using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>構築済み outer に属する入れ子方針 contract の分類診断</summary>
public sealed class Effsys010NestedConstructedPolicyTests
{
    private const string ProbeSource = """
        namespace Probe.Domain;

        internal interface IPort
        {
            int Read();
        }

        internal sealed class ConcretePort : IPort
        {
            public int Read() => 0;
        }

        internal sealed class Outer<T>
        {
            internal interface IPolicy
            {
                int Transform(int value);
            }
        }

        internal sealed class MemberOuter<T>
        {
            internal interface IPolicy
            {
                T Transform(T value);
            }
        }

        internal sealed class ConstrainedOuter<T>
            where T : IPort
        {
            internal interface IPolicy
            {
                int Transform(int value);
            }
        }

        internal static class Use
        {
            internal static void Capture(
                Outer<IPort>.IPolicy containingCapability,
                MemberOuter<IPort>.IPolicy substitutedMember,
                ConstrainedOuter<ConcretePort>.IPolicy nestedConstraint,
                Outer<int>.IPolicy byValue,
                MemberOuter<int>.IPolicy byValueMember)
            {
            }
        }
        """;

    /// <summary>outer の型引数と original constraint に含む能力の報告</summary>
    [Test]
    public async Task Effsys010_checks_constructed_containing_type_surface()
    {
        var diagnostics = await RunAnalyzer(ProbeSource);

        var sources = new List<string>();
        foreach (var diagnostic in diagnostics.Where(candidate => candidate.Id == "EFFSYS010"))
        {
            sources.Add(await DiagnosticSourceAsync(diagnostic, CancellationToken.None));
        }

        sources.Sort(StringComparer.Ordinal);
        await Assert
            .That(string.Join(",", sources))
            .IsEqualTo("containingCapability,nestedConstraint,substitutedMember");
    }

    /// <summary>member 型の constructed outer に隠れた能力の報告</summary>
    [Test]
    public async Task Effsys010_checks_constructed_containing_types_in_policy_members()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal interface IPort
            {
                int Read();
            }

            internal sealed class Outer<T>
            {
                internal sealed class Token;
            }

            internal interface IPolicy
            {
                int Transform(Outer<IPort>.Token token);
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

    /// <summary>型を収容するだけの non-generic outer interface の許可</summary>
    [Test]
    public async Task Effsys010_allows_non_generic_containing_interfaces_in_policy_members()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal interface IContainer
            {
                sealed class Token;
            }

            internal interface IPolicy
            {
                int Transform(IContainer.Token token);
            }

            internal static class Use
            {
                internal static void Capture(IPolicy policy)
                {
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS010"))
            .IsEqualTo(0);
    }
}
