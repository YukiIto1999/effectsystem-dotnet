using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys004;

/// <summary>delegate 引数と返却値になる合体代入の式の捕捉追跡</summary>
public sealed class Effsys004CoalescingDelegateValueTests
{
    /// <summary>Effect の callback として渡す合体代入の式と代入後に渡す代入先が、評価され得る代替だけの依存を捕捉する判定</summary>
    [Test]
    public async Task Effsys004_captures_only_the_alternatives_a_coalescing_assignment_may_evaluate()
    {
        var diagnostics = await RunAnalyzer(Source);

        await AssertIds(
            diagnostics,
            "EFFSYS004",
            "EFFSYS004",
            "EFFSYS004",
            "EFFSYS004",
            "EFFSYS004",
            "EFFSYS004",
            "EFFSYS004",
            "EFFSYS004"
        );
        var capturedSyntax = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS004")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .Order(StringComparer.Ordinal)
            .ToArray();
        await Assert.That(capturedSyntax[0]).IsEqualTo("_assignedPort");
        await Assert.That(capturedSyntax[1]).IsEqualTo("_branchPort");
        await Assert.That(capturedSyntax[2]).IsEqualTo("_coalescePort");
        await Assert.That(capturedSyntax[3]).IsEqualTo("_guardedPort");
        await Assert.That(capturedSyntax[4]).IsEqualTo("_memberPort");
        await Assert.That(capturedSyntax[5]).IsEqualTo("_replacedPort");
        await Assert.That(capturedSyntax[6]).IsEqualTo("_retainedPort");
        await Assert.That(capturedSyntax[7]).IsEqualTo("_returnedPort");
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
            private readonly IPort _deadPort = null!;
            private readonly IPort _storedDeadPort = null!;
            private readonly IPort _replacedPort = null!;
            private readonly IPort _branchPort = null!;
            private readonly IPort _guardedPort = null!;
            private readonly IPort _coalescePort = null!;
            private readonly IPort _deadCoalescePort = null!;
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

            internal Effect<NoRequirements, string, int> Independent()
            {
                System.Func<int>? source = () => 7;
                return new EffectContext<NoRequirements, string>().Sync(source ??= () => _deadPort.ReadValue());
            }

            internal Effect<NoRequirements, string, int> IndependentStored()
            {
                System.Func<int>? source = () => 7;
                source ??= () => _storedDeadPort.ReadValue();
                return new EffectContext<NoRequirements, string>().Sync(source);
            }

            internal Effect<NoRequirements, string, int> ReplacedStored()
            {
                System.Func<int>? source = null;
                source ??= () => _replacedPort.ReadValue();
                return new EffectContext<NoRequirements, string>().Sync(source);
            }

            internal Effect<NoRequirements, string, int> BranchStored(bool flag)
            {
                System.Func<int>? source = flag ? () => 7 : null;
                source ??= () => _branchPort.ReadValue();
                return new EffectContext<NoRequirements, string>().Sync(source);
            }

            internal Effect<NoRequirements, string, int> Guarded()
            {
                System.Func<int>? source = () => 7;
                Clear(out source);
                return new EffectContext<NoRequirements, string>().Sync(source ??= () => _guardedPort.ReadValue());
            }

            internal Effect<NoRequirements, string, int> PresentCoalesce()
            {
                System.Func<int>? source = () => 7;
                return new EffectContext<NoRequirements, string>().Sync(source ?? (() => _deadCoalescePort.ReadValue()));
            }

            internal Effect<NoRequirements, string, int> NullCoalesce()
            {
                System.Func<int>? source = null;
                return new EffectContext<NoRequirements, string>().Sync(source ?? (() => _coalescePort.ReadValue()));
            }

            private static void Clear(out System.Func<int>? source) => source = null;

            private System.Func<int> Make()
            {
                System.Func<int>? source = null;
                return source ??= () => _returnedPort.ReadValue();
            }
        }
        """;
}
