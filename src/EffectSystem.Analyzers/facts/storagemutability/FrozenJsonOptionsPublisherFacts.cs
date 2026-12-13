using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.StorageMutability;

/// <summary>凍結済み JsonSerializerOptions 発行元の記録</summary>
internal static class FrozenJsonOptionsPublisherFacts
{
    /// <summary>凍結 factory を最上位 initializer に使う発行元の収集</summary>
    /// <param name="operation">検査する initializer operation</param>
    /// <param name="jsonSerializerOptionsType">JsonSerializerOptions の型シンボル</param>
    /// <param name="frozenJsonOptionsMethods">許可された凍結 factory 群</param>
    /// <param name="publishers">確認済み発行元の格納先</param>
    internal static void Record(
        IOperation operation,
        INamedTypeSymbol? jsonSerializerOptionsType,
        ImmutableArray<IMethodSymbol> frozenJsonOptionsMethods,
        ConcurrentDictionary<ISymbol, byte> publishers
    )
    {
        if (
            jsonSerializerOptionsType is null
            || !IsFrozenFactoryInitializer(operation, frozenJsonOptionsMethods)
        )
        {
            return;
        }

        switch (operation)
        {
            case IFieldInitializerOperation fieldInitializer:
                RecordFields(fieldInitializer, jsonSerializerOptionsType, publishers);
                break;
            case IPropertyInitializerOperation propertyInitializer:
                RecordProperties(propertyInitializer, jsonSerializerOptionsType, publishers);
                break;
        }
    }

    /// <summary>initializer の最上位値が凍結 factory の呼び出しかの判定</summary>
    /// <param name="operation">検査する initializer operation</param>
    /// <param name="frozenJsonOptionsMethods">許可された凍結 factory 群</param>
    /// <returns>最上位値が許可された凍結 factory の呼び出しなら true</returns>
    private static bool IsFrozenFactoryInitializer(
        IOperation operation,
        ImmutableArray<IMethodSymbol> frozenJsonOptionsMethods
    ) =>
        !frozenJsonOptionsMethods.IsEmpty
        && InitializerValue(operation) is IInvocationOperation invocation
        && frozenJsonOptionsMethods.Any(method =>
            SymbolEqualityComparer.Default.Equals(method, invocation.TargetMethod)
        );

    /// <summary>再代入できない static field の発行元の記録</summary>
    /// <param name="fieldInitializer">凍結 factory を値に持つ field initializer</param>
    /// <param name="jsonSerializerOptionsType">JsonSerializerOptions の型シンボル</param>
    /// <param name="publishers">確認済み発行元の格納先</param>
    private static void RecordFields(
        IFieldInitializerOperation fieldInitializer,
        INamedTypeSymbol jsonSerializerOptionsType,
        ConcurrentDictionary<ISymbol, byte> publishers
    )
    {
        foreach (var field in fieldInitializer.InitializedFields)
        {
            if (
                field.IsStatic
                && field.IsReadOnly
                && SymbolEqualityComparer.Default.Equals(field.Type, jsonSerializerOptionsType)
            )
            {
                publishers.TryAdd(field, 0);
            }
        }
    }

    /// <summary>設定経路を制限した static property の発行元の記録</summary>
    /// <param name="propertyInitializer">凍結 factory を値に持つ property initializer</param>
    /// <param name="jsonSerializerOptionsType">JsonSerializerOptions の型シンボル</param>
    /// <param name="publishers">確認済み発行元の格納先</param>
    private static void RecordProperties(
        IPropertyInitializerOperation propertyInitializer,
        INamedTypeSymbol jsonSerializerOptionsType,
        ConcurrentDictionary<ISymbol, byte> publishers
    )
    {
        foreach (var property in propertyInitializer.InitializedProperties)
        {
            if (
                property.IsStatic
                && (property.SetMethod is null || property.SetMethod.IsInitOnly)
                && SymbolEqualityComparer.Default.Equals(property.Type, jsonSerializerOptionsType)
            )
            {
                publishers.TryAdd(property, 0);
            }
        }
    }

    /// <summary>宣言 initializer が保持する最上位値の抽出</summary>
    /// <param name="initializer">値を取り出す initializer operation</param>
    /// <returns>initializer の値または null</returns>
    private static IOperation? InitializerValue(IOperation initializer) =>
        initializer switch
        {
            IFieldInitializerOperation fieldInitializer => fieldInitializer.Value,
            IPropertyInitializerOperation propertyInitializer => propertyInitializer.Value,
            _ => null,
        };
}
