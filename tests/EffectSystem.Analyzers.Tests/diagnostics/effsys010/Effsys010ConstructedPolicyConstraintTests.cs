using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>構築済み純粋方針に残る original constraint の分類診断</summary>
public sealed class Effsys010ConstructedPolicyConstraintTests
{
    /// <summary>具象型引数で隠れた能力 constraint の報告</summary>
    [Test]
    public async Task Effsys010_checks_original_constraints_of_constructed_policy()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal interface IPort
            {
                int Read();
            }

            internal sealed class ConcretePort : IPort
            {
                public int Read() => 0;
            }

            internal interface IPolicy<T>
                where T : IPort
            {
                int Score(int value);
            }

            internal static class Use
            {
                internal static void Capture(
                    IPolicy<ConcretePort> constrainedPolicy)
                {
                }
            }
            """
        );

        var diagnostics010 = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .ToArray();
        await Assert.That(diagnostics010.Length).IsEqualTo(1);
        await Assert
            .That(await DiagnosticSourceAsync(diagnostics010[0], CancellationToken.None))
            .IsEqualTo("constrainedPolicy");
    }

    /// <summary>member 型の具象引数で隠れた能力 constraint の報告</summary>
    [Test]
    public async Task Effsys010_checks_original_constraints_of_constructed_member_types()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal interface IPort
            {
                int Read();
            }

            internal sealed class ConcretePort : IPort
            {
                public int Read() => 0;
            }

            internal sealed class Carrier<T>
                where T : IPort;

            internal interface IPolicy
            {
                int Transform(Carrier<ConcretePort> value);
            }

            internal static class Use
            {
                internal static void Capture(IPolicy policy)
                {
                }
            }
            """
        );

        var diagnostics010 = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .ToArray();
        await Assert.That(diagnostics010.Length).IsEqualTo(1);
        await Assert
            .That(await DiagnosticSourceAsync(diagnostics010[0], CancellationToken.None))
            .IsEqualTo("policy");
    }
}
