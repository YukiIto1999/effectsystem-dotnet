using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>Resource release cardinality at the runtime boundary</summary>
public sealed class ResourceReleaseBasicContract
{
    /// <summary>Exactly one release after successful use</summary>
    [Test]
    public async Task AcquireRelease_releases_once_when_use_succeeds()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releases = 0;
        var effect = fx.AcquireRelease(
            fx.Succeed("resource"),
            (_, _) =>
            {
                releases++;
                return ValueTask.CompletedTask;
            },
            _ => fx.Succeed(5)
        );
        var exit = await EffectTestExecution.Run(
            effect,
            NoRequirements.Shared,
            CancellationToken.None
        );
        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 5 }).IsTrue();
        await Assert.That(releases).IsEqualTo(1);
    }

    /// <summary>Exactly one release after failed use</summary>
    [Test]
    public async Task AcquireRelease_releases_once_when_use_fails()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releases = 0;
        var effect = fx.AcquireRelease(
            fx.Succeed("resource"),
            (_, _) =>
            {
                releases++;
                return ValueTask.CompletedTask;
            },
            _ => fx.Fail<int>("use-failed")
        );
        var exit = await EffectTestExecution.Run(
            effect,
            NoRequirements.Shared,
            CancellationToken.None
        );
        await Assert
            .That(exit is EffectExit<string, int>.Failed { Failure: "use-failed" })
            .IsTrue();
        await Assert.That(releases).IsEqualTo(1);
    }

    /// <summary>Exactly one release after parent cancellation during use</summary>
    [Test]
    public async Task AcquireRelease_releases_once_when_use_is_canceled()
    {
        using var parent = new CancellationTokenSource();
        var fx = new EffectContext<NoRequirements, string>();
        var releases = 0;
        var effect = fx.AcquireRelease(
            fx.Succeed("resource"),
            (_, _) =>
            {
                releases++;
                return ValueTask.CompletedTask;
            },
            _ =>
                fx.Try<int>(
                    (_, _, token) =>
                    {
                        parent.Cancel();
                        token.ThrowIfCancellationRequested();
                        return new ValueTask<int>(1);
                    },
                    _ => throw new InvalidOperationException()
                )
        );
        var exit = await EffectTestExecution.Run(effect, NoRequirements.Shared, parent.Token);
        await Assert.That(exit is EffectExit<string, int>.Canceled).IsTrue();
        await Assert.That(releases).IsEqualTo(1);
    }

    /// <summary>No release after failed acquisition</summary>
    [Test]
    public async Task AcquireRelease_does_not_release_when_acquire_fails()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releases = 0;
        var effect = fx.AcquireRelease(
            fx.Fail<string>("acquire-failed"),
            (_, _) =>
            {
                releases++;
                return ValueTask.CompletedTask;
            },
            _ => fx.Succeed(1)
        );
        var exit = await EffectTestExecution.Run(
            effect,
            NoRequirements.Shared,
            CancellationToken.None
        );
        await Assert
            .That(exit is EffectExit<string, int>.Failed { Failure: "acquire-failed" })
            .IsTrue();
        await Assert.That(releases).IsEqualTo(0);
    }
}
