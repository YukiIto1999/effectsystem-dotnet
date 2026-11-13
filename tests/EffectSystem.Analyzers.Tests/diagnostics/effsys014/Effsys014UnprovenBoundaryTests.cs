using TUnit.Core;
using static EffectSystem.Analyzers.Tests.Diagnostics.Effsys014.DeadlineAnalyzerSupport;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>Run に到達しないことを証明できない境界への例外の不付与</summary>
public sealed class Effsys014UnprovenBoundaryTests
{
    /// <summary>interface、abstract、virtual、delegate 引数の呼出しを持つ Composition 入口群</summary>
    private const string UnresolvedDispatchSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Composition;

        internal interface IProcessor
        {
            Task Process(CancellationToken token);
        }

        internal abstract class AbstractProcessor
        {
            internal abstract Task Process(CancellationToken token);
        }

        internal class VirtualProcessor
        {
            internal virtual Task Process(CancellationToken token) => Task.CompletedTask;
        }

        internal static class Host
        {
            internal static async Task ViaInterface(IProcessor processor, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                await processor.Process(source.Token);
            }

            internal static async Task ViaAbstract(AbstractProcessor processor, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                await processor.Process(source.Token);
            }

            internal static async Task ViaVirtual(VirtualProcessor processor, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                await processor.Process(source.Token);
            }

            internal static async Task ViaDelegateParameter(Func<CancellationToken, Task> callback, TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                await callback(source.Token);
            }
        }
        """;

    /// <summary>別 assembly として compile する利用側コード</summary>
    private const string VendorLibrarySource = """
        using System.Threading;
        using System.Threading.Tasks;

        namespace Vendor;

        public static class Telemetry
        {
            public static Task Flush(CancellationToken token) => Task.CompletedTask;
        }
        """;

    /// <summary>別 assembly の利用側コードか、既知の framework 型だけを呼ぶ Composition 入口群</summary>
    private const string ExternalUserCodeSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Composition;

        internal static class Host
        {
            internal static async Task ViaExternalUserCode(TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                await Vendor.Telemetry.Flush(source.Token);
            }

            internal static async Task KnownPrimitivesOnly(TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                await Task.Delay(Timeout.InfiniteTimeSpan, source.Token);
            }
        }
        """;

    /// <summary>callback を受けない framework 呼出しだけを持つ Composition 入口</summary>
    private const string FrameworkOnlySource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Shop.Composition;

        internal static class Host
        {
            internal static async Task Logging(TimeProvider clock)
            {
                var deadline = Deadline.FromBudget(clock, TimeSpan.FromSeconds(1));
                using var source = new CancellationTokenSource(deadline.Remaining(clock));
                Console.WriteLine("polling");
                await Task.Delay(Timeout.InfiniteTimeSpan, source.Token);
            }
        }
        """;

    /// <summary>interface、abstract、virtual、delegate 引数の呼出しを持つ入口の fail-closed な扱い</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_across_unresolved_dispatch()
    {
        var diagnostics = await RunConsumer(UnresolvedDispatchSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock))",
            "new CancellationTokenSource(deadline.Remaining(clock))"
        );
    }

    /// <summary>別 assembly の利用側コードの呼出しを持つ入口の fail-closed な扱い</summary>
    /// <returns>診断位置の比較完了</returns>
    [Test]
    public async Task Effsys014_withholds_the_boundary_exception_across_external_user_code()
    {
        var diagnostics = await RunConsumerWithLibrary(VendorLibrarySource, ExternalUserCodeSource);

        await AssertSites(
            diagnostics,
            "EFFSYS014",
            "new CancellationTokenSource(deadline.Remaining(clock))"
        );
    }

    /// <summary>callback を受けない framework 呼出しだけを持つ入口が境界の例外を保つ判定</summary>
    /// <returns>診断数の比較完了</returns>
    [Test]
    public async Task Effsys014_keeps_the_boundary_exception_across_framework_calls_without_callbacks()
    {
        var diagnostics = await RunConsumer(FrameworkOnlySource);

        await AssertSites(diagnostics, "EFFSYS014");
    }
}
