using System;
using System.Collections.Generic;
using System.Threading;
using EffectSystem.Analyzers.Facts.RequirementType;
using EffectSystem.Analyzers.Facts.StorageMutability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;
using static EffectSystem.Analyzers.Facts.EffectDelegateFacts;
using static EffectSystem.Analyzers.Facts.RequirementType.RequirementTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.MutableDurableStorage;

/// <summary>可変な永続格納候補の判定</summary>
internal static class DurableStorageCandidateFacts
{
    /// <summary>可変状態を保持し得る field 格納違反の識別</summary>
    /// <param name="field">検査する field</param>
    /// <param name="frozenJsonOptionsPublishers">凍結済み発行元の集合</param>
    /// <returns>可変な永続格納なら true</returns>
    internal static bool IsMutableDurableField(
        IFieldSymbol field,
        IReadOnlyDictionary<ISymbol, byte> frozenJsonOptionsPublishers) =>
        !field.IsImplicitlyDeclared &&
        !field.IsConst &&
        !IsDeadlineLifecycleState(field) &&
        (!field.IsReadOnly ||
         (field.IsStatic &&
          !ImmutableStorageTypeFacts.IsImmutableInstanceFieldType(field.Type) &&
          !frozenJsonOptionsPublishers.ContainsKey(field)));

    /// <summary>期限通知の完了まで所有する可変状態の識別</summary>
    /// <param name="field">検査する格納宣言</param>
    /// <returns>期限所有者の非公開ライフサイクル状態との一致</returns>
    private static bool IsDeadlineLifecycleState(IFieldSymbol field) =>
        IsEffectSystemDefinitionSymbol(field) &&
        field.ContainingType.ToDisplayString() == "EffectSystem.Domain.DeadlineCancellation" &&
        field is
        {
            IsReadOnly: false,
            IsStatic: false,
            DeclaredAccessibility: Accessibility.Private,
        } &&
        (field.Name switch
        {
            "_disposed" or "_expired" or "_notified" or "_rearming" or "_rearmRequested" =>
                field.Type.SpecialType == SpecialType.System_Boolean,
            "_notificationCompletion" =>
                field.Type.ToDisplayString() == "System.Threading.Tasks.Task",
            "_failure" =>
                field.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString() ==
                    "System.Exception",
            "_rearmStopped" =>
                field.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString() ==
                    "System.Threading.Tasks.TaskCompletionSource",
            _ => false,
        });

    /// <summary>可変状態を保持し得る property 格納違反の識別</summary>
    /// <param name="property">検査する property</param>
    /// <param name="frozenJsonOptionsPublishers">凍結済み発行元の集合</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>可変な永続格納なら true</returns>
    internal static bool IsMutableDurableProperty(
        IPropertySymbol property,
        IReadOnlyDictionary<ISymbol, byte> frozenJsonOptionsPublishers,
        CancellationToken cancellationToken) =>
        DurableStorageDeclarationFacts.IsDurableAutoProperty(
            property,
            cancellationToken) &&
        ((property.SetMethod is not null &&
          !property.SetMethod.IsInitOnly) ||
         (property.IsStatic &&
          !ImmutableStorageTypeFacts.IsImmutableInstanceFieldType(
              property.Type) &&
          !frozenJsonOptionsPublishers.ContainsKey(property)));

    /// <summary>利用者が宣言した event 格納違反の識別</summary>
    /// <param name="event">検査する event</param>
    /// <returns>明示宣言された event なら true</returns>
    internal static bool IsMutableDurableEvent(IEventSymbol @event) =>
        !@event.IsImplicitlyDeclared;

