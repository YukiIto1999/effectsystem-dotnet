using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>四終了状態を保つ基本効果操作の契約</summary>
public sealed class EffectContract
{
    private static ValueTask<EffectExit<TFailure, TValue>> Run<TFailure, TValue>(
        Effect<NoRequirements, TFailure, TValue> effect) =>
        new EffectRuntime<NoRequirements>(NoRequirements.Shared).Run(effect, CancellationToken.None);

    private static Effect<NoRequirements, string, int> Succeed(int value) =>
        new EffectContext<NoRequirements, string>().Succeed(value);

    private static Effect<NoRequirements, string, int> Fail(string failure) =>
        new EffectContext<NoRequirements, string>().Fail<int>(failure);

    /// <summary>成功値を格納した Succeeded 終了</summary>
    [Test]
    public async Task Succeed_produces_a_succeeded_exit_carrying_the_value()
    {
        var exit = await Run(Succeed(7));
        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 7 }).IsTrue();
    }

    /// <summary>想定内の失敗を格納した Failed 終了</summary>
    [Test]
    public async Task Fail_produces_a_failed_exit_carrying_the_failure()
    {
        var exit = await Run(Fail("nope"));
        await Assert.That(exit is EffectExit<string, int>.Failed { Failure: "nope" }).IsTrue();
    }

    /// <summary>成功経路に限定した値変換</summary>
    [Test]
    public async Task Map_transforms_the_value_of_a_succeeded_effect()
    {
        var exit = await Run(Succeed(20).Map(value => value + 1));
        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 21 }).IsTrue();
    }

    /// <summary>Map 通過時の想定内の失敗の保持</summary>
    [Test]
    public async Task Map_leaves_a_failed_effect_unchanged()
    {
        var exit = await Run(Fail("boom").Map(value => value + 1));
        await Assert.That(exit is EffectExit<string, int>.Failed { Failure: "boom" }).IsTrue();
    }

    /// <summary>成功値を入力とする後続効果の実行</summary>
    [Test]
    public async Task Bind_chains_the_next_effect_on_success()
    {
        var exit = await Run(Succeed(3).Bind(value => Succeed(value * 10)));
        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 30 }).IsTrue();
    }

    /// <summary>想定内の失敗時の後続効果の未実行</summary>
    [Test]
    public async Task Bind_short_circuits_the_next_effect_on_failure()
    {
        var reached = false;
        var exit = await Run(Fail("stop").Bind(value =>
        {
            reached = true;
            return Succeed(value);
        }));
        await Assert.That(exit is EffectExit<string, int>.Failed { Failure: "stop" }).IsTrue();
        await Assert.That(reached).IsFalse();
    }

    /// <summary>想定内の失敗経路に限定した失敗値変換</summary>
    [Test]
    public async Task MapFailure_transforms_the_failure_and_keeps_the_value_path()
    {
        var exit = await Run(Fail("e").MapFailure(failure => failure.Length));
        await Assert.That(exit is EffectExit<int, int>.Failed { Failure: 1 }).IsTrue();
    }

    /// <summary>想定内の失敗から handler 成功値への回復</summary>
    [Test]
    public async Task Recover_replaces_a_failed_effect_with_the_handler_result()
    {
        var exit = await Run(Fail("x").Recover(_ => Succeed(99)));
        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 99 }).IsTrue();
    }

    /// <summary>Recover 通過時の欠陥参照の保持</summary>
    [Test]
    public async Task Recover_leaves_a_defect_untouched()
    {
        var defect = new InvalidOperationException("bug");
        var exit = await Run(new EffectContext<NoRequirements, string>().Defect<int>(defect).Recover(_ => Succeed(1)));
        await Assert.That(exit is EffectExit<string, int>.Defected { Exception: var thrown } && ReferenceEquals(thrown, defect)).IsTrue();
    }

    /// <summary>例外 message から想定内の失敗への写像</summary>
    [Test]
    public async Task Try_folds_a_thrown_exception_into_a_failure()
    {
        var effect = new EffectContext<NoRequirements, string>().Try<int>(
            (_, _) => throw new InvalidOperationException("kaput"),
            exception => exception.Message);
        var exit = await Run(effect);
        await Assert.That(exit is EffectExit<string, int>.Failed { Failure: "kaput" }).IsTrue();
    }

    /// <summary>OperationCanceledException の Canceled 終了への写像</summary>
    [Test]
    public async Task Try_maps_a_cancellation_to_the_canceled_terminal_not_a_failure()
    {
        var effect = new EffectContext<NoRequirements, string>().Try<int>(
            (_, _) => throw new OperationCanceledException(),
            exception => exception.Message);
        var exit = await Run(effect);
        await Assert.That(exit is EffectExit<string, int>.Canceled).IsTrue();
    }

    /// <summary>未処理例外の Defected 終了への写像</summary>
    [Test]
    public async Task Runtime_maps_an_unexpected_exception_to_a_defect()
    {
        var boom = new InvalidOperationException("unexpected");
        var effect = new EffectContext<NoRequirements, string>().Try<int>(
            (_, _) => throw boom,
            _ => throw boom);
        var exit = await Run(effect);
        await Assert.That(exit is EffectExit<string, int>.Defected { Exception: var thrown } && ReferenceEquals(thrown, boom)).IsTrue();
    }

    /// <summary>伝播した取消例外の Canceled 終了への写像</summary>
    [Test]
    public async Task Runtime_maps_a_propagated_cancellation_to_the_canceled_terminal()
    {
        var effect = new EffectContext<NoRequirements, string>().Sync<int>(
            () => throw new OperationCanceledException());
        var exit = await Run(effect);
        await Assert.That(exit is EffectExit<string, int>.Canceled).IsTrue();
    }

    /// <summary>use 成功時の release 一回実行</summary>
    [Test]
    public async Task AcquireRelease_releases_once_when_use_succeeds()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releases = 0;
        var effect = fx.AcquireRelease(
            fx.Succeed("resource"),
            _ => { releases++; return ValueTask.CompletedTask; },
            _ => Succeed(5));
        var exit = await Run(effect);
        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 5 }).IsTrue();
        await Assert.That(releases).IsEqualTo(1);
    }

    /// <summary>use 失敗時の release 一回実行</summary>
    [Test]
    public async Task AcquireRelease_releases_once_when_use_fails()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releases = 0;
        var effect = fx.AcquireRelease(
            fx.Succeed("resource"),
            _ => { releases++; return ValueTask.CompletedTask; },
            _ => Fail("use-failed"));
        var exit = await Run(effect);
        await Assert.That(exit is EffectExit<string, int>.Failed { Failure: "use-failed" }).IsTrue();
        await Assert.That(releases).IsEqualTo(1);
    }

    /// <summary>use 取消時の release 一回実行</summary>
    [Test]
    public async Task AcquireRelease_releases_once_when_use_is_canceled()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releases = 0;
        var effect = fx.AcquireRelease(
            fx.Succeed("resource"),
            _ => { releases++; return ValueTask.CompletedTask; },
            _ => fx.Try<int>(
                (_, _) => throw new OperationCanceledException(),
                exception => exception.Message));
        var exit = await Run(effect);
        await Assert.That(exit is EffectExit<string, int>.Canceled).IsTrue();
        await Assert.That(releases).IsEqualTo(1);
    }

    /// <summary>acquire 失敗時の release 未実行</summary>
    [Test]
    public async Task AcquireRelease_does_not_release_when_acquire_fails()
    {
        var fx = new EffectContext<NoRequirements, string>();
        var releases = 0;
        var effect = fx.AcquireRelease(
            fx.Fail<string>("acquire-failed"),
            _ => { releases++; return ValueTask.CompletedTask; },
            _ => Succeed(1));
        var exit = await Run(effect);
        await Assert.That(exit is EffectExit<string, int>.Failed { Failure: "acquire-failed" }).IsTrue();
        await Assert.That(releases).IsEqualTo(0);
    }

    /// <summary>要求充足後の NoRequirements 効果としての実行</summary>
    [Test]
    public async Task Provide_folds_requirements_so_the_effect_runs_without_them()
    {
        var provided = Succeed(42).Provide(NoRequirements.Shared);
        var exit = await Run(provided);
        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 42 }).IsTrue();
    }

    /// <summary>runtime 解釈まで維持される効果記述の遅延性</summary>
    [Test]
    public async Task Creating_and_composing_an_effect_runs_nothing_until_the_runtime_interprets_it()
    {
        var executions = 0;
        var effect = new EffectContext<NoRequirements, string>().Sync(() => ++executions).Map(value => value + 1);
        await Assert.That(executions).IsEqualTo(0);

        var exit = await Run(effect);
        await Assert.That(executions).IsEqualTo(1);
        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 2 }).IsTrue();
    }
}
