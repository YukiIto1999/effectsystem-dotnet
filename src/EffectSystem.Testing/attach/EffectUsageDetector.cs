using Microsoft.CodeAnalysis;
using TypeModeling.Testing.Attach;

namespace EffectSystem.Testing.Attach;

/// <summary>Roslynコンパイル内で <c>Effect&lt;,,&gt;</c> が使われているかを判定する</summary>
/// <remarks>型の使用箇所とデリゲートのシグネチャを検査し、<c>Effect</c> 型そのものの宣言は検査しない</remarks>
public sealed class EffectUsageDetector : IGuardedFeatureDetector
{
    /// <summary>Effect 型の宣言元を識別する名前空間</summary>
    private const string EffectNamespace = "EffectSystem.Domain";

    /// <summary>Effect 型利用の semantic 走査</summary>
    private static readonly GuardedTypeUsageWalk UsageWalk = new(
        leafPredicate: IsEffectType,
        includeDeclaredTypes: false,
        includeDelegateSignatures: true);

    /// <summary>指定されたコンパイルが <c>Effect&lt;,,&gt;</c> を参照しているか判定する</summary>
    /// <param name="compilation">型の使用箇所を検査するRoslynコンパイル</param>
    /// <returns><c>EffectSystem.Domain.Effect&lt;,,&gt;</c> の使用が見つかった場合は <c>true</c></returns>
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
