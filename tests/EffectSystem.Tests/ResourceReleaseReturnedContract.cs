using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>資源の使用が返した終了を保持する解放の契約</summary>
public sealed class ResourceReleaseReturnedContract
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

    /// <summary>同一インスタンスの終了を返す資源利用の記述</summary>
    /// <param name="exit">使用が返す終了</param>
    /// <returns>指定された終了を返す処理</returns>
    private static Effect<NoRequirements, string, int> Return(EffectExit<string, int> exit) =>
        new((_, _, _) => new ValueTask<EffectExit<string, int>>(exit));

    /// <summary>成功した使用の終了を保持する解放失敗の診断記録</summary>
    [Test]
    public async Task A_release_failure_after_a_succeeded_use_keeps_the_succeeded_outcome_in_the_defect()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releases = 0;
        var releaseFailure = new InvalidOperationException("release failed");
        var useExit = new EffectExit<string, int>.Succeeded(5);
        var effect = fx.AcquireRelease(
            fx.Succeed("resource"),
            (_, _) =>
            {
                releases++;
                throw releaseFailure;
            },
            _ => Return(useExit)
        );

        var exit = await Run(effect, CancellationToken.None);

        await AssertPreservedUseOutcome(exit, useExit, releaseFailure);
        await Assert.That(releases).IsEqualTo(1);
    }

    /// <summary>想定内の失敗で終えた使用の終了を保持する解放失敗の診断記録</summary>
    [Test]
    public async Task A_release_failure_after_a_failed_use_keeps_the_failed_outcome_in_the_defect()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releaseFailure = new InvalidOperationException("release failed");
        var useExit = new EffectExit<string, int>.Failed("use-failed");
        var effect = fx.AcquireRelease(
            fx.Succeed("resource"),
            (_, _) => throw releaseFailure,
            _ => Return(useExit)
        );

        var exit = await Run(effect, CancellationToken.None);

        await AssertPreservedUseOutcome(exit, useExit, releaseFailure);
    }

    /// <summary>取り消された使用の終了を保持する解放失敗の診断記録</summary>
    [Test]
    public async Task A_release_failure_after_a_canceled_use_keeps_the_canceled_outcome_in_the_defect()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releaseFailure = new InvalidOperationException("release failed");
        var useExit = new EffectExit<string, int>.Canceled();
        var effect = fx.AcquireRelease(
            fx.Succeed("resource"),
            (_, _) => throw releaseFailure,
            _ => Return(useExit)
        );

        var exit = await Run(effect, CancellationToken.None);

        await AssertPreservedUseOutcome(exit, useExit, releaseFailure);
    }

    /// <summary>欠陥で終えた使用の終了を保持する解放失敗の診断記録</summary>
    [Test]
    public async Task A_release_failure_after_a_defected_use_keeps_the_original_defect_in_the_defect()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var useDefect = new InvalidOperationException("use defected");
        var releaseFailure = new InvalidOperationException("release failed");
        var useExit = new EffectExit<string, int>.Defected(useDefect);
        var effect = fx.AcquireRelease(
            fx.Succeed("resource"),
            (_, _) => throw releaseFailure,
            _ => Return(useExit)
        );

        var exit = await Run(effect, CancellationToken.None);

        await AssertPreservedUseOutcome(exit, useExit, releaseFailure);
    }

    /// <summary>解放の取り消し例外の欠陥としての保持</summary>
    [Test]
    public async Task A_release_that_throws_cancellation_is_a_defect_not_a_cancellation()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releaseFailure = new OperationCanceledException();
        var effect = fx.AcquireRelease(
            fx.Succeed("resource"),
            (_, _) => throw releaseFailure,
            _ => Succeed(5)
        );

        var exit = await Run(effect, CancellationToken.None);

        await Assert
            .That(
                exit
                    is EffectExit<string, int>.Defected
                    {
                        Exception: ResourceReleaseException<string, int>
                        {
                            InnerException: var inner
                        },
                    }
                    && ReferenceEquals(inner, releaseFailure)
            )
            .IsTrue();
    }

    /// <summary>解放の成功後も同一インスタンスのまま返る使用の終了</summary>
    [Test]
    public async Task A_successful_release_returns_the_same_use_exit()
    {
        EffectExit<string, int>[] useExits =
        [
            new EffectExit<string, int>.Succeeded(5),
            new EffectExit<string, int>.Failed("use failed"),
            new EffectExit<string, int>.Canceled(),
            new EffectExit<string, int>.Defected(new InvalidOperationException("use defected")),
        ];
        var fx = new EffectContext<NoRequirements, string>();
        foreach (var useExit in useExits)
        {
            var releases = 0;
            var effect = fx.AcquireRelease(
                fx.Succeed("resource"),
                (_, _) =>
                {
                    releases++;
                    return ValueTask.CompletedTask;
                },
                _ => Return(useExit)
            );

            var exit = await effect.Run(
                NoRequirements.Shared,
                EffectTestExecution.Deadline,
                CancellationToken.None
            );

            await Assert.That(ReferenceEquals(exit, useExit)).IsTrue();
            await Assert.That(releases).IsEqualTo(1);
        }
    }

    /// <summary>使用の終了と解放の例外の同一 instance の保持</summary>
    /// <param name="exit">資源利用の終了</param>
    /// <param name="useExit">使用が返した元の終了</param>
    /// <param name="releaseFailure">解放が送出した元の例外</param>
    /// <returns>元の終了と例外の保持の確認完了</returns>
    private static async Task AssertPreservedUseOutcome(
        EffectExit<string, int> exit,
        EffectExit<string, int> useExit,
        Exception releaseFailure
    )
    {
        await Assert
            .That(
                exit
                    is EffectExit<string, int>.Defected
                    {
                        Exception: ResourceReleaseException<string, int>
                        {
                            UseOutcome: ResourceUseOutcome<string, int>.Returned
                            {
                                Exit: var original
                            },
                            InnerException: var inner,
                        },
                    }
                    && ReferenceEquals(original, useExit)
                    && ReferenceEquals(inner, releaseFailure)
            )
            .IsTrue();
    }
}
