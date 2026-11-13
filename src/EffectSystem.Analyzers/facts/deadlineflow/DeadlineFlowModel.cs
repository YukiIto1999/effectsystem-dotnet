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
    private readonly ConcurrentDictionary<ISymbol, DeadlineUnit> _units = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>単位ごとの現在の要約</summary>
    private readonly Dictionary<ISymbol, UnitSummary> _summaries = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>Deadline 由来の遅延を書き込まれた field と property</summary>
    private readonly HashSet<ISymbol> _derivedMembers = new(SymbolEqualityComparer.Default);

    /// <summary>記録済みの呼出し元の delegate 実引数の重複排除</summary>
    private readonly Dictionary<ISymbol, HashSet<IOperation>> _recordedCallSites = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>直近の反復で member の由来か定義値が増えた真偽</summary>
    private bool _membersChanged;

    /// <summary>Deadline の symbol 照合器</summary>
    /// <value>compilation が解決した照合器</value>
    internal DeadlineSymbols Symbols { get; } = symbols;

    /// <summary>ローカル変数と引数への全ての書込みの索引</summary>
    /// <value>本体の起点ごとに集めた書込み</value>
    internal VariableWriteIndex Writes { get; } = new();

    /// <summary>delegate を保持する member へ書き込まれた全ての値</summary>
    /// <value>EFFSYS004 と型を共有する initializer と代入の索引</value>
    internal DelegateMemberDefinitionIndex DelegateDefinitions { get; } = new();

    /// <summary>呼出し元が渡した delegate の実引数</summary>
    /// <value>呼出し先が member へ保存した delegate と primary constructor の delegate 引数ごとの実引数の索引</value>
    internal DelegateMemberDefinitionIndex CallSiteDelegates { get; } = new();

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

    /// <summary>field と property の initializer の呼出し単位と delegate の定義値の記録</summary>
    /// <param name="context">解析中の initializer か代入の operation の文脈</param>
    internal void RecordOperation(OperationAnalysisContext context)
    {
        DelegateDefinitions.RecordDefinition(context.Operation);
        var owners = context.Operation switch
        {
            IFieldInitializerOperation field => field.InitializedFields.Cast<ISymbol>(),
            IPropertyInitializerOperation property =>
                property.InitializedProperties.Cast<ISymbol>(),
            _ => [],
        };
        foreach (var owner in owners)
            _units[owner] = new DeadlineUnit(owner, [context.Operation], null);
    }

    /// <summary>記録した本体に含まれる入れ子の関数の単位としての登録</summary>
    internal void Prepare()
    {
        var functions = _units
            .Values.SelectMany(unit => unit.Operations())
            .Where(operation => operation is IAnonymousFunctionOperation or ILocalFunctionOperation)
            .ToList();
        foreach (var function in functions)
            Register(function);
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
        } while (changed || _membersChanged);
    }

    /// <summary>symbol に対応する記録済みの単位の取得</summary>
    /// <param name="symbol">method・local function・匿名関数の symbol</param>
    /// <param name="unit">対応する単位の格納先</param>
    /// <returns>同じ compilation の source に本体があれば true</returns>
    internal bool TryGetUnit(IMethodSymbol symbol, out DeadlineUnit unit) =>
        _units.TryGetValue(MethodBodyKey(symbol), out unit);

    /// <summary>単位の現在の要約</summary>
    /// <param name="symbol">要約を取得する単位の symbol</param>
    /// <returns>未計算なら空となる固定点計算が進んだ要約</returns>
    internal UnitSummary SummaryOf(ISymbol symbol) =>
        _summaries.TryGetValue(symbol, out var summary) ? summary : UnitSummary.Empty;

    /// <summary>member が Deadline 由来の遅延を保持する真偽の判定</summary>
    /// <param name="member">field か property</param>
    /// <returns>由来を持つ値が書き込まれていれば true</returns>
    internal bool IsMemberDerived(ISymbol member) =>
        _derivedMembers.Contains(member.OriginalDefinition);

    /// <summary>member への書込みの由来の記録</summary>
    /// <param name="member">書き込まれる field か property</param>
    /// <param name="value">書き込む値の由来</param>
    internal void NoteMemberWrite(ISymbol member, FlowValue value)
    {
        if (value.Derived && _derivedMembers.Add(member.OriginalDefinition))
            _membersChanged = true;
    }

    /// <summary>member か引数が呼出し元から受け取った delegate 実引数の記録</summary>
    /// <param name="owner">delegate を保持する field・property か primary constructor の引数</param>
    /// <param name="value">呼出し元が渡した delegate 実引数の式</param>
    internal void NoteDelegateDefinition(ISymbol owner, IOperation value)
    {
        var key = owner.OriginalDefinition;
        if (!_recordedCallSites.TryGetValue(key, out var recorded))
        {
            recorded = new HashSet<IOperation>();
            _recordedCallSites[key] = recorded;
        }

        if (!recorded.Add(value))
            return;

        CallSiteDelegates.AddDefinition(key, value);
        _membersChanged = true;
    }

    /// <summary>入れ子の関数の単位としての登録</summary>
    /// <param name="function">匿名関数か local function の operation</param>
    private void Register(IOperation function)
    {
        switch (function)
        {
            case IAnonymousFunctionOperation anonymous:
                _units[MethodBodyKey(anonymous.Symbol)] = new DeadlineUnit(
                    anonymous.Symbol,
                    [anonymous.Body],
                    anonymous
                );
                break;
            case ILocalFunctionOperation { Body: { } body } local:
                _units[MethodBodyKey(local.Symbol)] = new DeadlineUnit(local.Symbol, [body], local);
                break;
        }
    }
}
