using EffectSystem.Analyzers.Diagnostics.Guard;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DiagnosticGuardFixture;

namespace EffectSystem.Analyzers.Tests;

/// <summary>診断を弱める設定の検出が、公開する診断の全てを覆うことの確認</summary>
public sealed class DiagnosticGuardCoverageTests
{
    /// <summary>EffectEnvironment の生成が報告する診断。analyzer の SupportedDiagnostics には現れない</summary>
    private static readonly string[] GeneratorDiagnosticIds =
    [
        "EFFSYS005",
        "EFFSYS006",
        "EFFSYS007",
    ];

    /// <summary>診断を弱める設定の診断が公開する契約</summary>
    [Test]
    public async Task The_guard_publishes_its_diagnostic()
    {
        var rule = new DiagnosticGuardAnalyzer().SupportedDiagnostics.Single();

        await Assert
            .That(
                $"{rule.Id} | {rule.DefaultSeverity} | {rule.Title} | {rule.MessageFormat} | {rule.Category}"
            )
            .IsEqualTo("EFFSYS016 | Error | EffectSystem の診断を弱める設定 | {0} | Effect");
    }

    /// <summary>公開する診断の全てを、設定で none にすると検出する</summary>
    [Test]
    public async Task Every_published_diagnostic_is_guarded()
    {
        var published = DisciplineAnalyzerTestHarness
            .All.SelectMany(analyzer => analyzer.SupportedDiagnostics.Select(rule => rule.Id))
            .Concat(GeneratorDiagnosticIds)
            .Append(DiagnosticGuardAnalyzer.DiagnosticId)
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToArray();

        var unguarded = new List<string>();
        foreach (var id in published)
        {
            var messages = await Messages(
                "class C;",
                new GuardSettings
                {
                    GlobalConfig = $"is_global = true\ndotnet_diagnostic.{id}.severity = none\n",
                }
            );
            if (messages.Length != 1)
                unguarded.Add(id);
        }

        await Assert.That(unguarded).IsEmpty();
        await Assert.That(published.Length).IsEqualTo(16);
    }
}
