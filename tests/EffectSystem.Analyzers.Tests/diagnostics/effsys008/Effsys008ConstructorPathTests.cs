using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys008;

/// <summary>constructor の分岐と委譲と generic storage の初期化の境界</summary>
public sealed class Effsys008ConstructorPathTests
{
    /// <summary>全正常経路の代入と初期化済み constructor への委譲の許可</summary>
    /// <returns>診断の不在の確認完了</returns>
    [Test]
    public async Task Effsys008_allows_assignment_on_every_normal_constructor_exit()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System;
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal sealed class Branched
            {
                private readonly Effect<NoRequirements, string, int> _field;

                internal Branched(bool chooseFirst, Effect<NoRequirements, string, int> first, Effect<NoRequirements, string, int> second)
                {
                    if (chooseFirst)
                        _field = first;
                    else
                        _field = second;
                }
            }

            internal sealed class Delegated
            {
                private readonly Effect<NoRequirements, string, int> _field;

                internal Delegated(Effect<NoRequirements, string, int> effect) => _field = effect;
                internal Delegated(bool accept, Effect<NoRequirements, string, int> effect) : this(effect)
                {
                    if (!accept)
                        throw new ArgumentException(nameof(accept));
                }
            }

            internal sealed class Throwing
            {
                private readonly Effect<NoRequirements, string, int> _field;

                internal Throwing(bool accept, Effect<NoRequirements, string, int> effect)
                {
                    if (!accept)
                        throw new ArgumentException(nameof(accept));
                    _field = effect;
                }
            }
            """
        );

        await AssertIds(diagnostics);
    }

    /// <summary>生成された record の copy constructor と初期化済み generic storage の許可</summary>
    /// <returns>診断の不在の確認完了</returns>
    [Test]
    public async Task Effsys008_allows_initialized_records_and_generic_member_reads()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal sealed record Recorded
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Recorded(Effect<NoRequirements, string, int> effect) => _field = effect;
            }

            internal sealed class Box<T>
            {
                internal readonly T Value;
                internal T Property => Value;
                internal Box(T value) => Value = value;
                internal T Read() => Value;
            }

            internal static class Consumer
            {
                internal static Effect<NoRequirements, string, int> Field(Box<Effect<NoRequirements, string, int>> box) => box.Value;
                internal static Effect<NoRequirements, string, int> Property(Box<Effect<NoRequirements, string, int>> box) => box.Property;
                internal static Effect<NoRequirements, string, int> Method(Box<Effect<NoRequirements, string, int>> box) => box.Read();
            }
            """
        );

        await AssertIds(diagnostics);
    }

    /// <summary>代入されない分岐と早期 return と別 instance への代入と未初期化 constructor の拒否</summary>
    /// <returns>四つの未初期化 storage の診断の確認完了</returns>
    [Test]
    public async Task Effsys008_rejects_incomplete_paths_and_writes_to_another_instance()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal sealed class MissingBranch
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal MissingBranch(bool assign, Effect<NoRequirements, string, int> effect)
                {
                    if (assign)
                        _field = effect;
                }
            }

            internal sealed class Returning
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Returning(bool assign, Effect<NoRequirements, string, int> effect)
                {
                    if (!assign)
                        return;
                    _field = effect;
                }
            }

            internal sealed class ForeignWrite
            {
                private Effect<NoRequirements, string, int> _field;
                internal ForeignWrite(ForeignWrite other, Effect<NoRequirements, string, int> effect) => other._field = effect;
            }

            internal sealed class OneMissing
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal OneMissing(Effect<NoRequirements, string, int> effect) => _field = effect;
                internal OneMissing() { }
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS008", "EFFSYS008", "EFFSYS008", "EFFSYS008");
    }
}
