using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>別 assembly の演算子と変換が Deadline を作り直せる呼出しとしての扱い</summary>
public sealed class Effsys015ExternalOperatorTests
{
    /// <summary>Deadline を作り直す変換と演算子を持つ別 assembly の型</summary>
    private const string LibrarySource = """
        using System;
        using EffectSystem.Domain;

        namespace Vendor.Library;

        public readonly struct Stamp(DateTimeOffset at)
        {
            public DateTimeOffset At => at;

            public static explicit operator Stamp(Deadline deadline) => new(deadline.At);

            public static explicit operator Deadline(Stamp stamp) => new(stamp.At);
        }

        public readonly struct Reserve(TimeProvider clock, TimeSpan limit)
        {
            public TimeProvider Clock => clock;

            public TimeSpan Limit => limit;

            public static Deadline operator -(Deadline deadline, Reserve reserve) =>
                Deadline.FromBudget(reserve.Clock, reserve.Limit);
        }
        """;

    /// <summary>別 assembly の変換と演算子を使う利用側の hop 群</summary>
    private const string ConsumerSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;
        using Vendor.Library;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task RoundTrip(Deadline deadline, CancellationToken token) =>
                Next((Deadline)(Stamp)deadline, token);

            internal static Task Subtracted(Deadline deadline, Reserve reserve, CancellationToken token) =>
                Next(deadline - reserve, token);

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>本体を追えない別 assembly の変換と演算子の結果を、受け取った Deadline そのものとしない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_treats_an_external_operator_or_conversion_as_an_unknown_deadline()
    {
        var diagnostics = await RunConsumerWithEffectLibrary(LibrarySource, ConsumerSource);

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "(Deadline)(Stamp)deadline",
            "deadline - reserve"
        );
    }
}
