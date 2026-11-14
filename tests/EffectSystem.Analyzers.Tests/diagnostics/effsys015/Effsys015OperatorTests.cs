using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>source の演算子と変換が Roslyn の選んだ method として運ぶ Deadline の同一性の追跡</summary>
public sealed class Effsys015OperatorTests
{
    /// <summary>Deadline を作り直す変換と演算子と受け取った Deadline を返す演算子を使う hop 群</summary>
    private const string OperatorSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal readonly struct Carrier(DateTimeOffset at)
        {
            internal DateTimeOffset At => at;

            public static explicit operator Carrier(Deadline deadline) => new(deadline.At);

            public static explicit operator Deadline(Carrier carrier) => new(carrier.At);
        }

        internal readonly struct Budget(TimeProvider clock, TimeSpan limit)
        {
            internal TimeProvider Clock => clock;

            internal TimeSpan Limit => limit;

            public static Deadline operator -(Deadline deadline, Budget budget) =>
                Deadline.FromBudget(budget.Clock, budget.Limit);

            public static Deadline operator +(Budget budget, Deadline deadline) => deadline;
        }

        internal static class Gateway
        {
            internal static Task RoundTrip(Deadline deadline, CancellationToken token) =>
                Next((Deadline)(Carrier)deadline, token);

            internal static Task Subtracted(Deadline deadline, Budget budget, CancellationToken token) =>
                Next(deadline - budget, token);

            internal static Task Kept(Deadline deadline, Budget budget, CancellationToken token) =>
                Next(budget + deadline, token);

            internal static Task BuiltinConversion(Deadline deadline, CancellationToken token)
            {
                Deadline? maybe = deadline;
                return Next(maybe.Value, token);
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>演算子と変換の method が作り直した Deadline と返した受け取った Deadline と組み込みの変換の区別</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_follows_the_method_roslyn_selects_for_operators_and_conversions()
    {
        var diagnostics = await RunConsumer(OperatorSource);

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "(Deadline)(Carrier)deadline",
            "deadline - budget"
        );
    }
}
