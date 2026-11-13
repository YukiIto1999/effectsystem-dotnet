using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys004;

/// <summary>合体代入が delegate member へ書く定義値の捕捉追跡</summary>
public sealed class Effsys004CoalescingDelegateMemberTests
{
    /// <summary>delegate member への合体代入が書く値の依存捕捉</summary>
    [Test]
    public async Task Effsys004_prohibits_captured_delegate_member_definitions_written_by_coalescing_assignment()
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
                private readonly IPort _readPort;
                private readonly IPort _mixedPort;
                private System.Func<int>? _read;
                private System.Func<int>? _mixed = () => 42;
                private System.Func<int>? _pure;

                internal Handler(IPort readPort, IPort mixedPort)
                {
                    _readPort = readPort;
                    _mixedPort = mixedPort;
                }

                internal void Configure()
                {
                    _read ??= () => _readPort.ReadValue();
                    _mixed ??= () => _mixedPort.ReadValue();
                    _pure ??= () => 42;
                }

                internal Effect<NoRequirements, string, int> CaptureRead() =>
                    new EffectContext<NoRequirements, string>().Sync(_read!);

                internal Effect<NoRequirements, string, int> CaptureMixed() =>
                    new EffectContext<NoRequirements, string>().Sync(_mixed!);

                internal Effect<NoRequirements, string, int> UsePure() =>
                    new EffectContext<NoRequirements, string>().Sync(_pure!);
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS004", "EFFSYS004");
        var capturedSyntax = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS004")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .Order(StringComparer.Ordinal)
            .ToArray();
        await Assert.That(capturedSyntax[0]).IsEqualTo("_mixedPort");
        await Assert.That(capturedSyntax[1]).IsEqualTo("_readPort");
    }
}
