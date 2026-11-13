namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>awaiter・列挙子・資源の fixture が EffectRuntime.Run を起動するために共有する前置 source</summary>
internal static class TriggerFixture
{
    /// <summary>usings・Composition の名前空間・EffectRuntime.Run を呼ぶ静的な起動点</summary>
    internal const string Prelude = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Composition;

        internal static class Trigger
        {
            internal static EffectRuntime<NoRequirements> Runtime = null!;
            internal static Effect<NoRequirements, string, int> Work;
            internal static Deadline Incoming;

            internal static void Fire() =>
                _ = Runtime.Run(Work, Incoming, expired => "expired", CancellationToken.None);
        }
        """;
}
