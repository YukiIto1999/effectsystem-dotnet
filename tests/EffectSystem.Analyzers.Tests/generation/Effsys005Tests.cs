using System.Collections.Immutable;
using System.Reflection;
using EffectSystem.Analyzers.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;
using static EffectSystem.Analyzers.Tests.Generation.EffectEnvironment.EffectEnvironmentGeneratorTestHarness;

namespace EffectSystem.Analyzers.Tests.Generation;

/// <summary>partial 宣言要件の generator 診断</summary>
public sealed class Effsys005Tests
{
    /// <summary>非 partial 環境宣言に対する help link 付き EFFSYS005</summary>
    [Test]
    public async Task Non_partial_environment_reports_effsys005_with_help_link()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            internal interface IPort;
            internal interface IRequirePort : IEffectRequirements
            {
                IPort Port { get; }
            }

            [EffectEnvironment]
            internal sealed record Environment : IRequirePort;
            """
        );

        await AssertDiagnostic(result.GeneratorDiagnostics, "EFFSYS005");
    }

    /// <summary>最外 non-partial containing type を指す生成前 EFFSYS005</summary>
    [Test]
    public async Task Outermost_non_partial_containing_type_reports_effsys005_before_generation()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            internal interface IPort;
            internal interface IRequirePort : IEffectRequirements
            {
                IPort Port { get; }
            }

            internal sealed class Outer
            {
                internal static partial class Middle
                {
                    [EffectEnvironment]
                    internal sealed partial record Environment : IRequirePort;
                }
            }
            """
        );

        var diagnostic = result.GeneratorDiagnostics.Single(item => item.Id == "EFFSYS005");
        var source = await DiagnosticSourceAsync(diagnostic, CancellationToken.None);
        await Assert.That(source).IsEqualTo("Outer");
        await Assert
            .That(diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture))
            .IsEqualTo(
                "[EffectEnvironment] を付ける型と、その型を含むすべての型は partial で宣言する。"
                    + "型 Outer は partial ではない。"
            );
        await Assert.That(diagnostic.Descriptor.HelpLinkUri).IsNotNull().And.IsNotEmpty();
        await Assert.That(result.GeneratedSources).IsEmpty();
        await Assert
            .That(CompilationErrors(result.Compilation).Any(item => item.Id == "CS0260"))
            .IsFalse();
    }

    /// <summary>containing type の non-partial 宣言部を指す生成前 EFFSYS005</summary>
    [Test]
    public async Task Non_partial_part_of_containing_type_reports_effsys005_before_generation()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            internal interface IPort;
            internal interface IRequirePort : IEffectRequirements
            {
                IPort Port { get; }
            }

            internal partial class Outer
            {
            }

            internal class Outer
            {
                [EffectEnvironment]
                internal sealed partial record Environment : IRequirePort;
            }
            """
        );

        var diagnostic = result.GeneratorDiagnostics.Single(item => item.Id == "EFFSYS005");
        var source = await DiagnosticSourceAsync(diagnostic, CancellationToken.None);
        await Assert.That(source).IsEqualTo("Outer");
        var sourceTree =
            diagnostic.Location.SourceTree
            ?? throw new InvalidOperationException("診断位置に source tree がない。");
        var root = await sourceTree.GetRootAsync(CancellationToken.None);
        var diagnosedDeclaration = root.FindToken(diagnostic.Location.SourceSpan.Start)
            .Parent!.AncestorsAndSelf()
            .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax>()
            .First();
        await Assert.That(diagnosedDeclaration.Modifiers.Any(SyntaxKind.PartialKeyword)).IsFalse();
        await Assert.That(result.GeneratedSources).IsEmpty();
    }
}
