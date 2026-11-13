using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.MethodBodyIndex;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>compilation 内の呼出し単位を通る Deadline 由来の遅延の固定点</summary>
/// <param name="symbols">Deadline の symbol 照合器</param>
internal sealed class DeadlineFlowModel(DeadlineSymbols symbols)
{
    /// <summary>記録した呼出し単位</summary>
    private readonly ConcurrentDictionary<ISymbol, DeadlineUnit> _units = new(SymbolEqualityComparer.Default);

    /// <summary>delegate を保持する member へ書き込まれた全ての値</summary>
    private readonly ConcurrentDictionary<ISymbol, ConcurrentQueue<IOperation>> _delegateDefinitions =
        new(SymbolEqualityComparer.Default);

    /// <summary>単位ごとの現在の要約</summary>
    private readonly Dictionary<ISymbol, UnitSummary> _summaries = new(SymbolEqualityComparer.Default);

    /// <summary>Deadline 由来の遅延を書き込まれた field と property</summary>
    private readonly HashSet<ISymbol> _derivedMembers = new(SymbolEqualityComparer.Default);

    /// <summary>直近の反復で member の由来が増えたか</summary>
    private bool _membersChanged;

    /// <summary>Deadline の symbol 照合器</summary>
    /// <value>compilation が解決した照合器</value>
    internal DeadlineSymbols Symbols { get; } = symbols;

    /// <summary>入れ子でない呼出し単位</summary>
    /// <value>診断の起点になる method・constructor・initializer</value>
    internal IEnumerable<DeadlineUnit> TopLevelUnits => _units.Values.Where(unit => !unit.IsNested);

    /// <summary>method・constructor・accessor の本体の呼出し単位としての記録</summary>
    /// <param name="context">解析中の operation block 文脈</param>
    internal void Record(OperationBlockAnalysisContext context)
    {
        if (context.OwningSymbol is IMethodSymbol method)
            _units[MethodBodyKey(method)] = new DeadlineUnit(method, context.OperationBlocks, null);
    }

    /// <summary>field と property の initializer の呼出し単位としての記録</summary>
    /// <param name="context">解析中の initializer operation の文脈</param>
    internal void RecordInitializer(OperationAnalysisContext context)
    {
        var owners = context.Operation switch
        {
            IFieldInitializerOperation field => field.InitializedFields.Cast<ISymbol>(),
            IPropertyInitializerOperation property => property.InitializedProperties.Cast<ISymbol>(),
            _ => [],
        };
        foreach (var owner in owners)
            _units[owner] = new DeadlineUnit(owner, [context.Operation], null);
    }

    /// <summary>記録した本体に含まれる入れ子の関数と delegate の定義の収集</summary>
    internal void Prepare()
    {
        foreach (var unit in _units.Values.ToArray())
        {
            foreach (var operation in unit.Operations())
                Discover(operation);
        }
    }

    /// <summary>全ての単位の要約が変わらなくなるまでの反復</summary>
    internal void Compute()
    {
        bool changed;
        do
        {
            changed = _membersChanged;
            _membersChanged = false;
            foreach (var unit in _units.Values)
            {
                var summary = new DeadlineUnitWalker(this, unit, null).Walk();
                if (SummaryOf(unit.Symbol).SameAs(summary))
                    continue;

                _summaries[unit.Symbol] = summary;
                changed = true;
            }
        }
        while (changed || _membersChanged);
    }

    /// <summary>symbol に対応する記録済みの単位の取得</summary>
    /// <param name="symbol">method・local function・匿名関数の symbol</param>
    /// <param name="unit">対応する単位の格納先</param>
    /// <returns>同じ compilation の source に本体があれば true</returns>
    internal bool TryGetUnit(IMethodSymbol symbol, out DeadlineUnit unit) =>
        _units.TryGetValue(MethodBodyKey(symbol), out unit);

    /// <summary>単位の現在の要約</summary>
    /// <param name="symbol">要約を取得する単位の symbol</param>
    /// <returns>未計算なら空となる固定点計算の途中の要約</returns>
    internal UnitSummary SummaryOf(ISymbol symbol) =>
        _summaries.TryGetValue(symbol, out var summary) ? summary : UnitSummary.Empty;

    /// <summary>member が Deadline 由来の遅延を保持するかの判定</summary>
    /// <param name="member">field か property</param>
    /// <returns>由来を持つ値が書き込まれていれば true</returns>
    internal bool IsMemberDerived(ISymbol member) => _derivedMembers.Contains(member.OriginalDefinition);

    /// <summary>member への書込みの由来の記録</summary>
    /// <param name="member">書き込まれる field か property</param>
    /// <param name="taint">書き込む値の由来</param>
    internal void NoteMemberWrite(ISymbol member, DeadlineTaint taint)
    {
        if (taint.Intrinsic && _derivedMembers.Add(member.OriginalDefinition))
            _membersChanged = true;
    }

    /// <summary>delegate を保持する member へ書き込まれた全ての値</summary>
    /// <param name="member">field か property</param>
    /// <returns>記録が無ければ空となる initializer と代入の値の集合</returns>
    internal IReadOnlyCollection<IOperation> DelegateDefinitions(ISymbol member) =>
        _delegateDefinitions.TryGetValue(member, out var values) ? values : [];

    /// <summary>入れ子の関数の単位化と delegate の定義の記録</summary>
    /// <param name="operation">走査中の operation</param>
    private void Discover(IOperation operation)
    {
        switch (operation)
        {
            case IAnonymousFunctionOperation function:
                _units[MethodBodyKey(function.Symbol)] = new DeadlineUnit(function.Symbol, [function.Body], function);
                break;
            case ILocalFunctionOperation { Body: { } body } local:
                _units[MethodBodyKey(local.Symbol)] = new DeadlineUnit(local.Symbol, [body], local);
                break;
            case IFieldInitializerOperation fieldInitializer:
                foreach (var field in fieldInitializer.InitializedFields)
                    RecordDefinition(field, fieldInitializer.Value);
                break;
            case IPropertyInitializerOperation propertyInitializer:
                foreach (var property in propertyInitializer.InitializedProperties)
                    RecordDefinition(property, propertyInitializer.Value);
                break;
            case ISimpleAssignmentOperation assignment:
                RecordAssignedDefinition(assignment);
                break;
        }
    }

    /// <summary>代入先の field か property への delegate の定義の記録</summary>
    /// <param name="assignment">走査中の代入</param>
    private void RecordAssignedDefinition(ISimpleAssignmentOperation assignment)
    {
        ISymbol? member = OperationTraversalFacts.UnwrapConversionsAndParentheses(assignment.Target) switch
        {
            IFieldReferenceOperation field => field.Field,
            IPropertyReferenceOperation property => property.Property,
            _ => null,
        };
        if (member is not null)
            RecordDefinition(member, assignment.Value);
    }

    /// <summary>delegate 型の member への定義の追加</summary>
    /// <param name="member">書き込まれる field か property</param>
    /// <param name="value">書き込まれる値</param>
    private void RecordDefinition(ISymbol member, IOperation value)
    {
        var type = member switch
        {
            IFieldSymbol field => field.Type,
            IPropertySymbol property => property.Type,
            _ => null,
        };
        if (type?.TypeKind != TypeKind.Delegate)
            return;

        _delegateDefinitions.GetOrAdd(member, static _ => new ConcurrentQueue<IOperation>()).Enqueue(value);
    }
}
