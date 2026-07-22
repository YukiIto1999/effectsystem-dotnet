using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Reflection;

/// <summary>CSharp dynamic runtime binding の終端規則</summary>
internal static class DynamicBindingTerminationRule
{
    /// <summary>dynamic runtime binding operation の列挙</summary>
    /// <param name="root">走査する構文木 root</param>
    /// <param name="model">operation を解決する semantic model</param>
    /// <returns>dynamic operation 式と primitive 名</returns>
    internal static IEnumerable<(ExpressionSyntax Expression, string Primitive)> Operations(
        SyntaxNode root,
        SemanticModel model)
    {
        foreach (var expression in root.DescendantNodes().OfType<ExpressionSyntax>())
        {
            var operation = model.GetOperation(expression);
            var primitive = operation switch
            {
                IDynamicInvocationOperation => "CSharp.dynamic invocation",
                IDynamicMemberReferenceOperation
                    when !PureCoreExpressionReferences.IsDirectInvocationCallee(expression) =>
                    "CSharp.dynamic member reference",
                IDynamicIndexerAccessOperation => "CSharp.dynamic indexer access",
                IDynamicObjectCreationOperation => "CSharp.dynamic object creation",
                IBinaryOperation binary
                    when IsDynamic(binary.LeftOperand.Type) ||
                         IsDynamic(binary.RightOperand.Type) =>
                    "CSharp.dynamic binary operation",
                IUnaryOperation unary when IsDynamic(unary.Operand.Type) =>
                    "CSharp.dynamic unary operation",
                IConversionOperation conversion when IsDynamic(conversion.Operand.Type) =>
                    "CSharp.dynamic conversion",
                IIncrementOrDecrementOperation increment when IsDynamic(increment.Target.Type) =>
                    "CSharp.dynamic increment or decrement",
                ICompoundAssignmentOperation compound
                    when IsDynamic(compound.Target.Type) || IsDynamic(compound.Value.Type) =>
                    "CSharp.dynamic compound assignment",
                _ => null,
            };

            if (primitive is not null)
                yield return (expression, primitive);
        }
    }

    /// <summary>dynamic 型の判定</summary>
    /// <param name="type">判定する operation 型</param>
    /// <returns>dynamic 型なら true</returns>
    private static bool IsDynamic(ITypeSymbol? type) =>
        type?.TypeKind == TypeKind.Dynamic;
}
