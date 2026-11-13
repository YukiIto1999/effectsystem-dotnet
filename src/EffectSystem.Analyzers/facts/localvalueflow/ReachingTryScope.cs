using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>finally の通過まで保留する try 領域の制御移譲</summary>
/// <param name="operation">所有する try</param>
internal sealed class ReachingTryScope(ITryOperation operation)
{
    /// <summary>この領域を所有する try</summary>
    /// <value>source の try operation</value>
    internal ITryOperation Operation { get; } = operation;

    /// <summary>finally の評価後に再開する分岐と return</summary>
    /// <value>移譲する operation と移譲前の状態の組</value>
    internal List<(IOperation Operation, FlowState State)> Departures { get; } = new();

    /// <summary>現在の本体か handler から例外へ移る状態</summary>
    /// <value>明示的な throw と例外を起こし得る評価の状態の合流</value>
    internal FlowState Thrown { get; set; } = new([], false);
}
