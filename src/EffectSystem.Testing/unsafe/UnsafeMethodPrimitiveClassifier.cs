using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe 終端に属する method primitive の判定</summary>
internal static class UnsafeMethodPrimitiveClassifier
{
    /// <summary>method からの unsafe primitive 解決</summary>
    /// <param name="method">判定する method symbol</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <returns>method が到達する unsafe primitive または null</returns>
    internal static string? Primitive(IMethodSymbol method, UnsafeTerminationSymbols symbols)
    {
        var target = method.ReducedFrom ?? method;
        var typePrimitive = UnsafeTypePrimitiveClassifier.Primitive(target.ContainingType, symbols);
        if (typePrimitive is not null)
            return typePrimitive;

        if (
            SymbolEqualityComparer.Default.Equals(
                target.ContainingType,
                symbols.AssemblyLoadContext
            ) && target.Name.StartsWith("LoadUnmanagedDll", StringComparison.Ordinal)
        )
        {
            return $"{target.ContainingType.ToDisplayString()}.{target.Name}";
        }

        if (
            SymbolEqualityComparer.Default.Equals(target.ContainingType, symbols.ILGenerator)
            && target.Name.StartsWith("EmitCalli", StringComparison.Ordinal)
        )
        {
            return $"{target.ContainingType.ToDisplayString()}.{target.Name}";
        }

        typePrimitive = SignaturePrimitive(target, symbols);
        return typePrimitive ?? PInvokeUseSitePrimitive(target, symbols);
    }

    /// <summary>method signature からの unsafe primitive 解決</summary>
    /// <param name="method">判定する method symbol</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <returns>戻り値または parameter に含まれる unsafe primitive</returns>
    private static string? SignaturePrimitive(
        IMethodSymbol method,
        UnsafeTerminationSymbols symbols
    )
    {
        var primitive = UnsafeTypePrimitiveClassifier.Primitive(method.ReturnType, symbols);
        if (primitive is not null)
            return primitive;

        foreach (var parameter in method.Parameters)
        {
            primitive = UnsafeTypePrimitiveClassifier.Primitive(parameter.Type, symbols);
            if (primitive is not null)
                return primitive;
        }

        return null;
    }

    /// <summary>PInvoke method の純粋核 use-site primitive 解決</summary>
    /// <param name="method">判定する method symbol</param>
    /// <param name="symbols">unsafe termination symbols</param>
    /// <returns>import 属性または extern use-site primitive</returns>
    private static string? PInvokeUseSitePrimitive(
        IMethodSymbol method,
        UnsafeTerminationSymbols symbols
    )
    {
        var target = method.ReducedFrom ?? method;
        if (
            target
                .GetAttributes()
                .Any(attribute =>
                    SymbolEqualityComparer.Default.Equals(
                        attribute.AttributeClass,
                        symbols.LibraryImportAttribute
                    )
                )
        )
        {
            return "System.Runtime.InteropServices.LibraryImportAttribute use-site";
        }

        if (target.GetDllImportData() is not null)
            return "System.Runtime.InteropServices.DllImportAttribute use-site";
        if (target.IsExtern)
            return "extern use-site";
        return null;
    }
}
