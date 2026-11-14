using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Tests;

/// <summary>compiler の検査で共有する platform metadata</summary>
internal static class PlatformMetadata
{
    /// <summary>プロセス内で再利用する不変の参照列</summary>
    /// <value>信頼済み platform assembly から一度だけ作る metadata 参照</value>
    internal static ImmutableArray<MetadataReference> References { get; } =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)),
    ];
}
