using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>資源の取得結果に従う非取消の解放の契約</summary>
public sealed class ResourceReleaseLifetimeContract
{
    /// <summary>公開 runtime での資源利用の実行</summary>
    /// <param name="effect">資源の使用を記述した処理</param>
    /// <param name="cancellationToken">使用へ渡す取り消しの通知</param>
    /// <returns>runtime が分類した終了</returns>
    private static ValueTask<EffectExit<string, int>> Run(
        Effect<NoRequirements, string, int> effect,
        CancellationToken cancellationToken
    ) => EffectTestExecution.Run(effect, NoRequirements.Shared, cancellationToken);

    /// <summary>成功する資源利用の記述</summary>
    /// <param name="value">使用の成功値</param>
    /// <returns>指定された値で成功する処理</returns>
    private static Effect<NoRequirements, string, int> Succeed(int value) =>
        new EffectContext<NoRequirements, string>().Succeed(value);

    /// <summary>使用の取り消し後も完了まで待機する非取消の解放</summary>
    [Test]
    public async Task Release_completes_after_the_use_was_canceled_and_the_run_waits_for_it()
    {
        using var cancellation = new CancellationTokenSource();
        var useStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releaseEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releaseGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releases = 0;
        var fx = new EffectContext<NoRequirements, string>();
        var effect = fx.AcquireRelease(
            fx.Succeed("resource"),
            async (_, _) =>
            {
                releases++;
                releaseEntered.SetResult();
                await releaseGate.Task.ConfigureAwait(false);
            },
            _ =>
                fx.Try<int>(
                    async (_, _, cancellationToken) =>
                    {
                        useStarted.SetResult();
                        await new TaskCompletionSource()
                            .Task.WaitAsync(cancellationToken)
                            .ConfigureAwait(false);
                        return 0;
                    },
                    exception => exception.Message
                )
        );

        var run = Run(effect, cancellation.Token).AsTask();
        await useStarted.Task;
        await cancellation.CancelAsync();
        await releaseEntered.Task;
        var completedBeforeRelease = run.IsCompleted;
        releaseGate.SetResult();
        var exit = await run;

        await Assert.That(completedBeforeRelease).IsFalse();
        await Assert.That(exit is EffectExit<string, int>.Canceled).IsTrue();
        await Assert.That(releases).IsEqualTo(1);
    }

    /// <summary>取得の失敗後に実行されない資源の使用と解放</summary>
    [Test]
    public async Task An_acquire_failure_does_not_start_the_use_or_release()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var uses = 0;
        var releases = 0;
        var effect = fx.AcquireRelease(
            fx.Fail<string>("acquire failed"),
            (_, _) =>
            {
                releases++;
                return ValueTask.CompletedTask;
            },
            _ =>
            {
                uses++;
                return Succeed(5);
            }
        );

        var exit = await Run(effect, CancellationToken.None);

        await Assert
            .That(exit is EffectExit<string, int>.Failed { Failure: "acquire failed" })
            .IsTrue();
        await Assert.That(uses).IsEqualTo(0);
        await Assert.That(releases).IsEqualTo(0);
    }
}
