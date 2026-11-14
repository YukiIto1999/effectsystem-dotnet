using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>Deadline の API を指す既知の method group を経た遅延の追跡</summary>
public sealed class Effsys014DelegateProvenanceTests
{
    /// <summary>Remaining の method group を local と field に保持して呼ぶ hop 群と期限と無関係な method group を呼ぶ hop</summary>
    private const string KnownDelegateSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal sealed class Gateway
        {
            private Func<TimeProvider, TimeSpan>? _remaining;

            internal Task Direct(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeProvider, TimeSpan> remaining = deadline.Remaining;
                return Task.Delay(remaining(clock), token);
            }

            internal void Capture(Deadline deadline) => _remaining = deadline.Remaining;

            internal Task Stored(TimeProvider clock, CancellationToken token) =>
                Task.Delay(_remaining!(clock), token);

            internal Task Independent(CancellationToken token)
            {
                Func<TimeSpan> limit = Limit;
                return Task.Delay(limit(), token);
            }

            private static TimeSpan Limit() => TimeSpan.FromSeconds(5);
        }
        """;

    /// <summary>Remaining の method group を helper の delegate 引数として渡す hop と期限と無関係な method group を渡す hop</summary>
    private const string HelperDelegateSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Derived(Deadline deadline, TimeProvider clock, CancellationToken token) =>
                Task.Delay(Invoke(deadline.Remaining, clock), token);

            internal static Task Independent(TimeProvider clock, CancellationToken token) =>
                Task.Delay(Invoke(Limit, clock), token);

            private static TimeSpan Invoke(Func<TimeProvider, TimeSpan> source, TimeProvider clock) => source(clock);

            private static TimeSpan Limit(TimeProvider clock) => TimeSpan.FromSeconds(5);
        }
        """;

    /// <summary>Remaining を指す既知の delegate を local と field から呼んだ値の timeout への流入の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_a_known_remaining_method_group_through_locals_and_fields()
    {
        var diagnostics = await RunConsumer(KnownDelegateSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(remaining(clock), token)",
            "Task.Delay(_remaining!(clock), token)"
        );
    }

    /// <summary>helper の delegate 引数として渡した既知の Remaining の helper の戻り値を経た timeout への流入の判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_follows_a_known_remaining_method_group_passed_to_a_helper()
    {
        var diagnostics = await RunConsumer(HelperDelegateSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "Task.Delay(Invoke(deadline.Remaining, clock), token)"
        );
    }
}
