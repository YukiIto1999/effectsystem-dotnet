using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>Deadline 由来の値を引数から結果へ運ぶだけの framework の値演算の判定</summary>
internal static class FrameworkCallFacts
{
    /// <summary>入力から結果を計算するだけの framework の型</summary>
    private static readonly ImmutableHashSet<string> ValueTypes = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.TimeSpan",
        "System.DateTimeOffset",
        "System.DateTime",
        "System.Math",
        "System.Convert",
        "System.Nullable<T>",
        "System.Int32",
        "System.Int64",
        "System.UInt32",
        "System.Double",
        "System.Decimal"
    );

    /// <summary>型が値の演算だけを行う framework の型の判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns>framework の値型か演算型なら true</returns>
    internal static bool IsValueType(ITypeSymbol? type) =>
        type is not null
        && FrameworkAssemblies.IsFramework(type.ContainingAssembly)
        && ValueTypes.Contains(type.OriginalDefinition.ToDisplayString());

    /// <summary>型が <c>Nullable&lt;T&gt;</c> の判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns>値型の nullable なら true</returns>
    internal static bool IsNullable(ITypeSymbol? type) =>
        type?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;

    /// <summary>method が値の演算だけを行う framework の member の判定</summary>
    /// <param name="method">判定する method</param>
    /// <returns>引数の値から結果を計算する member なら true</returns>
    internal static bool CarriesValue(IMethodSymbol method) => IsValueType(method.ContainingType);
}
