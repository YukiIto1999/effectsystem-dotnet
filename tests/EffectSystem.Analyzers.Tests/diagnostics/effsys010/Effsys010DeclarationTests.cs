using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>依存 interface 宣言による能力保持診断</summary>
public sealed class Effsys010DeclarationTests
{
    /// <summary>純粋核の dependency interface 型宣言に対する EFFSYS010 発火</summary>
    [Test]
    public async Task Effsys010_prohibits_dependency_interface_declarations_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer("""
            using EffectSystem.Domain;

            namespace Probe.Application;

            internal interface IStore
            {
                int CountRows();
            }

            internal sealed class Handler
            {
                private readonly IStore _field;

                private IStore Stored { get; }

                internal Handler(IStore store)
                {
                    _field = store;
                    Stored = store;
                }

                internal Effect<NoRequirements, string, int> ThroughForward() =>
                    new EffectContext<NoRequirements, string>().Sync(Forward(() => _field.CountRows()));

                internal Effect<NoRequirements, string, int> ThroughMethodGroup() =>
                    new EffectContext<NoRequirements, string>().Sync(Forward(Stored.CountRows));

                internal static Effect<NoRequirements, string, int> ThroughLocal(IStore store)
                {
                    IStore local = store;
                    return new EffectContext<NoRequirements, string>().Sync(local.CountRows);
                }

                private static System.Func<int> Forward(System.Func<int> read) => read;
            }
            """);

        var declarations = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .ToImmutableArray();
        await Assert.That(declarations.Length).IsEqualTo(5);
        var declaredSyntax = declarations
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .Order()
            .ToArray();
        await Assert.That(declaredSyntax)
            .IsEquivalentTo(["Stored", "_field", "local", "store", "store"]);
    }

    /// <summary>dependency interface 制約を含む宣言に対する EFFSYS010 発火</summary>
    [Test]
    public async Task Effsys010_prohibits_dependency_interface_constrained_declarations()
    {
        var diagnostics = await RunAnalyzer("""
            namespace Probe.Domain;

            internal interface IStore
            {
                int CountRows();
            }

            internal sealed class GenericLaundering<TStore>
                where TStore : IStore
            {
                private readonly TStore _store;

                internal GenericLaundering(TStore store)
                {
                    _store = store;
                }

                internal int Count(System.Collections.Generic.IEnumerable<TStore> stores)
                {
                    TStore local = _store;
                    return local.CountRows() + System.Linq.Enumerable.Count(stores);
                }
            }
            """);

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS010")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .Order()
            .ToArray();
        await Assert.That(names).IsEquivalentTo(["_store", "local", "store", "stores"]);
    }
}
