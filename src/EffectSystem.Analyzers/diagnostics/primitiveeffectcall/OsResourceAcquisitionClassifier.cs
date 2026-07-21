using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>OSリソース取得構造の分類器</summary>
internal static class OsResourceAcquisitionClassifier
{
    // 取得系構造規則(第8監査12巡・d-effect-companion-design.md §37): 個別型の列挙でなく、構築または
    // 返却された型が OS リソースを取得しうる基底(Stream・TextReader・TextWriter・Socket・WaitHandle・
    // SafeHandle)へ派生するかどうかで判定する。NamedPipeClientStream の constructor や
    // MemoryMappedFile.CreateViewStream() のような取得系 factory を型ごとの列挙なしに1規則へ畳む。
    // 閉性そのものは台帳(PureCoreMetadataCalleeLedgerTests)が担い、この規則は deny overlay。
    /// <summary>OS resource 取得を示す基底型の metadata 名集合</summary>
    private static readonly ImmutableHashSet<string> AcquisitionBaseTypeMetadataNames =
        ImmutableHashSet.Create(
            StringComparer.Ordinal,
            "System.IO.Stream",
            "System.IO.TextReader",
            "System.IO.TextWriter",
            "System.Net.Sockets.Socket",
            "System.Threading.WaitHandle",
            "System.Runtime.InteropServices.SafeHandle");

    // System.IO.MemoryStream は OS リソースを一切取得しない純粋なインメモリバッファであり、
    // Stream から派生するというだけで取得系構造規則が誤検出してはならない
    // (Effsys001_does_not_detect_pure_apis_or_primitive_effects_in_adapters で固定済み)。
    /// <summary>取得規則から除外するインメモリ stream の metadata 名</summary>
    private const string BenignInMemoryStreamMetadataName = "System.IO.MemoryStream";

    /// <summary>型が OS resource を取得する基底型へ派生するかの判定</summary>
    /// <param name="type">構築型または返却型</param>
    /// <returns>OS resource を取得しうるなら true</returns>
    internal static bool DerivesFromAcquisitionBaseType(ITypeSymbol? type)
    {
        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            var name = current.ToDisplayString();
            if (name == BenignInMemoryStreamMetadataName)
                return false;
            if (AcquisitionBaseTypeMetadataNames.Contains(name))
                return true;
        }

        return false;
    }
}
