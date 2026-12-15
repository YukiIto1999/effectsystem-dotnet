using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys004;

/// <summary>method body の再帰的な捕捉追跡</summary>
public sealed class Effsys004MethodTraversalTests
{
    /// <summary>通常 method 本体の再帰的な依存捕捉追跡</summary>
    [Test]
    public async Task Effsys004_recursively_scans_ordinary_method_bodies_for_property_and_static_dependencies()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IPort
            {
                int ReadValue();
            }

            internal sealed class Handler
            {
                private readonly IPort _port;
                private static readonly IPort StaticPort = null!;

                internal Handler(IPort port) => _port = port;

                private IPort Port => _port;

                internal Effect<NoRequirements, string, int> CapturePropertyThroughHelpers() =>
                    new EffectContext<NoRequirements, string>().Sync(First);

                internal static Effect<NoRequirements, string, int> CaptureStaticDependency() =>
                    new EffectContext<NoRequirements, string>().Sync(ReadStatic);

                private int First() => Second();

                private int Second() => Port.ReadValue();

                private static int ReadStatic() => StaticPort.ReadValue();
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS004", "EFFSYS004");
        var bypasses = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS004")
            .ToImmutableArray();
        var firstSource = await DiagnosticSourceAsync(bypasses[0], CancellationToken.None);
        await Assert.That(firstSource).IsEqualTo("Port");
        var secondSource = await DiagnosticSourceAsync(bypasses[1], CancellationToken.None);
        await Assert.That(secondSource).IsEqualTo("StaticPort");
    }

    /// <summary>呼出済み local function 本体の一回走査</summary>
    [Test]
    public async Task Effsys004_scans_invoked_local_function_bodies_once()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IPort
            {
                int ReadValue();
            }

            internal sealed class Handler
            {
                private readonly IPort _port;

                internal Handler(IPort port) => _port = port;

                internal Effect<NoRequirements, string, int> Capture() =>
                    new EffectContext<NoRequirements, string>().Sync(Read);

                private int Read()
                {
                    int Local() => _port.ReadValue();
                    return Local();
                }
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS004");
    }

    /// <summary>参照 assembly の method 本体に対する追跡停止</summary>
    [Test]
    public async Task Effsys004_does_not_scan_reference_assembly_method_bodies()
    {
        var diagnostics = await RunAnalyzerWithReferenceAssembly(
            """
            using EffectSystem.Domain;

            namespace ExternalCallbacks;

            public interface IPort
            {
                int ReadValue();
            }

            public static class HiddenDependency
            {
                private static readonly IPort Port = null!;

                public static int Read() => Port.ReadValue();
            }
            """,
            """
            using ExternalCallbacks;
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal static class Composition
            {
                internal static Effect<NoRequirements, string, int> Read() =>
                    new EffectContext<NoRequirements, string>().Sync(HiddenDependency.Read);
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
