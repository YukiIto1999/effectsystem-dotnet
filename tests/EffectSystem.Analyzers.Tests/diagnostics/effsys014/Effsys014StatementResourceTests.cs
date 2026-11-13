using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>await using 文の変数宣言と await foreach が new した資源を選ぶ public な解放の判定</summary>
public sealed class Effsys014StatementResourceTests
{
    /// <summary>入れ子の private な資源を await using の変数宣言と await foreach の new で使う Composition 入口</summary>
    private const string StatementSource =
        TriggerFixture.Prelude
        + """


            internal static class Host
            {
                private static int _selected;

                internal static async Task Observe(TimeProvider clock)
                {
                    var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(30));
                    using var cancellation = new CancellationTokenSource(deadline.Remaining(clock) / 2);
                    await using (var resource = new Resource(deadline))
                    {
                    }

                    await foreach (var item in new Resource(deadline))
                        _ = item;
                }

                private sealed class Resource : IAsyncDisposable
                {
                    private readonly Deadline _deadline;

                    public Resource(Deadline deadline)
                    {
                        _deadline = deadline;
                    }

                    public Resource GetAsyncEnumerator() => this;

                    public ValueTask<bool> MoveNextAsync() => default;

                    public int Current => 0;

                    public ValueTask DisposeAsync()
                    {
                        _selected++;
                        return default;
                    }

                    async ValueTask IAsyncDisposable.DisposeAsync()
                    {
                        Trigger.Fire();
                        await Task.CompletedTask;
                    }
                }
            }
            """;

    /// <summary>選ばれない interface の解放が Run へ届いても public な解放だけを辿り境界の例外を維持する判定</summary>
    /// <returns>診断が無いことの確認完了</returns>
    [Test]
    public async Task Effsys014_follows_the_public_pattern_for_statement_resources_and_constructed_enumerators()
    {
        var diagnostics = await RunConsumer(StatementSource);

        await AssertSites(diagnostics, "EFFSYS014");
    }
}
