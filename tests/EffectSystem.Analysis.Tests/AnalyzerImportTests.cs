using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Analysis.Tests;

/// <summary>Directory.Build.props の 1 か所の取り込みで、EffectSystem と TypeModeling の analyzer が全ての C# project に届くこと</summary>
/// <remarks>旧 EffectAnalyzerAttachmentConformanceTests と、旧 engine である TypeModeling の AnalyzerAttachment の取り込みの性質に当たる</remarks>
[NotInParallel]
public sealed class AnalyzerImportTests
{
    /// <summary>analyzer への参照を書かない新しい project が、EffectSystem の規則を守らされること</summary>
    [Test]
    public async Task A_project_without_its_own_reference_is_checked_by_the_EffectSystem_analyzer()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteSource(ConsumerFixture.ViolatingSource);

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports("EFFSYS001")).IsTrue().Because(result.Describe());
        await Assert.That(result.Succeeded).IsFalse();
    }

    /// <summary>同じ import が TypeModeling の analyzer も届け、閉じた型の規則を守らされること</summary>
    [Test]
    public async Task The_same_import_also_attaches_the_TypeModeling_analyzer()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteSource(ConsumerFixture.TypeModelingViolatingSource);

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports("TYPMOD003")).IsTrue().Because(result.Describe());
    }

    /// <summary>規則に従う project は Debug と Release の両方で build できること</summary>
    /// <param name="configuration">build の構成</param>
    [Test]
    [Arguments("Debug")]
    [Arguments("Release")]
    public async Task A_conforming_project_builds(string configuration)
    {
        using var fixture = new ConsumerFixture();

        var result = await fixture.BuildAsync("-c", configuration);

        await Assert.That(result.Succeeded).IsTrue().Because(result.Describe());
    }

    /// <summary>Release にだけある違反も、Release の build で analyzer が検出すること</summary>
    [Test]
    public async Task A_violation_that_exists_only_in_release_is_found_by_the_release_build()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteProject(
            """
            <PropertyGroup><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup>
            <ItemGroup><Compile Include="Source.cs" /></ItemGroup>
            <ItemGroup Condition="'$(Configuration)' == 'Release'">
              <Compile Include="ReleaseOnly.cs" />
            </ItemGroup>
            """
        );
        fixture.WriteFile(
            "consumer/ReleaseOnly.cs",
            "namespace Fixture.Consumer.Domain { internal static class ReleaseViolation { internal static System.DateTimeOffset Now() => System.DateTimeOffset.UtcNow; } }"
        );

        var debug = await fixture.BuildAsync("-c", "Debug");
        var release = await fixture.BuildAsync("-c", "Release");

        await Assert.That(release.Reports("EFFSYS001")).IsTrue().Because(release.Describe());
        await Assert.That(debug.Succeeded).IsTrue().Because(debug.Describe());
    }

    /// <summary>入れ子の Directory.Build.props が親を取り込めば、入れ子の project にも届くこと</summary>
    [Test]
    public async Task A_nested_Directory_Build_props_that_chains_to_its_parent_still_reaches_the_project()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteFile(
            "consumer/Directory.Build.props",
            """
            <Project>
              <Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />
            </Project>
            """
        );
        fixture.WriteSource(ConsumerFixture.ViolatingSource);

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports("EFFSYS001")).IsTrue().Because(result.Describe());
    }

    /// <summary>props が指す analyzer project が checkout に無ければ、build が EFFSYS201 で失敗すること</summary>
    [Test]
    public async Task A_checkout_without_the_analyzer_project_fails_the_build()
    {
        var incomplete = Path.Combine(
            Path.GetTempPath(),
            "effectsystem-incomplete-" + Guid.NewGuid().ToString("N")
        );
        var checkout = Path.Combine(incomplete, "effectsystem-dotnet");
        var typeModeling = Path.Combine(incomplete, "typemodeling-dotnet");
        Directory.CreateDirectory(checkout);
        Directory.CreateDirectory(typeModeling);
        try
        {
            var current = ConsumerFixture.CurrentCheckout();
            File.Copy(
                Path.Combine(current, "EffectSystem.Analysis.props"),
                Path.Combine(checkout, "EffectSystem.Analysis.props")
            );
            File.Copy(
                Path.Combine(
                    ConsumerFixture.CurrentTypeModelingCheckout(),
                    "TypeModeling.Analysis.props"
                ),
                Path.Combine(typeModeling, "TypeModeling.Analysis.props")
            );
            using var fixture = new ConsumerFixture(checkout);

            var result = await fixture.BuildAsync();

            await Assert.That(result.Reports("EFFSYS201")).IsTrue().Because(result.Describe());
        }
        finally
        {
            Directory.Delete(incomplete, recursive: true);
        }
    }

    /// <summary>build の出力が無い checkout でも、利用側より先に analyzer が build されて届くこと</summary>
    [Test]
    public async Task A_fresh_checkout_builds_the_analyzers_before_the_consumer()
    {
        var fresh = Path.Combine(
            Path.GetTempPath(),
            "effectsystem-fresh-" + Guid.NewGuid().ToString("N")
        );
        try
        {
            var checkout = CheckoutCopy.Create(ConsumerFixture.CurrentCheckout(), fresh);
            using var fixture = new ConsumerFixture(checkout);
            fixture.WriteSource(
                ConsumerFixture.TypeModelingViolatingSource
                    + "\nnamespace Fixture.Consumer.Domain { internal static class Late { internal static System.DateTimeOffset Now() => System.DateTimeOffset.UtcNow; } }"
            );

            var result = await fixture.BuildAsync();

            await Assert.That(result.Reports("EFFSYS001")).IsTrue().Because(result.Describe());
            await Assert.That(result.Reports("TYPMOD003")).IsTrue().Because(result.Describe());
        }
        finally
        {
            Directory.Delete(fresh, recursive: true);
        }
    }
}
