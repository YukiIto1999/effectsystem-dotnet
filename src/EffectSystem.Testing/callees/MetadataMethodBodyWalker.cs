using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace EffectSystem.Testing.Callees;

/// <summary>metadata type の method body walker</summary>
internal static class MetadataMethodBodyWalker
{
    /// <summary>TypeDef 配下の method body 走査</summary>
    /// <param name="peReader">method body を所有する PE reader</param>
    /// <param name="reader">対象 assembly の metadata reader</param>
    /// <param name="typeHandle">走査する TypeDef handle</param>
    /// <param name="scan">metadata 走査指定</param>
    /// <param name="callees">metadata callee の追加先</param>
    internal static void WalkType(
        PEReader peReader,
        MetadataReader reader,
        TypeDefinitionHandle typeHandle,
        MetadataCalleeScan scan,
        List<MetadataCallee> callees
    )
    {
        MetadataDeclaringType originType;
        TypeDefinition type;
        try
        {
            originType = MetadataTypeResolver.FromTypeDefinition(reader, typeHandle);
            type = reader.GetTypeDefinition(typeHandle);
        }
        catch (Exception exception)
        {
            callees.Add(
                MetadataCallee.Failure(
                    $"!!type-0x{MetadataTokens.GetToken(typeHandle):X8}",
                    $"TypeDef 解決不能 ({exception.GetType().Name})"
                )
            );
            return;
        }

        if (originType.Unresolved)
        {
            callees.Add(
                MetadataCallee.Failure(
                    $"!!type-0x{MetadataTokens.GetToken(typeHandle):X8}",
                    "TypeDef 解決不能"
                )
            );
            return;
        }

        foreach (var methodHandle in type.GetMethods())
        {
            WalkMethod(peReader, reader, methodHandle, originType.Canonical, scan, callees);
        }
    }

    /// <summary>MethodDef の method body 走査</summary>
    /// <param name="peReader">method body を所有する PE reader</param>
    /// <param name="reader">対象 assembly の metadata reader</param>
    /// <param name="methodHandle">走査する MethodDef handle</param>
    /// <param name="originType">callee の起点となる canonical type</param>
    /// <param name="scan">metadata 走査指定</param>
    /// <param name="callees">metadata callee の追加先</param>
    private static void WalkMethod(
        PEReader peReader,
        MetadataReader reader,
        MethodDefinitionHandle methodHandle,
        string originType,
        MetadataCalleeScan scan,
        List<MetadataCallee> callees
    )
    {
        MethodDefinition method;
        string origin;
        try
        {
            method = reader.GetMethodDefinition(methodHandle);
            origin = $"{originType}::{reader.GetString(method.Name)}";
        }
        catch (Exception exception)
        {
            callees.Add(
                MetadataCallee.Failure(
                    $"{originType}::0x{MetadataTokens.GetToken(methodHandle):X8}",
                    $"MethodDef 解決不能 ({exception.GetType().Name})"
                )
            );
            return;
        }

        if (method.RelativeVirtualAddress == 0)
            return;

        try
        {
            var body = peReader.GetMethodBody(method.RelativeVirtualAddress);
            var il = body.GetILReader();
            MetadataInstructionWalker.Walk(reader, ref il, origin, scan, callees);
        }
        catch (Exception exception)
        {
            // 不正 RVA や壊れた method header は例外を公開せず default-deny する
            callees.Add(
                MetadataCallee.Failure(
                    origin,
                    $"method body 読み取り不能 ({exception.GetType().Name})"
                )
            );
        }
    }
}
