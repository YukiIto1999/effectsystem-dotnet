using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EffectSystem.Testing.Reflection;

/// <summary>runtime reflection invocation の receiver 規則</summary>
/// <remarks>
/// Delegate や invoker や function pointer を作る factory と metadata 取得は実行しないため対象外
/// </remarks>
internal static class ReflectionTerminationRule
{
    /// <summary>参照式からの receiver 宣言型解決</summary>
    /// <param name="reference">method を参照する式</param>
    /// <param name="model">receiver 型を解決する semantic model</param>
    /// <param name="method">参照先 method</param>
    /// <returns>構文上の receiver 宣言型</returns>
    internal static ITypeSymbol ReceiverDeclaredType(
        ExpressionSyntax reference,
        SemanticModel model,
        IMethodSymbol method
    )
    {
        var receiver = reference switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } =>
                member.Expression,
            MemberAccessExpressionSyntax member => member.Expression,
            _ => null,
        };

        if (receiver is null)
            return method.ContainingType;

        return model.GetTypeInfo(receiver).Type
            ?? model.GetSymbolInfo(receiver).Symbol as ITypeSymbol
            ?? method.ContainingType;
    }

    /// <summary>reflection invocation API の判定</summary>
    /// <param name="method">参照先 method</param>
    /// <param name="receiverType">構文上の receiver 宣言型</param>
    /// <param name="symbols">reflection receiver symbols</param>
    /// <returns>reflected member を実行する invoke family なら true</returns>
    internal static bool IsInvocationApi(
        IMethodSymbol method,
        ITypeSymbol receiverType,
        ReflectionTerminationSymbols symbols
    )
    {
        var name = method.Name;
        return (
                IsOrDerivedFrom(receiverType, symbols.MethodBase)
                && name.StartsWith("Invoke", StringComparison.Ordinal)
            )
            || (
                IsOrDerivedFrom(receiverType, symbols.MethodInvoker)
                && name.StartsWith("Invoke", StringComparison.Ordinal)
            )
            || (
                IsOrDerivedFrom(receiverType, symbols.ConstructorInvoker)
                && name.StartsWith("Invoke", StringComparison.Ordinal)
            )
            || (
                IsOrDerivedFrom(receiverType, symbols.IReflect)
                && name.StartsWith("Invoke", StringComparison.Ordinal)
            )
            || (
                IsOrDerivedFrom(receiverType, symbols.PropertyInfo)
                && (
                    name.StartsWith("GetValue", StringComparison.Ordinal)
                    || name.StartsWith("SetValue", StringComparison.Ordinal)
                )
            )
            || (
                IsOrDerivedFrom(receiverType, symbols.FieldInfo)
                && (
                    name.StartsWith("GetValue", StringComparison.Ordinal)
                    || name.StartsWith("SetValue", StringComparison.Ordinal)
                )
            )
            || (
                IsOrDerivedFrom(receiverType, symbols.EventInfo)
                && (
                    name.StartsWith("AddEventHandler", StringComparison.Ordinal)
                    || name.StartsWith("RemoveEventHandler", StringComparison.Ordinal)
                )
            )
            || (
                IsOrDerivedFrom(receiverType, symbols.Activator)
                && name.StartsWith("CreateInstance", StringComparison.Ordinal)
            )
            || (
                IsOrDerivedFrom(receiverType, symbols.TypeDescriptor)
                && name.StartsWith("CreateInstance", StringComparison.Ordinal)
            )
            || (
                IsOrDerivedFrom(receiverType, symbols.Type)
                && name.StartsWith("InvokeMember", StringComparison.Ordinal)
            )
            || (
                IsOrDerivedFrom(receiverType, symbols.Delegate)
                && name.StartsWith("DynamicInvoke", StringComparison.Ordinal)
            );
    }

    /// <summary>receiver 型の派生関係判定</summary>
    /// <param name="type">判定する receiver 型</param>
    /// <param name="expected">規則を所有する receiver 型</param>
    /// <returns>base または interface または型制約で到達できるなら true</returns>
    private static bool IsOrDerivedFrom(ITypeSymbol? type, INamedTypeSymbol expected) =>
        IsOrDerivedFrom(type, expected, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>訪問済み集合を用いる receiver 型の派生関係判定</summary>
    /// <param name="type">判定する receiver 型</param>
    /// <param name="expected">規則を所有する receiver 型</param>
    /// <param name="visited">再帰済み型の集合</param>
    /// <returns>base または interface または型制約で到達できるなら true</returns>
    private static bool IsOrDerivedFrom(
        ITypeSymbol? type,
        INamedTypeSymbol expected,
        ISet<ITypeSymbol> visited
    )
    {
        if (type is null || !visited.Add(type))
            return false;

        if (type is ITypeParameterSymbol typeParameter)
        {
            return typeParameter.ConstraintTypes.Any(constraint =>
                IsOrDerivedFrom(constraint, expected, visited)
            );
        }

        for (
            var current = type as INamedTypeSymbol;
            current is not null;
            current = current.BaseType
        )
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, expected))
                return true;
        }

        if (type is INamedTypeSymbol named)
        {
            return named.AllInterfaces.Any(implementedInterface =>
                SymbolEqualityComparer.Default.Equals(
                    implementedInterface.OriginalDefinition,
                    expected
                )
            );
        }

        return false;
    }
}
