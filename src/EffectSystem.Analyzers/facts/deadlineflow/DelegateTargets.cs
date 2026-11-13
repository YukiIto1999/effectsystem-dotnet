using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>delegate 値から解決した呼出し先の集合</summary>
internal sealed class DelegateTargets
{
    /// <summary>解決できた呼出し先の method</summary>
    /// <value>匿名関数・local function・method group の method</value>
    internal List<IMethodSymbol> Methods { get; } = [];

    /// <summary>追跡できない delegate 値の存在</summary>
    /// <value>引数・外部の値・定義の見つからない member を含む場合に true</value>
    internal bool Unresolved { get; private set; }

    /// <summary>解決できない値を含むことの記録</summary>
    internal void MarkUnresolved() => Unresolved = true;
}
