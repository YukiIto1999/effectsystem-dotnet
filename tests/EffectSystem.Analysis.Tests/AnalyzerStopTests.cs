using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Analysis.Tests;

/// <summary>analyzer を止める設定が build を失敗させること。止める検査は TypeModeling の props が担い、EffectSystem の props が取り込む</summary>
/// <remarks>旧 TypeModeling の AnalyzerAttachmentExecutionDisableTests、AnalyzerAttachmentExecutionOverrideTests の性質に当たる</remarks>
[NotInParallel]
public sealed class AnalyzerStopTests
{
    /// <summary>RunAnalyzers か RunAnalyzersDuringBuild を false にした project の build が TYPMOD202 で失敗すること</summary>
    /// <param name="property">analyzer の実行を制御する MSBuild property</param>
    [Test]
    [Arguments("RunAnalyzers")]
    [Arguments("RunAnalyzersDuringBuild")]
    public async Task Stopping_the_analyzers_fails_the_build(string property)
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteProject($"<PropertyGroup><{property}>false</{property}></PropertyGroup>");

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports("TYPMOD202")).IsTrue().Because(result.Describe());
    }

    /// <summary>Release 構成だけで analyzer を止める project は、Release の build だけが失敗すること</summary>
    [Test]
    public async Task A_configuration_specific_stop_fails_that_configuration()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteProject(
            "<PropertyGroup Condition=\"'$(Configuration)' == 'Release'\"><RunAnalyzers>false</RunAnalyzers></PropertyGroup>"
        );

        var debug = await fixture.BuildAsync("-c", "Debug");
        var release = await fixture.BuildAsync("-c", "Release");

        await Assert.That(debug.Succeeded).IsTrue().Because(debug.Describe());
        await Assert.That(release.Reports("TYPMOD202")).IsTrue().Because(release.Describe());
    }

    /// <summary>property が真のときだけ analyzer を止める記述は、その property を与えた build が失敗すること</summary>
    [Test]
    public async Task A_stop_behind_a_custom_property_fails_when_the_property_is_set()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteProject(
            """
            <PropertyGroup>
              <DisableAnalyzer Condition="'$(DisableAnalyzer)' == ''">false</DisableAnalyzer>
              <RunAnalyzers Condition="'$(DisableAnalyzer)' == 'true'">false</RunAnalyzers>
            </PropertyGroup>
            """
        );

        var normal = await fixture.BuildAsync();
        var disabled = await fixture.BuildAsync("-p:DisableAnalyzer=true");

        await Assert.That(normal.Succeeded).IsTrue().Because(normal.Describe());
        await Assert.That(disabled.Reports("TYPMOD202")).IsTrue().Because(disabled.Describe());
    }

    /// <summary>RunAnalyzers が true なら RunAnalyzersDuringBuild の false は analyzer を止めないので許すこと</summary>
    [Test]
    public async Task RunAnalyzers_true_overrides_the_build_time_stop()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteProject(
            """
            <PropertyGroup>
              <RunAnalyzers>true</RunAnalyzers>
              <RunAnalyzersDuringBuild>false</RunAnalyzersDuringBuild>
            </PropertyGroup>
            """
        );
        fixture.WriteSource(ConsumerFixture.ViolatingSource);

        var result = await fixture.BuildAsync();

        await Assert
            .That(result.Reports("EFFSYS001"))
            .IsTrue()
            .Because("analyzer が動いて違反を報告する:" + result.Describe());
        await Assert.That(result.Reports("TYPMOD202")).IsFalse().Because(result.Describe());
    }
}
