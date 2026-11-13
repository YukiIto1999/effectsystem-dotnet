using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>同じ位置の同じ変数の評価の再入を打ち切る記録</summary>
internal sealed class VisitGuard
{
    /// <summary>変数ごとの評価中の構文位置</summary>
    private readonly Dictionary<ISymbol, HashSet<int>> _active = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>変数の位置での評価の開始</summary>
    /// <param name="variable">評価するローカル変数か引数</param>
    /// <param name="position">評価する参照の構文位置</param>
    /// <returns>同じ位置を評価中でなく評価を始められる場合に true</returns>
    internal bool Enter(ISymbol variable, int position)
    {
        if (!_active.TryGetValue(variable, out var positions))
        {
            positions = [];
            _active[variable] = positions;
        }

        return positions.Add(position);
    }

    /// <summary>変数の位置での評価の終了</summary>
    /// <param name="variable">評価したローカル変数か引数</param>
    /// <param name="position">評価した参照の構文位置</param>
    internal void Exit(ISymbol variable, int position)
    {
        if (_active.TryGetValue(variable, out var positions))
            positions.Remove(position);
    }
}
