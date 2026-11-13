using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys011;

/// <summary>raw thunk factory 参照の診断</summary>
public sealed class Effsys011MethodGroupTests
{
    /// <summary>純粋核の raw thunk factory method group に対する EFFSYS011 発火</summary>
    [Test]
    public async Task Effsys011_prohibits_raw_thunk_factory_method_groups_in_pure_layers()
    {
        var diagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal static class Authoring
            {
                private static int SideEffects;

                internal static Effect<NoRequirements, string, int> Sync()
                {
                    var fx = new EffectContext<NoRequirements, string>();
                    Func<Func<int>, Effect<NoRequirements, string, int>> sync =
                        fx.Sync;
                    return sync(() =>
                    {
                        SideEffects++;
                        return 42;
                    });
                }

                internal static void CaptureOtherFactories()
                {
                    var fx = new EffectContext<NoRequirements, string>();
                    Func<
                        Func<NoRequirements, Deadline, CancellationToken, ValueTask<int>>,
                        Func<Exception, string>,
                        Effect<NoRequirements, string, int>> attempt =
                            fx.Try;
                    Func<
                        Effect<NoRequirements, string, int>,
                        Func<int, Deadline, ValueTask>,
                        Func<int, Effect<NoRequirements, string, int>>,
                        Effect<NoRequirements, string, int>> acquireRelease =
                            fx.AcquireRelease;
                    _ = attempt;
                    _ = acquireRelease;
                }
            }
            """
        );

        var references = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS011")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .Order()
            .ToArray();
        await Assert.That(references).IsEquivalentTo(["fx.AcquireRelease", "fx.Sync", "fx.Try"]);
        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS010"))
            .IsEqualTo(0);
    }

    /// <summary>raw thunk を生成しない method group に対する EFFSYS011 非発火</summary>
    [Test]
    public async Task Effsys011_allows_non_raw_thunk_factory_method_groups_in_pure_layers()
    {
        var diagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            """
            using System;
            using EffectSystem.Domain;

            namespace Probe.Domain;

            internal static class Authoring
            {
                internal static void Capture()
                {
                    var fx = new EffectContext<NoRequirements, string>();
                    Func<int, Effect<NoRequirements, string, int>> succeed =
                        fx.Succeed;
                    Func<string, Effect<NoRequirements, string, int>> fail =
                        fx.Fail<int>;
                    Func<
                        Func<NoRequirements, Effect<NoRequirements, string, int>>,
                        Effect<NoRequirements, string, int>> access =
                            fx.Access;
                    _ = succeed;
                    _ = fail;
                    _ = access;
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS010"))
            .IsEqualTo(0);
        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS011"))
            .IsEqualTo(0);
    }
}
