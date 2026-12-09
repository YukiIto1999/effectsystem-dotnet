using System.Runtime.CompilerServices;
using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>資源の使用が送出した例外を保持する解放の契約</summary>
public sealed class ResourceReleaseThrownContract
{
    /// <summary>公開 runtime での資源利用の実行</summary>
    /// <param name="effect">資源の使用を記述した処理</param>
    /// <param name="cancellationToken">使用へ渡す取り消しの通知</param>
    /// <returns>runtime が分類した終了</returns>
    private static ValueTask<EffectExit<string, int>> Run(
        Effect<NoRequirements, string, int> effect,
        CancellationToken cancellationToken
    ) => EffectTestExecution.Run(effect, NoRequirements.Shared, cancellationToken);

    /// <summary>送出元の frame を固定した使用構築例外の送出</summary>
    /// <param name="exception">使用の構築から送出する例外</param>
    /// <returns>例外の送出により返却しない処理</returns>
    /// <exception cref="Exception">使用の構築から送出する指定例外</exception>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Effect<NoRequirements, string, int> ThrowUseFactoryFailure(
        Exception exception
    ) => throw exception;

    /// <summary>使用の構築例外の同一性を保つ解放後の欠陥</summary>
    [Test]
    public async Task A_use_factory_exception_is_rethrown_after_release_and_becomes_the_defect()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releases = 0;
        var useFailure = new InvalidOperationException("factory failed");
        var effect = fx.AcquireRelease<string, int>(
            fx.Succeed("resource"),
            (_, _) =>
            {
                releases++;
                return ValueTask.CompletedTask;
            },
            _ => ThrowUseFactoryFailure(useFailure)
        );

        var exit = await Run(effect, CancellationToken.None);

        await Assert
            .That(
                exit is EffectExit<string, int>.Defected { Exception: var thrown }
                    && ReferenceEquals(thrown, useFailure)
            )
            .IsTrue();
        await Assert.That(releases).IsEqualTo(1);
        await Assert
            .That(
                useFailure.StackTrace?.Contains(
                    nameof(ThrowUseFactoryFailure),
                    StringComparison.Ordinal
                ) == true
            )
            .IsTrue();
    }

    /// <summary>使用の取り消し例外の同一性を保つ解放後の runtime の帰属判定への受け渡し</summary>
    /// <param name="fromFactory">使用の構築で例外を送出する場合の指定</param>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_use_cancellation_reaches_runtime_attribution_unchanged_after_a_successful_release(
        bool fromFactory
    )
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releases = 0;
        var useFailure = new OperationCanceledException();
        var effect = fx.AcquireRelease<string, int>(
            fx.Succeed("resource"),
            (_, _) =>
            {
                releases++;
                return ValueTask.CompletedTask;
            },
            _ =>
                fromFactory
                    ? ThrowUseFactoryFailure(useFailure)
                    : fx.Sync<int>(() => throw useFailure)
        );

        var exit = await Run(effect, CancellationToken.None);

        await Assert
            .That(
                exit
                    is EffectExit<string, int>.Defected
                    {
                        Exception: UnattributedCancellationException
                        {
                            InnerException: var original
                        },
                    }
                    && ReferenceEquals(original, useFailure)
            )
            .IsTrue();
        await Assert.That(releases).IsEqualTo(1);
    }

    /// <summary>使用例外の同一性を保つ解放失敗の診断記録</summary>
    /// <param name="fromFactory">使用の構築で例外を送出する場合の指定</param>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_use_exception_and_a_release_failure_are_both_kept_in_the_defect(
        bool fromFactory
    )
    {
        var fx = new EffectContext<NoRequirements, string>();
        var useFailure = new InvalidOperationException("factory failed");
        var releaseFailure = new InvalidOperationException("release failed");
        var effect = fx.AcquireRelease<string, int>(
            fx.Succeed("resource"),
            (_, _) => throw releaseFailure,
            _ =>
                fromFactory
                    ? ThrowUseFactoryFailure(useFailure)
                    : fx.Sync<int>(() => throw useFailure)
        );

        var exit = await Run(effect, CancellationToken.None);

        await Assert
            .That(
                exit
                    is EffectExit<string, int>.Defected
                    {
                        Exception: ResourceReleaseException<string, int>
                        {
                            UseOutcome: ResourceUseOutcome<string, int>.Threw
                            {
                                Exception: var outcome
                            },
                            InnerException: var inner,
                        },
                    }
                    && ReferenceEquals(outcome, useFailure)
                    && ReferenceEquals(inner, releaseFailure)
            )
            .IsTrue();
    }

    /// <summary>使用の取り消し例外の同一性を保つ解放失敗の診断記録</summary>
    /// <param name="fromFactory">使用の構築で例外を送出する場合の指定</param>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_use_cancellation_and_a_release_failure_are_both_kept_in_the_defect(
        bool fromFactory
    )
    {
        var fx = new EffectContext<NoRequirements, string>();
        var useFailure = new OperationCanceledException();
        var releaseFailure = new InvalidOperationException("release failed");
        var effect = fx.AcquireRelease<string, int>(
            fx.Succeed("resource"),
            (_, _) => throw releaseFailure,
            _ =>
                fromFactory
                    ? ThrowUseFactoryFailure(useFailure)
                    : fx.Sync<int>(() => throw useFailure)
        );

        var exit = await Run(effect, CancellationToken.None);

        await Assert
            .That(
                exit
                    is EffectExit<string, int>.Defected
                    {
                        Exception: ResourceReleaseException<string, int>
                        {
                            UseOutcome: ResourceUseOutcome<string, int>.Threw
                            {
                                Exception: var outcome
                            },
                            InnerException: var inner,
                        },
                    }
                    && ReferenceEquals(outcome, useFailure)
                    && ReferenceEquals(inner, releaseFailure)
            )
            .IsTrue();
    }
}