    /// <summary>primary constructor capture への書込違反の識別</summary>
    /// <param name="reference">検査する constructor 引数参照</param>
    /// <param name="containingSymbol">参照を含むシンボル</param>
    /// <param name="classifier">compilation 固有の契約 classifier</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>解析対象 capture への書込なら true</returns>
    internal static bool IsMutablePrimaryConstructorCapture(
        IParameterReferenceOperation reference,
        ISymbol containingSymbol,
        InterfaceContractClassifier classifier,
        CancellationToken cancellationToken)
    {
        var parameter = reference.Parameter;
        return IsAnalyzedCore(parameter) &&
            IsAnalyzedPrimaryConstructorDefinition(
                parameter,
                cancellationToken) &&
            IsAnalyzedCaptureType(parameter.Type, classifier) &&
            IsPrimaryConstructorParameterWriteTarget(reference) &&
            IsAnalyzedContainingSymbol(parameter, containingSymbol);
    }

    /// <summary>primary constructor capture 規則を適用する名前空間の識別</summary>
    /// <param name="parameter">所属を調べる constructor 引数</param>
    /// <returns>純粋核に属するなら true</returns>
    private static bool IsAnalyzedCore(IParameterSymbol parameter) =>
        IsPureCore(NamespaceOf(parameter));

    /// <summary>解析対象となる source primary constructor 引数の識別</summary>
    /// <param name="parameter">宣言形を調べる constructor 引数</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>EffectSystem アセンブリ以外にある検査対象の宣言なら <c>true</c></returns>
    private static bool IsAnalyzedPrimaryConstructorDefinition(
        IParameterSymbol parameter,
        CancellationToken cancellationToken) =>
        DurableStorageDeclarationFacts.IsClassPrimaryConstructorParameter(
            parameter,
            cancellationToken) &&
        !IsEffectSystemDefinitionSymbol(parameter);

    /// <summary>依存関係を提供する値を除き、プライマリコンストラクターから保持される型の判定</summary>
    /// <param name="type">分類する constructor 引数型</param>
    /// <param name="classifier">compilation 固有の契約 classifier</param>
    /// <returns>永続格納規則の対象型なら true</returns>
    private static bool IsAnalyzedCaptureType(
        ITypeSymbol type,
        InterfaceContractClassifier classifier) =>
        !IsCapabilityContract(type, classifier) &&
        !ContainsEffectShapedDelegate(type);

    /// <summary>constructor 引数参照が状態更新位置にあるかの識別</summary>
    /// <param name="reference">検査する constructor 引数参照</param>
    /// <returns>値を書き換える位置なら true</returns>
    private static bool IsPrimaryConstructorParameterWriteTarget(
        IParameterReferenceOperation reference)
    {
        IOperation target = reference;
        while (target.Parent is
               IParenthesizedOperation or IConversionOperation)
        {
            target = target.Parent;
        }

        return target.Parent switch
        {
            ISimpleAssignmentOperation assignment =>
                ReferenceEquals(assignment.Target, target),
            ICompoundAssignmentOperation assignment =>
                ReferenceEquals(assignment.Target, target),
            ICoalesceAssignmentOperation assignment =>
                ReferenceEquals(assignment.Target, target),
            IIncrementOrDecrementOperation increment =>
                ReferenceEquals(increment.Target, target),
            IArgumentOperation argument =>
                ReferenceEquals(argument.Value, target) &&
                argument.Parameter?.RefKind is RefKind.Ref or RefKind.Out,
            _ => false,
        };
    }

    /// <summary>プライマリコンストラクターを宣言した型の本体に属するシンボルかの判定</summary>
    /// <param name="parameter">所属の基準となる constructor 引数</param>
    /// <param name="containingSymbol">参照を含むシンボル</param>
    /// <returns>診断対象となる型の本体に属する場合は <c>true</c></returns>
    private static bool IsAnalyzedContainingSymbol(
        IParameterSymbol parameter,
        ISymbol containingSymbol) =>
        containingSymbol is not IFieldSymbol and not IPropertySymbol &&
        !SymbolEqualityComparer.Default.Equals(
            containingSymbol,
            parameter.ContainingSymbol);
}
