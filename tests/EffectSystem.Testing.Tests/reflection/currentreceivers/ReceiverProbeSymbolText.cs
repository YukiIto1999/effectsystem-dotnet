using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace EffectSystem.Testing.Tests.Reflection.CurrentReceivers;

/// <summary>検査用ソースに書く symbol の C# 表現</summary>
internal static class ReceiverProbeSymbolText
{
    /// <summary>generic method を具体化した overload symbol</summary>
    /// <param name="method">具体化する method symbol</param>
    /// <param name="compilation">型引数を解決する compilation</param>
    /// <returns>非 generic method または Int32 で具体化した method</returns>
    internal static IMethodSymbol ConstructedMethod(
        IMethodSymbol method,
        CSharpCompilation compilation
    ) =>
        method.IsGenericMethod
            ? method.Construct(
                Enumerable
                    .Repeat(
                        compilation.GetSpecialType(SpecialType.System_Int32),
                        method.TypeParameters.Length
                    )
                    .ToArray()
            )
            : method;

    /// <summary>delegate parameter の C# 表現</summary>
    /// <param name="parameter">変換する parameter symbol</param>
    /// <returns>ref kind を含む parameter 宣言</returns>
    internal static string Parameter(IParameterSymbol parameter)
    {
        var modifier = parameter.RefKind switch
        {
            RefKind.Ref => "ref ",
            RefKind.Out => "out ",
            RefKind.In or RefKind.RefReadOnlyParameter => "in ",
            _ => string.Empty,
        };
        return $"{modifier}{TypeName(parameter.Type)} parameter{parameter.Ordinal}";
    }

    /// <summary>delegate return type の C# 表現</summary>
    /// <param name="method">変換する method symbol</param>
    /// <returns>ref kind を含む return type</returns>
    internal static string ReturnType(IMethodSymbol method)
    {
        string modifier;
        if (method.ReturnsByRefReadonly)
            modifier = "ref readonly ";
        else if (method.ReturnsByRef)
            modifier = "ref ";
        else
            modifier = string.Empty;

        return modifier + TypeName(method.ReturnType);
    }

    /// <summary>symbol type の完全修飾 C# 表現</summary>
    /// <param name="type">変換する type symbol</param>
    /// <returns>global alias から始まる type 名</returns>
    internal static string TypeName(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
}
