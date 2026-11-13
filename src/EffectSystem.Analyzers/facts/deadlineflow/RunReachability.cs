using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>入口の呼出し graph が <c>EffectRuntime.Run</c> へ到達しないことの証明</summary>
/// <param name="model">呼出し単位を保持する model</param>
internal sealed class RunReachability(DeadlineFlowModel model)
{
    /// <summary>delegate の呼出し先の解決器</summary>
    private readonly DelegateTargetResolver _delegates = new(model);

    /// <summary>入口ごとの証明の結果</summary>
    private readonly Dictionary<ISymbol, bool> _proofs = new(SymbolEqualityComparer.Default);

    /// <summary>入口の source から見える全ての呼出しが Run へ到達しないことの判定</summary>
    /// <param name="unit">入口の単位</param>
    /// <returns>Run への到達も、追跡できない呼出しも無いと証明できた場合だけ true</returns>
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
    /// <param name="visited">探索済みの単位の symbol。循環を安全に打ち切る</param>
    /// <returns>全ての呼出しが Run へ到達しないと証明できた場合に true</returns>
    private bool Explore(DeadlineUnit unit, HashSet<ISymbol> visited) =>
        !visited.Add(unit.Symbol) || unit.Operations().All(operation => IsOperationRunFree(operation, visited));

    /// <summary>operation が暗黙の呼出しを含めて Run へ到達しないことの判定</summary>
    /// <param name="operation">判定する operation</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>呼出しでない、または呼出し先を証明できた場合に true</returns>
    private bool IsOperationRunFree(IOperation operation, HashSet<ISymbol> visited)
    {
        switch (operation)
        {
            case IInvocationOperation invocation:
                return invocation.TargetMethod.MethodKind == MethodKind.DelegateInvoke
                    ? IsDelegateRunFree(invocation.Instance, visited)
                    : IsMethodRunFree(invocation.TargetMethod, visited);
            case IObjectCreationOperation creation:
                return creation.Constructor is null || IsMethodRunFree(creation.Constructor, visited);
            case IPropertyReferenceOperation property:
                return IsAccessorRunFree(property, visited);
            case IBinaryOperation { OperatorMethod: { } binaryOperator }:
                return IsMethodRunFree(binaryOperator, visited);
            case IUnaryOperation { OperatorMethod: { } unaryOperator }:
                return IsMethodRunFree(unaryOperator, visited);
            case IConversionOperation { OperatorMethod: { } conversionOperator }:
                return IsMethodRunFree(conversionOperator, visited);
            default:
                return true;
        }
    }

    /// <summary>delegate 呼出しの全ての呼出し先が Run へ到達しないことの判定</summary>
    /// <param name="instance">呼び出す delegate 値</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>呼出し先を全て解決でき、いずれも Run へ到達しなければ true</returns>
    private bool IsDelegateRunFree(IOperation? instance, HashSet<ISymbol> visited)
    {
        var targets = _delegates.Resolve(instance);
        return !targets.Unresolved && targets.Methods.All(method => IsMethodRunFree(method, visited));
    }

    /// <summary>property の getter か setter が Run へ到達しないことの判定</summary>
    /// <param name="reference">property 参照</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>参照が使う accessor を証明できた場合に true</returns>
    private bool IsAccessorRunFree(IPropertyReferenceOperation reference, HashSet<ISymbol> visited)
    {
        var isWrite = reference.Parent is IAssignmentOperation assignment &&
            ReferenceEquals(assignment.Target, reference);
        var accessor = isWrite ? reference.Property.SetMethod : reference.Property.GetMethod;
        return accessor is null || IsMethodRunFree(accessor, visited);
    }

    /// <summary>method の呼出しが Run へ到達しないことの判定</summary>
    /// <param name="method">呼び出す method か constructor</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>Run でなく、本体か framework の規則で証明できた場合に true</returns>
    private bool IsMethodRunFree(IMethodSymbol method, HashSet<ISymbol> visited)
    {
        if (DeadlineOperationFacts.IsEffectRun(method))
            return false;
        if (model.Symbols.IsMember(method))
            return true;
        if (model.TryGetUnit(method, out var unit))
            return !IsDispatched(method) && Explore(unit, visited);

        return IsAutoPropertyAccessor(method) || FrameworkCallFacts.IsCallbackFree(method);
    }

    /// <summary>呼出し先が実行時の型で決まる dispatch かの判定</summary>
    /// <param name="method">呼び出す method</param>
    /// <returns>virtual、abstract、override、interface の member なら true</returns>
    private static bool IsDispatched(IMethodSymbol method) =>
        method.IsVirtual ||
        method.IsAbstract ||
        method.IsOverride ||
        method.ContainingType.TypeKind == TypeKind.Interface;

    /// <summary>本体を持たない source の自動実装 property の accessor かの判定</summary>
    /// <param name="method">判定する accessor</param>
    /// <returns>実行時の型で決まらない自動実装 accessor なら true</returns>
    private static bool IsAutoPropertyAccessor(IMethodSymbol method) =>
        method.MethodKind is MethodKind.PropertyGet or MethodKind.PropertySet &&
        method.AssociatedSymbol is IPropertySymbol property &&
        !property.IsVirtual &&
        !property.IsAbstract &&
        !property.IsOverride &&
        property.ContainingType.TypeKind != TypeKind.Interface &&
        !method.DeclaringSyntaxReferences.IsEmpty;
}
