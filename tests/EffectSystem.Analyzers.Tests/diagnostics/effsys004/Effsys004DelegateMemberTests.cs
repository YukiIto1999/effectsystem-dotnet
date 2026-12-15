using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys004;

/// <summary>delegate member 経由の捕捉追跡</summary>
public sealed class Effsys004DelegateMemberTests
{
    /// <summary>delegate member の全定義から到達する捕捉追跡</summary>
    [Test]
    public async Task Effsys004_resolves_delegate_valued_fields_and_properties()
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
                private static readonly IPort StaticPort = null!;
                private static readonly System.Func<int> FieldRead = () => StaticPort.ReadValue();
                private static readonly System.Func<int> MethodFieldRead = ReadStaticPort;
                private static readonly System.Func<int> PureMethodFieldRead = ReadConstant;
                private readonly IPort _port;
                private readonly System.Func<int> _localFieldRead;

                internal Handler(IPort port)
                {
                    _port = port;
                    System.Func<int> local = () => port.ReadValue();
                    _localFieldRead = local;
                }

                private System.Func<int> PropertyRead => () => _port.ReadValue();

                private static System.Func<int> PureRead => () => 42;

                private static int ReadStaticPort() => StaticPort.ReadValue();

                private static int ReadConstant() => 42;

                internal static Effect<NoRequirements, string, int> CaptureField() =>
                    new EffectContext<NoRequirements, string>().Sync(FieldRead);

                internal Effect<NoRequirements, string, int> CaptureProperty() =>
                    new EffectContext<NoRequirements, string>().Sync(PropertyRead);

                internal Effect<NoRequirements, string, int> CaptureLocalField() =>
                    new EffectContext<NoRequirements, string>().Sync(_localFieldRead);

                internal static Effect<NoRequirements, string, int> CaptureMethodField() =>
                    new EffectContext<NoRequirements, string>().Sync(MethodFieldRead);

                internal static Effect<NoRequirements, string, int> UsePureProperty() =>
                    new EffectContext<NoRequirements, string>().Sync(PureRead);

                internal static Effect<NoRequirements, string, int> UsePureMethodField() =>
                    new EffectContext<NoRequirements, string>().Sync(PureMethodFieldRead);
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS004", "EFFSYS004", "EFFSYS004", "EFFSYS004");
    }

    /// <summary>後続上書き前の依存捕捉 delegate 定義に対する EFFSYS004 発火</summary>
    [Test]
    public async Task Effsys004_prohibits_captured_delegate_member_definitions_even_when_later_overwritten()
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
                private static readonly IPort Port = null!;
                private System.Func<int> _read = () => Port.ReadValue();

                internal Handler() => _read = () => 42;

                internal Effect<NoRequirements, string, int> Read() =>
                    new EffectContext<NoRequirements, string>().Sync(_read);
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS004");
    }
}
