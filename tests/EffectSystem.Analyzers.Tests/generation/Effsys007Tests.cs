using System.Collections.Immutable;
using System.Reflection;
using EffectSystem.Analyzers.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Generation.EffectEnvironment.EffectEnvironmentGeneratorTestHarness;

namespace EffectSystem.Analyzers.Tests.Generation;

/// <summary>要求 property 衝突の generator 診断</summary>
public sealed class Effsys007Tests
{
    /// <summary>衝突する要求 property に対する help link 付き EFFSYS007</summary>
    [Test]
    public async Task Conflicting_requirement_properties_report_effsys007_with_help_link()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            internal interface IRequireText : IEffectRequirements
            {
                string Value { get; }
            }

            internal interface IRequireNumber : IEffectRequirements
            {
                int Value { get; }
            }

            [EffectEnvironment]
            internal sealed partial record Environment : IRequireText, IRequireNumber;
            """
        );

        await AssertDiagnostic(result.GeneratorDiagnostics, "EFFSYS007");
    }
}
