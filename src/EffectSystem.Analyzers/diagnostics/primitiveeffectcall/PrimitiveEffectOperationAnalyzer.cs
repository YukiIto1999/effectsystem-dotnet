using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;
using static EffectSystem.Analyzers.Facts.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>原始効果操作の解析入口</summary>
/// <param name="rule">原始効果診断の記述子</param>
/// <param name="mutableGlobals">可変グローバル解析の compilation 状態</param>
internal sealed class PrimitiveEffectOperationAnalyzer(
    DiagnosticDescriptor rule, MutableGlobalCompilationState mutableGlobals)
{
    /// <summary>原始効果に分類されるメソッド呼出しの検査</summary>
    /// <param name="context">invocation operation の解析文脈</param>
    internal void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (IsPureCore(NamespaceOf(context)) &&
            PrimitiveEffectClassifier.TryClassifyMethod(
                invocation.TargetMethod, invocation.Instance?.Type, out var description))
            Report(context, invocation.Syntax.GetLocation(), description);
    }

    /// <summary>原始効果メソッドの method group 参照検査</summary>
    /// <param name="context">method reference operation の解析文脈</param>
    internal void AnalyzeMethodReference(OperationAnalysisContext context)
    {
        var reference = (IMethodReferenceOperation)context.Operation;
        if (IsPureCore(NamespaceOf(context)) &&
            PrimitiveEffectClassifier.TryClassifyMethod(
                reference.Method, reference.Instance?.Type, out var description))
            Report(context, reference.Syntax.GetLocation(), description);
    }

    /// <summary>property 参照に含まれる原始効果の検査</summary>
    /// <param name="context">property reference operation の解析文脈</param>
    internal void AnalyzePropertyReference(OperationAnalysisContext context)
    {
        if (!IsPureCore(NamespaceOf(context)))
            return;
        var reference = (IPropertyReferenceOperation)context.Operation;
        var property = reference.Property;
        if (IsPureCoreDurablePropertyDeclaration(property, context.CancellationToken))
            return;
        if (PrimitiveEffectClassifier.TryClassifyProperty(property, out var description))
        {
            Report(context, reference.Syntax.GetLocation(), description);
            return;
        }
        if (property.IsStatic &&
            property.SetMethod is null &&
            IsKnownMutableGlobalType(property.Type) &&
            HasStablePropertyStorage(property))
        {
            mutableGlobals.Record(property, reference.Syntax.GetLocation(),
                IsMutableGlobalMutation(reference) ||
                property.DeclaredAccessibility != Accessibility.Private);
        }
    }

    /// <summary>static field に保持された可変 global 状態の検査</summary>
    /// <param name="context">field reference operation の解析文脈</param>
    internal void AnalyzeFieldReference(OperationAnalysisContext context)
    {
        var reference = (IFieldReferenceOperation)context.Operation;
        var field = reference.Field;
        if (!IsPureCore(NamespaceOf(context)) || !field.IsStatic || field.IsConst)
            return;
        if (IsPureCoreDurableFieldDeclaration(field))
            return;
        if (field.IsReadOnly)
        {
            if (IsKnownMutableGlobalType(field.Type))
            {
                mutableGlobals.Record(field, reference.Syntax.GetLocation(),
                    IsMutableGlobalMutation(reference) ||
                    field.DeclaredAccessibility != Accessibility.Private);
            }
            return;
        }
        var description = field.ContainingType.ToDisplayString() + "." + field.Name;
        Report(context, reference.Syntax.GetLocation(), description);
    }

    /// <summary>static event の購読状態を変える操作の検査</summary>
    /// <param name="context">event assignment operation の解析文脈</param>
    internal void AnalyzeEventAssignment(OperationAnalysisContext context)
    {
        if (!IsPureCore(NamespaceOf(context)))
            return;

        var assignment = (IEventAssignmentOperation)context.Operation;
        if (assignment.EventReference is not IEventReferenceOperation { Event: { IsStatic: true } @event })
            return;

        var description = @event.ContainingType.ToDisplayString() + "." + @event.Name;
        Report(context, assignment.Syntax.GetLocation(), description);
    }

    /// <summary>外部資源を取得する object creation の検査</summary>
    /// <param name="context">object creation operation の解析文脈</param>
    internal void AnalyzeObjectCreation(OperationAnalysisContext context)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        if (!IsPureCore(NamespaceOf(context)) ||
            !PrimitiveEffectClassifier.IsPrimitiveEffectConstruction(creation))
        {
            return;
        }

        Report(context, creation.Syntax.GetLocation(), "new " + creation.Type!.ToDisplayString() + "()");
    }

    /// <summary>原始効果の使用位置への診断追加</summary>
    /// <param name="context">診断を追加する解析文脈</param>
    /// <param name="location">原始効果の使用位置</param>
    /// <param name="description">診断に表示する操作名</param>
    private void Report(OperationAnalysisContext context, Location location, string description) =>
        context.ReportDiagnostic(Diagnostic.Create(rule, location, description));
}
