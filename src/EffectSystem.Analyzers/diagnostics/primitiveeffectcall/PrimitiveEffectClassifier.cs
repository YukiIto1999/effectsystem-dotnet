using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>操作が直接実行する副作用を分類する</summary>
internal static class PrimitiveEffectClassifier
{
    /// <summary>メソッド呼び出しが直接実行する副作用を分類する</summary>
    /// <param name="method">呼び出されたメソッド</param>
    /// <param name="receiverType">呼出し receiver の静的型</param>
    /// <param name="description">診断に表示する操作名の格納先</param>
    /// <returns>検査対象の副作用を実行する場合は <c>true</c></returns>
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

    /// <summary>プロパティ参照が直接実行する副作用を分類する</summary>
    /// <param name="property">参照されたプロパティ</param>
    /// <param name="description">診断に表示する操作名の格納先</param>
    /// <returns>検査対象の副作用を実行する場合は <c>true</c></returns>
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
    /// <returns>検査対象の副作用を実行するオブジェクト作成の場合は <c>true</c></returns>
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
