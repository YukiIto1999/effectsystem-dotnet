using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>async method の state machine を駆動する builder が標準 framework のものかの判定</summary>
internal static class AsyncMethodBuilders
{
    /// <summary>builder を指定する属性の照合 key</summary>
    private const string BuilderAttribute =
        "System.Runtime.CompilerServices.AsyncMethodBuilderAttribute";

    /// <summary>builder の属性を持たず compiler が framework の機構へ直接結ぶ戻り値の型</summary>
    private static readonly ImmutableHashSet<string> FrameworkReturnTypes = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.Threading.Tasks.Task",
        "System.Threading.Tasks.Task`1",
        "System.Threading.Tasks.ValueTask",
        "System.Threading.Tasks.ValueTask`1",
        "System.Collections.Generic.IAsyncEnumerable`1",
        "System.Collections.Generic.IAsyncEnumerator`1"
    );

    /// <summary>method の async state machine が標準 framework の builder だけで駆動されるかの判定</summary>
    /// <param name="method">判定する method・local function・匿名関数</param>
    /// <returns>非 async か選ばれる builder が署名付き framework のものなら true</returns>
    /// <remarks>戻り値の型より method の属性を優先した builder の選択</remarks>
    internal static bool UsesFrameworkBuilder(IMethodSymbol method)
    {
        if (!method.IsAsync)
            return true;

        var overridden = BuilderAttributeOf(method.GetAttributes());
        if (overridden is not null)
            return IsFrameworkBuilder(overridden);

        var returnType = method.ReturnType;
        if (returnType.SpecialType == SpecialType.System_Void || IsFrameworkReturnType(returnType))
            return true;

        var declared = BuilderAttributeOf(returnType.OriginalDefinition.GetAttributes());
        return declared is not null && IsFrameworkBuilder(declared);
    }

    /// <summary>署名付き framework が compiler の既定で結ぶ戻り値の型かの判定</summary>
    /// <param name="returnType">async method の戻り値の型</param>
    /// <returns>Task 系か非同期の列挙の framework の型なら true</returns>
    private static bool IsFrameworkReturnType(ITypeSymbol returnType) =>
        returnType is INamedTypeSymbol named
        && FrameworkAssemblies.IsFramework(named.ContainingAssembly)
        && FrameworkReturnTypes.Contains(FrameworkMemberKey.TypeKey(named));

    /// <summary>署名付き framework の builder 属性</summary>
    /// <param name="attributes">method か型の属性</param>
    /// <returns>属性が無ければ <c>null</c></returns>
    private static AttributeData? BuilderAttributeOf(ImmutableArray<AttributeData> attributes) =>
        attributes.FirstOrDefault(attribute =>
            attribute.AttributeClass is { } attributeClass
            && FrameworkAssemblies.IsFramework(attributeClass.ContainingAssembly)
            && FrameworkMemberKey.TypeKey(attributeClass) == BuilderAttribute
        );

    /// <summary>builder 属性が指す型が署名付き framework のものかの判定</summary>
    /// <param name="attribute">builder 属性</param>
    /// <returns>引数の型を解決でき framework の署名鍵の assembly が宣言していれば true</returns>
    private static bool IsFrameworkBuilder(AttributeData attribute) =>
        attribute.ConstructorArguments.Length == 1
        && attribute.ConstructorArguments[0].Value is ITypeSymbol builder
        && FrameworkAssemblies.IsFramework(builder.ContainingAssembly);
}
