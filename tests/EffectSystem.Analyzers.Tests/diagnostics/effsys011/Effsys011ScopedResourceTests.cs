using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys011;

/// <summary>純粋核が資源の範囲を開いて使う <c>AcquireRelease</c> の診断</summary>
public sealed class Effsys011ScopedResourceTests
{
    private const string ScopePortSource = """
        using System;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Probe.Application
        {
            internal interface IWriteScope : IEffectRequirements, IAsyncDisposable
            {
                Effect<NoRequirements, string, int> Write(int value);

                Effect<NoRequirements, string, int> Commit();
            }

            internal interface IWriteScopes
            {
                Effect<NoRequirements, string, IWriteScope> Open();
            }

            internal interface IRequireWriteScopes : IEffectRequirements
            {
                IWriteScopes Scopes { get; }
            }

            internal static class Work
            {
                internal static Effect<IWriteScope, string, int> WriteAndCommit(int value) =>
                    new EffectContext<IWriteScope, string>()
                        .Access(scope => scope.Write(value))
                        .Bind(_ => new EffectContext<IWriteScope, string>().Access(scope => scope.Commit()));
            }
        }

        namespace EffectSystem.Domain
        {
            public static class EffectProvision
            {
                public static Effect<NoRequirements, TFailure, TValue> Provide<TRequirements, TFailure, TValue>(
                    Effect<TRequirements, TFailure, TValue> effect,
                    TRequirements requirements)
                    where TRequirements : IEffectRequirements => new(true);
            }
        }
        """;

    private const string BypassSource = """
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Probe.Application;

        internal static class Lookalike
        {
            internal static Effect<NoRequirements, string, int> Provide(
                Effect<IWriteScope, string, int> effect,
                IWriteScope scope) => new(true);
        }

        internal static class Bypass
        {
            internal static Effect<IRequireWriteScopes, string, int> ReleaseDelegates(int value) =>
                new EffectContext<IRequireWriteScopes, string>().Access(requirements =>
                    new EffectContext<NoRequirements, string>().AcquireRelease(
                        requirements.Scopes.Open(),
                        static (scope, _) => Release(scope),
                        scope => Work.WriteAndCommit(value).Provide(scope)));

            internal static Effect<IRequireWriteScopes, string, int> UseCallsScope(int value) =>
                new EffectContext<IRequireWriteScopes, string>().Access(requirements =>
                    new EffectContext<NoRequirements, string>().AcquireRelease(
                        requirements.Scopes.Open(),
                        static (scope, _) => scope.DisposeAsync(),
                        scope => scope.Write(value)));

            internal static Effect<IRequireWriteScopes, string, int> UseKeepsScope(int value) =>
                new EffectContext<IRequireWriteScopes, string>().Access(requirements =>
                    new EffectContext<NoRequirements, string>().AcquireRelease(
                        requirements.Scopes.Open(),
                        static (scope, _) => scope.DisposeAsync(),
                        scope => Work.WriteAndCommit(value).Provide(scope).Bind(_ => scope.Commit())));

            internal static Effect<IRequireWriteScopes, string, int> LookalikeProvision(int value) =>
                new EffectContext<IRequireWriteScopes, string>().Access(requirements =>
                    new EffectContext<NoRequirements, string>().AcquireRelease(
                        requirements.Scopes.Open(),
                        static (scope, _) => scope.DisposeAsync(),
                        scope => Lookalike.Provide(Work.WriteAndCommit(value), scope)));

            private static async ValueTask Release(IWriteScope scope)
            {
                await Task.Yield();
                await scope.DisposeAsync();
            }
        }
        """;

    /// <summary>解放が資源の破棄だけで使用が資源を要求へ渡すだけの形の無診断</summary>
    [Test]
    public async Task Scoped_resource_acquire_release_in_application_is_not_reported()
    {
        var diagnostics = await RunAnalyzer(
            ScopePortSource,
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal static class SaveUseCase
            {
                internal static Effect<IRequireWriteScopes, string, int> Save(int value) =>
                    new EffectContext<IRequireWriteScopes, string>().Access(requirements =>
                        new EffectContext<NoRequirements, string>().AcquireRelease(
                            requirements.Scopes.Open(),
                            static (scope, _) => scope.DisposeAsync(),
                            scope => Work.WriteAndCommit(value).Provide(scope)));

                internal static Effect<IRequireWriteScopes, string, int> SaveWithStaticProvision(
                    int value) =>
                    new EffectContext<IRequireWriteScopes, string>().Access(requirements =>
                        new EffectContext<NoRequirements, string>().AcquireRelease(
                            requirements.Scopes.Open(),
                            (scope, _) => scope.DisposeAsync(),
                            scope => EffectProvision.Provide(Work.WriteAndCommit(value), scope)));
            }
            """
        );

        await Assert.That(diagnostics.IsEmpty).IsTrue();
    }

    /// <summary>解放か使用が資源を破棄と要求への受け渡し以外に使う形の診断</summary>
    [Test]
    public async Task Acquire_release_that_uses_the_resource_otherwise_stays_reported()
    {
        var diagnostics = await RunAnalyzer(ScopePortSource, BypassSource);

        var rawThunks = diagnostics.Where(diagnostic => diagnostic.Id == "EFFSYS011").ToArray();
        await Assert.That(rawThunks.Length).IsEqualTo(4);
        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS013"))
            .IsEqualTo(4);
        var parameters = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .ToImmutableArray();
        await Assert.That(parameters.Count(source => source == "scope")).IsGreaterThanOrEqualTo(8);
    }

    /// <summary>使用の中で資源を要求の閉包へ捕える形の診断</summary>
    [Test]
    public async Task Acquire_release_that_captures_the_resource_in_access_stays_reported()
    {
        var diagnostics = await RunAnalyzer(
            ScopePortSource,
            """
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal static class Captured
            {
                internal static Effect<IRequireWriteScopes, string, int> Save(int value)
                {
                    var fx = new EffectContext<IRequireWriteScopes, string>();
                    return fx.Access(requirements =>
                        new EffectContext<NoRequirements, string>().AcquireRelease(
                            requirements.Scopes.Open(),
                            static (scope, _) => scope.DisposeAsync(),
                            scope => new EffectContext<NoRequirements, string>().Access(
                                _ => Work.WriteAndCommit(value).Provide(scope))));
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS011"))
            .IsEqualTo(1);
        await Assert.That(diagnostics.Any(diagnostic => diagnostic.Id == "EFFSYS004")).IsTrue();
    }
}
