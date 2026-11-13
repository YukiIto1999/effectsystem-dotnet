using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>framework の型と member の照合 key</summary>
internal static class FrameworkMemberKey
{
    /// <summary>型の完全名と member 名からなる照合 key</summary>
    /// <param name="method">key を作る method か constructor</param>
    /// <returns>generic 型の定義名を使い constructor を <c>.ctor</c> と表す照合 key</returns>
    internal static string Of(IMethodSymbol method) =>
        TypeKey(method.ContainingType)
        + "::"
        + (method.MethodKind == MethodKind.Constructor ? ".ctor" : method.Name);

    /// <summary>型の完全名の照合 key</summary>
    /// <param name="type">key を作る型</param>
    /// <returns>generic 型の定義名を使う照合 key</returns>
    internal static string TypeKey(INamedTypeSymbol type)
    {
        var definition = type.OriginalDefinition;
        return definition.ContainingNamespace.ToDisplayString() + "." + definition.MetadataName;
    }
}
