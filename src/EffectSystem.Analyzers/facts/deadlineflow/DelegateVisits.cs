using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>同じ文脈の同じ symbol を再び辿らないための訪問記録</summary>
internal sealed class DelegateVisits
{
    /// <summary>symbol ごとの訪問済みの文脈</summary>
    private readonly Dictionary<ISymbol, List<DelegateFrame?>> _visited = new(SymbolEqualityComparer.Default);

    /// <summary>symbol を文脈つきで訪問済みとして記録</summary>
    /// <param name="symbol">辿る変数か member</param>
    /// <param name="frame">辿る文脈</param>
    /// <returns>同じ文脈で初めて辿る場合に true</returns>
    internal bool Add(ISymbol symbol, DelegateFrame? frame)
    {
        if (!_visited.TryGetValue(symbol, out var frames))
        {
            frames = [];
            _visited[symbol] = frames;
        }

        if (frames.Any(visited => ReferenceEquals(visited, frame)))
            return false;

        frames.Add(frame);
        return true;
    }
}
