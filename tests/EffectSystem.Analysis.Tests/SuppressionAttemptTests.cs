using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Analysis.Tests;

/// <summary>source の #pragma と SuppressMessage で EffectSystem の診断を弱めても、build が EFFSYS016 で失敗すること</summary>
/// <remarks>旧 TypeModeling の AnalyzerAttachmentPragmaTests の性質に当たる。SuppressMessage は旧 test に無い</remarks>
[NotInParallel]
public sealed class SuppressionAttemptTests
{
    /// <summary>restore のない #pragma warning disable が、build を EFFSYS016 で失敗させること</summary>
    /// <param name="directive">source の末尾に足す directive</param>
    [Test]
    [Arguments("#pragma warning disable EFFSYS001")]
    [Arguments("#pragma warning disable")]
    public async Task An_unrestored_pragma_fails_the_build(string directive)
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteSource(
            ConsumerFixture.CleanSource
                + "\n"
                + directive
                + "\nnamespace Fixture.Consumer.Domain { internal sealed class Probe; }\n"
        );

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports("EFFSYS016")).IsTrue().Because(result.Describe());
    }

    /// <summary>同じ file の中で restore する #pragma と、コメントと無効な記述は許し、build が成功すること</summary>
    [Test]
    public async Task A_scoped_pragma_and_inactive_lookalikes_are_accepted()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteSource(
            """
            // #pragma warning disable EFFSYS001
            #if false
            #pragma warning disable EFFSYS003
            #endif
            #pragma warning disable EFFSYS001
            namespace Fixture.Consumer.Domain { internal sealed class Scoped; }
            #pragma warning restore EFFSYS001
            """
        );

        var result = await fixture.BuildAsync();

        await Assert.That(result.Succeeded).IsTrue().Because(result.Describe());
    }

    /// <summary>assembly 全体を対象にする SuppressMessage が、build を EFFSYS016 で失敗させること</summary>
    [Test]
    public async Task An_assembly_wide_SuppressMessage_fails_the_build()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteSource(
            "[assembly: System.Diagnostics.CodeAnalysis.SuppressMessage(\"Effect\", \"EFFSYS001\")]\n"
                + ConsumerFixture.CleanSource
        );

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports("EFFSYS016")).IsTrue().Because(result.Describe());
    }
}
