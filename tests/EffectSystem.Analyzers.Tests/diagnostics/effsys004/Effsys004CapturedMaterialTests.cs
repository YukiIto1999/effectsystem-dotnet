using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys004;

/// <summary>捕捉された能力 material の迂回診断</summary>
public sealed class Effsys004CapturedMaterialTests
{
    private const string CapturedCapabilityMaterialProbeSource =
        """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IPort
            {
                int ReadValue();
                Effect<NoRequirements, string, int> Read();
            }

            internal interface IRequirePort : IEffectRequirements
            {
                IPort Port { get; }
            }

            internal sealed class Handler
            {
                private readonly IPort _port;

                internal Handler(IPort port) => _port = port;

                internal static Effect<NoRequirements, string, int> CaptureParameter(IPort port) =>
                    new EffectContext<NoRequirements, string>().Sync(() => port.ReadValue());

                internal Effect<IRequirePort, string, int> CaptureField() =>
                    new EffectContext<IRequirePort, string>().Access(_ => _port.Read());

                internal static Effect<NoRequirements, string, int> CaptureLocal(IPort port)
                {
                    var captured = port;
                    return new EffectContext<NoRequirements, string>().Sync(() => captured.ReadValue());
                }

                internal static Effect<NoRequirements, string, int> CaptureFromRequirementFreeEffect(
                    Effect<NoRequirements, string, IPort> hidden) =>
                    hidden.Bind(port => new EffectContext<NoRequirements, string>().Access(_ => port.Read()));

                internal static Effect<NoRequirements, string, int> CaptureMethodGroup(IPort port) =>
                    new EffectContext<NoRequirements, string>().Sync(port.ReadValue);

                internal static Effect<NoRequirements, string, int> CaptureLocalFunction(IPort port)
                {
                    int ReadValue() => port.ReadValue();
                    return new EffectContext<NoRequirements, string>().Sync(ReadValue);
                }

                internal static Effect<NoRequirements, string, int> CapturePortCollection(
                    System.Collections.Generic.IReadOnlyList<IPort> ports) =>
                    new EffectContext<NoRequirements, string>().Sync(() => ports[0].ReadValue());

                internal static Effect<NoRequirements, string, int> CaptureDelegateLocal(IPort port)
                {
                    System.Func<int> read = () => 0;
                    read = port.ReadValue;
                    return new EffectContext<NoRequirements, string>().Sync(read);
                }
            }
            """;

    /// <summary>捕捉元を問わない port material に対する EFFSYS004 発火</summary>
    [Test]
    public async Task Effsys004_detects_captured_parameter_field_and_local_ports()
    {
        var diagnostics = await RunAnalyzer(CapturedCapabilityMaterialProbeSource);

        await AssertIds(
            diagnostics,
            "EFFSYS004", "EFFSYS004", "EFFSYS004", "EFFSYS004",
            "EFFSYS004", "EFFSYS004", "EFFSYS004", "EFFSYS004");
    }
}
