using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>参照渡しの引数の別名を通る書込みを含む ValueTask の由来の判定</summary>
public sealed class Effsys014RefParameterOriginTests
{
    /// <summary>引数を上書きした後に別の経路が引数の指す storage を書き換える method 群</summary>
    private const string ProducerSource =
        TriggerFixture.Prelude
        + """

            internal static class Producers
            {
                internal static ValueTask<bool> Pending;
                internal static ValueTask<bool> Opaque;

                internal static void ReplacePending() => Pending = Opaque;

                internal static ValueTask<bool> ByReference(ref ValueTask<bool> value)
                {
                    value = default;
                    ReplacePending();
                    return value;
                }

                internal static ValueTask<bool> ByOut(out ValueTask<bool> value)
                {
                    value = default;
                    ReplacePending();
                    return value;
                }

                internal static ValueTask<bool> BySharedReference(ref ValueTask<bool> value, ref ValueTask<bool> other)
                {
                    value = default;
                    other = Opaque;
                    return value;
                }

                internal static ValueTask<bool> ByReadonlyReference(in ValueTask<bool> value)
                {
                    ReplacePending();
                    return value;
                }

                internal static ValueTask<bool> ByValue(ValueTask<bool> value)
                {
                    value = default;
                    ReplacePending();
                    return value;
                }

                internal static ValueTask<bool> IgnoringReference(ref ValueTask<bool> value)
                {
                    value = default;
                    ReplacePending();
                    return default;
                }
            }
            """;

    /// <summary>参照渡しの引数の値を待機する入口群</summary>
    private const string ReferenceSource =
        ProducerSource
        + """

            internal static class Host
            {
                internal static async Task ViaRef(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await Producers.ByReference(ref Producers.Pending);
                }

                internal static async Task ViaOut(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    await Producers.ByOut(out Producers.Pending);
                }

                internal static async Task ViaSharedReference(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    await Producers.BySharedReference(ref Producers.Pending, ref Producers.Pending);
                }

                internal static async Task ViaReadonlyReference(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    await Producers.ByReadonlyReference(in Producers.Pending);
                }
            }
            """;

    /// <summary>値渡しの引数の上書きと参照渡しの引数を読まない戻り値を待機する入口群</summary>
    private const string ValueSource =
        ProducerSource
        + """

            internal static class Host
            {
                internal static async Task ViaValue(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await Producers.ByValue(Producers.Pending);
                }

                internal static async Task ViaIgnoredReference(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    await Producers.IgnoringReference(ref Producers.Pending);
                }
            }
            """;

    /// <summary>ref・out・同じ storage を指す二つの ref・in の引数を返す待機に対する境界の例外の判定</summary>
    /// <returns>全ての入口に境界の例外を与えない診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_for_value_tasks_read_through_references()
    {
        var diagnostics = await RunConsumer(ReferenceSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 4)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 5)"
        );
    }

    /// <summary>値渡しの引数の上書きと参照渡しの引数を読まず default を返す戻り値の待機に対する境界の例外の判定</summary>
    /// <returns>全ての入口で境界の例外を維持する診断が無いことの確認完了</returns>
    [Test]
    public async Task Effsys014_keeps_the_boundary_exception_for_value_tasks_independent_of_references()
    {
        var diagnostics = await RunConsumer(ValueSource);

        await AssertSites(diagnostics, "EFFSYS014");
    }
}
