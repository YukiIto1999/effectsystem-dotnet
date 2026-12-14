using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Policies;

/// <summary>.NET で定義された列挙、比較、値変換用 interface のシンボルの保持</summary>
internal sealed record SourcePolicyFrameworkCatalog(
    ImmutableHashSet<INamedTypeSymbol> DataCarriers,
    ImmutableHashSet<INamedTypeSymbol> PurePolicies,
    ImmutableHashSet<INamedTypeSymbol> ComparerPolicies,
    ImmutableHashSet<INamedTypeSymbol> AsynchronousValues
)
{
    internal static SourcePolicyFrameworkCatalog Create(Compilation compilation) =>
        new(
            Resolve(
                compilation,
                "System.Collections.ICollection",
                "System.Collections.IDictionary",
                "System.Collections.IEnumerable",
                "System.Collections.IList",
                "System.Collections.Generic.ICollection`1",
                "System.Collections.Generic.IDictionary`2",
                "System.Collections.Generic.IEnumerable`1",
                "System.Collections.Generic.IList`1",
                "System.Collections.Generic.IReadOnlyCollection`1",
                "System.Collections.Generic.IReadOnlyDictionary`2",
                "System.Collections.Generic.IReadOnlyList`1",
                "System.Collections.Generic.IReadOnlySet`1",
                "System.Collections.Generic.ISet`1",
                "System.Collections.Immutable.IImmutableDictionary`2",
                "System.Collections.Immutable.IImmutableList`1",
                "System.Collections.Immutable.IImmutableQueue`1",
                "System.Collections.Immutable.IImmutableSet`1",
                "System.Collections.Immutable.IImmutableStack`1",
                "System.Linq.IGrouping`2",
                "System.Linq.ILookup`2",
                "System.Linq.IOrderedEnumerable`1"
            ),
            Resolve(
                compilation,
                "System.Collections.IComparer",
                "System.Collections.IEqualityComparer",
                "System.Collections.Generic.IComparer`1",
                "System.Collections.Generic.IEqualityComparer`1",
                "System.IComparable",
                "System.IComparable`1",
                "System.IConvertible",
                "System.IEquatable`1",
                "System.IFormattable",
                "System.IFormatProvider",
                "System.ISpanFormattable",
                "System.IUtf8SpanFormattable"
            ),
            Resolve(
                compilation,
                "System.Collections.IComparer",
                "System.Collections.IEqualityComparer",
                "System.Collections.Generic.IComparer`1",
                "System.Collections.Generic.IEqualityComparer`1"
            ),
            Resolve(
                compilation,
                "System.Threading.Tasks.Task",
                "System.Threading.Tasks.Task`1",
                "System.Threading.Tasks.ValueTask",
                "System.Threading.Tasks.ValueTask`1"
            )
        );

    internal static bool HasReservedPurePolicyName(INamedTypeSymbol type) =>
        type.MetadataName
            is "IComparer"
                or "IComparer`1"
                or "IEqualityComparer"
                or "IEqualityComparer`1"
                or "IComparable"
                or "IComparable`1"
                or "IConvertible"
                or "IEquatable`1"
                or "IFormattable"
                or "IFormatProvider"
                or "ISpanFormattable"
                or "IUtf8SpanFormattable";

    private static ImmutableHashSet<INamedTypeSymbol> Resolve(
        Compilation compilation,
        params string[] metadataNames
    )
    {
        var symbols = ImmutableHashSet.CreateBuilder<INamedTypeSymbol>(
            SymbolEqualityComparer.Default
        );
        foreach (var metadataName in metadataNames)
        {
            if (
                compilation.GetTypeByMetadataName(metadataName) is { } type
                && !SymbolEqualityComparer.Default.Equals(
                    type.ContainingAssembly,
                    compilation.Assembly
                )
            )
            {
                symbols.Add(type.OriginalDefinition);
            }
        }

        return symbols.ToImmutable();
    }
}
