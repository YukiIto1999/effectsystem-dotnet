using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DiagnosticGuardFixture;

namespace EffectSystem.Analyzers.Tests;

/// <summary>EffectSystem の診断を弱める設定の検出</summary>
public sealed class DiagnosticGuardTests
{
    /// <summary>設定が無い compilation は何も報告しない</summary>
    [Test]
    public async Task A_compilation_without_settings_is_accepted()
    {
        await Assert.That(await Messages("class C;")).IsEmpty();
    }

    /// <summary>.editorconfig が診断を既定の warning より下げる設定の検出</summary>
    /// <param name="severity">.editorconfig の重大度</param>
    [Test]
    [Arguments("none")]
    [Arguments("silent")]
    [Arguments("suggestion")]
    public async Task An_editorconfig_that_lowers_a_diagnostic_is_reported(string severity)
    {
        var messages = await Messages(
            "class C;",
            new GuardSettings
            {
                EditorConfig =
                    $"root = true\n\n[Source.cs]\ndotnet_diagnostic.EFFSYS003.severity = {severity}\n",
            }
        );

        await Assert
            .That(messages)
            .IsEquivalentTo([
                $"'EFFSYS003' の重大度が .editorconfig の設定により {severity} に下げられている",
            ]);
    }

    /// <summary>重大度を保つか上げる設定と、source に当たらない section の許可</summary>
    /// <param name="severity">.editorconfig の重大度</param>
    [Test]
    [Arguments("warning")]
    [Arguments("error")]
    public async Task An_editorconfig_that_keeps_the_severity_is_accepted(string severity)
    {
        var messages = await Messages(
            "class C;",
            new GuardSettings
            {
                EditorConfig =
                    $"root = true\n\n[Source.cs]\ndotnet_diagnostic.EFFSYS003.severity = {severity}\n\n[DoesNotMatch.cs]\ndotnet_diagnostic.EFFSYS004.severity = none\n",
            }
        );

        await Assert.That(messages).IsEmpty();
    }

    /// <summary>全ての source に当たる global config の設定の検出</summary>
    [Test]
    public async Task A_global_config_that_lowers_a_diagnostic_is_reported()
    {
        var messages = await Messages(
            "class C;",
            new GuardSettings
            {
                GlobalConfig = "is_global = true\ndotnet_diagnostic.EFFSYS005.severity = none\n",
            }
        );

        await Assert
            .That(messages)
            .IsEquivalentTo([
                "'EFFSYS005' の重大度が global config の設定により none に下げられている",
            ]);
    }

    /// <summary>診断を隠す一括の重大度の設定の検出</summary>
    /// <param name="key">一括の重大度の key</param>
    /// <param name="severity">一括の重大度</param>
    [Test]
    [Arguments("dotnet_analyzer_diagnostic.severity", "none")]
    [Arguments("dotnet_analyzer_diagnostic.severity", "silent")]
    [Arguments("dotnet_analyzer_diagnostic.category-Effect.severity", "none")]
    [Arguments("dotnet_analyzer_diagnostic.category-Effect.severity", "suggestion")]
    [Arguments("dotnet_analyzer_diagnostic.category-Effect.EarlyWarning.severity", "none")]
    public async Task A_bulk_severity_that_hides_the_diagnostics_is_reported(
        string key,
        string severity
    )
    {
        var messages = await Messages(
            "class C;",
            new GuardSettings { EditorConfig = $"root = true\n\n[Source.cs]\n{key} = {severity}\n" }
        );

        await Assert
            .That(messages)
            .IsEquivalentTo([$"{key} が {severity} なので、EffectSystem の診断が隠れる"]);
    }

    /// <summary>global config の一括の重大度の設定の検出</summary>
    [Test]
    public async Task A_global_bulk_severity_that_hides_the_diagnostics_is_reported()
    {
        var messages = await Messages(
            "class C;",
            new GuardSettings
            {
                GlobalConfig = "is_global = true\ndotnet_analyzer_diagnostic.severity = none\n",
            }
        );

        await Assert
            .That(messages)
            .IsEquivalentTo([
                "dotnet_analyzer_diagnostic.severity が none なので、EffectSystem の診断が隠れる",
            ]);
    }

    /// <summary>EffectSystem に無関係な一括の設定と、診断を隠さない一括の設定の許可</summary>
    /// <param name="line">.editorconfig の行</param>
    [Test]
    [Arguments("dotnet_analyzer_diagnostic.category-Style.severity = none")]
    [Arguments("dotnet_analyzer_diagnostic.severity = warning")]
    [Arguments("dotnet_analyzer_diagnostic.category-Effect.severity = error")]
    public async Task A_bulk_severity_that_keeps_the_diagnostics_visible_is_accepted(string line)
    {
        var messages = await Messages(
            "class C;",
            new GuardSettings { EditorConfig = $"root = true\n\n[Source.cs]\n{line}\n" }
        );

        await Assert.That(messages).IsEmpty();
    }

    /// <summary>NoWarn などが compiler へ渡す診断の抑止の検出</summary>
    /// <param name="id">NoWarn に指定する診断 ID</param>
    [Test]
    [Arguments("EFFSYS001")]
    [Arguments("EFFSYS003")]
    [Arguments("EFFSYS015")]
    [Arguments("EFFSYS*")]
    public async Task NoWarn_of_an_EffectSystem_diagnostic_is_reported(string id)
    {
        var messages = await Messages(
            "class C;",
            new GuardSettings
            {
                Specific = ImmutableDictionary<string, ReportDiagnostic>.Empty.Add(
                    id,
                    ReportDiagnostic.Suppress
                ),
            }
        );

        await Assert
            .That(messages)
            .IsEquivalentTo([
                $"'{id}' の重大度が NoWarn など compiler の設定により none に下げられている",
            ]);
    }

    /// <summary>診断を弱めない compiler の設定の許可</summary>
    [Test]
    public async Task Compiler_settings_that_keep_the_diagnostics_are_accepted()
    {
        var messages = await Messages(
            "class C;",
            new GuardSettings
            {
                Specific = ImmutableDictionary<string, ReportDiagnostic>
                    .Empty.Add("EFFSYS003", ReportDiagnostic.Error)
                    .Add("EFFSYS004", ReportDiagnostic.Warn)
                    .Add("CS1591", ReportDiagnostic.Suppress),
            }
        );

        await Assert.That(messages).IsEmpty();
    }
}
