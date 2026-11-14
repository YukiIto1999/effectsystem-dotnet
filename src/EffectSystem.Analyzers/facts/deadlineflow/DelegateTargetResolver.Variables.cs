using EffectSystem.Analyzers.Facts.LocalValueFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>local と引数へ到達する delegate 値の解決</summary>
internal sealed partial class DelegateTargetResolver
{
    /// <summary>ローカル変数へ到達する delegate 値の収集</summary>
    /// <param name="reference">ローカル変数の参照</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectLocal(
        ILocalReferenceOperation reference,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        if (!visits.Add(reference.Local, frame))
            return;

        var reaching = ReachingSymbolValues(
            reference.Local,
            DeadlineOperationFacts.Topmost(reference),
            reference.Syntax.SpanStart,
            EntriesOf(frame)
        );
        if (reaching.Values.Count == 0)
            targets.MarkUnresolved();

        CollectDefinitions(reaching.Values, frame, targets, visits);
    }

    /// <summary>引数の参照が指す delegate 値の収集</summary>
    /// <param name="reference">引数の参照</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectParameter(
        IParameterReferenceOperation reference,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        var root = DeadlineOperationFacts.Topmost(reference);
        var writes = VariableWriteIndex.Of(root, reference.Parameter);
        if (writes.Items.Count == 0)
        {
            CollectIncoming(reference.Parameter, frame, targets, visits);
            return;
        }

        if (!visits.Add(reference.Parameter, frame, reference.Syntax.SpanStart))
            return;

        if (writes.IsFlowInsensitiveAt(reference))
            CollectWrites(reference.Parameter, writes, frame, targets, visits);
        else
            CollectReaching(reference, root, frame, targets, visits);
    }

    /// <summary>本体の全ての書込みと呼出し時の値の収集</summary>
    /// <param name="parameter">書き込まれる引数</param>
    /// <param name="writes">引数への本体の全ての書込み</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectWrites(
        IParameterSymbol parameter,
        VariableWrites writes,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        for (var index = 0; index < writes.Items.Count; index++)
        {
            var write = writes.Items[index];
            if (write.Value is null)
                targets.MarkUnresolved();
            else
                Collect(write.Value, frame, targets, visits);
        }

        CollectIncoming(parameter, frame, targets, visits);
    }

    /// <summary>参照の位置へ到達する定義と残る呼出し時の値の収集</summary>
    /// <param name="reference">引数の参照</param>
    /// <param name="root">引数を含む本体の起点</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectReaching(
        IParameterReferenceOperation reference,
        IOperation root,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        var reaching = ReachingDefinitions.BeforeOwnAssignment(
            reference.Parameter,
            root,
            reference.Syntax.SpanStart,
            EntriesOf(frame)
        );
        CollectDefinitions(reaching.Values, frame, targets, visits);

        if (reaching.IncomingReaches && reaching.IncomingPresent)
            CollectPresentIncoming(reference.Parameter, frame, targets, visits);
        else if (reaching.IncomingReaches)
            CollectIncoming(reference.Parameter, frame, targets, visits);
        else if (reaching.Values.Count == 0)
            targets.MarkUnresolved();
    }

    /// <summary>参照の位置へ到達する定義値が持つ delegate 値の収集</summary>
    /// <param name="definitions">参照の位置へ到達する定義値</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    /// <remarks>合体代入が代入先の null でないことを確かめた経路の定義値は、null の欠如を除いて集める規則</remarks>
    private void CollectDefinitions(
        List<ReachingDefinition> definitions,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        foreach (var definition in definitions)
        {
            if (definition.Present)
                CollectPresent(definition.Value, frame, targets, visits);
            else
                Collect(definition.Value, frame, targets, visits);
        }
    }

    /// <summary>引数へ呼出し時に渡された delegate 値の収集</summary>
    /// <param name="parameter">参照された引数</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectIncoming(
        IParameterSymbol parameter,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        if (frame?.BindingOf(parameter) is { } binding)
        {
            Collect(binding.Argument.Value, binding.Scope.Caller, targets, visits);
            return;
        }

        if (frame is not null)
            targets.NoteUnbound(parameter);

        CollectMember(parameter, false, targets, visits);
    }

    /// <summary>合体代入が null でないと確かめた後に残る呼出し時の delegate 値の収集</summary>
    /// <param name="parameter">参照された引数</param>
    /// <param name="frame">参照を含む本体の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    /// <remarks>null の実引数は残らないので欠如を除き、追跡できない実引数は未解決のまま残す規則</remarks>
    private void CollectPresentIncoming(
        IParameterSymbol parameter,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        var incoming = new DelegateTargets();
        CollectIncoming(parameter, frame, incoming, visits);
        targets.AbsorbPresent(incoming);
    }
}
