using System.Diagnostics;
using System.Runtime.CompilerServices;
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
        Effect<NoRequirements, TFailure, TValue> effect
    ) => EffectTestExecution.Run(effect, NoRequirements.Shared, CancellationToken.None);

    /// <summary>要求型を保つ Never からの失敗型包含と実行時までの遅延</summary>
    [Test]
    public async Task WidenFailure_infers_the_target_failure_without_changing_requirements_or_running_early()
    {
        var executions = 0;
        Effect<NoRequirements, string, int> widened = new EffectContext<NoRequirements, Never>()
            .Sync(() => ++executions)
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
        var impossible = Unsafe.As<Never>(RuntimeHelpers.GetUninitializedObject(typeof(Never)));
        var source = new EffectContext<NoRequirements, Never>().Fail<int>(impossible);
        var exit = await Run(source.WidenFailure(new EffectContext<RequirementsOne, string>()));

        await Assert
            .That(exit is EffectExit<string, int>.Defected { Exception: InvalidOperationException })
            .IsTrue();
    }

    /// <summary>WidenFailure 通過時の欠陥参照の保持</summary>
    [Test]
    public async Task WidenFailure_preserves_the_same_defect()
    {
        var defect = new InvalidOperationException("bug");
        var source = new EffectContext<NoRequirements, Never>().Defect<int>(defect);
        var exit = await Run(source.WidenFailure(new EffectContext<RequirementsOne, string>()));

        await Assert
            .That(
                exit is EffectExit<string, int>.Defected { Exception: var thrown }
                    && ReferenceEquals(thrown, defect)
            )
            .IsTrue();
    }

    /// <summary>WidenFailure を通過した帰属先のない取消の欠陥化</summary>
    [Test]
    public async Task WidenFailure_preserves_an_unattributed_cancellation_as_a_defect()
    {
        var cancellation = new OperationCanceledException();
        var source = new EffectContext<NoRequirements, Never>().Try<int>(
            (_, _, _) => throw cancellation,
            _ => throw new UnreachableException()
        );
        var exit = await Run(source.WidenFailure(new EffectContext<RequirementsOne, string>()));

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
                    && ReferenceEquals(original, cancellation)
            )
            .IsTrue();
    }

    /// <summary>失敗しない handler による Never への失敗型の変更</summary>
    [Test]
    public async Task Recover_with_a_never_failing_handler_changes_the_failure_type_to_never()
    {
        Effect<NoRequirements, Never, int> recovered = new EffectContext<NoRequirements, string>()
            .Fail<int>("abc")
            .Recover(failure => new EffectContext<NoRequirements, Never>().Succeed(failure.Length));

        var exit = await Run(recovered);

        await Assert.That(exit is EffectExit<Never, int>.Succeeded { Value: 3 }).IsTrue();
    }

    /// <summary>handler の失敗型への想定内の失敗の置き換え</summary>
    [Test]
    public async Task Recover_returns_the_failure_of_the_handler_in_its_failure_type()
    {
        var exit = await Run(
            new EffectContext<NoRequirements, string>()
                .Fail<int>("abc")
                .Recover(failure =>
                    new EffectContext<NoRequirements, int>().Fail<int>(failure.Length)
                )
        );

        await Assert.That(exit is EffectExit<int, int>.Failed { Failure: 3 }).IsTrue();
    }

    /// <summary>失敗型を変える Recover での成功値と欠陥参照の保持</summary>
    [Test]
    public async Task Recover_keeps_a_success_and_the_same_defect_when_the_failure_type_changes()
    {
        var handlerCalls = 0;
        Effect<NoRequirements, Never, int> Handler(string failure)
        {
            handlerCalls++;
            return new EffectContext<NoRequirements, Never>().Succeed(failure.Length);
        }

        var defect = new InvalidOperationException("bug");
        var succeeded = await Run(
            new EffectContext<NoRequirements, string>().Succeed(7).Recover(Handler)
        );
        var defected = await Run(
            new EffectContext<NoRequirements, string>().Defect<int>(defect).Recover(Handler)
        );

        await Assert.That(succeeded is EffectExit<Never, int>.Succeeded { Value: 7 }).IsTrue();
        await Assert
            .That(
                defected is EffectExit<Never, int>.Defected { Exception: var thrown }
                    && ReferenceEquals(thrown, defect)
            )
            .IsTrue();
        await Assert.That(handlerCalls).IsEqualTo(0);
    }

    private sealed class RequirementsOne : IEffectRequirements;
}
