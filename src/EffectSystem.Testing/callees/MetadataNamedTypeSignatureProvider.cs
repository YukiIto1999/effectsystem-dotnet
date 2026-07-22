using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace EffectSystem.Testing.Callees;

/// <summary>TypeSpec から underlying named type を得る signature provider</summary>
internal sealed class MetadataNamedTypeSignatureProvider :
    ISignatureTypeProvider<MetadataDeclaringType?, object?>
{
    MetadataDeclaringType? ISimpleTypeProvider<MetadataDeclaringType?>.GetPrimitiveType(
        PrimitiveTypeCode typeCode) =>
        null;

    MetadataDeclaringType? ISimpleTypeProvider<MetadataDeclaringType?>.GetTypeFromDefinition(
        MetadataReader reader,
        TypeDefinitionHandle handle,
        byte rawTypeKind) =>
        MetadataTypeResolver.FromTypeDefinition(reader, handle);

    MetadataDeclaringType? ISimpleTypeProvider<MetadataDeclaringType?>.GetTypeFromReference(
        MetadataReader reader,
        TypeReferenceHandle handle,
        byte rawTypeKind) =>
        MetadataTypeResolver.FromTypeReference(reader, handle);

    MetadataDeclaringType? ISignatureTypeProvider<MetadataDeclaringType?, object?>.GetTypeFromSpecification(
        MetadataReader reader,
        object? genericContext,
        TypeSpecificationHandle handle,
        byte rawTypeKind) =>
        reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);

    MetadataDeclaringType? IConstructedTypeProvider<MetadataDeclaringType?>.GetArrayType(
        MetadataDeclaringType? elementType,
        ArrayShape shape) =>
        null;

    MetadataDeclaringType? IConstructedTypeProvider<MetadataDeclaringType?>.GetByReferenceType(
        MetadataDeclaringType? elementType) =>
        null;

    MetadataDeclaringType? ISignatureTypeProvider<MetadataDeclaringType?, object?>.GetFunctionPointerType(
        MethodSignature<MetadataDeclaringType?> signature) =>
        null;

    MetadataDeclaringType? IConstructedTypeProvider<MetadataDeclaringType?>.GetGenericInstantiation(
        MetadataDeclaringType? genericType,
        ImmutableArray<MetadataDeclaringType?> typeArguments) =>
        genericType;

    MetadataDeclaringType? ISignatureTypeProvider<MetadataDeclaringType?, object?>.GetGenericMethodParameter(
        object? genericContext,
        int index) =>
        null;

    MetadataDeclaringType? ISignatureTypeProvider<MetadataDeclaringType?, object?>.GetGenericTypeParameter(
        object? genericContext,
        int index) =>
        null;

    MetadataDeclaringType? ISignatureTypeProvider<MetadataDeclaringType?, object?>.GetModifiedType(
        MetadataDeclaringType? modifier,
        MetadataDeclaringType? unmodifiedType,
        bool isRequired) =>
        unmodifiedType;

    MetadataDeclaringType? ISignatureTypeProvider<MetadataDeclaringType?, object?>.GetPinnedType(
        MetadataDeclaringType? elementType) =>
        elementType;

    MetadataDeclaringType? IConstructedTypeProvider<MetadataDeclaringType?>.GetPointerType(
        MetadataDeclaringType? elementType) =>
        null;

    MetadataDeclaringType? ISZArrayTypeProvider<MetadataDeclaringType?>.GetSZArrayType(
        MetadataDeclaringType? elementType) =>
        null;
}
