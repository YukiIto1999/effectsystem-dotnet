using System.Collections.Generic;
using System.Linq;
using EffectSystem.Analyzers.Facts.LocalValueFlow;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>入口の呼出し graph が <c>EffectRuntime.Run</c> へ到達しないことの証明</summary>
/// <param name="model">呼出し単位を保持する model</param>
internal sealed partial class RunReachability(DeadlineFlowModel model)
{
    /// <summary>全ての呼出し元を証明できないので呼出し元の実引数を辿らない delegate の呼出し先の解決器</summary>
    private readonly DelegateTargetResolver _delegates = new(model, followCallSites: false);

    /// <summary>framework の ValueTask 系の await が利用側の IValueTaskSource を起動しないことを値の起源から証明する器</summary>
    private readonly AwaitableOrigin _origins = new(model);

    /// <summary>入口ごとの証明の結果</summary>
    private readonly Dictionary<ISymbol, bool> _proofs = new(SymbolEqualityComparer.Default);

    /// <summary>入口の source から見える全ての呼出しが Run へ到達しないことの判定</summary>
    /// <param name="unit">入口の単位</param>
    /// <returns>Run への到達も追跡できない呼出しも無いと証明できた場合だけ true</returns>
    internal bool IsRunFree(DeadlineUnit unit)
    {
        if (!_proofs.TryGetValue(unit.Symbol, out var proven))
        {
            proven = Explore(unit, new HashSet<ISymbol>(SymbolEqualityComparer.Default));
            _proofs[unit.Symbol] = proven;
        }

        return proven;
    }

    /// <summary>単位の本体と入れ子の関数の全ての呼出しの探索</summary>
    /// <param name="unit">探索する単位</param>
    /// <param name="visited">循環を打ち切る探索済みの単位の symbol の集合</param>
    /// <returns>全ての呼出しが Run へ到達しないと証明できた場合に true</returns>
    /// <remarks>
    /// 利用側の async method builder を未知として除外する解析範囲
    /// 反射による属性の構築を含めない単位の実行範囲
    /// </remarks>
    private bool Explore(DeadlineUnit unit, HashSet<ISymbol> visited) =>
        !visited.Add(unit.Symbol)
        || (
            UsesFrameworkBuilder(unit)
            && ExecutedOperations(unit).All(operation => IsOperationRunFree(operation, visited))
        );

    /// <summary>単位の async state machine が標準 framework の builder だけで駆動されるかの判定</summary>
    /// <param name="unit">判定する単位</param>
    /// <returns>非 async か実際の builder が署名付き framework のものなら true</returns>
    private static bool UsesFrameworkBuilder(DeadlineUnit unit) =>
        unit.Symbol is not IMethodSymbol method || AsyncMethodBuilders.UsesFrameworkBuilder(method);

    /// <summary>単位が実行時に評価する本体の全 operation</summary>
    /// <param name="unit">対象の単位</param>
    /// <returns>属性の適用と、左辺が null でないと証明できる <c>??</c> と合体代入の評価されない右辺を除いた、本体と入れ子の関数の全ての operation</returns>
    /// <remarks>評価されない右辺だけを除き、他の入れ子の関数は全て実行される扱いを保つ走査</remarks>
    private static IEnumerable<IOperation> ExecutedOperations(DeadlineUnit unit)
    {
        var pending = new Stack<IOperation>(unit.Roots);
        while (pending.Count > 0)
        {
            var operation = pending.Pop();
            if (operation is IAttributeOperation)
                continue;
            yield return operation;
            var unevaluated = UnevaluatedRightSide(operation);
            var children = operation.ChildOperations.GetEnumerator();
            while (children.MoveNext())
            {
                var child = children.Current;
                if (!ReferenceEquals(child, unevaluated))
                    pending.Push(child);
            }
        }
    }

    /// <summary>operation の左辺が null でないと証明できるために評価されない右辺</summary>
    /// <param name="operation">調べる operation</param>
    /// <returns><c>??</c> か合体代入の左辺か代入先が null でないと共有の null の有無の証明で決まるなら右辺で、他は null</returns>
    private static IOperation? UnevaluatedRightSide(IOperation operation) =>
        operation switch
        {
            ICoalesceOperation coalesce when IsPresent(coalesce.Value) => coalesce.WhenNull,
            ICoalesceAssignmentOperation coalesced when IsPresent(coalesced.Target) =>
                coalesced.Value,
            _ => null,
        };

    /// <summary>左辺か代入先が評価の直前に null でないと証明できる判定</summary>
    /// <param name="existing">null でなければ残る左辺か合体代入の代入先</param>
    /// <returns>全ての書込みを位置で追えて到達する全ての定義値が null でないと共有の証明で決まる場合に true</returns>
    private static bool IsPresent(IOperation existing) =>
        ReachingDefinitions.NullStateOf(existing) == NullState.Present;

