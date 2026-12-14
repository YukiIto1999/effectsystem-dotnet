using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>静的 event 操作の原始効果診断</summary>
public sealed class Effsys001StaticEventTests
{
    /// <summary>静的 event 購読位置への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_static_event_subscription_as_mutable_global()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class GlobalEventSubscription
            {
                internal static void Register(System.ConsoleCancelEventHandler handler) =>
                    System.Console.CancelKeyPress += handler;

                internal static void Unregister(System.ConsoleCancelEventHandler handler) =>
                    System.Console.CancelKeyPress -= handler;

                internal static void ObserveTaskFaults(
                    System.EventHandler<System.Threading.Tasks.UnobservedTaskExceptionEventArgs> handler) =>
                    System.Threading.Tasks.TaskScheduler.UnobservedTaskException += handler;
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS001", "EFFSYS001", "EFFSYS001");
    }

    /// <summary>instance event 購読に対する EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_does_not_detect_instance_event_subscription()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal sealed class LocalPublisher
            {
                internal event System.EventHandler Changed;
            }

            internal static class InstanceEventSubscription
            {
                internal static void Subscribe(LocalPublisher publisher, System.EventHandler handler)
                {
                    publisher.Changed += handler;
                    publisher.Changed -= handler;
                }
            }
            """
        );

        await AssertIds(diagnostics);
    }

    /// <summary>Effect 定義 namespace で static event を購読する probe</summary>
    private const string EffectDefinitionSubscriptionSource = """
        using System;

        namespace EffectSystem.Domain;

        internal static class Subscriptions
        {
            internal static void Subscribe(ConsoleCancelEventHandler handler) =>
                Console.CancelKeyPress += handler;
        }
        """;

    /// <summary>Infrastructure と Composition の namespace で static event を購読する probe</summary>
    private const string AdapterSubscriptionSource = """
        using System;

        namespace Probe.Infrastructure.Domain
        {
            internal static class Adapter
            {
                internal static void Subscribe(ConsoleCancelEventHandler handler) =>
                    Console.CancelKeyPress += handler;
            }
        }

        namespace Probe.Composition.Application
        {
            internal static class Wiring
            {
                internal static void Subscribe(ConsoleCancelEventHandler handler) =>
                    Console.CancelKeyPress += handler;
            }
        }
        """;

    /// <summary>利用側の純粋核で static event を購読する probe</summary>
    private const string PureConsumerSubscriptionSource = """
        using System;

        namespace Probe.Application;

        internal static class Subscriptions
        {
            internal static void Subscribe(ConsoleCancelEventHandler handler) =>
                Console.CancelKeyPress += handler;
        }
        """;

    /// <summary>静的 event 購読に適用される原始効果 layer 境界</summary>
    [Test]
    public async Task Effsys001_static_event_subscription_uses_primitive_effect_scope()
    {
        // static event 購読は primitive-effect(可変グローバル変異)ゆえ IsMutableStaticProperty と同一 scope
        // = IsPureCore のみで判定する。delegate material 規則(EFFSYS010/011/013)の Effect 定義 namespace・
        // test project 除外は適用しない。非発火は Infrastructure/Composition segment を含む純粋核外だけ。
        var effectDefinitionDiagnostics = await RunAnalyzerWithEffectSystemReference(
            "EffectSystem",
            EffectDefinitionSubscriptionSource
        );
        var adapterDiagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            AdapterSubscriptionSource
        );
        var pureConsumerDiagnostics = await RunAnalyzerWithEffectSystemReference(
            "Probe.Consumer",
            PureConsumerSubscriptionSource
        );

        // Effect 定義 namespace は .Domain=純粋核ゆえ primitive-effect 規則は発火する(IsMutableStaticProperty と同一)。
        await Assert
            .That(effectDefinitionDiagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS001"))
            .IsEqualTo(1);
        // Infrastructure/Composition segment を含む namespace は純粋核でない=非発火。
        await Assert
            .That(adapterDiagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS001"))
            .IsEqualTo(0);
        await Assert
            .That(pureConsumerDiagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS001"))
            .IsEqualTo(1);
    }
}
