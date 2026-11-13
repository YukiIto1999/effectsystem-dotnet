using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys008;

/// <summary>正常終了前の代入だけでは防げない未初期化 Effect の使用の検出</summary>
public sealed class Effsys008ConstructorSafetyTests
{
    /// <summary>直接の読取りと this の公開と早期の local function 呼出しによる未初期化値の使用の拒否</summary>
    /// <returns>三つの未初期化 storage の診断の確認完了</returns>
    [Test]
    public async Task Effsys008_rejects_member_use_or_instance_publication_before_constructor_assignment()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal sealed class Reading
            {
                private readonly Effect<NoRequirements, string, int> _readBefore;

                internal Reading(Effect<NoRequirements, string, int> effect)
                {
                    _ = _readBefore;
                    _readBefore = effect;
                }
            }

            internal sealed class Escaping
            {
                private readonly Effect<NoRequirements, string, int> _escapeBefore;

                internal Escaping(Effect<NoRequirements, string, int> effect)
                {
                    _ = Capture(this);
                    _escapeBefore = effect;
                }

                private static Effect<NoRequirements, string, int> Capture(Escaping instance) => instance._escapeBefore;
            }

            internal sealed class CallingLocal
            {
                private readonly Effect<NoRequirements, string, int> _localBefore;

                internal CallingLocal(Effect<NoRequirements, string, int> effect)
                {
                    _ = Read();
                    _localBefore = effect;

                    Effect<NoRequirements, string, int> Read() => _localBefore;
                }
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS008", "EFFSYS008", "EFFSYS008");
    }

    /// <summary>override が書込みを捨てる virtual な自動 property の未初期化の検出</summary>
    /// <returns>基底 property の未初期化の診断の確認完了</returns>
    [Test]
    public async Task Effsys008_rejects_constructor_assignment_through_an_overridable_setter()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System;
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal class Storage
            {
                internal virtual Effect<NoRequirements, string, int> Value { get; set; }
                internal Storage(Effect<NoRequirements, string, int> effect) => Value = effect;
            }

            internal sealed class Derived(Effect<NoRequirements, string, int> effect) : Storage(effect)
            {
                internal override Effect<NoRequirements, string, int> Value
                {
                    get => throw new InvalidOperationException();
                    set { }
                }

                internal Effect<NoRequirements, string, int> ReadBase() => base.Value;
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS008");
    }

    /// <summary>virtual getter を呼ばない get-only 自動 property の構築時の書込みの許可</summary>
    /// <returns>診断の不在の確認完了</returns>
    [Test]
    public async Task Effsys008_allows_direct_constructor_assignment_to_a_virtual_get_only_property()
    {
        var diagnostics = await RunAnalyzer(
            """
            using EffectSystem.Domain;

            namespace Probe.Infrastructure;

            internal class Storage
            {
                internal virtual Effect<NoRequirements, string, int> Value { get; }
                internal Storage(Effect<NoRequirements, string, int> effect) => Value = effect;
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
