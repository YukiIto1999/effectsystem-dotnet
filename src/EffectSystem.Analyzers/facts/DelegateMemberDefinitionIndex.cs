using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts;

/// <summary>delegate メンバの全定義値索引</summary>
internal sealed class DelegateMemberDefinitionIndex
{
    /// <summary>delegate member の全書込値索引</summary>
    private readonly ConcurrentDictionary<ISymbol, ConcurrentQueue<IOperation>> _definitions = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>delegate member へ書き込まれる値の記録</summary>
    /// <param name="operation">initializer・単純代入・合体代入の operation</param>
    internal void RecordDefinition(IOperation operation)
    {
        switch (operation)
        {
            case IFieldInitializerOperation fieldInitializer:
                foreach (var field in fieldInitializer.InitializedFields)
                    AddDefinition(field, fieldInitializer.Value);
                break;
            case IPropertyInitializerOperation propertyInitializer:
                foreach (var property in propertyInitializer.InitializedProperties)
                    AddDefinition(property, propertyInitializer.Value);
                break;
            case ISimpleAssignmentOperation assignment:
                RecordAssignment(assignment.Target, assignment.Value);
                break;
            case ICoalesceAssignmentOperation coalescing:
                RecordAssignment(coalescing.Target, coalescing.Value);
                break;
        }
    }

    /// <summary>代入先が delegate 型の field か property である場合のその member</summary>
    /// <param name="assignmentTarget">代入先</param>
    /// <returns>組み込みの変換を外した代入先が delegate 型の field か property なら定義値を記録する member で他は <c>null</c></returns>
    internal static ISymbol? DelegateMemberOf(IOperation assignmentTarget)
    {
        var target = assignmentTarget;
        while (target is IConversionOperation conversion)
            target = conversion.Operand;

        return target switch
        {
            IFieldReferenceOperation { Field.Type.TypeKind: TypeKind.Delegate } field =>
                field.Field,
            IPropertyReferenceOperation { Property.Type.TypeKind: TypeKind.Delegate } property =>
                property.Property,
            _ => null,
        };
    }

    /// <summary>delegate 型の field か property への代入が書き込む値の記録</summary>
    /// <param name="assignmentTarget">代入先</param>
    /// <param name="value">代入する値。合体代入では代入先が null の場合だけ書き込む右辺で、代入先に残る既存の定義値と並ぶ</param>
    private void RecordAssignment(IOperation assignmentTarget, IOperation value)
    {
        if (DelegateMemberOf(assignmentTarget) is { } member)
            AddDefinition(member, value);
    }

    /// <summary>member に記録された全定義値の取得</summary>
    /// <param name="member">定義値を取得する member</param>
    /// <param name="values">記録済み定義値の格納先</param>
    /// <returns>定義値が記録されていれば true</returns>
    internal bool TryGetDefinitions(ISymbol member, out ConcurrentQueue<IOperation> values) =>
        _definitions.TryGetValue(member, out values);

    /// <summary>member 索引への定義値追加</summary>
    /// <param name="member">値が代入される member</param>
    /// <param name="value">代入される delegate 値</param>
    internal void AddDefinition(ISymbol member, IOperation value) =>
        _definitions.GetOrAdd(member, static _ => new ConcurrentQueue<IOperation>()).Enqueue(value);
}
