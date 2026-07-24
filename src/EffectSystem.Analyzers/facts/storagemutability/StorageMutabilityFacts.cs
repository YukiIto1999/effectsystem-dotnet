using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.StorageMutability;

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

    /// <summary>公開後も状態変更できる framework storage 型の識別</summary>
    /// <param name="type">分類する格納型</param>
    /// <returns>既知の可変型なら true</returns>
    internal static bool IsKnownMutableGlobalType(ITypeSymbol type) =>
        MutableGlobalStorageFacts.IsKnownMutableGlobalType(type);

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
