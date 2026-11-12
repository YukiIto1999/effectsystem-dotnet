using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;
using static EffectSystem.Analyzers.Facts.StorageMutability.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>副作用を直接実行する操作の分類と診断</summary>
/// <param name="rule">副作用の直接実行に対する診断規則</param>
/// <param name="mutableGlobals">可変グローバル解析の compilation 状態</param>
internal sealed class PrimitiveEffectOperationAnalyzer(
    DiagnosticDescriptor rule, MutableGlobalCompilationState mutableGlobals)
{
    /// <summary>副作用を直接実行するメソッド呼び出しかの検査</summary>
    /// <param name="context">invocation operation の解析文脈</param>
    internal void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (IsPureCore(NamespaceOf(context)) &&
            PrimitiveEffectClassifier.TryClassifyMethod(
                invocation.TargetMethod, invocation.Instance?.Type, out var description) &&
            !IsDeadlineOwnedInvocation(context.ContainingSymbol, invocation))
            Report(context, invocation.Syntax.GetLocation(), description);
    }

    /// <summary>副作用を直接実行するメソッドの参照かの検査</summary>
    /// <param name="context">method reference operation の解析文脈</param>
    internal void AnalyzeMethodReference(OperationAnalysisContext context)
    {
        var reference = (IMethodReferenceOperation)context.Operation;
        if (IsPureCore(NamespaceOf(context)) &&
            PrimitiveEffectClassifier.TryClassifyMethod(
                reference.Method, reference.Instance?.Type, out var description))
            Report(context, reference.Syntax.GetLocation(), description);
    }

    /// <summary>副作用を伴うプロパティ参照かの検査</summary>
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

    /// <summary>期限の実行所有者に限定した時刻操作の許可判定</summary>
    /// <param name="symbol">呼び出しを直接含む宣言</param>
    /// <param name="invocation">呼び出す時刻操作</param>
    /// <returns>所有者の固定された操作との一致</returns>
    private static bool IsDeadlineOwnedInvocation(ISymbol symbol, IInvocationOperation invocation)
    {
        if (symbol is not IMethodSymbol owner ||
            !IsEffectSystemDefinitionSymbol(owner) ||
            owner.Arity != 0)
        {
            return false;
        }

        for (var parent = invocation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IAnonymousFunctionOperation or ILocalFunctionOperation)
                return false;
        }

        var target = invocation.TargetMethod;
        var ownerType = owner.ContainingType.ToDisplayString();
        var targetType = target.ContainingType.ToDisplayString();
        if (ownerType == "EffectSystem.Domain.Deadline" &&
            targetType == "System.TimeProvider" &&
            target.Name == "GetUtcNow" &&
            target.Parameters.Length == 0)
        {
            return (owner is { Name: "FromBudget", IsStatic: true, Parameters.Length: 2 } &&
                    owner.Parameters[0].Type.ToDisplayString() == "System.TimeProvider" &&
                    owner.Parameters[1].Type.ToDisplayString() == "System.TimeSpan" &&
                    owner.ReturnType.ToDisplayString() == "EffectSystem.Domain.Deadline") ||
                (owner is { Name: "Remaining", IsStatic: false, Parameters.Length: 1 } &&
                    owner.Parameters[0].Type.ToDisplayString() == "System.TimeProvider" &&
                    owner.ReturnType.ToDisplayString() == "System.TimeSpan");
        }

        if (ownerType != "EffectSystem.Domain.DeadlineCancellation")
            return false;

        return (owner is { MethodKind: MethodKind.Constructor, Parameters.Length: 2 } &&
                owner.Parameters[0].Type.ToDisplayString() == "EffectSystem.Domain.Deadline" &&
                owner.Parameters[1].Type.ToDisplayString() == "System.TimeProvider" &&
                targetType == "System.TimeProvider" && target.Name == "CreateTimer") ||
            (owner is { Name: "RearmOnce", IsStatic: false, ReturnsVoid: true, Parameters.Length: 0 } &&
                targetType == "System.Threading.ITimer" && target.Name == "Change");
    }

    /// <summary>副作用を直接実行する操作の位置への診断の追加</summary>
    /// <param name="context">診断を追加する解析文脈</param>
    /// <param name="location">副作用を直接実行する操作の位置</param>
    /// <param name="description">診断に表示する操作名</param>
    private void Report(OperationAnalysisContext context, Location location, string description) =>
        context.ReportDiagnostic(Diagnostic.Create(rule, location, description));
}
