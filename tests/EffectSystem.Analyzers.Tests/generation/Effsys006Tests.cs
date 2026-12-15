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

/// <summary>要求能力欠落の generator 診断</summary>
public sealed class Effsys006Tests
{
    /// <summary>要求能力を欠く環境宣言に対する help link 付き EFFSYS006</summary>
    [Test]
    public async Task Environment_without_requirement_reports_effsys006_with_help_link()
    {
        var result = RunGenerator(
            """
            using EffectSystem.Domain;

            namespace Probe;

            [EffectEnvironment]
            internal sealed partial record Environment;
            """
        );

        await AssertDiagnostic(result.GeneratorDiagnostics, "EFFSYS006");
    }
}
