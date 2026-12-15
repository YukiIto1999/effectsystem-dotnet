using System.Reflection.Metadata;

namespace EffectSystem.Testing.Callees;

/// <summary>metadata token の宣言型解決</summary>
internal static class MetadataTypeResolver
{
    /// <summary>member token の宣言型解決</summary>
    /// <param name="reader">対象 assembly の metadata reader</param>
    /// <param name="handle">解決する metadata handle</param>
    /// <returns>宣言型、または実行 member でない type token の場合は null</returns>
    internal static MetadataDeclaringType? Resolve(MetadataReader reader, EntityHandle handle) =>
        handle.Kind switch
        {
            HandleKind.MethodDefinition => FromTypeDefinition(
                reader,
                reader.GetMethodDefinition((MethodDefinitionHandle)handle).GetDeclaringType()
            ),
            HandleKind.FieldDefinition => FromTypeDefinition(
                reader,
                reader.GetFieldDefinition((FieldDefinitionHandle)handle).GetDeclaringType()
            ),
            HandleKind.MemberReference => ResolveMemberReferenceParent(
                reader,
                reader.GetMemberReference((MemberReferenceHandle)handle).Parent
            ),
            HandleKind.MethodSpecification => Resolve(
                reader,
                reader.GetMethodSpecification((MethodSpecificationHandle)handle).Method
            ),
            HandleKind.TypeDefinition or HandleKind.TypeReference or HandleKind.TypeSpecification =>
                null,
            _ => Unresolved,
        };

    /// <summary>member token の metadata member 名</summary>
    /// <param name="reader">対象 assembly の metadata reader</param>
    /// <param name="handle">名前を得る metadata handle</param>
    /// <returns>metadata に格納された member 名</returns>
    internal static string MemberName(MetadataReader reader, EntityHandle handle) =>
        handle.Kind switch
        {
            HandleKind.MethodDefinition => reader.GetString(
                reader.GetMethodDefinition((MethodDefinitionHandle)handle).Name
            ),
            HandleKind.FieldDefinition => reader.GetString(
                reader.GetFieldDefinition((FieldDefinitionHandle)handle).Name
            ),
            HandleKind.MemberReference => reader.GetString(
                reader.GetMemberReference((MemberReferenceHandle)handle).Name
            ),
            HandleKind.MethodSpecification => MemberName(
                reader,
                reader.GetMethodSpecification((MethodSpecificationHandle)handle).Method
            ),
            _ => throw new BadImageFormatException("member 名を持たない metadata token"),
        };

    /// <summary>TypeDef の metadata 正規形解決</summary>
    /// <param name="reader">対象 assembly の metadata reader</param>
    /// <param name="handle">解決する TypeDef handle</param>
    /// <returns>assembly、namespace、nested 名を含む宣言型</returns>
    internal static MetadataDeclaringType FromTypeDefinition(
        MetadataReader reader,
        TypeDefinitionHandle handle
    )
    {
        var names = new List<string>();
        var visited = new HashSet<TypeDefinitionHandle>();
        var current = handle;
        string? @namespace = null;

        while (!current.IsNil)
        {
            if (!visited.Add(current))
                return Unresolved;

            var definition = reader.GetTypeDefinition(current);
            names.Add(reader.GetString(definition.Name));
            var declaring = definition.GetDeclaringType();
            if (declaring.IsNil)
            {
                @namespace = reader.GetString(definition.Namespace);
                break;
            }

            current = declaring;
        }

        if (@namespace is null || names.Count == 0)
            return Unresolved;

        names.Reverse();
        var canonical = string.Join('+', names);
        if (@namespace.Length > 0)
            canonical = $"{@namespace}.{canonical}";

        return new MetadataDeclaringType(SelfAssembly(reader), canonical, @namespace);
    }

    /// <summary>TypeRef の metadata 正規形解決</summary>
    /// <param name="reader">対象 assembly の metadata reader</param>
    /// <param name="handle">解決する TypeRef handle</param>
    /// <returns>resolution scope、namespace、nested 名を含む宣言型</returns>
    internal static MetadataDeclaringType FromTypeReference(
        MetadataReader reader,
        TypeReferenceHandle handle
    )
    {
        var names = new List<string>();
        var visited = new HashSet<TypeReferenceHandle>();
        var current = handle;

        while (!current.IsNil)
        {
            if (!visited.Add(current))
                return Unresolved;

            var reference = reader.GetTypeReference(current);
            names.Add(reader.GetString(reference.Name));
            var scope = reference.ResolutionScope;
            if (scope.Kind == HandleKind.TypeReference)
            {
                current = (TypeReferenceHandle)scope;
                continue;
            }

            string? assembly;
            if (scope.Kind == HandleKind.AssemblyReference)
            {
                assembly = reader.GetString(
                    reader.GetAssemblyReference((AssemblyReferenceHandle)scope).Name
                );
            }
            else if (scope.IsNil || scope.Kind == HandleKind.ModuleDefinition)
            {
                assembly = SelfAssembly(reader);
            }
            else
            {
                assembly = null;
            }

            if (assembly is null)
                return Unresolved;

            var @namespace = reader.GetString(reference.Namespace);
            names.Reverse();
            var canonical = string.Join('+', names);
            if (@namespace.Length > 0)
                canonical = $"{@namespace}.{canonical}";

            return new MetadataDeclaringType(assembly, canonical, @namespace);
        }

        return Unresolved;
    }

    /// <summary>MemberRef の親 handle からの宣言型解決</summary>
    /// <param name="reader">対象 assembly の metadata reader</param>
    /// <param name="parent">解決する MemberRef の親 handle</param>
    /// <returns>親 handle が指す宣言型</returns>
    private static MetadataDeclaringType? ResolveMemberReferenceParent(
        MetadataReader reader,
        EntityHandle parent
    ) =>
        parent.Kind switch
        {
            HandleKind.TypeReference => FromTypeReference(reader, (TypeReferenceHandle)parent),
            HandleKind.TypeDefinition => FromTypeDefinition(reader, (TypeDefinitionHandle)parent),
            HandleKind.TypeSpecification => reader
                .GetTypeSpecification((TypeSpecificationHandle)parent)
                .DecodeSignature(new MetadataNamedTypeSignatureProvider(), genericContext: null),
            HandleKind.MethodDefinition => FromTypeDefinition(
                reader,
                reader.GetMethodDefinition((MethodDefinitionHandle)parent).GetDeclaringType()
            ),
            _ => Unresolved,
        };

    /// <summary>metadata reader が表す自己 assembly 名の取得</summary>
    /// <param name="reader">対象 assembly の metadata reader</param>
    /// <returns>metadata に格納された自己 assembly 名</returns>
    private static string SelfAssembly(MetadataReader reader) =>
        reader.GetString(reader.GetAssemblyDefinition().Name);

    /// <summary>宣言型を解決できない状態の表現</summary>
    private static MetadataDeclaringType Unresolved => new("", "", "", Unresolved: true);
}
