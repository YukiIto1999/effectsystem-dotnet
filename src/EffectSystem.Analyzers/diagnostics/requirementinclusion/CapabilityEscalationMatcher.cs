using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.CapabilityMaterialFacts;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;
using static EffectSystem.Analyzers.Facts.RequirementType.RequirementTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.RequirementInclusion;

/// <summary>要求能力昇格規則の照合器</summary>
internal static class CapabilityEscalationMatcher
{
    /// <summary>runtime 型消去包装を除いた能力値の型解決</summary>
    /// <param name="operation">能力値を表す operation</param>
    /// <returns>静的な発生源型と型消去通過フラグ</returns>
    internal static (ITypeSymbol? Type, bool RuntimeErased) CapabilitySource(IOperation operation)
    {
        var runtimeErased = false;
        while (true)
        {
            if (operation is IParenthesizedOperation parenthesized)
            {
                operation = parenthesized.Operand;
                continue;
            }

            if (
                operation is IConversionOperation { Type: { } convertedType } conversion
                && (
                    convertedType.SpecialType == SpecialType.System_Object
                    || convertedType.TypeKind == TypeKind.Dynamic
                )
            )
            {
                runtimeErased = true;
                operation = conversion.Operand;
                continue;
            }

            break;
        }

        return (operation.Type, runtimeErased);
    }

    /// <summary>pattern 内にある未宣言能力型の検索</summary>
    /// <param name="source">pattern 入力の発生源型</param>
    /// <param name="runtimeErased">runtime 型を経由していれば true</param>
    /// <param name="pattern">検査する pattern operation</param>
    /// <param name="compilation">暗黙変換を判定する compilation</param>
    /// <param name="classifier">compilation 固有の契約 classifier</param>
    /// <returns>昇格先となる最初の能力型</returns>
    internal static ITypeSymbol? FindEscalatedPatternTarget(
        ITypeSymbol? source,
        bool runtimeErased,
        IPatternOperation pattern,
        Compilation? compilation,
        InterfaceContractClassifier classifier
    ) => FindEscalatedPatternTargetCore(source, runtimeErased, pattern, compilation, classifier);

    /// <summary>型変換が未宣言能力を復元するかの判定</summary>
    /// <param name="source">変換元の型</param>
    /// <param name="target">変換先の型</param>
    /// <param name="runtimeErased">runtime 型を経由していれば true</param>
    /// <param name="compilation">暗黙変換を判定する compilation</param>
    /// <param name="classifier">compilation 固有の契約 classifier</param>
    /// <returns>能力を不正に昇格するなら true</returns>
    internal static bool IsCapabilityEscalation(
        ITypeSymbol? source,
        ITypeSymbol? target,
        bool runtimeErased,
        Compilation? compilation,
        InterfaceContractClassifier classifier
    )
    {
        if (
            source is null
            || target is null
            || StaticallyIncludesRequirement(source, target)
            || (
                !runtimeErased
                && source.TypeKind != TypeKind.Dynamic
                && compilation?.HasImplicitConversion(source, target) == true
            )
        )
        {
            return false;
        }

        if (IsEffectRequirementsValueType(source) && IsEffectRequirementsType(target))
        {
            return runtimeErased
                || source.ToDisplayString() == NoRequirementsMetadataName
                || source is not INamedTypeSymbol { TypeKind: TypeKind.Class, IsSealed: true };
        }

        return IsCapabilityContract(target, classifier)
            && CanRecoverCapabilityContract(source, runtimeErased);
    }

    /// <summary>入れ子 pattern から昇格先能力型を再帰検索する処理</summary>
    /// <param name="source">pattern 入力の発生源型</param>
    /// <param name="runtimeErased">runtime 型を経由していれば true</param>
    /// <param name="operation">現在調べる pattern operation</param>
    /// <param name="compilation">暗黙変換を判定する compilation</param>
    /// <param name="classifier">compilation 固有の契約 classifier</param>
    /// <returns>昇格先となる最初の能力型</returns>
    private static ITypeSymbol? FindEscalatedPatternTargetCore(
        ITypeSymbol? source,
        bool runtimeErased,
        IOperation operation,
        Compilation? compilation,
        InterfaceContractClassifier classifier
    )
    {
        if (
            operation is IPatternOperation pattern
            && IsCapabilityEscalation(
                source,
                pattern.NarrowedType,
                runtimeErased,
                compilation,
                classifier
            )
        )
        {
            return pattern.NarrowedType;
        }

        foreach (var child in operation.ChildOperations)
        {
            if (
                FindEscalatedPatternTargetCore(
                    source,
                    runtimeErased,
                    child,
                    compilation,
                    classifier
                ) is
                { } target
            )
            {
                return target;
            }
        }

        return null;
    }

    /// <summary>発生源型から依存 interface を runtime に復元できるかの判定</summary>
    /// <param name="source">変換元の型</param>
    /// <param name="runtimeErased">runtime 型を経由していれば true</param>
    /// <returns>依存 interface を復元できる形なら true</returns>
    private static bool CanRecoverCapabilityContract(ITypeSymbol source, bool runtimeErased) =>
        runtimeErased
        || source.TypeKind == TypeKind.Dynamic
        || source is ITypeParameterSymbol
        || source is INamedTypeSymbol { TypeKind: TypeKind.Interface }
        || source is INamedTypeSymbol { TypeKind: TypeKind.Class, IsSealed: false };
}
