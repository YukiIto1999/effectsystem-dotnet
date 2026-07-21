using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using EffectSystem.Analyzers.Facts.StorageMutability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts;

/// <summary>永続格納値の可変性判定</summary>
internal static class StorageMutabilityFacts
{
    /// <summary>凍結済み JsonSerializerOptions の発行型を識別する metadata 名</summary>
    internal const string FrozenJsonOptionsMetadataName =
        "TypeModeling.Domain.FrozenJsonOptions";

    /// <summary>閉じた派生集合の属性を識別する metadata 名</summary>
    internal const string ClosedUnionAttributeMetadataName =
        "TypeModeling.Domain.ClosedUnionAttribute";

    /// <summary>凍結 factory を initializer に使う static 発行元の記録</summary>
    /// <param name="operation">検査する initializer operation</param>
    /// <param name="jsonSerializerOptionsType">JsonSerializerOptions の型シンボル</param>
    /// <param name="frozenJsonOptionsMethods">許可された凍結 factory 群</param>
    /// <param name="publishers">確認済み発行元の格納先</param>
    internal static void RecordFrozenJsonOptionsPublisher(
        IOperation operation,
        INamedTypeSymbol? jsonSerializerOptionsType,
        ImmutableArray<IMethodSymbol> frozenJsonOptionsMethods,
        ConcurrentDictionary<ISymbol, byte> publishers) =>
        FrozenJsonOptionsPublisherFacts.Record(
            operation,
            jsonSerializerOptionsType,
            frozenJsonOptionsMethods,
            publishers);

    /// <summary>明示的な accessor 本体を持たない property 宣言の識別</summary>
    /// <param name="property">検査する property</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>compiler が格納を生成する property なら true</returns>
    internal static bool IsAutoProperty(
        IPropertySymbol property,
        CancellationToken cancellationToken) =>
        DurableStorageDeclarationFacts.IsAutoProperty(
            property,
            cancellationToken);

    /// <summary>field-backed durable storage を生成する property 宣言の識別</summary>
    /// <param name="property">検査する property</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>永続格納を持つ property なら true</returns>
    internal static bool IsDurableAutoProperty(
        IPropertySymbol property,
        CancellationToken cancellationToken) =>
        DurableStorageDeclarationFacts.IsDurableAutoProperty(
            property,
            cancellationToken);

    /// <summary>capture による格納を生み得る primary constructor 引数の識別</summary>
    /// <param name="parameter">検査する constructor 引数</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>record 以外の primary constructor 引数なら true</returns>
    internal static bool IsClassPrimaryConstructorParameter(
        IParameterSymbol parameter,
        CancellationToken cancellationToken) =>
        DurableStorageDeclarationFacts.IsClassPrimaryConstructorParameter(
            parameter,
            cancellationToken);

    /// <summary>永続格納に安全な再帰的不変型の識別</summary>
    /// <param name="type">不変性を調べる型</param>
    /// <returns>公開後の instance 状態が変化しない型なら true</returns>
    internal static bool IsImmutableInstanceFieldType(ITypeSymbol type) =>
        ImmutableStorageTypeFacts.IsImmutableInstanceFieldType(type);

    /// <summary>探索履歴を共有する再帰的不変型の識別</summary>
    /// <param name="type">現在の検査対象型</param>
    /// <param name="visited">探索済み型の集合</param>
    /// <returns>公開後の instance 状態が変化しない型なら true</returns>
    internal static bool IsImmutableInstanceFieldType(
        ITypeSymbol type,
        HashSet<ITypeSymbol> visited) =>
        ImmutableStorageTypeFacts.IsImmutableInstanceFieldType(
            type,
            visited);

    /// <summary>閉じた派生集合として宣言された型の識別</summary>
    /// <param name="type">属性を調べる型</param>
    /// <returns>閉集合属性を持つ型なら true</returns>
    internal static bool IsClosedUnionType(INamedTypeSymbol type) =>
        ImmutableStorageTypeFacts.IsClosedUnionType(type);

    /// <summary>状態を公開後に変更しない framework 型の識別</summary>
    /// <param name="type">分類する framework 型</param>
    /// <returns>既知の不変型なら true</returns>
    internal static bool IsKnownImmutableFrameworkType(
        INamedTypeSymbol type) =>
        ImmutableStorageTypeFacts.IsKnownImmutableFrameworkType(type);

    /// <summary>継承列を含む instance field 群の不変性検査</summary>
    /// <param name="type">格納構造を調べる型</param>
    /// <param name="visited">探索済み型の集合</param>
    /// <returns>全 instance 格納が不変なら true</returns>
    internal static bool HasImmutableInstanceStorage(
        INamedTypeSymbol type,
        HashSet<ITypeSymbol> visited) =>
        ImmutableStorageTypeFacts.HasImmutableInstanceStorage(
            type,
            visited);

