using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>source の変換演算子を経た delegate の呼出し先の解決</summary>
public sealed class Effsys014DelegateConversionTests
{
    /// <summary>Remaining を呼ぶ delegate へ変換される型と元の delegate を捨てて別の delegate を返す変換を持つ型を使う hop 群</summary>
    private const string ConversionSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal readonly struct Gate
        {
            internal Deadline Source { get; init; }

            public static implicit operator Func<TimeProvider, TimeSpan>(Gate gate) =>
                clock => gate.Source.Remaining(clock);
        }

        internal sealed class Box
        {
            private Box()
            {
            }

            public static implicit operator Box(Func<TimeProvider, TimeSpan> source) => new();

            public static explicit operator Func<TimeProvider, TimeSpan>(Box box) => _ => TimeSpan.FromSeconds(5);
        }

        internal static class Gateway
        {
            internal static Task Converted(Gate gate, TimeProvider clock, CancellationToken token)
            {
                Func<TimeProvider, TimeSpan> remaining = gate;
                return Task.Delay(remaining(clock), token);
            }

            internal static Task Swapped(Deadline deadline, TimeProvider clock, CancellationToken token)
            {
                Func<TimeProvider, TimeSpan> source = deadline.Remaining;
                var replaced = (Func<TimeProvider, TimeSpan>)(Box)source;
                return Task.Delay(replaced(clock), token);
            }
        }
        """;

    /// <summary>変換演算子が返した delegate の追跡と変換演算子が捨てた delegate の非追跡</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_resolves_a_delegate_through_the_user_defined_conversion_method()
    {
        var diagnostics = await RunConsumer(ConversionSource);

        await AssertSites(diagnostics, "EFFSYS014", "Task.Delay(remaining(clock), token)");
    }
}
