using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>compilation が参照する <c>Deadline</c> 型とその API の symbol 照合</summary>
internal sealed class DeadlineSymbols
{
    /// <summary>EffectSystem が提供する <c>Deadline</c> の metadata 名</summary>
    private const string DeadlineMetadataName = "EffectSystem.Domain.Deadline";

    /// <summary>照合の基準になる <c>Deadline</c> 型</summary>
    private readonly INamedTypeSymbol _deadline;

    /// <summary>解決済みの <c>Deadline</c> 型を保持する照合器</summary>
    /// <param name="deadline">compilation が解決した <c>Deadline</c> 型</param>
    private DeadlineSymbols(INamedTypeSymbol deadline) => _deadline = deadline;

    /// <summary>compilation から <c>Deadline</c> を解決する照合器の作成</summary>
    /// <param name="compilation">解析対象の compilation</param>
    /// <returns><c>Deadline</c> を参照する場合の照合器。参照しなければ <c>null</c></returns>
    internal static DeadlineSymbols? Create(Compilation compilation) =>
        compilation.GetTypeByMetadataName(DeadlineMetadataName) is { } deadline
            ? new DeadlineSymbols(deadline)
            : null;

    /// <summary>型が <c>Deadline</c> かの判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns><c>Deadline</c> 型なら true</returns>
    internal bool IsDeadline(ITypeSymbol? type) =>
        type is not null && SymbolEqualityComparer.Default.Equals(type, _deadline);

    /// <summary>symbol が <c>Deadline</c> の member かの判定</summary>
    /// <param name="symbol">判定する symbol</param>
    /// <returns><c>Deadline</c> 自身が宣言する member なら true</returns>
    internal bool IsMember(ISymbol symbol) => IsDeadline(symbol.ContainingType);

    /// <summary>残り時間を計算する <c>Deadline.Remaining</c> の判定</summary>
    /// <param name="method">判定する method</param>
    /// <returns><c>Deadline.Remaining</c> なら true</returns>
    internal bool IsRemaining(IMethodSymbol method) =>
        method is { Name: "Remaining", IsStatic: false } && IsDeadline(method.ContainingType);

    /// <summary>絶対期限を作る <c>Deadline.FromBudget</c> の判定</summary>
    /// <param name="method">判定する method</param>
    /// <returns><c>Deadline.FromBudget</c> なら true</returns>
    internal bool IsFromBudget(IMethodSymbol method) =>
        method is { Name: "FromBudget", IsStatic: true } && IsDeadline(method.ContainingType);

    /// <summary>絶対時刻を返す <c>Deadline.At</c> の判定</summary>
    /// <param name="property">判定する property</param>
    /// <returns><c>Deadline.At</c> なら true</returns>
    internal bool IsAt(IPropertySymbol property) =>
        property.Name == "At" && IsDeadline(property.ContainingType);
}
