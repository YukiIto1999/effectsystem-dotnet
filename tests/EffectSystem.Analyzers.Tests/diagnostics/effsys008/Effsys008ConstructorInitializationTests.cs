using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys008;

/// <summary>constructor で初期化される Effect storage の誤検出の防止</summary>
public sealed class Effsys008ConstructorInitializationTests
{
    /// <summary>constructor の正常終了前に代入される field と自動 property の許可</summary>
    /// <returns>診断の不在の確認完了</returns>
    [Test]
    public async Task Effsys008_allows_effect_fields_and_auto_properties_initialized_by_the_constructor()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal sealed class EffectState
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Effect<NoRequirements, string, int> Property { get; }

                internal EffectState(Effect<NoRequirements, string, int> effect)
                {
                    _field = effect;
                    Property = effect;
                }

                internal Effect<NoRequirements, string, int> Read() => _field;
            }
            """
        );

        await AssertIds(diagnostics);
    }

    /// <summary>構築済みの別 instance から値を受け取る copy constructor の許可</summary>
    /// <returns>診断の不在の確認完了</returns>
    [Test]
    public async Task Effsys008_allows_copying_an_initialized_effect_from_another_instance()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal sealed class EffectState
            {
                private readonly Effect<NoRequirements, string, int> _field;

                internal EffectState(Effect<NoRequirements, string, int> effect) => _field = effect;

                internal EffectState(EffectState other) => _field = other._field;

                internal Effect<NoRequirements, string, int> Read() => _field;
            }
            """
        );

        await AssertIds(diagnostics);
    }

    /// <summary>代入前の純粋な local function と代入後の instance の読取りの許可</summary>
    /// <returns>診断の不在の確認完了</returns>
    [Test]
    public async Task Effsys008_allows_local_functions_that_only_read_the_member_after_assignment()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal sealed class EffectState
            {
                private readonly Effect<NoRequirements, string, int> _field;

                internal EffectState(Effect<NoRequirements, string, int> effect)
                {
                    _field = Identity();
                    _ = Read();

                    Effect<NoRequirements, string, int> Identity() => effect;
                    Effect<NoRequirements, string, int> Read() => _field;
                }
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
