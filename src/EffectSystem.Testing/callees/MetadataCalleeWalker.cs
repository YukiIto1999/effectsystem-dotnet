using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace EffectSystem.Testing.Callees;

/// <summary>PE metadata assembly の callee walker</summary>
internal static class MetadataCalleeWalker
{
    /// <summary>walked region が参照する metadata callee の列挙</summary>
    /// <param name="peReader">所有権を呼び出し側に残す PE reader</param>
    /// <param name="scan">metadata 走査指定</param>
    /// <returns>metadata callee の一覧</returns>
    internal static IReadOnlyList<MetadataCallee> Walk(
        PEReader peReader,
        MetadataCalleeScan scan)
    {
        var callees = new List<MetadataCallee>();

        try
        {
            var reader = peReader.GetMetadataReader();
            var assembly =
                reader.GetString(reader.GetAssemblyDefinition().Name);
            if (!scan.ScanSetAssemblies.Contains(assembly))
            {
                // 宣言外 artifact の silent skip は閉世界の観測欠落になるため拒否する
                callees.Add(MetadataCallee.Failure(
                    $"{assembly}::<artifact>",
                    "artifact assembly が scan set にない"));
                return callees;
            }

            foreach (var typeHandle in
                     MetadataWalkedRegion.Types(reader, scan))
            {
                MetadataMethodBodyWalker.WalkType(
                    peReader,
                    reader,
                    typeHandle,
                    scan,
                    callees);
            }
        }
        catch (Exception exception)
        {
            // 壊れた metadata は観測を続けられないため台帳外として閉じる
            callees.Add(MetadataCallee.Failure(
                "!!assembly::<metadata>",
                $"metadata 読み取り不能 ({exception.GetType().Name})"));
        }

        return callees;
    }
}
