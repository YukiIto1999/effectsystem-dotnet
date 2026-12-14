using TUnit.Core;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys013;

/// <summary>delegate 引数転送範囲の境界検証</summary>
public sealed class Effsys013ArgumentScopeTests
{
    /// <summary>effect-shaped delegate 引数転送に対する診断適用範囲</summary>
    [Test]
    public Task Effsys013_argument_forwarding_matches_effsys011_scope_exclusions() =>
        Effsys013ScopeAssertions.AssertMatchesEffsys011ScopeExclusions(
            "internal static void Forward(int[] items, Action<int> action) => Array.ForEach(items, action);"
        );
}
