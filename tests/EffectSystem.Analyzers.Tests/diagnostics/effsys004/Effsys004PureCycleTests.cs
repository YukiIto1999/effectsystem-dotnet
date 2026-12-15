using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys004;

/// <summary>純粋な helper cycle の許容判定</summary>
public sealed class Effsys004PureCycleTests
{
    /// <summary>依存を捕捉しない helper cycle に対する EFFSYS004 非発火</summary>
    [Test]
    public async Task Effsys004_allows_pure_helper_chains_and_recursive_pure_cycles()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal static class PureCallbacks
            {
                internal static Effect<NoRequirements, string, int> ThroughHelpers() =>
                    new EffectContext<NoRequirements, string>().Sync(First);

                internal static Effect<NoRequirements, string, int> ThroughRecursiveCycle() =>
                    new EffectContext<NoRequirements, string>().Sync(RecursiveA);

                private static int First() => Second();

                private static int Second() => 42;

                private static int RecursiveA() => RecursiveB();

                private static int RecursiveB() => RecursiveA();
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
