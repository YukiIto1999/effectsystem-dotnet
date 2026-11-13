using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>framework の呼出しが値の演算か、利用側の callback へ到達し得ないかの判定</summary>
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
        "System.Double");

    /// <summary>型が値の演算だけを行う framework の型かの判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns>framework の値型か演算型なら true</returns>
    internal static bool IsValueType(ITypeSymbol? type) =>
        type is not null &&
        FrameworkAssemblies.IsFramework(type.ContainingAssembly) &&
        ValueTypes.Contains(type.OriginalDefinition.ToDisplayString());

    /// <summary>method が値の演算だけを行う framework の member かの判定</summary>
    /// <param name="method">判定する method</param>
    /// <returns>引数の値から結果を計算する member なら true</returns>
    internal static bool CarriesValue(IMethodSymbol method) => IsValueType(method.ContainingType);

    /// <summary>framework の method が利用側の callback や override へ到達し得ないかの判定</summary>
    /// <param name="method">判定する method</param>
    /// <returns>署名付き framework の非 virtual で非 generic な member で、全ての引数が値型か sealed な型なら true</returns>
    internal static bool IsCallbackFree(IMethodSymbol method) =>
        FrameworkAssemblies.IsFramework(method.ContainingAssembly) &&
        !method.IsVirtual &&
        !method.IsAbstract &&
        !method.IsOverride &&
        !method.IsGenericMethod &&
        method.ContainingType.TypeKind != TypeKind.Interface &&
        method.Parameters.All(parameter => CannotCarryCallback(parameter.Type));

    /// <summary>型の値が利用側の callback や override を運べないかの判定</summary>
    /// <param name="type">判定する引数の型</param>
    /// <returns>値型か sealed な型で、delegate、型引数、dynamic でなければ true。利用側が派生できる型と interface は false</returns>
    private static bool CannotCarryCallback(ITypeSymbol type) =>
        type switch
        {
            IArrayTypeSymbol array => CannotCarryCallback(array.ElementType),
            ITypeParameterSymbol => false,
            IDynamicTypeSymbol => false,
            _ => type.TypeKind != TypeKind.Delegate && (type.IsValueType || type.IsSealed),
        };
}
