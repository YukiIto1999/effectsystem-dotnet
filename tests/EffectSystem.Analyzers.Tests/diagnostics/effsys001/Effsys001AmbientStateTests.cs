using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>周辺状態 API の原始効果診断</summary>
public sealed class Effsys001AmbientStateTests
{
    /// <summary>周辺状態 API 呼出しに対する EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_environment_process_and_stopwatch_primitive_effects()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class PrimitiveEffects
            {
                internal static string? ReadEnvironment() => System.Environment.GetEnvironmentVariable("SETTING");

                internal static System.Diagnostics.Process? StartProcess() =>
                    System.Diagnostics.Process.Start("worker");

                internal static System.Diagnostics.Stopwatch StartTimer() =>
                    System.Diagnostics.Stopwatch.StartNew();
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS001", "EFFSYS001", "EFFSYS001");
    }

    /// <summary>CultureInfo の ambient setter 代入位置への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_culture_info_ambient_setter_assignment()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class LocaleMutation
            {
                internal static void SetCurrentCulture(System.Globalization.CultureInfo culture) =>
                    System.Globalization.CultureInfo.CurrentCulture = culture;

                internal static void SetCurrentUiCulture(System.Globalization.CultureInfo culture) =>
                    System.Globalization.CultureInfo.CurrentUICulture = culture;

                internal static void SetDefaultThreadCultures(System.Globalization.CultureInfo culture)
                {
                    System.Globalization.CultureInfo.DefaultThreadCurrentCulture = culture;
                    System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = culture;
                }
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS001", "EFFSYS001", "EFFSYS001", "EFFSYS001");
    }

    /// <summary>InvariantCulture 読取りに対する EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_does_not_detect_culture_info_invariant_culture_read()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal static class LocaleReads
            {
                internal static string FormatInvariant(int value) =>
                    value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
