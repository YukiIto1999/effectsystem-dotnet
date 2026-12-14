using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts;

/// <summary>Effect 型と効果実行 delegate のシンボル判定</summary>
/// <remarks>型情報を失う変換、直接実行、低水準な作成 API、副作用を実行できるデリゲートの判定</remarks>
internal static class EffectTypeFacts
{
    /// <summary>内部実行点の所有元を識別する assembly 名</summary>
    internal const string EffectSystemAssemblyName = "EffectSystem";

    /// <summary>効果記述型を識別する metadata 名</summary>
    internal const string EffectMetadataName = "EffectSystem.Domain.Effect";

    /// <summary>効果著述 API の型を識別する metadata 名</summary>
    internal const string EffectContextMetadataName = "EffectSystem.Domain.EffectContext";

    /// <summary>要求能力の基底契約を識別する metadata 名</summary>
    internal const string EffectRequirementsMetadataName =
        "EffectSystem.Domain.IEffectRequirements";

    /// <summary>能力要求の空集合型を識別する metadata 名</summary>
    internal const string NoRequirementsMetadataName = "EffectSystem.Domain.NoRequirements";

    /// <summary>効果記述を表す三引数型の識別</summary>
    /// <param name="type">検査する型</param>
    /// <returns>Effect 型なら true</returns>
    internal static bool IsEffectType(ITypeSymbol? type) =>
        type is INamedTypeSymbol named
        && named.OriginalDefinition.Name == "Effect"
        && named.OriginalDefinition.Arity == 3
        && named.OriginalDefinition.ContainingType is null
        && named.OriginalDefinition.ContainingNamespace.ToDisplayString()
            == EffectMetadataName.Substring(0, EffectMetadataName.LastIndexOf('.'));

    /// <summary>効果著述 API を提供する二引数型の識別</summary>
    /// <param name="type">検査する型</param>
    /// <returns>EffectContext 型なら true</returns>
    internal static bool IsEffectContextType(ITypeSymbol? type) =>
        type is INamedTypeSymbol named
        && named.OriginalDefinition.Name == "EffectContext"
        && named.OriginalDefinition.Arity == 2
        && named.OriginalDefinition.ContainingType is null
        && named.OriginalDefinition.ContainingNamespace.ToDisplayString()
            == EffectContextMetadataName.Substring(0, EffectContextMetadataName.LastIndexOf('.'));

    /// <summary>Effect 型境界を跨ぐ変換の識別</summary>
    /// <param name="source">変換元の型</param>
    /// <param name="target">変換先の型</param>
    /// <returns>Effect 型の消去または復元に当たるなら true</returns>
    internal static bool ErasesOrRecoversEffectType(ITypeSymbol? source, ITypeSymbol? target)
    {
        if (source is null || target is null)
            return false;

        var sourceIsEffect = IsEffectType(source);
        var targetIsEffect = IsEffectType(target);
        if (sourceIsEffect == targetIsEffect)
            return false;

        var effect = sourceIsEffect ? source : target;
        var other = sourceIsEffect ? target : source;
        return !IsNullableOfEffect(other, effect);
    }

    /// <summary>Effect 型から要求能力型を分離する試行</summary>
    /// <param name="type">分解する Effect 候補型</param>
    /// <param name="requirements">抽出した要求能力型</param>
    /// <returns>要求能力型を抽出できたなら true</returns>
    internal static bool TryGetEffectRequirements(ITypeSymbol? type, out ITypeSymbol requirements)
    {
        if (type is INamedTypeSymbol { TypeArguments.Length: 3 } named && IsEffectType(named))
        {
            requirements = named.TypeArguments[0];
            return true;
        }

        requirements = null!;
        return false;
    }

    /// <summary>能力要求を持たない Effect 型の識別</summary>
    /// <param name="type">検査する Effect 候補型</param>
    /// <returns>要求能力型が NoRequirements なら true</returns>
    internal static bool IsNoRequirementsEffect(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeArguments.Length: 3 } named
        && IsEffectType(named)
        && named.TypeArguments[0].ToDisplayString() == NoRequirementsMetadataName;

    /// <summary>指定 metadata 型を基底列に持つ型の識別</summary>
    /// <param name="type">基底列を調べる型</param>
    /// <param name="metadataName">照合する完全修飾 metadata 名</param>
    /// <returns>対象型または基底型が一致するなら true</returns>
    internal static bool IsTypeOrBase(ITypeSymbol? type, string metadataName)
    {
        for (
            var current = type as INamedTypeSymbol;
            current is not null;
            current = current.BaseType
        )
        {
            if (current.ToDisplayString() == metadataName)
                return true;
        }

        return false;
    }

    /// <summary>副作用 thunk を受ける著述 API の識別</summary>
    /// <param name="method">検査する method</param>
    /// <returns>低水準な <c>Effect</c> 作成メソッドの場合は <c>true</c></returns>
    internal static bool IsRawThunkFactory(IMethodSymbol method) =>
        !method.IsStatic
        && IsEffectContextType(method.OriginalDefinition.ContainingType)
        && method.Name is "Sync" or "Try" or "AcquireRelease";

    /// <summary>run delegate を直接受ける内部 constructor の識別</summary>
    /// <param name="constructor">検査する constructor</param>
    /// <returns>Effect の内部 constructor なら true</returns>
    internal static bool IsRawThunkEffectConstructor(IMethodSymbol? constructor) =>
        constructor is { MethodKind: MethodKind.Constructor, Parameters.Length: 1 }
        && constructor.ContainingAssembly.Name == EffectSystemAssemblyName
        && IsEffectType(constructor.ContainingType)
        && constructor.Parameters[0].Type.TypeKind == TypeKind.Delegate;

    /// <summary>Effect を境界外で実行できる内部 method の識別</summary>
    /// <param name="method">検査する method</param>
    /// <returns>Effect の内部実行 method なら true</returns>
    internal static bool IsDirectEffectRun(IMethodSymbol method) =>
        !method.IsStatic
        && method.DeclaredAccessibility == Accessibility.Internal
        && method.ContainingAssembly.Name == EffectSystemAssemblyName
        && IsEffectType(method.ContainingType);

    /// <summary>Effect 値を保持する nullable wrapper の識別</summary>
    /// <param name="candidate">nullable wrapper 候補の型</param>
    /// <param name="effect">保持対象の Effect 型</param>
    /// <returns>同じ Effect 型を包む nullable 型なら true</returns>
    private static bool IsNullableOfEffect(ITypeSymbol? candidate, ITypeSymbol effect) =>
        candidate
            is INamedTypeSymbol
            {
                OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
                TypeArguments.Length: 1,
            } nullable
        && SymbolEqualityComparer.Default.Equals(nullable.TypeArguments[0], effect);
}
