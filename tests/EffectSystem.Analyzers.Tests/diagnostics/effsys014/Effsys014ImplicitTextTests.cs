using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>補間文字列と文字列連結が起動する ToString を含む入口への、Run を呼ばない境界の例外の判定</summary>
public sealed class Effsys014ImplicitTextTests
{
    /// <summary>ToString が EffectRuntime.Run を呼ぶ型と、それを文字列へ変換する入口群と、基本型と framework の値型だけを変換する入口</summary>
    private const string TextSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Composition;

        internal sealed class Request(
            EffectRuntime<NoRequirements> runtime, Effect<NoRequirements, string, int> effect, Deadline incoming)
        {
            public override string ToString()
            {
                _ = runtime.Run(effect, incoming, expired => "expired", CancellationToken.None);
                return "request";
            }
        }

        internal static class Host
        {
            internal static void ViaInterpolation(Request request, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                Console.WriteLine($"{request}");
            }

            internal static void ViaConcatenation(Request request, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                Console.WriteLine("request: " + request);
            }

            internal static void ViaCompoundConcatenation(Request request, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                var text = "request: ";
                text += request;
                Console.WriteLine(text);
            }

            internal static void Safe(TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                Console.WriteLine($"{deadline.Remaining(clock)} {deadline.Budget}");
                Console.WriteLine("remaining: " + deadline.Remaining(clock));
                var text = "remaining: ";
                text += deadline.Remaining(clock);
                Console.WriteLine(text);
            }
        }
        """;

    /// <summary>利用側の型を文字列へ変換する入口だけが例外を得られず、基本型と framework の値型の入口は例外を保つ判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_across_implicit_to_string_calls()
    {
        var diagnostics = await RunConsumer(TextSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)"
        );
    }
}
