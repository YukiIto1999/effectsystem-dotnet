using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>時間上限 combinator の終了状態写像契約</summary>
public sealed class EffectTimeoutContract
{
    private static ValueTask<EffectExit<TFailure, TValue>> Run<TFailure, TValue>(
        Effect<NoRequirements, TFailure, TValue> effect, CancellationToken cancellationToken) =>
        new EffectRuntime<NoRequirements>(NoRequirements.Shared).Run(effect, cancellationToken);

    private static Effect<NoRequirements, string, int> SlowValue() =>
        new EffectContext<NoRequirements, string>().Try(
            async (_, ct) =>
            {
                await Task.Delay(TimeSpan.FromSeconds(30), ct).ConfigureAwait(false);
                return 1;
            },
            exception => exception.Message);

    /// <summary>上限超過時の指定失敗値への写像</summary>
    [Test]
    public async Task Timeout_maps_an_overrun_to_the_failure_built_by_on_timeout()
    {
        var effect = SlowValue().Timeout(TimeSpan.FromMilliseconds(20), () => "timed_out");

        var exit = await Run(effect, CancellationToken.None);

        await Assert.That(exit is EffectExit<string, int>.Failed { Failure: "timed_out" }).IsTrue();
    }

    /// <summary>時間内に完了した成功終了の保持</summary>
    [Test]
    public async Task Timeout_lets_an_effect_within_the_limit_succeed()
    {
        var effect = new EffectContext<NoRequirements, string>().Try(
                (_, _) => new ValueTask<int>(7),
                exception => exception.Message)
            .Timeout(TimeSpan.FromSeconds(30), () => "timed_out");

        var exit = await Run(effect, CancellationToken.None);

        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 7 }).IsTrue();
    }

    /// <summary>実行 token が未キャンセルの場合の自発的な取消の保持</summary>
    [Test]
    public async Task Timeout_keeps_a_spontaneous_cancellation_that_no_token_requested()
    {
        var effect = new EffectContext<NoRequirements, string>().Try<int>(
                (_, _) => throw new OperationCanceledException(),
                exception => exception.Message)
            .Timeout(TimeSpan.FromSeconds(30), () => "timed_out");

        var exit = await Run(effect, CancellationToken.None);

        await Assert.That(exit is EffectExit<string, int>.Canceled).IsTrue();
    }

    /// <summary>外側 token の取消による Canceled 終了</summary>
    [Test]
    public async Task Timeout_propagates_an_outer_cancellation_as_canceled_not_a_timeout_failure()
    {
        using var cancellation = new CancellationTokenSource();
        var effect = SlowValue().Timeout(TimeSpan.FromSeconds(30), () => "timed_out");

        await cancellation.CancelAsync();
        var exit = await Run(effect, cancellation.Token);

        await Assert.That(exit is EffectExit<string, int>.Canceled).IsTrue();
    }
}
