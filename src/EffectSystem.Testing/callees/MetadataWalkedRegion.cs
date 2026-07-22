using System.Reflection.Metadata;
using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Callees;

/// <summary>metadata callee の walked-region policy</summary>
internal static class MetadataWalkedRegion
{
    /// <summary>origin と target skip に共通する walked-region 判定</summary>
    /// <param name="type">判定する宣言型</param>
    /// <param name="scan">閉世界 assembly と追加 namespace の指定</param>
    /// <returns>この走査で method body を観測する型なら true</returns>
    internal static bool Includes(MetadataDeclaringType type, MetadataCalleeScan scan)
    {
        if (type.Unresolved || !scan.ScanSetAssemblies.Contains(type.Assembly))
            return false;

        if (type.Namespace.Length == 0)
            return type.Canonical.StartsWith('<');

        return PureCoreNamespacePolicy.Includes(type.Namespace, scan.AdditionalWalkedNamespaces);
    }

    /// <summary>走査対象となる全 TypeDef の列挙</summary>
    /// <param name="reader">対象 assembly の metadata reader</param>
    /// <param name="scan">閉世界 assembly と追加 namespace の指定</param>
    /// <returns>origin として method body を観測する TypeDef</returns>
    internal static IEnumerable<TypeDefinitionHandle> Types(
        MetadataReader reader,
        MetadataCalleeScan scan)
    {
        foreach (var handle in reader.TypeDefinitions)
        {
            var type = MetadataTypeResolver.FromTypeDefinition(reader, handle);
            if (Includes(type, scan))
                yield return handle;
        }
    }
}
