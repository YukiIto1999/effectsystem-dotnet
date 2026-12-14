using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>Bind local function の要求追跡</summary>
public sealed class Effsys003LocalFunctionTests
{
    /// <summary>Bind へ渡す local function 本体の要求型追跡</summary>
    [Test]
    public async Task Effsys003_analyzes_bind_local_function_method_group_bodies()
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
                internal static Effect<TRequirements, string, int> Launder<TRequirements>()
                    where TRequirements : IRequireClock
                {
                    Effect<TRequirements, string, int> ThroughObject(int _) =>
                        (Effect<TRequirements, string, int>)(object)Effects.Id<BothEnvironment>();

                    Effect<TRequirements, string, int> ThroughDynamic(int _)
                    {
                        dynamic hidden = Effects.Id<BothEnvironment>();
                        return hidden;
                    }

                    return Effects.Clock<TRequirements>()
                        .Bind(ThroughObject)
                        .SelectMany(ThroughDynamic, (_, value) => value);
                }

                internal static Effect<TRequirements, string, int> Compatible<TRequirements>()
                    where TRequirements : IRequireClock
                {
                    Effect<TRequirements, string, int> SameRequirements(int _) =>
                        Effects.Clock<TRequirements>();

                    return Effects.Clock<TRequirements>().Bind(SameRequirements);
                }
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS003", 2), ("EFFSYS009", 4));
    }

    /// <summary>Bind 系 lambda 内で宣言した local function の要求型追跡</summary>
    [Test]
    public async Task Effsys003_records_local_function_method_groups_declared_inside_bind_and_select_many_lambdas()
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
                internal static Effect<TRequirements, string, int> ThroughBind<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>().Bind(_ =>
                    {
                        Effect<TRequirements, string, int> Launder(int __) =>
                            (Effect<TRequirements, string, int>)(object)Effects.Id<BothEnvironment>();

                        return Effects.Clock<TRequirements>().Bind(Launder);
                    });

                internal static Effect<TRequirements, string, int> ThroughSelectMany<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Effects.Clock<TRequirements>().SelectMany(
                        _ =>
                        {
                            Effect<TRequirements, string, int> Launder(int __)
                            {
                                dynamic hidden = Effects.Id<BothEnvironment>();
                                return hidden;
                            }

                            return Effects.Clock<TRequirements>().Bind(Launder);
                        },
                        (_, value) => value);
            }
            """
        );

        await AssertCounts(diagnostics, ("EFFSYS003", 2), ("EFFSYS009", 4));
    }
}
