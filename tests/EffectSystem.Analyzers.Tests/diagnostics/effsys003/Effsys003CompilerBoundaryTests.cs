using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys003;

/// <summary>compiler 要求型検査との境界検証</summary>
public sealed class Effsys003CompilerBoundaryTests
{
    private const string RequirementProbeSource = """
        using EffectSystem.Domain;

        namespace Probe;

        internal interface IIdMint
        {
            Effect<NoRequirements, string, int> Next();
        }

        internal interface IRequireClock : IEffectRequirements;

        internal interface IRequireIdMint : IEffectRequirements
        {
            IIdMint IdMint { get; }
        }

        internal sealed class BothEnvironment : IRequireClock, IRequireIdMint
        {
            public IIdMint IdMint => throw new System.NotImplementedException();
        }

        internal sealed class ClockOnlyEnvironment : IRequireClock;

        internal static class Clock
        {
            internal static Effect<TRequirements, string, int> Now<TRequirements>()
                where TRequirements : IRequireClock => new Effect<TRequirements, string, int>(true);
        }

        internal static class IdMint
        {
            internal static Effect<TRequirements, string, int> Next<TRequirements>()
                where TRequirements : IRequireIdMint => new Effect<TRequirements, string, int>(true);
        }
        """;

    private const string J1ConstraintErrorProbeSource =
        """
            using EffectSystem.Domain;
            using Probe;

            namespace Probe.Application;

            internal static class J1
            {
                internal static Effect<TRequirements, string, int> Compose<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Clock.Now<TRequirements>().Bind(_ => IdMint.Next<TRequirements>());
            }
            """;

    private const string J2ConstraintErrorProbeSource =
        """
            using EffectSystem.Domain;
            using Probe;

            namespace Probe.Application;

            internal static class J2
            {
                internal static Effect<IRequireClock, string, int> Compose() =>
                    Clock.Now<IRequireClock>().Bind(_ => IdMint.Next<IRequireClock>());
            }
            """;

    private const string J3ConstraintErrorProbeSource =
        """
            using EffectSystem.Domain;
            using Probe;

            namespace Probe.Application;

            internal static class J3
            {
                internal static Effect<TRequirements, string, int> Compose<TRequirements>()
                    where TRequirements : IRequireClock =>
                    Clock.Now<TRequirements>().Bind(_ => IdMint.Next<BothEnvironment>());
            }
            """;

    private const string J4ConstraintErrorProbeSource =
        """
            using EffectSystem.Domain;
            using Probe;

            namespace Probe.Application;

            internal static class J4
            {
                internal static Effect<NoRequirements, string, int> Compose() =>
                    new EffectContext<NoRequirements, string>().Sync(() => 0)
                        .Bind(_ => Clock.Now<NoRequirements>());
            }
            """;

    private const string InvalidAccessRecoveryProbeSource =
        """
            using EffectSystem.Domain;
            using Probe;

            namespace Probe.Application;

            internal static class Access
            {
                internal static Effect<ClockOnlyEnvironment, string, int> Cast() =>
                    new EffectContext<ClockOnlyEnvironment, string>().Access(requirements =>
                        ((IRequireIdMint)requirements).IdMint.Next());

                internal static Effect<ClockOnlyEnvironment, string, int> Pattern() =>
                    new EffectContext<ClockOnlyEnvironment, string>().Access(requirements =>
                        requirements is IRequireIdMint hidden
                            ? hidden.IdMint.Next()
                            : new EffectContext<NoRequirements, string>().Sync(() => 0));

                internal static IRequireIdMint ArrayCast(int[] values) =>
                    (IRequireIdMint)values;

                internal static bool ArrayPattern(int[] values) =>
                    values is IRequireIdMint;

                internal static IRequireIdMint ImplicitRecovery(object value) =>
                    value;
            }
            """;

    /// <summary>compiler が拒否する要求型不一致に対する EFFSYS003 非重複</summary>
    [Test]
    public async Task Effsys003_does_not_duplicate_compiler_requirement_errors()
    {
        var j1 = await RunAnalyzerAllowingCompilerErrors(
            RequirementProbeSource,
            J1ConstraintErrorProbeSource);
        var j2 = await RunAnalyzerAllowingCompilerErrors(
            RequirementProbeSource,
            J2ConstraintErrorProbeSource);
        var j3 = await RunAnalyzerAllowingCompilerErrors(
            RequirementProbeSource,
            J3ConstraintErrorProbeSource);
        var j4 = await RunAnalyzerAllowingCompilerErrors(
            RequirementProbeSource,
            J4ConstraintErrorProbeSource);
        var access = await RunAnalyzerAllowingCompilerErrors(
            RequirementProbeSource,
            InvalidAccessRecoveryProbeSource);

        await Assert.That(j1.CompilerDiagnostics.Any(diagnostic => diagnostic.Id == "CS0314")).IsTrue();
        await Assert.That(j2.CompilerDiagnostics.Any(diagnostic => diagnostic.Id == "CS0311")).IsTrue();
        await Assert.That(j3.CompilerDiagnostics.Any(diagnostic => diagnostic.Id is "CS0029" or "CS1662")).IsTrue();
        await Assert.That(j4.CompilerDiagnostics.Any(diagnostic => diagnostic.Id == "CS0311")).IsTrue();
        await Assert.That(access.CompilerDiagnostics.Count(diagnostic => diagnostic.Id == "CS0030")).IsEqualTo(2);
        await Assert.That(access.CompilerDiagnostics.Count(diagnostic => diagnostic.Id == "CS8121")).IsEqualTo(1);
        await Assert.That(access.CompilerDiagnostics.Any(diagnostic => diagnostic.Id == "CS0266")).IsTrue();
        await AssertIds(j1.AnalyzerDiagnostics);
        await AssertIds(j2.AnalyzerDiagnostics);
        await AssertIds(j3.AnalyzerDiagnostics);
        await AssertIds(j4.AnalyzerDiagnostics);
        await AssertIds(access.AnalyzerDiagnostics);
    }
}
