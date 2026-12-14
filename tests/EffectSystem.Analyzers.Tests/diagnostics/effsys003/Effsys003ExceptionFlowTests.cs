using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>例外経路を通る要求定義の flow 追跡</summary>
public sealed class Effsys003ExceptionFlowTests
{
    /// <summary>catch へ到達する throw 前代入の要求型追跡</summary>
    [Test]
    public async Task Effsys003_keeps_values_from_caught_throw_paths()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IRequireClock : IEffectRequirements;
            internal interface IRequireIdMint : IEffectRequirements;
            internal sealed class BothEnvironment : IRequireClock, IRequireIdMint;

            internal static class Effects
            {
                internal static Effect<TRequirements, string, int> Clock<TRequirements>()
                    where TRequirements : IRequireClock => new Effect<TRequirements, string, int>(true);

                internal static Effect<TRequirements, string, int> Id<TRequirements>()
                    where TRequirements : IRequireIdMint => new Effect<TRequirements, string, int>(true);
            }

            internal static class Composition
            {
                internal static Effect<TRequirements, string, int> Compose<TRequirements>()
                    where TRequirements : IRequireClock
                {
                    dynamic hidden = Effects.Clock<TRequirements>();
                    try
                    {
                        hidden = Effects.Id<BothEnvironment>();
                        throw new System.Exception();
                    }
                    catch (System.Exception)
                    {
                    }

                    return Effects.Clock<TRequirements>().Bind<int>(_ => hidden);
                }
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS003", 1), ("EFFSYS009", 3));
    }
}
