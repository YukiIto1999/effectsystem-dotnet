using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys008;

/// <summary>constructor の制御移譲で代入が実行されない経路の拒否</summary>
public sealed class Effsys008ConstructorControlTransferTests
{
    /// <summary>break と continue と goto が初期化を飛ばす正常終了の拒否</summary>
    /// <returns>三つの未初期化 storage の診断の確認完了</returns>
    [Test]
    public async Task Effsys008_rejects_assignments_skipped_by_control_transfers()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal sealed class Breaking
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Breaking(bool skip, bool repeat, Effect<NoRequirements, string, int> effect)
                {
                    do
                    {
                        if (skip) break;
                        _field = effect;
                    } while (repeat);
                }
            }

            internal sealed class Continuing
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Continuing(bool skip, bool repeat, Effect<NoRequirements, string, int> effect)
                {
                    do
                    {
                        if (skip) continue;
                        _field = effect;
                    } while (repeat);
                }
            }

            internal sealed class Jumping
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Jumping(bool skip, Effect<NoRequirements, string, int> effect)
                {
                    if (skip) goto End;
                    _field = effect;
                End: ;
                }
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS008", "EFFSYS008", "EFFSYS008");
    }

    /// <summary>制御移譲の前と finally と移譲先で必ず実行する初期化の許可</summary>
    /// <returns>診断の不在の確認完了</returns>
    [Test]
    public async Task Effsys008_accepts_initialization_on_executed_transfer_paths()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal sealed class Breaking
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Breaking(bool stop, bool repeat, Effect<NoRequirements, string, int> effect)
                {
                    do
                    {
                        _field = effect;
                        if (stop) break;
                    } while (repeat);
                }
            }

            internal sealed class FinallyInitializing
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal FinallyInitializing(bool stop, bool repeat, Effect<NoRequirements, string, int> effect)
                {
                    do
                    {
                        try { if (stop) break; }
                        finally { _field = effect; }
                    } while (repeat);
                }
            }

            internal sealed class Jumping
            {
                private readonly Effect<NoRequirements, string, int> _field;
                internal Jumping(bool skip, Effect<NoRequirements, string, int> effect)
                {
                    if (skip) goto Assign;
                    _ = skip;
                Assign:
                    _field = effect;
                }
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
