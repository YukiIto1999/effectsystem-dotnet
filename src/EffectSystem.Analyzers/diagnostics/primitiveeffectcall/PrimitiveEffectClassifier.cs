using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>原始効果分類の合成器</summary>
internal static class PrimitiveEffectClassifier
{
    /// <summary>メソッド呼出しに含まれる原始効果の分類</summary>
    /// <param name="method">呼び出されたメソッド</param>
    /// <param name="receiverType">呼出し receiver の静的型</param>
    /// <param name="description">診断に表示する操作名の格納先</param>
    /// <returns>原始効果として分類できれば true</returns>
    internal static bool TryClassifyMethod(
        IMethodSymbol method,
        ITypeSymbol? receiverType,
        out string description)
    {
        var definition = method.ReducedFrom ?? method;
        var type = definition.ContainingType?.ToDisplayString() ?? string.Empty;
        var name = definition.Name;

        if (NondeterministicEffectClassifier.IsMethod(method, type, name) ||
            AmbientStateEffectClassifier.IsMethod(type, name) ||
            ExternalCommunicationEffectClassifier.IsMethod(type, name) ||
            FileSystemStreamEffectClassifier.IsMethod(method, receiverType, type, name) ||
            DatabaseEffectClassifier.IsMethod(method, definition, name) ||
            OsResourceAcquisitionClassifier.DerivesFromAcquisitionBaseType(definition.ReturnType))
        {
            description = type + "." + name + "()";
            return true;
        }

        description = string.Empty;
        return false;
    }

    /// <summary>プロパティ参照に含まれる原始効果の分類</summary>
    /// <param name="property">参照されたプロパティ</param>
    /// <param name="description">診断に表示する操作名の格納先</param>
    /// <returns>原始効果として分類できれば true</returns>
    internal static bool TryClassifyProperty(
        IPropertySymbol property,
        out string description)
    {
        var type = property.ContainingType?.ToDisplayString() ?? string.Empty;
        var name = property.Name;
        if (NondeterministicEffectClassifier.IsProperty(type, name) ||
            AmbientStateEffectClassifier.IsProperty(type, name) ||
            ExternalCommunicationEffectClassifier.IsProperty(type, name) ||
            FileSystemStreamEffectClassifier.IsProperty(property, type, name) ||
            property.IsStatic && property.SetMethod is not null)
        {
            description = type + "." + name;
            return true;
        }

        description = string.Empty;
        return false;
    }

    /// <summary>object creation が外部資源を取得するかの判定</summary>
    /// <param name="creation">object creation operation</param>
    /// <returns>原始効果を発生させる構築なら true</returns>
    internal static bool IsPrimitiveEffectConstruction(IObjectCreationOperation creation)
    {
        var type = creation.Type?.ToDisplayString();
        return NondeterministicEffectClassifier.IsConstruction(type) ||
            ExternalCommunicationEffectClassifier.IsConstruction(type) ||
            FileSystemStreamEffectClassifier.IsConstruction(type) ||
            OsResourceAcquisitionClassifier.DerivesFromAcquisitionBaseType(creation.Type) ||
            FileSystemStreamEffectClassifier.IsPathBasedTextReaderOrWriterConstruction(creation, type);
    }
}
