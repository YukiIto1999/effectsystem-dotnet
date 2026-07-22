using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace EffectSystem.Testing.Callees;

/// <summary>metadata member token の callee 解決</summary>
internal static class MetadataMemberTokenResolver
{
    /// <summary>member token の解決</summary>
    /// <param name="reader">対象 assembly の metadata reader</param>
    /// <param name="token">解決する metadata token</param>
    /// <param name="opCode">token を所有する IL opcode</param>
    /// <param name="origin">callee の起点 member</param>
    /// <param name="scan">metadata 走査指定</param>
    /// <param name="callees">metadata callee の追加先</param>
    internal static void Resolve(
        MetadataReader reader,
        int token,
        ILOpCode opCode,
        string origin,
        MetadataCalleeScan scan,
        List<MetadataCallee> callees)
    {
        try
        {
            var handle = MetadataTokens.EntityHandle(token);
            var declaringType = MetadataTypeResolver.Resolve(reader, handle);
            if (declaringType is null)
            {
                if (IsExcludedNonMemberToken(reader, handle, opCode))
                    return;

                callees.Add(MetadataCallee.Failure(
                    origin,
                    $"token 解決不能 {opCode}"));
                return;
            }

            if (declaringType.Value.Unresolved)
            {
                callees.Add(MetadataCallee.Failure(
                    origin,
                    $"token 解決不能 {opCode}"));
                return;
            }

            if (MetadataWalkedRegion.Includes(
                    declaringType.Value,
                    scan))
            {
                return;
            }

            var member =
                MetadataTypeResolver.MemberName(reader, handle);
            callees.Add(new MetadataCallee(
                declaringType.Value,
                member,
                opCode,
                origin));
        }
        catch (Exception exception)
        {
            callees.Add(MetadataCallee.Failure(
                origin,
                $"token 解決不能 {opCode} ({exception.GetType().Name})"));
        }
    }

    /// <summary>実行 member でない token の除外判定</summary>
    /// <param name="reader">対象 assembly の metadata reader</param>
    /// <param name="handle">判定する metadata handle</param>
    /// <param name="opCode">handle を所有する IL opcode</param>
    /// <returns>callee 解決対象外なら true</returns>
    private static bool IsExcludedNonMemberToken(
        MetadataReader reader,
        EntityHandle handle,
        ILOpCode opCode)
    {
        if (opCode == ILOpCode.Ldtoken &&
            handle.Kind is
                HandleKind.TypeDefinition or
                HandleKind.TypeReference or
                HandleKind.TypeSpecification)
        {
            return true;
        }

        if (handle.Kind != HandleKind.MemberReference)
            return false;

        var parent =
            reader.GetMemberReference((MemberReferenceHandle)handle).Parent;
        return parent.Kind == HandleKind.TypeSpecification;
    }
}
