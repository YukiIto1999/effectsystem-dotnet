using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys015;

/// <summary>nullable な引数を複写した変数へ合体代入した後に読む Deadline の同一性</summary>
public sealed class Effsys015CopiedDelegateTests
{
    /// <summary>nullable な delegate 引数を複写した変数へ合体代入した後に呼ぶ入口群と、実引数が null と既存の delegate と追跡できない delegate の入口群</summary>
    private const string DelegateCopySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Infrastructure;

        internal static class Gateway
        {
            internal static Task NullArgument(Deadline deadline, CancellationToken token) =>
                Next(Resolve(null, deadline)(), token);

            internal static Task SuppliedArgument(Deadline deadline, CancellationToken token) =>
                Next(Resolve(() => deadline, deadline)(), token);

            internal static Task ReplacedArgument(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? other = () => default;
                return Next(Resolve(other, deadline)(), token);
            }

            internal static Task UnknownArgument(Deadline deadline, Func<Deadline>? supplied, CancellationToken token) =>
                Next(Resolve(supplied, deadline)(), token);

            internal static Task UnknownCopy(Deadline deadline, Func<Deadline>? supplied, CancellationToken token)
            {
                Func<Deadline>? copy = supplied;
                copy ??= () => deadline;
                return Next(copy(), token);
            }

            internal static Task RetainedCopy(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = () => deadline;
                Func<Deadline>? copy = source;
                copy ??= () => deadline;
                return Next(copy(), token);
            }

            internal static Task AbsentCopy(Deadline deadline, CancellationToken token)
            {
                Func<Deadline>? source = null;
                Func<Deadline>? copy = source;
                copy ??= () => deadline;
                return Next(copy(), token);
            }

            private static Func<Deadline> Resolve(Func<Deadline>? source, Deadline deadline)
            {
                Func<Deadline>? copy = source;
                copy ??= () => deadline;
                return copy;
            }

            private static Task Next(Deadline deadline, CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>複写した delegate が null でないと確かめた後に残る値の欠如だけが消え、既存の delegate と追跡できない delegate は残る判定</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys015_drops_only_the_absence_of_a_copied_delegate_that_the_fill_proved_present()
    {
        var diagnostics = await RunConsumer(DelegateCopySource);

        await AssertMemberSites(
            diagnostics,
            "EFFSYS015",
            ("ReplacedArgument", "Resolve(other, deadline)()"),
            ("UnknownArgument", "Resolve(supplied, deadline)()"),
            ("UnknownCopy", "copy()")
        );
    }
}
