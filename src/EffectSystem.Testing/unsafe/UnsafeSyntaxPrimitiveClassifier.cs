using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe 構文 primitive の分類</summary>
internal static class UnsafeSyntaxPrimitiveClassifier
{
    /// <summary>function pointer invocation の primitive 名</summary>
    internal static string FunctionPointerInvocation => "calli";

    /// <summary>function pointer type の primitive 名</summary>
    internal static string FunctionPointerType => "delegate*";

    /// <summary>expression 構文 primitive の解決</summary>
    /// <param name="operation">expression の operation</param>
    /// <param name="expression">分類する expression</param>
    /// <returns>違反 primitive 名</returns>
    internal static string? ExpressionPrimitive(
        IOperation? operation,
        ExpressionSyntax expression) =>
        operation switch
        {
            IAddressOfOperation => "address-of",
            _ when expression.IsKind(
                SyntaxKind.PointerIndirectionExpression) =>
                "pointer-indirection",
            _ when expression.IsKind(
                SyntaxKind.PointerMemberAccessExpression) =>
                "pointer-member-access",
            _ => null,
        };

    /// <summary>keyword token primitive の解決</summary>
    /// <param name="token">分類する keyword token</param>
    /// <returns>違反 primitive 名</returns>
    internal static string? KeywordPrimitive(SyntaxToken token) =>
        token.Kind() switch
        {
            SyntaxKind.UnsafeKeyword => "unsafe",
            SyntaxKind.MakeRefKeyword => "__makeref",
            SyntaxKind.RefValueKeyword => "__refvalue",
            SyntaxKind.ArgListKeyword => "__arglist",
            _ => null,
        };
}
