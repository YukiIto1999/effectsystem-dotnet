using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>同じ文脈の同じ symbol を再び辿らないための訪問記録と解決中の delegate の呼出しの記録</summary>
internal sealed class DelegateVisits
{
    /// <summary>位置で区別しない訪問を表す構文位置</summary>
    private const int NoPosition = -1;

    /// <summary>symbol ごとの訪問済みの文脈と参照の構文位置</summary>
    private readonly Dictionary<ISymbol, List<(DelegateFrame? Frame, int Position)>> _visited = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>分岐した訪問記録の間で共有する解決中の delegate の呼出し</summary>
    private readonly HashSet<IOperation> _calls;

    /// <summary>空の訪問記録の構築</summary>
    internal DelegateVisits()
        : this([]) { }

    /// <summary>解決中の呼出しを共有する訪問記録の構築</summary>
    /// <param name="calls">分岐した訪問記録の間で共有する解決中の delegate の呼出し</param>
    private DelegateVisits(HashSet<IOperation> calls) => _calls = calls;

    /// <summary>別の格納先へ収集するために symbol の訪問済みの記録を引き継がず解決中の呼出しだけを共有する訪問記録の作成</summary>
    /// <returns>symbol を未訪問として扱い呼出しの再帰だけは元と共有して検出する訪問記録</returns>
    internal DelegateVisits Fork() => new(_calls);

    /// <summary>delegate の呼出しの解決の開始の記録</summary>
    /// <param name="call">解決する delegate の呼出し</param>
    /// <returns>同じ呼出しを解決中でなければ true</returns>
    internal bool EnterCall(IOperation call) => _calls.Add(call);

    /// <summary>delegate の呼出しの解決の終了の記録</summary>
    /// <param name="call">解決を終えた delegate の呼出し</param>
    internal void ExitCall(IOperation call) => _calls.Remove(call);

    /// <summary>symbol を文脈つきで訪問済みとして記録</summary>
    /// <param name="symbol">辿る変数か member</param>
    /// <param name="frame">辿る文脈</param>
    /// <param name="position">同じ symbol の別の位置の参照を区別する参照の構文位置で区別しない場合は既定値</param>
    /// <returns>同じ文脈の同じ位置で初めて辿る場合に true</returns>
    internal bool Add(ISymbol symbol, DelegateFrame? frame, int position = NoPosition)
    {
        if (!_visited.TryGetValue(symbol, out var visits))
        {
            visits = [];
            _visited[symbol] = visits;
        }

        if (
            visits.Any(visited =>
                ReferenceEquals(visited.Frame, frame) && visited.Position == position
            )
        )
            return false;

        visits.Add((frame, position));
        return true;
    }
}
