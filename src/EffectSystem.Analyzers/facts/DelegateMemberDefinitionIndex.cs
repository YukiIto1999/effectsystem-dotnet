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
    /// <param name="operation">initializer または assignment operation</param>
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
                IOperation target = assignment.Target;
                while (target is IConversionOperation conversion)
                    target = conversion.Operand;
                if (
                    target is IFieldReferenceOperation
                    {
                        Field.Type.TypeKind: TypeKind.Delegate,
                    } fieldTarget
                )
                {
                    AddDefinition(fieldTarget.Field, assignment.Value);
                }
                else if (
                    target is IPropertyReferenceOperation
                    {
                        Property.Type.TypeKind: TypeKind.Delegate,
                    } propertyTarget
                )
                {
                    AddDefinition(propertyTarget.Property, assignment.Value);
                }
                break;
        }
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
