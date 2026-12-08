using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics;

/// <summary>並行の走査 <c>TraverseConcurrent</c> を使う利用側の code の診断</summary>
public sealed class ConcurrentTraversalUsageTests
{
    /// <summary>要求型を保って各層から <c>TraverseConcurrent</c> で合成する code に、どの規則も診断を出さないこと</summary>
    [Test]
    public async Task Composing_with_TraverseConcurrent_in_every_layer_reports_no_diagnostic()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System.Collections.Generic;
            using EffectSystem.Domain;

            namespace Probe.Domain
            {
                internal interface IRequireReader : IEffectRequirements;

                internal static class Pages
                {
                    internal static Effect<TRequirements, string, IReadOnlyList<int>> Doubled<TRequirements>(
                        IReadOnlyList<int> pages,
                        int limit)
                        where TRequirements : IRequireReader
                    {
                        var fx = new EffectContext<TRequirements, string>();
                        return fx.TraverseConcurrent(pages, limit, page => fx.Succeed(page * 2));
                    }
                }
            }

            namespace Probe.Application
            {
                using Probe.Domain;

                internal static class Reading
                {
                    internal static Effect<TRequirements, string, IReadOnlyList<int>> ReadAll<TRequirements>(
                        IReadOnlyList<int> pages)
                        where TRequirements : IRequireReader
                    {
                        var fx = new EffectContext<TRequirements, string>();
                        return fx.TraverseConcurrent(
                                pages,
                                4,
                                page => Probe.Infrastructure.Reader.Read<TRequirements>(page)
                                    .Bind(text => fx.Succeed(text.Length)))
                            .Bind(lengths => Pages.Doubled<TRequirements>(lengths, 2));
                    }
                }
            }

            namespace Probe.Infrastructure
            {
                using Probe.Domain;

                internal static class Reader
                {
                    internal static Effect<TRequirements, string, string> Read<TRequirements>(int page)
                        where TRequirements : IRequireReader =>
                        new EffectContext<TRequirements, string>().Try(
                            (_, _, _) => new System.Threading.Tasks.ValueTask<string>(page.ToString()),
                            exception => exception.Message);
                }
            }
            """
        );

        await Assert.That(diagnostics.Select(diagnostic => diagnostic.Id)).IsEmpty();
    }

    /// <summary><c>TraverseConcurrent</c> の要素の関数の中の <c>Effect</c> の型消去は、<c>Traverse</c> と同じ診断になること</summary>
    /// <remarks>analyzer が要素の関数を見落とさず、<c>Traverse</c> より多くも報告しないことの対照</remarks>
    [Test]
    public async Task A_type_erasure_inside_the_body_is_reported_as_it_is_for_Traverse()
    {
        var sequential = await RunAnalyzer(ErasingBody("Traverse(items,"));
        var concurrent = await RunAnalyzer(ErasingBody("TraverseConcurrent(items, 2,"));

        await AssertCounts(sequential, ("EFFSYS009", 2));
        await AssertCounts(concurrent, ("EFFSYS009", 2));
        await Assert
            .That(concurrent.Select(diagnostic => diagnostic.Id))
            .IsEquivalentTo(sequential.Select(diagnostic => diagnostic.Id));
    }

    /// <summary>要素の関数が <c>Effect</c> を object 経由で別の要求型へ付け替える利用側の code</summary>
    /// <param name="traversal">走査の呼び出しの、要素の関数の前までの記述</param>
    /// <returns>利用側の source</returns>
    private static string ErasingBody(string traversal) =>
        """
            using System.Collections.Generic;
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IRequireClock : IEffectRequirements;

            internal interface IRequireIdMint : IEffectRequirements;

            internal sealed class BothEnvironment : IRequireClock, IRequireIdMint;

            internal static class IdMint
            {
                internal static Effect<TRequirements, string, int> Next<TRequirements>()
                    where TRequirements : IRequireIdMint => new Effect<TRequirements, string, int>(true);
            }

            internal static class Composition
            {
                internal static Effect<TRequirements, string, IReadOnlyList<int>> All<TRequirements>(
                    IReadOnlyList<int> items)
                    where TRequirements : IRequireClock =>
                    new EffectContext<TRequirements, string>().
            """
        + traversal
        + """

                        _ => (Effect<TRequirements, string, int>)(object)IdMint.Next<BothEnvironment>());
            }
            """;
}
