using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Domain;

namespace EffectSystem.Tests;

/// <summary>失敗型を扱う効果操作の契約</summary>
public sealed class EffectFailureHandlingContract
{
    private static ValueTask<EffectExit<TFailure, TValue>> Run<TFailure, TValue>(
        Effect<NoRequirements, TFailure, TValue> effect) =>
        new EffectRuntime<NoRequirements>(NoRequirements.Shared).Run(effect, CancellationToken.None);

    /// <summary>要求型を保つ Never からの失敗型包含と実行時までの遅延</summary>
    [Test]
    public async Task WidenFailure_infers_the_target_failure_without_changing_requirements_or_running_early()
    {
        var executions = 0;
        Effect<NoRequirements, string, int> widened =
            new EffectContext<NoRequirements, Never>().Sync(() => ++executions)
                .WidenFailure(new EffectContext<RequirementsOne, string>());
        await Assert.That(executions).IsEqualTo(0);

        var exit = await Run(widened);

        await Assert.That(exit is EffectExit<string, int>.Succeeded { Value: 1 }).IsTrue();
        await Assert.That(executions).IsEqualTo(1);
    }

    /// <summary>Never を失敗型に持つ不正な Failed 終了の欠陥化</summary>
    [Test]
    public async Task WidenFailure_maps_an_impossible_failed_exit_to_a_defect()
    {
        var source = new EffectContext<NoRequirements, Never>().Fail<int>(null!);
        var exit = await Run(source.WidenFailure(new EffectContext<RequirementsOne, string>()));

        await Assert.That(exit is EffectExit<string, int>.Defected
        {
            Exception: InvalidOperationException
            {
                Message: "Never を失敗型に持つ Effect が Failed で終了した。",
            },
        }).IsTrue();
    }

    /// <summary>WidenFailure 通過時の欠陥参照の保持</summary>
    [Test]
    public async Task WidenFailure_preserves_the_same_defect()
    {
        var defect = new InvalidOperationException("bug");
        var source = new EffectContext<NoRequirements, Never>().Defect<int>(defect);
        var exit = await Run(source.WidenFailure(new EffectContext<RequirementsOne, string>()));

        await Assert.That(exit is EffectExit<string, int>.Defected { Exception: var thrown }
                          && ReferenceEquals(thrown, defect)).IsTrue();
    }

    /// <summary>WidenFailure 通過時の Canceled 終了の保持</summary>
    [Test]
    public async Task WidenFailure_preserves_a_canceled_exit()
    {
        var source = new EffectContext<NoRequirements, Never>().Try<int>(
            (_, _) => throw new OperationCanceledException(),
            _ => null!);
        var exit = await Run(source.WidenFailure(new EffectContext<RequirementsOne, string>()));

        await Assert.That(exit is EffectExit<string, int>.Canceled).IsTrue();
    }

    private sealed class RequirementsOne : IEffectRequirements;
}
