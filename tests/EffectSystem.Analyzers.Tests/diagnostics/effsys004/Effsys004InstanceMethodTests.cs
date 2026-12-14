using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys004;

/// <summary>instance method 経由の捕捉追跡</summary>
public sealed class Effsys004InstanceMethodTests
{
    /// <summary>instance method 本体から到達する port 捕捉診断</summary>
    [Test]
    public async Task Effsys004_scans_instance_method_bodies_for_captured_ports()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IPort
            {
                int ReadValue();
            }

            internal sealed partial class Handler
            {
                private readonly IPort _port;

                internal Handler(IPort port) => _port = port;

                internal Effect<NoRequirements, string, int> CaptureInstanceMethod() =>
                    new EffectContext<NoRequirements, string>().Sync(Read);

                internal Effect<NoRequirements, string, int> UsePureInstanceMethod() =>
                    new EffectContext<NoRequirements, string>().Sync(Pure);

                internal static Effect<NoRequirements, string, int> UseExternalInstanceMethod(string value) =>
                    new EffectContext<NoRequirements, string>().Sync(value.GetHashCode);
            }
            """,
            """
            namespace Probe.Application;

            internal sealed partial class Handler
            {
                private int Read() => _port.ReadValue();

                private int Pure() => 42;
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS004");
        var source = await DiagnosticSourceAsync(diagnostics[0], CancellationToken.None);
        await Assert.That(source).IsEqualTo("_port");
    }

    /// <summary>delegate local 経由の instance method 捕捉追跡</summary>
    [Test]
    public async Task Effsys004_scans_instance_method_bodies_reached_through_delegate_locals()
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

                internal Effect<NoRequirements, string, int> CaptureInstanceMethodThroughLocal()
                {
                    System.Func<int> read = Read;
                    return new EffectContext<NoRequirements, string>().Sync(read);
                }

                private int Read() => _port.ReadValue();
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS004");
    }
}
