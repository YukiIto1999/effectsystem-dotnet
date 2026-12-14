using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys004;

/// <summary>property getter の再帰的な捕捉追跡</summary>
public sealed class Effsys004GetterTraversalTests
{
    /// <summary>scalar property getter 本体の再帰的な依存捕捉追跡</summary>
    [Test]
    public async Task Effsys004_recursively_scans_scalar_property_getter_bodies()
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

                private int Value => _port.ReadValue();

                internal Effect<NoRequirements, string, int> Capture() =>
                    new EffectContext<NoRequirements, string>().Sync(Read);

                private int Read() => First();

                private int First() => Value;
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS004");
        var source = await DiagnosticSourceAsync(diagnostics[0], CancellationToken.None);
        await Assert.That(source).IsEqualTo("_port");
    }

    /// <summary>delegate 経路から到達する scalar getter の捕捉追跡</summary>
    [Test]
    public async Task Effsys004_reaches_scalar_getters_from_lambda_local_function_and_delegate_local()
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
                private readonly IPort _lambdaPort;
                private readonly IPort _localFunctionPort;
                private readonly IPort _delegateLocalPort;

                internal Handler(IPort lambdaPort, IPort localFunctionPort, IPort delegateLocalPort)
                {
                    _lambdaPort = lambdaPort;
                    _localFunctionPort = localFunctionPort;
                    _delegateLocalPort = delegateLocalPort;
                }

                private int LambdaValue => _lambdaPort.ReadValue();

                private int LocalFunctionValue => _localFunctionPort.ReadValue();

                private int DelegateLocalValue => _delegateLocalPort.ReadValue();

                internal Effect<NoRequirements, string, int> CaptureLambda() =>
                    new EffectContext<NoRequirements, string>().Sync(() => LambdaValue);

                internal Effect<NoRequirements, string, int> CaptureLocalFunction()
                {
                    int Read() => LocalFunctionValue;
                    return new EffectContext<NoRequirements, string>().Sync(Read);
                }

                internal Effect<NoRequirements, string, int> CaptureDelegateLocal()
                {
                    System.Func<int> read = () => DelegateLocalValue;
                    return new EffectContext<NoRequirements, string>().Sync(read);
                }
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS004", "EFFSYS004", "EFFSYS004");
        var capturedSyntax = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS004")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .Order()
            .ToArray();
        await Assert.That(capturedSyntax[0]).IsEqualTo("_delegateLocalPort");
        await Assert.That(capturedSyntax[1]).IsEqualTo("_lambdaPort");
        await Assert.That(capturedSyntax[2]).IsEqualTo("_localFunctionPort");
    }

    /// <summary>interface property receiver 捕捉ごとの単一診断</summary>
    [Test]
    public async Task Effsys004_reports_captured_interface_property_receivers_once()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IPort
            {
                int ReadValue();
            }

            internal interface IPortHolder
            {
                IPort Port { get; }
            }

            internal static class Composition
            {
                internal static Effect<NoRequirements, string, int> Read(IPortHolder holder) =>
                    new EffectContext<NoRequirements, string>().Sync(() => holder.Port.ReadValue());
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS004");
    }
}