    /// <summary>operation が暗黙の呼出しを含めて Run へ到達しないことの判定</summary>
    /// <param name="operation">判定する operation</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>利用側のコードを起動しない場合か起動先を全て証明できた場合に true</returns>
    private bool IsOperationRunFree(IOperation operation, HashSet<ISymbol> visited)
    {
        switch (operation)
        {
            case IInvocationOperation invocation:
                return invocation.TargetMethod.MethodKind == MethodKind.DelegateInvoke
                    ? IsDelegateRunFree(invocation.Instance, visited)
                    : IsMethodRunFree(invocation.TargetMethod, visited);
            case IObjectCreationOperation creation:
                return creation.Constructor is null
                    || IsMethodRunFree(creation.Constructor, visited);
            case IPropertyReferenceOperation property:
                return IsAccessorRunFree(property, visited);
            case IBinaryOperation binary:
                return IsOperatorRunFree(binary.OperatorMethod, visited) && IsTextRunFree(binary);
            case ICompoundAssignmentOperation compound:
                return IsOperatorRunFree(compound.OperatorMethod, visited)
                    && IsTextRunFree(compound);
            case IUnaryOperation unary:
                return IsOperatorRunFree(unary.OperatorMethod, visited);
            case IIncrementOrDecrementOperation increment:
                return IsOperatorRunFree(increment.OperatorMethod, visited);
            case IConversionOperation conversion:
                return IsOperatorRunFree(conversion.OperatorMethod, visited);
            case IAwaitOperation awaited:
                return IsAwaitRunFree(awaited, visited);
            case IForEachLoopOperation loop:
                return IsEnumerationRunFree(loop, visited);
            case IUsingOperation usingOperation:
                return IsDisposalRunFree(
                    usingOperation.Resources,
                    usingOperation.IsAsynchronous,
                    visited
                );
            case IUsingDeclarationOperation declaration:
                return IsDisposalRunFree(
                    declaration.DeclarationGroup,
                    declaration.IsAsynchronous,
                    visited
                );
            case IDeconstructionAssignmentOperation deconstruction:
                return deconstruction.Value.Type is INamedTypeSymbol { IsTupleType: true };
            case IEventAssignmentOperation eventAssignment:
                return IsEventRunFree(eventAssignment, visited);
            case IDynamicInvocationOperation
            or IDynamicMemberReferenceOperation
            or IDynamicObjectCreationOperation
            or IDynamicIndexerAccessOperation
            or IInvalidOperation:
                return false;
            default:
                return IsTextRunFree(operation);
        }
    }

    /// <summary>演算子の呼出しが Run へ到達しないことの判定</summary>
    /// <param name="operatorMethod">組み込みの演算子では <c>null</c> となる演算子の method</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>組み込みの演算子か呼出し先を証明できた演算子なら true</returns>
    private bool IsOperatorRunFree(IMethodSymbol? operatorMethod, HashSet<ISymbol> visited) =>
        operatorMethod is null
        || operatorMethod.MethodKind == MethodKind.BuiltinOperator
        || IsMethodRunFree(operatorMethod, visited);

    /// <summary>delegate 呼出しの全ての呼出し先が Run へ到達しないことの判定</summary>
    /// <param name="instance">呼び出す delegate 値</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>全て解決できたいずれの呼出し先も Run へ到達しない場合に true</returns>
    private bool IsDelegateRunFree(IOperation? instance, HashSet<ISymbol> visited)
    {
        var targets = _delegates.Resolve(instance);
        return !targets.Unresolved
            && targets.Targets.All(target => IsMethodRunFree(target.Method, visited));
    }

    /// <summary>method の呼出しが Run へ到達しないことの判定</summary>
    /// <param name="method">呼び出す method か constructor</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>Run 以外の本体か framework の明示的な一覧で証明できた場合に true</returns>
    private bool IsMethodRunFree(IMethodSymbol method, HashSet<ISymbol> visited) =>
        IsTargetRunFree(method, DeadlineOperationFacts.IsDispatched(method), visited);

    /// <summary>呼出し先の method が Run へ到達しないことの判定</summary>
    /// <param name="method">呼び出す method か constructor</param>
    /// <param name="dispatched">実行時の型で呼出し先が決まり <paramref name="method"/> が確定した実装でない真偽</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>確定した実装の本体か framework の明示的な一覧で証明できた場合に true</returns>
    private bool IsTargetRunFree(IMethodSymbol method, bool dispatched, HashSet<ISymbol> visited)
    {
        if (DeadlineOperationFacts.IsEffectRun(method))
            return false;

        if (model.Symbols.IsMember(method))
            return true;

        if (model.TryGetUnit(method, out var unit))
            return !dispatched && Explore(unit, visited);

        return IsAutoPropertyAccessor(method) || RunFreeFrameworkCatalog.IsRunFree(method);
    }

    /// <summary>本体を持たない source の自動実装 property の accessor の判定</summary>
    /// <param name="method">判定する accessor</param>
    /// <returns>実行時の型で決まらない自動実装 accessor なら true</returns>
    private static bool IsAutoPropertyAccessor(IMethodSymbol method) =>
        method.MethodKind is MethodKind.PropertyGet or MethodKind.PropertySet
        && method.AssociatedSymbol is IPropertySymbol property
        && !property.IsVirtual
        && !property.IsAbstract
        && !property.IsOverride
        && property.ContainingType.TypeKind != TypeKind.Interface
        && !method.DeclaringSyntaxReferences.IsEmpty;
}
