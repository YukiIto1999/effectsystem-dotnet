using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys013;

/// <summary>EFFSYS013 の適用範囲が EFFSYS011 の除外と一致することの検証</summary>
internal static class Effsys013ScopeAssertions
{
    /// <summary>定義 assembly、試験 assembly、adapter と composition の namespace では非発火、定義の namespace を詐称した利用側では発火</summary>
    /// <param name="member">各 source の static class に置く member の宣言</param>
    /// <returns>検証の完了</returns>
    internal static async Task AssertMatchesEffsys011ScopeExclusions(string member)
    {
        var definitionSource = $$"""
            using System;

            namespace EffectSystem.Domain;

            internal static class Invocations
            {
                {{member}}
            }
            """;
        var testSource = $$"""
            using System;

            namespace Probe.Application;

            internal static class Invocations
            {
                {{member}}
            }
            """;
        var adapterSource = $$"""
            using System;

            namespace Probe.Infrastructure.Domain
            {
                internal static class Adapter
                {
                    {{member}}
                }
            }

            namespace Probe.Composition.Application
            {
                internal static class Wiring
                {
                    {{member}}
                }
            }
            """;

        await AssertCount("EffectSystem", definitionSource, 0);
        await AssertCount("Probe.Tests", testSource, 0);
        await AssertCount("Probe.Consumer", adapterSource, 0);
        await AssertCount("Probe.Consumer", definitionSource, 1);
    }

    /// <summary>1 つの assembly での EFFSYS013 の件数の検証</summary>
    /// <param name="assemblyName">解析する assembly の名前</param>
    /// <param name="source">解析する source</param>
    /// <param name="expected">期待する EFFSYS013 の件数</param>
    /// <returns>検証の完了</returns>
    private static async Task AssertCount(string assemblyName, string source, int expected)
    {
        var diagnostics = await RunAnalyzerWithEffectSystemReference(assemblyName, source);
        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS013"))
            .IsEqualTo(expected);
    }
}
