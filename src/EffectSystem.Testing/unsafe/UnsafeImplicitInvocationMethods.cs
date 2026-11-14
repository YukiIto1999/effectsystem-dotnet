using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Testing.Unsafe;

/// <summary>operation が暗黙に呼び出す method の解決</summary>
internal static class UnsafeImplicitInvocationMethods
{
    /// <summary>operation が暗黙に呼び出す method の列挙</summary>
    /// <param name="operation">判定する semantic operation</param>
    /// <returns>operator または accessor の method symbol</returns>
    internal static IEnumerable<IMethodSymbol> Resolve(IOperation? operation) =>
        operation switch
        {
            IBinaryOperation { OperatorMethod: not null } binary => [binary.OperatorMethod],
            IUnaryOperation { OperatorMethod: not null } unary => [unary.OperatorMethod],
            ICompoundAssignmentOperation { OperatorMethod: not null } compound =>
            [
                compound.OperatorMethod,
            ],
            IIncrementOrDecrementOperation { OperatorMethod: not null } increment =>
            [
                increment.OperatorMethod,
            ],
            IConversionOperation { OperatorMethod: not null } conversion =>
            [
                conversion.OperatorMethod,
            ],
            IPropertyReferenceOperation property => PropertyAccessors(property),
            IEventAssignmentOperation
            {
                EventReference: IEventReferenceOperation eventReference,
            } eventAssignment => OptionalMethods(
                eventAssignment.Adds
                    ? eventReference.Event.AddMethod
                    : eventReference.Event.RemoveMethod
            ),
            _ => [],
        };

    /// <summary>property operation が暗黙に呼び出す accessor の列挙</summary>
    /// <param name="property">判定する property reference</param>
    /// <returns>read または write に対応する accessor method</returns>
    private static IEnumerable<IMethodSymbol> PropertyAccessors(
        IPropertyReferenceOperation property
    ) =>
        property.Parent switch
        {
            ISimpleAssignmentOperation assignment
                when ReferenceEquals(assignment.Target, property) => OptionalMethods(
                property.Property.SetMethod
            ),
            ICompoundAssignmentOperation assignment
                when ReferenceEquals(assignment.Target, property) => OptionalMethods(
                property.Property.GetMethod,
                property.Property.SetMethod
            ),
            ICoalesceAssignmentOperation assignment
                when ReferenceEquals(assignment.Target, property) => OptionalMethods(
                property.Property.GetMethod,
                property.Property.SetMethod
            ),
            IIncrementOrDecrementOperation increment
                when ReferenceEquals(increment.Target, property) => OptionalMethods(
                property.Property.GetMethod,
                property.Property.SetMethod
            ),
            _ => OptionalMethods(property.Property.GetMethod),
        };

    /// <summary>null を除いた method symbol の列挙</summary>
    /// <param name="methods">候補となる method symbols</param>
    /// <returns>null を含まない method symbol 列</returns>
    private static IEnumerable<IMethodSymbol> OptionalMethods(params IMethodSymbol?[] methods) =>
        methods.OfType<IMethodSymbol>();
}