    /// <summary>要素型を固定する immutable collection 型の識別</summary>
    /// <param name="type">分類する collection 型</param>
    /// <returns>既知の immutable collection 型なら true</returns>
    internal static bool IsImmutableCollectionType(
        INamedTypeSymbol type) =>
        ImmutableStorageTypeFacts.IsImmutableCollectionType(type);

    /// <summary>公開後も状態変更できる framework storage 型の識別</summary>
    /// <param name="type">分類する格納型</param>
    /// <returns>既知の可変型なら true</returns>
    internal static bool IsKnownMutableGlobalType(ITypeSymbol type) =>
        MutableGlobalStorageFacts.IsKnownMutableGlobalType(type);

    /// <summary>可変状態を保持し得る field 格納違反の識別</summary>
    /// <param name="field">検査する field</param>
    /// <param name="frozenJsonOptionsPublishers">凍結済み発行元の集合</param>
    /// <returns>可変な永続格納なら true</returns>
    internal static bool IsMutableDurableField(
        IFieldSymbol field,
        IReadOnlyDictionary<ISymbol, byte> frozenJsonOptionsPublishers) =>
        DurableStorageCandidateFacts.IsMutableDurableField(
            field,
            frozenJsonOptionsPublishers);

    /// <summary>可変状態を保持し得る property 格納違反の識別</summary>
    /// <param name="property">検査する property</param>
    /// <param name="frozenJsonOptionsPublishers">凍結済み発行元の集合</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>可変な永続格納なら true</returns>
    internal static bool IsMutableDurableProperty(
        IPropertySymbol property,
        IReadOnlyDictionary<ISymbol, byte> frozenJsonOptionsPublishers,
        CancellationToken cancellationToken) =>
        DurableStorageCandidateFacts.IsMutableDurableProperty(
            property,
            frozenJsonOptionsPublishers,
            cancellationToken);

    /// <summary>再購読可能な event 格納の識別</summary>
    /// <param name="event">検査する event</param>
    /// <returns>利用者が宣言した event なら true</returns>
    internal static bool IsMutableDurableEvent(IEventSymbol @event) =>
        DurableStorageCandidateFacts.IsMutableDurableEvent(@event);

    /// <summary>primary constructor capture への書込違反の識別</summary>
    /// <param name="reference">検査する constructor 引数参照</param>
    /// <param name="containingSymbol">参照を含むシンボル</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>永続 capture への書込なら true</returns>
    internal static bool IsMutablePrimaryConstructorCapture(
        IParameterReferenceOperation reference,
        ISymbol containingSymbol,
        CancellationToken cancellationToken) =>
        DurableStorageCandidateFacts.IsMutablePrimaryConstructorCapture(
            reference,
            containingSymbol,
            cancellationToken);

    /// <summary>更新 API を公開する immutable collection builder の識別</summary>
    /// <param name="type">分類する named type</param>
    /// <returns>既知の builder 型なら true</returns>
    internal static bool IsImmutableCollectionBuilderType(
        INamedTypeSymbol type) =>
        MutableGlobalStorageFacts.IsImmutableCollectionBuilderType(type);

    /// <summary>純粋核で宣言された source field の識別</summary>
    /// <param name="field">所属を調べる field</param>
    /// <returns>純粋核にある source field なら true</returns>
    internal static bool IsPureCoreDurableFieldDeclaration(
        IFieldSymbol field) =>
        DurableStorageDeclarationFacts
            .IsPureCoreDurableFieldDeclaration(field);

    /// <summary>純粋核で永続格納を持つ source property の識別</summary>
    /// <param name="property">所属を調べる property</param>
    /// <param name="cancellationToken">構文取得の中断通知</param>
    /// <returns>純粋核にある永続 property なら true</returns>
    internal static bool IsPureCoreDurablePropertyDeclaration(
        IPropertySymbol property,
        CancellationToken cancellationToken) =>
        DurableStorageDeclarationFacts
            .IsPureCoreDurablePropertyDeclaration(
                property,
                cancellationToken);

    /// <summary>解析間で同じ property storage を参照できる宣言形の識別</summary>
    /// <param name="property">格納形を調べる property</param>
    /// <returns>安定した格納先を持つなら true</returns>
    internal static bool HasStablePropertyStorage(
        IPropertySymbol property) =>
        DurableStorageDeclarationFacts.HasStablePropertyStorage(property);

    /// <summary>static 参照から状態を書き換える operation の識別</summary>
    /// <param name="reference">格納値を指す operation</param>
    /// <returns>参照先を変更する使用なら true</returns>
    internal static bool IsMutableGlobalMutation(IOperation reference) =>
        MutableGlobalStorageFacts.IsMutableGlobalMutation(reference);
}
