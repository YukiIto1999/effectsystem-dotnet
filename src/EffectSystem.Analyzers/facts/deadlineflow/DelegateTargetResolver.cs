using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>delegate 値が呼び出し得る method の解決</summary>
/// <param name="model">member の定義値を保持する model</param>
internal sealed class DelegateTargetResolver(DeadlineFlowModel model)
{
    /// <summary>delegate 値から source で追跡できる呼出し先の収集</summary>
    /// <param name="value">呼び出す delegate 値</param>
    /// <returns>解決できた呼出し先と、解決できない値の有無</returns>
    internal DelegateTargets Resolve(IOperation? value)
    {
        var targets = new DelegateTargets();
        Collect(value, targets, new HashSet<ISymbol>(SymbolEqualityComparer.Default));
        return targets;
    }

    /// <summary>delegate 値の形に応じた呼出し先の再帰的な収集</summary>
    /// <param name="value">呼出し先を解決する delegate 値</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visited">循環を防ぐ訪問済み symbol 集合</param>
    private void Collect(IOperation? value, DelegateTargets targets, HashSet<ISymbol> visited)
    {
        switch (value is null ? null : OperationTraversalFacts.UnwrapConversionsAndParentheses(value))
        {
            case IDelegateCreationOperation creation:
                Collect(creation.Target, targets, visited);
                break;
            case IAnonymousFunctionOperation function:
                targets.Methods.Add(function.Symbol);
                break;
            case IMethodReferenceOperation reference:
                targets.Methods.Add(reference.Method);
                break;
            case ILocalReferenceOperation local:
                CollectLocal(local, targets, visited);
                break;
            case IFieldReferenceOperation field:
                CollectMember(field.Field, targets, visited);
                break;
            case IPropertyReferenceOperation property:
                CollectMember(property.Property, targets, visited);
                break;
            case IConditionalOperation conditional:
                Collect(conditional.WhenTrue, targets, visited);
                Collect(conditional.WhenFalse, targets, visited);
                break;
            case ICoalesceOperation coalesce:
                Collect(coalesce.Value, targets, visited);
                Collect(coalesce.WhenNull, targets, visited);
                break;
            default:
                targets.MarkUnresolved();
                break;
        }
    }

    /// <summary>ローカル変数へ到達する delegate 値の収集</summary>
    /// <param name="reference">ローカル変数の参照</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visited">循環を防ぐ訪問済み symbol 集合</param>
    private void CollectLocal(ILocalReferenceOperation reference, DelegateTargets targets, HashSet<ISymbol> visited)
    {
        if (!visited.Add(reference.Local))
            return;

        var values = ReachingLocalValues(
            reference.Local,
            DeadlineOperationFacts.Topmost(reference),
            reference.Syntax.SpanStart);
        if (values.Count == 0)
            targets.MarkUnresolved();

        foreach (var value in values)
            Collect(value, targets, visited);
    }

    /// <summary>field か property へ書き込まれた delegate 値の収集</summary>
    /// <param name="member">参照された field か property</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visited">循環を防ぐ訪問済み symbol 集合</param>
    private void CollectMember(ISymbol member, DelegateTargets targets, HashSet<ISymbol> visited)
    {
        if (!visited.Add(member))
            return;

        var definitions = model.DelegateDefinitions(member);
        if (definitions.Count == 0)
            targets.MarkUnresolved();

        foreach (var definition in definitions)
            Collect(definition, targets, visited);
    }
}
