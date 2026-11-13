using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>呼出しの構文を持たずに利用側のコードを起動する using・foreach・await が Run へ届く入口への Run を呼ばない境界の例外の不付与</summary>
public sealed class Effsys014ImplicitInvocationTests
{
    /// <summary>解放・列挙・await の暗黙の呼出し先が EffectRuntime.Run を呼ぶ型とそれらを使う Composition 入口群</summary>
    private const string ImplicitSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Composition;

        internal sealed class Resource(
            EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect, Deadline incoming)
            : IDisposable
        {
            public void Dispose() => _ = runtime.Run(effect, incoming, expired => "expired", CancellationToken.None);
        }

        internal sealed class Sequence(
            EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect, Deadline incoming)
        {
            public Enumerator GetEnumerator() => new(runtime, effect, incoming);

            public sealed class Enumerator(
                EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect, Deadline incoming)
            {
                public int Current => 0;

                public bool MoveNext()
                {
                    _ = runtime.Run(effect, incoming, expired => "expired", CancellationToken.None);
                    return false;
                }
            }
        }

        internal sealed class Signal(
            EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect, Deadline incoming)
        {
            public Awaiter GetAwaiter()
            {
                _ = runtime.Run(effect, incoming, expired => "expired", CancellationToken.None);
                return new Awaiter();
            }

            public sealed class Awaiter : INotifyCompletion
            {
                public bool IsCompleted => true;

                public void OnCompleted(Action continuation) => continuation();

                public void GetResult()
                {
                }
            }
        }

        internal static class Host
        {
            internal static void ViaUsing(Resource resource, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                using (resource)
                {
                }
            }

            internal static void ViaForeach(Sequence sequence, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                foreach (var item in sequence)
                    _ = item;
            }

            internal static async Task ViaAwait(Signal signal, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                await signal;
            }
        }
        """;

    /// <summary>暗黙の Dispose・GetEnumerator と MoveNext・GetAwaiter を呼出しとして扱い Run へ届く入口に例外を与えない判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_across_implicit_user_code_invocations()
    {
        var diagnostics = await RunConsumer(ImplicitSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock))"
        );
    }
}
