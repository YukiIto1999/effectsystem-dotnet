using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>メソッドグループ参照の原始効果診断</summary>
public sealed class Effsys001MethodGroupTests
{
    /// <summary>純粋核の原始効果 method group に限定した EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_primitive_effect_method_groups_only_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer("""
            namespace Probe.Application
            {
                internal static class PureAuthoring
                {
                    internal static string Read(string path)
                    {
                        System.Func<string, string> read = System.IO.File.ReadAllText;
                        return read(path);
                    }
                }
            }

            namespace Probe.Infrastructure
            {
                internal static class AdapterAuthoring
                {
                    internal static string Read(string path)
                    {
                        System.Func<string, string> read = System.IO.File.ReadAllText;
                        return read(path);
                    }
                }
            }
            """);

        await AssertIds(diagnostics, "EFFSYS001");
        var diagnostic = diagnostics.Single(candidate => candidate.Id == "EFFSYS001");
        var source = await DiagnosticSourceAsync(
            diagnostic,
            CancellationToken.None);
        await Assert.That(source).IsEqualTo("System.IO.File.ReadAllText");
    }
}
