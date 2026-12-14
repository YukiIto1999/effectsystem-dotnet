using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.RequirementType;

/// <summary>.NET で定義された列挙、比較、値変換用 interface のシンボルの保持</summary>
/// <param name="DataCarriers">列挙や値の読み取りに使う interface の generic 型定義</param>
/// <param name="PurePolicies">比較や値変換に使う interface の generic 型定義</param>
/// <param name="AsynchronousValues">非同期の結果を表す型の generic 型定義</param>
internal sealed record FrameworkInterfaceCatalog(
    ImmutableHashSet<INamedTypeSymbol> DataCarriers,
    ImmutableHashSet<INamedTypeSymbol> PurePolicies,
    ImmutableHashSet<INamedTypeSymbol> AsynchronousValues
)
{
    /// <summary>コンパイルが参照する .NET のシンボルからの一覧の作成</summary>
    /// <param name="compilation">型を解決する compilation</param>
    /// <returns>解決できた型だけを含む一覧</returns>
    internal static FrameworkInterfaceCatalog Create(Compilation compilation) =>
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
                "System.Threading.Tasks.Task",
                "System.Threading.Tasks.Task`1",
                "System.Threading.Tasks.ValueTask",
                "System.Threading.Tasks.ValueTask`1"
            )
        );

    /// <summary>正規 symbol 以外では能力側へ閉じる BCL 方針名の識別</summary>
    /// <param name="type">名前を照合する interface</param>
    /// <returns>BCL 純粋方針と同じ metadata 名なら true</returns>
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

    /// <summary>metadata 名から一意に解決できた original definition の収集</summary>
    /// <param name="compilation">型を解決する compilation</param>
    /// <param name="metadataNames">解決する metadata 名</param>
    /// <returns>正規 symbol の集合</returns>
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
                && !IsOwnedByCompilation(compilation, type)
            )
            {
                symbols.Add(type.OriginalDefinition);
            }
        }

        return symbols.ToImmutable();
    }

    /// <summary>symbol が現在の compilation または source module に属するかの判定</summary>
    private static bool IsOwnedByCompilation(Compilation compilation, INamedTypeSymbol type) =>
        SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly)
        || SymbolEqualityComparer.Default.Equals(type.ContainingModule, compilation.SourceModule);
}
