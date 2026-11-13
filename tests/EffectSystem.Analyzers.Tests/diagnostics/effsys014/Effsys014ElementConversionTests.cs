using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>foreach が選ぶ要素の変換による Run 到達の判定</summary>
public sealed class Effsys014ElementConversionTests
{
    /// <summary>要素の変換による Run 到達が異なる foreach を持つ Composition 入口群</summary>
    private const string ConversionSource =
        TriggerFixture.Prelude
        + """


            internal readonly struct Element;

            internal readonly struct ImplicitTarget
            {
                public static implicit operator ImplicitTarget(Element element)
                {
                    Trigger.Fire();
                    return default;
                }
            }

            internal readonly struct ExplicitTarget
            {
                public static explicit operator ExplicitTarget(Element element)
                {
                    Trigger.Fire();
                    return default;
                }
            }

            internal readonly struct SafeTarget
            {
                public static implicit operator SafeTarget(Element element) => default;
            }

            internal struct ElementSequence
            {
                public ElementSequence GetEnumerator() => this;

                public bool MoveNext() => false;

                public Element Current => default;
            }

            internal struct IntSequence
            {
                public IntSequence GetEnumerator() => this;

                public bool MoveNext() => false;

                public int Current => 0;
            }

            internal static class Host
            {
                internal static void ViaImplicitConversion(ElementSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    foreach (ImplicitTarget item in sequence)
                        _ = item;
                }

                internal static void ViaExplicitConversion(ElementSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 3);
                    foreach (ExplicitTarget item in sequence)
                        _ = item;
                }

                internal static void ViaSafeConversion(ElementSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 4);
                    foreach (SafeTarget item in sequence)
                        _ = item;
                }

                internal static void ViaBuiltInConversion(IntSequence sequence, TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                    using var source = new CancellationTokenSource(deadline.Remaining(clock) / 5);
                    foreach (long value in sequence)
                        _ = value;
                }
            }
            """;

    /// <summary>選ばれた要素の変換が Run に到達する入口だけの除外</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_across_user_defined_foreach_element_conversions()
    {
        var diagnostics = await RunConsumer(ConversionSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock) / 2)",
            "new CancellationTokenSource(deadline.Remaining(clock) / 3)"
        );
    }
}
