using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys004;

/// <summary>条件分岐を通る delegate 値の追跡</summary>
public sealed class Effsys004ConditionalFlowTests
{
    private const string ConditionalDelegateFlowProbeSource =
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
                private readonly System.Func<int> _conditional;

                internal Handler(IPort port, bool usePort)
                {
                    _port = port;
                    _conditional = usePort ? port.ReadValue : () => 42;
                }

                internal Effect<NoRequirements, string, int> CaptureConditional() =>
                    new EffectContext<NoRequirements, string>().Sync(_conditional);

                internal Effect<NoRequirements, string, int> CaptureBranch(bool usePort)
                {
                    System.Func<int> read;
                    if (usePort)
                        read = _port.ReadValue;
                    else
                        read = () => 42;
                    return new EffectContext<NoRequirements, string>().Sync(read);
                }

                internal Effect<NoRequirements, string, int> CaptureHelper() =>
                    new EffectContext<NoRequirements, string>().Sync(BuildReader());

                internal Effect<NoRequirements, string, int> CaptureCoalesce(System.Func<int>? fallback) =>
                    new EffectContext<NoRequirements, string>().Sync(fallback ?? _port.ReadValue);

                internal Effect<NoRequirements, string, int> CaptureSwitch(int choice) =>
                    new EffectContext<NoRequirements, string>().Sync<int>(choice switch
                    {
                        0 => _port.ReadValue,
                        _ => () => 42,
                    });

                internal static Effect<NoRequirements, string, int> UsePureConditional(bool chooseFirst) =>
                    new EffectContext<NoRequirements, string>().Sync<int>(
                        chooseFirst ? () => 1 : () => 2);

                internal static Effect<NoRequirements, string, int> UsePureHelper() =>
                    new EffectContext<NoRequirements, string>().Sync(BuildPureReader());

                private System.Func<int> BuildReader() => ForwardReader();

                private System.Func<int> ForwardReader() => _port.ReadValue;

                private static System.Func<int> BuildPureReader() => () => 42;
            }
            """;

    /// <summary>条件分岐から到達する delegate 値の捕捉追跡</summary>
    [Test]
    public async Task Effsys004_resolves_conditional_branch_and_delegate_returning_helper_values()
    {
        var diagnostics = await RunAnalyzer(ConditionalDelegateFlowProbeSource);

        await AssertIds(
            diagnostics,
            "EFFSYS004",
            "EFFSYS004",
            "EFFSYS004",
            "EFFSYS004",
            "EFFSYS004");
    }

    /// <summary>純粋な分岐 delegate 値に対する EFFSYS004 非発火</summary>
    [Test]
    public async Task Effsys004_allows_pure_conditional_branch_and_delegate_returning_helper_values()
    {
        var diagnostics = await RunAnalyzer("""
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal static class Handler
            {
                internal static Effect<NoRequirements, string, int> CaptureBranch(bool chooseFirst)
                {
                    System.Func<int> read;
                    if (chooseFirst)
                        read = () => 1;
                    else
                        read = () => 2;
                    return new EffectContext<NoRequirements, string>().Sync(read);
                }

                internal static Effect<NoRequirements, string, int> CaptureConditional(bool chooseFirst) =>
                    new EffectContext<NoRequirements, string>().Sync<int>(
                        chooseFirst ? () => 1 : () => 2);

                internal static Effect<NoRequirements, string, int> CaptureHelper() =>
                    new EffectContext<NoRequirements, string>().Sync(BuildReader());

                internal static Effect<NoRequirements, string, int> CaptureCoalesce(System.Func<int>? fallback) =>
                    new EffectContext<NoRequirements, string>().Sync(fallback ?? (() => 42));

                internal static Effect<NoRequirements, string, int> CaptureSwitch(int choice) =>
                    new EffectContext<NoRequirements, string>().Sync<int>(choice switch
                    {
                        0 => () => 1,
                        _ => () => 2,
                    });

                private static System.Func<int> BuildReader() => ForwardReader();

                private static System.Func<int> ForwardReader() => () => 42;
            }
            """);

        await AssertIds(diagnostics);
    }
}
