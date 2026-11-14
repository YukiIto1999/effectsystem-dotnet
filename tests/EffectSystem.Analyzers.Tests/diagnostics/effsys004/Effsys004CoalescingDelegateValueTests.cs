using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys004;

/// <summary>delegate 引数と返却値になる合体代入の式の捕捉追跡</summary>
public sealed class Effsys004CoalescingDelegateValueTests
{
    /// <summary>Effect の callback として渡す合体代入の式と返却する合体代入の式の全ての代替の依存捕捉</summary>
    [Test]
    public async Task Effsys004_resolves_both_alternatives_of_a_coalescing_assignment_delegate()
    {
        var diagnostics = await RunAnalyzer(Source);

        await AssertIds(diagnostics, "EFFSYS004", "EFFSYS004", "EFFSYS004", "EFFSYS004");
        var capturedSyntax = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS004")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .Order(StringComparer.Ordinal)
            .ToArray();
        await Assert.That(capturedSyntax[0]).IsEqualTo("_assignedPort");
        await Assert.That(capturedSyntax[1]).IsEqualTo("_memberPort");
        await Assert.That(capturedSyntax[2]).IsEqualTo("_retainedPort");
        await Assert.That(capturedSyntax[3]).IsEqualTo("_returnedPort");
    }

    /// <summary>条件付き代入の戻り値を Effect の callback として渡す利用側 source</summary>
    private const string Source = """
        using EffectSystem.Domain;

        namespace Probe.Application;

        internal interface IPort
        {
            int ReadValue();
        }

        internal sealed class Handler
        {
            private readonly IPort _assignedPort;
            private readonly IPort _retainedPort;
            private readonly IPort _memberPort;
            private readonly IPort _returnedPort;
            private System.Func<int>? _stored;

            internal Handler(
                IPort assignedPort,
                IPort retainedPort,
                IPort memberPort,
                IPort returnedPort)
            {
                _assignedPort = assignedPort;
                _retainedPort = retainedPort;
                _memberPort = memberPort;
                _returnedPort = returnedPort;
                _stored = () => _memberPort.ReadValue();
            }

            internal Effect<NoRequirements, string, int> Assigned()
            {
                System.Func<int>? source = null;
                return new EffectContext<NoRequirements, string>()
                    .Sync(source ??= () => _assignedPort.ReadValue());
            }

            internal Effect<NoRequirements, string, int> Retained()
            {
                System.Func<int>? source = () => _retainedPort.ReadValue();
                return new EffectContext<NoRequirements, string>().Sync(source ??= () => 42);
            }

            internal Effect<NoRequirements, string, int> Stored() =>
                new EffectContext<NoRequirements, string>().Sync(_stored ??= () => 42);

            internal Effect<NoRequirements, string, int> Returned() =>
                new EffectContext<NoRequirements, string>().Sync(Make());

            internal Effect<NoRequirements, string, int> Pure()
            {
                System.Func<int>? source = () => 7;
                return new EffectContext<NoRequirements, string>().Sync(source ??= () => 42);
            }

            private System.Func<int> Make()
            {
                System.Func<int>? source = null;
                return source ??= () => _returnedPort.ReadValue();
            }
        }
        """;
}
