using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys012;

/// <summary>再帰的な不変値の storage 判定</summary>
public sealed class Effsys012ImmutableValueTests
{
    /// <summary>static storage の再帰的不変性判定</summary>
    [Test]
    public async Task Effsys012_allows_recursive_immutable_values_and_rejects_static_collection_builders()
    {
        var diagnostics = await RunAnalyzerWithReferenceAssembly(
            """
            namespace TypeModeling.Domain;

            [System.AttributeUsage(System.AttributeTargets.Class)]
            public sealed class ClosedUnionAttribute : System.Attribute
            {
            }
            """,
            """
            using System.Collections.Immutable;

            namespace Spoof
            {
                [System.AttributeUsage(System.AttributeTargets.Class)]
                internal sealed class ClosedUnionAttribute : System.Attribute
                {
                }
            }

            namespace Probe.Domain
            {
                [TypeModeling.Domain.ClosedUnion]
                internal abstract record CanonicalClosedUnion
                {
                }

                [Spoof.ClosedUnion]
                internal abstract record SpoofClosedUnion
                {
                }

                internal readonly struct Node
                {
                    private readonly ImmutableArray<Node> _children;
                }

                internal sealed class Tree
                {
                    private readonly Node _root;
                    private static readonly ImmutableArray<int>.Builder _builder =
                        ImmutableArray.CreateBuilder<int>();
                    private static readonly CanonicalClosedUnion? _canonicalClosedUnion = null;
                    private static readonly SpoofClosedUnion? _spoofClosedUnion = null;
                }
            }
            """);

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .Order()
            .ToArray();
        await Assert.That(names).IsEquivalentTo(["_builder", "_spoofClosedUnion"]);
    }
}
