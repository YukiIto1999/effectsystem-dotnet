using EffectSystem.Testing.Attach;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Attach;

namespace EffectSystem.Testing.Tests.Attach;

/// <summary>Effect 使用 project の analyzer attachment 検査</summary>
[NotInParallel]
public sealed class EffectAnalyzerAttachmentConformanceTests
{
    /// <summary>Effect 使用 detector を差した attachment engine の成立</summary>
    [Test]
    public async Task Effect_using_project_attaches_the_companion_analyzer()
    {
        using var fixture = new TemporaryEffectAnalyzerAttachmentFixture();

        var violations = await AnalyzerAttachmentConformance.ViolationsAsync(
            fixture.RepoRoot,
            fixture.Requirement,
            new EffectUsageDetector(),
            CancellationToken.None);

        await Assert.That(violations).IsEmpty();
    }
}
