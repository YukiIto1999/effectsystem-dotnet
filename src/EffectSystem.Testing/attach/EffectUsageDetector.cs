using Microsoft.CodeAnalysis;
using TypeModeling.Testing.Attach;

namespace EffectSystem.Testing.Attach;

/// <summary>Effect 型の semantic 利用検出器</summary>
public sealed class EffectUsageDetector : IGuardedFeatureDetector
{
    /// <summary>Effect 型の宣言元を識別する名前空間</summary>
    private const string EffectNamespace = "EffectSystem.Domain";

    /// <summary>Effect 型利用の semantic 走査</summary>
    private static readonly GuardedTypeUsageWalk UsageWalk = new(
        leafPredicate: IsEffectType,
        includeDeclaredTypes: false,
        includeDelegateSignatures: true);

    /// <summary>Effect 型の利用判定</summary>
    /// <param name="compilation">検査対象 compilation</param>
    /// <returns>Effect 型を使う場合に true</returns>
    public bool UsesGuardedFeature(Compilation compilation) =>
        UsageWalk.UsesGuardedFeature(compilation);

    /// <summary>Effect 型の直接判定</summary>
    /// <param name="type">検査する型</param>
    /// <returns>Effect 型の場合に true</returns>
    private static bool IsEffectType(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named)
            return false;

        var definition = named.OriginalDefinition;
        return definition.Name == "Effect" &&
               definition.Arity == 3 &&
               definition.ContainingType is null &&
               definition.ContainingNamespace.ToDisplayString() == EffectNamespace;
    }
}
