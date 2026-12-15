using TUnit.Core;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys013;

/// <summary>delegate 呼出し範囲の境界検証</summary>
public sealed class Effsys013InvocationScopeTests
{
    /// <summary>effect-shaped delegate 呼出しに対する診断適用範囲</summary>
    [Test]
    public Task Effsys013_matches_effsys011_scope_exclusions() =>
        Effsys013ScopeAssertions.AssertMatchesEffsys011ScopeExclusions(
            "internal static void Invoke(Action action) => action();"
        );
}
