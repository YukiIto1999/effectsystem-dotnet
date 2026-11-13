using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>同じ文脈の同じ symbol を再び辿らないための訪問記録</summary>
internal sealed class DelegateVisits
{
    /// <summary>位置で区別しない訪問を表す構文位置</summary>
    private const int NoPosition = -1;

    /// <summary>symbol ごとの訪問済みの文脈と参照の構文位置</summary>
    private readonly Dictionary<ISymbol, List<(DelegateFrame? Frame, int Position)>> _visited = new(
        SymbolEqualityComparer.Default
    );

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
