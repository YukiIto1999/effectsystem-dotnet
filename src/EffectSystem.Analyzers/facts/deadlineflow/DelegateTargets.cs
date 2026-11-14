using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>delegate 値から解決した呼出し先の集合</summary>
internal sealed class DelegateTargets
{
    /// <summary>追跡できない値を含むことの記録</summary>
    private bool _unresolved;

    /// <summary>null の欠如を含むことの記録</summary>
    private bool _absent;

    /// <summary>解決できた呼出し先</summary>
    /// <value>匿名関数・local function・method group の呼出し先と束縛した受信側の式</value>
    internal List<DelegateTarget> Targets { get; } = [];

    /// <summary>呼出し文脈の連鎖に実引数が見つからなかった引数</summary>
    /// <value>連鎖を持つ解決で束縛を探しても見つからず追跡を打ち切った引数</value>
    internal List<IParameterSymbol> Unbound { get; } = [];

    /// <summary>追跡を打ち切った呼出しが返す delegate が捕捉し得る実引数</summary>
    /// <value>呼出し先を特定できず再帰も辿れない呼出しの実引数と文脈</value>
    internal List<CapturedInputs> Captured { get; } = [];

    /// <summary>追跡できない delegate 値の存在</summary>
    /// <value>引数・外部の値・定義の見つからない member・表現の限界で特定できない値と null の欠如のいずれかを含む場合に true</value>
    internal bool Unresolved => _unresolved || _absent;

    /// <summary>source にある呼出し先を表現の限界で特定できない状態</summary>
    /// <value>呼出しの文脈が不明か同じ呼出しの展開の再帰か捕捉した引数を束縛する文脈が無く呼出し先を特定できない場合に true</value>
    internal bool Indeterminate { get; private set; }

    /// <summary>解決できない値を含むことの記録</summary>
    internal void MarkUnresolved() => _unresolved = true;

    /// <summary>null の欠如を含むことの記録</summary>
    internal void MarkAbsent() => _absent = true;

    /// <summary>別の格納先へ収集した delegate 値のうち null の欠如を除いた分の取り込み</summary>
    /// <param name="other">代入先の既存の値を収集した格納先</param>
    internal void AbsorbPresent(DelegateTargets other)
    {
        Targets.AddRange(other.Targets);
        Unbound.AddRange(other.Unbound);
        Captured.AddRange(other.Captured);
        if (other.Indeterminate)
            MarkIndeterminate();
        else if (other._unresolved)
            MarkUnresolved();
    }

    /// <summary>source にある呼出し先を表現の限界で特定できないことの記録</summary>
    internal void MarkIndeterminate()
    {
        _unresolved = true;
        Indeterminate = true;
    }

    /// <summary>呼出し文脈の連鎖に束縛が見つからなかった引数の記録</summary>
    /// <param name="parameter">連鎖を探して束縛が見つからなかった引数</param>
    internal void NoteUnbound(IParameterSymbol parameter) => Unbound.Add(parameter);

    /// <summary>追跡を打ち切った呼出しの実引数が返す delegate に捕捉され得ることの記録</summary>
    /// <param name="arguments">打ち切った呼出しの実引数</param>
    /// <param name="frame">実引数の式を含む本体の呼出し文脈で最上位の式なら null</param>
    internal void Capture(ImmutableArray<CallArgument> arguments, DelegateFrame? frame) =>
        Captured.Add(new CapturedInputs(arguments, frame));
}
