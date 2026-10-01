using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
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
    [SuppressMessage(
        "Critical Code Smell",
        "S3776",
        Justification = "基線台帳 docs/conformance-baseline.json の S3776-004(複雑さ 16)。field と property の initializer の発行元判定を一つの switch で処理")]
    internal static void Record(
        IOperation operation,
        INamedTypeSymbol? jsonSerializerOptionsType,
        ImmutableArray<IMethodSymbol> frozenJsonOptionsMethods,
        ConcurrentDictionary<ISymbol, byte> publishers)
    {
        if (jsonSerializerOptionsType is null ||
            frozenJsonOptionsMethods.IsEmpty ||
            InitializerValue(operation) is not
                IInvocationOperation invocation ||
            !frozenJsonOptionsMethods.Any(method =>
                SymbolEqualityComparer.Default.Equals(
                    method,
                    invocation.TargetMethod)))
        {
            return;
        }

        switch (operation)
        {
            case IFieldInitializerOperation fieldInitializer:
                foreach (var field in fieldInitializer.InitializedFields)
                {
                    if (field.IsStatic &&
                        field.IsReadOnly &&
                        SymbolEqualityComparer.Default.Equals(
                            field.Type,
                            jsonSerializerOptionsType))
                    {
                        publishers.TryAdd(field, 0);
                    }
                }
                break;
            case IPropertyInitializerOperation propertyInitializer:
                foreach (var property in
                         propertyInitializer.InitializedProperties)
                {
                    if (property.IsStatic &&
                        (property.SetMethod is null ||
                         property.SetMethod.IsInitOnly) &&
                        SymbolEqualityComparer.Default.Equals(
                            property.Type,
                            jsonSerializerOptionsType))
                    {
                        publishers.TryAdd(property, 0);
                    }
                }
                break;
        }
    }

    /// <summary>宣言 initializer が保持する最上位値の抽出</summary>
    /// <param name="initializer">値を取り出す initializer operation</param>
    /// <returns>initializer の値または null</returns>
    private static IOperation? InitializerValue(IOperation initializer) =>
        initializer switch
        {
            IFieldInitializerOperation fieldInitializer =>
                fieldInitializer.Value,
            IPropertyInitializerOperation propertyInitializer =>
                propertyInitializer.Value,
            _ => null,
        };
}
