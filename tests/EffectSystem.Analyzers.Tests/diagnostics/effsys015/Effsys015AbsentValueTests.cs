using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>値の欠如と既定値の代替と型引数の helper が運ぶ Deadline の同一性の追跡</summary>
public sealed class Effsys015AbsentValueTests
{
    /// <summary>nullable な Deadline の欠如を既定値へ置き換える hop 群と欠如が届かない hop 群と型引数の helper を使う hop 群</summary>
    private const string AbsentSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task Defaulted(Deadline deadline, bool flag, CancellationToken token)
            {
                Deadline? maybe = flag ? deadline : null;
                return Next(maybe.GetValueOrDefault(), token);
            }

            internal static Task Supplied(Deadline deadline, bool flag, CancellationToken token)
            {
                Deadline? maybe = flag ? deadline : null;
                return Next(maybe.GetValueOrDefault(deadline), token);
            }

            internal static Task Present(Deadline deadline, CancellationToken token) =>
                Next(((Deadline?)deadline).GetValueOrDefault(), token);

            internal static Task Guarded(Deadline deadline, bool flag, CancellationToken token)
            {
                Deadline? maybe = flag ? deadline : null;
                return maybe is null ? Task.CompletedTask : Next(maybe.Value, token);
            }

            internal static Task Coalesced(Deadline deadline, bool flag, CancellationToken token)
            {
                Deadline? maybe = flag ? deadline : null;
                return Next(maybe ?? deadline, token);
            }

            internal static Task CoalescedDefault(Deadline deadline, bool flag, CancellationToken token)
            {
                Deadline? maybe = flag ? deadline : null;
                return Next(maybe ?? default, token);
            }

            internal static Task Generic(Deadline deadline, CancellationToken token) =>
                Next(Id(deadline), token);

            internal static Task Selective(Deadline deadline, bool keep, CancellationToken token) =>
                Next(Choose(deadline, keep), token);

            internal static Task Delegated(Deadline deadline, Func<Deadline> source, bool flag, CancellationToken token) =>
                Next(flag ? deadline : source(), token);

            internal static Task Unrelated<T>(Deadline deadline, T other, CancellationToken token) =>
                Next((Deadline)(object)other, token);

            internal static async Task Pending(
                Deadline deadline, Task<Deadline> pending, bool flag, CancellationToken token) =>
                await Next(flag ? deadline : await pending, token);

            internal static async Task Echoed(Deadline deadline, CancellationToken token) =>
                await Next(await Echo(deadline), token);

            internal static async Task Relayed(Deadline deadline, Task<Deadline> pending, CancellationToken token) =>
                await Next(await Relay(pending), token);

            private static T Id<T>(T value) => value;

            private static T Choose<T>(T value, bool keep) => keep ? value : default!;

            private static async Task<Deadline> Echo(Deadline value)
            {
                await Task.Yield();
                return value;
            }

            private static async Task<Deadline> Relay(Task<Deadline> source) => await source;

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>欠如した値の既定値と呼出し元の delegate の結果を受け取った Deadline そのものとしない判定と欠如が届かない経路と型引数の恒等な helper を保つ判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_keeps_an_absent_alternative_distinct_from_the_neutral_origin()
    {
        var diagnostics = await RunConsumer(AbsentSource);

        await AssertSites(
            diagnostics,
            "EFFSYS015",
            "maybe.GetValueOrDefault()",
            "maybe ?? default",
            "Choose(deadline, keep)",
            "flag ? deadline : source()",
            "(Deadline)(object)other",
            "flag ? deadline : await pending",
            "await Relay(pending)"
        );
    }
}
