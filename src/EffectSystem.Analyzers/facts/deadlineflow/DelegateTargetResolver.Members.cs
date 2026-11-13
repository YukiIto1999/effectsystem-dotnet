using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>field・property・引数と factory が返す delegate 値の解決</summary>
internal sealed partial class DelegateTargetResolver
{
    /// <summary>field・property・引数へ書き込まれた delegate 値の収集</summary>
    /// <param name="member">参照された field・property・引数</param>
    /// <param name="bodyKnown">getter の本体から値を収集できる真偽</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectMember(
        ISymbol member,
        bool bodyKnown,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        if (!visits.Add(member, null))
            return;

        if (!bodyKnown && !Model.DelegateDefinitions.TryGetDefinitions(member, out _))
            targets.MarkUnresolved();

        foreach (var definition in DefinitionsOf(member))
            Collect(definition, null, targets, visits);
    }

    /// <summary>property の参照が返す delegate 値の収集</summary>
    /// <param name="reference">property の参照</param>
    /// <param name="frame">参照を含む factory の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectProperty(
        IPropertyReferenceOperation reference,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        var getter = reference.Property.GetMethod;
        if (getter is null || !TryGetFactory(getter, out var unit))
        {
            CollectMember(reference.Property, false, targets, visits);
            return;
        }

        CollectMember(reference.Property, true, targets, visits);
        CollectReturns(
            unit,
            reference,
            getter,
            CallArgument.From(reference.Arguments),
            frame,
            targets,
            visits
        );
    }

    /// <summary>source の factory の呼出しが返す delegate 値の収集</summary>
    /// <param name="invocation">factory の呼出し</param>
    /// <param name="frame">呼出しを含む factory の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectInvocation(
        IInvocationOperation invocation,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        var method = invocation.TargetMethod;
        if (!TryGetFactory(method, out var unit))
        {
            targets.MarkUnresolved();
            return;
        }

        CollectReturns(
            unit,
            invocation,
            method,
            CallArgument.From(invocation.Arguments),
            frame,
            targets,
            visits
        );
    }

    /// <summary>source の演算子と変換の呼出しが返す delegate 値の収集</summary>
    /// <param name="operation">演算子か変換の operation</param>
    /// <param name="method">operation が呼ぶ演算子の method</param>
    /// <param name="frame">operation を含む factory の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectOperator(
        IOperation operation,
        IMethodSymbol method,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        if (!TryGetFactory(method, out var unit))
        {
            targets.MarkUnresolved();
            return;
        }

        CollectReturns(
            unit,
            operation,
            method,
            CallArgument.Operands(operation, method),
            frame,
            targets,
            visits
        );
    }

    /// <summary>factory の全ての戻り値の呼出し文脈つきの収集</summary>
    /// <param name="unit">factory の単位</param>
    /// <param name="call">factory を呼ぶ呼出しか getter の参照</param>
    /// <param name="method">呼び出される factory の method か getter</param>
    /// <param name="arguments">呼出しの実引数</param>
    /// <param name="frame">呼出しを含む factory の呼出し文脈で最上位の式なら null</param>
    /// <param name="targets">収集結果の格納先</param>
    /// <param name="visits">循環を防ぐ訪問記録</param>
    private void CollectReturns(
        DeadlineUnit unit,
        IOperation call,
        IMethodSymbol method,
        ImmutableArray<CallArgument> arguments,
        DelegateFrame? frame,
        DelegateTargets targets,
        DelegateVisits visits
    )
    {
        if (IsActive(frame, call))
        {
            targets.MarkUnresolved();
            return;
        }

        var inner = new DelegateFrame(call, method, arguments, frame);
        var returns = unit.Operations()
            .OfType<IReturnOperation>()
            .Where(returned =>
                returned.Kind == OperationKind.Return
                && returned.ReturnedValue is not null
                && ReferenceEquals(
                    DeadlineOperationFacts.EnclosingFunction(returned),
                    unit.Function
                )
            );
        foreach (var returned in returns)
            Collect(returned.ReturnedValue, inner, targets, visits);
    }

    /// <summary>同じ呼出しを展開中の再帰の判定</summary>
    /// <param name="frame">展開中の呼出し文脈</param>
    /// <param name="call">展開しようとする呼出しか getter の参照</param>
    /// <returns>展開中の文脈の連鎖に同じ呼出しがある場合に true</returns>
    private static bool IsActive(DelegateFrame? frame, IOperation call)
    {
        for (var current = frame; current is not null; current = current.Caller)
        {
            if (ReferenceEquals(current.Call, call))
                return true;
        }

        return false;
    }

    /// <summary>戻り値を source の本体から求められる factory の判定</summary>
    /// <param name="method">呼び出される method か getter</param>
    /// <param name="unit">factory の単位の格納先</param>
    /// <returns>実行時の型で決まらない source の本体を持つなら true</returns>
    private bool TryGetFactory(IMethodSymbol method, out DeadlineUnit unit) =>
        Model.TryGetUnit(method, out unit)
        && method.MethodKind != MethodKind.DelegateInvoke
        && !DeadlineOperationFacts.IsDispatched(method);

    /// <summary>member に記録された書込みの値の列挙</summary>
    /// <param name="member">定義値を調べる field・property・引数</param>
    /// <returns>代入と初期化の値に続く呼出し元が渡した実引数</returns>
    private IEnumerable<IOperation> DefinitionsOf(ISymbol member)
    {
        var written = Model.DelegateDefinitions.TryGetDefinitions(member, out var recorded)
            ? recorded.AsEnumerable()
            : Enumerable.Empty<IOperation>();
        var passed =
            FollowCallSites
            && Model.CallSiteDelegates.TryGetDefinitions(
                member.OriginalDefinition,
                out var arguments
            )
                ? arguments.AsEnumerable()
                : Enumerable.Empty<IOperation>();
        return written.Concat(passed);
    }
}
