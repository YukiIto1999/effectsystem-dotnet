using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Testing.Scanning;

/// <summary>終端規則が検査する source 参照式の列挙</summary>
internal static class PureCoreExpressionReferences
{
    /// <summary>invocation 参照の列挙</summary>
    /// <param name="root">走査する構文木 root</param>
    /// <param name="model">nameof を識別する semantic model</param>
    /// <returns>invocation と method group の参照候補</returns>
    internal static IEnumerable<ExpressionSyntax> Enumerate(SyntaxNode root, SemanticModel model)
    {
        foreach (var expression in root.DescendantNodes().OfType<ExpressionSyntax>())
        {
            if (expression is InvocationExpressionSyntax)
            {
                yield return expression;
                continue;
            }

            if (expression is MemberAccessExpressionSyntax memberAccess)
            {
                if (!IsDirectInvocationCallee(memberAccess) && !IsWithinNameOf(memberAccess, model))
                {
                    yield return memberAccess;
                }

                continue;
            }

            if (
                expression is IdentifierNameSyntax identifier
                && identifier.Parent is not MemberAccessExpressionSyntax
                && identifier.Parent is not MemberBindingExpressionSyntax
                && !IsDirectInvocationCallee(identifier)
                && !IsWithinNameOf(identifier, model)
            )
            {
                yield return identifier;
            }
        }
    }

    /// <summary>直接 invocation の callee 判定</summary>
    /// <param name="expression">判定する参照式</param>
    /// <returns>同じ invocation の callee なら true</returns>
    internal static bool IsDirectInvocationCallee(ExpressionSyntax expression) =>
        expression.Parent is InvocationExpressionSyntax invocation
        && invocation.Expression == expression;

    /// <summary>semantic nameof 引数内の参照判定</summary>
    /// <param name="node">判定する構文 node</param>
    /// <param name="model">nameof を識別する semantic model</param>
    /// <returns>INameOfOperation の引数内なら true</returns>
    internal static bool IsWithinNameOf(SyntaxNode node, SemanticModel model) =>
        node.Ancestors()
            .OfType<InvocationExpressionSyntax>()
            .Any(invocation =>
                model.GetOperation(invocation) is INameOfOperation
                && invocation.ArgumentList.Span.Contains(node.Span)
            );
}
