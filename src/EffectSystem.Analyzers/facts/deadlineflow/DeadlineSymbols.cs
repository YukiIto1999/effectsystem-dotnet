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
    /// <returns><c>Deadline</c> を参照しなければ <c>null</c> となる照合器</returns>
    internal static DeadlineSymbols? Create(Compilation compilation) =>
        compilation.GetTypeByMetadataName(DeadlineMetadataName) is { } deadline
            ? new DeadlineSymbols(deadline)
            : null;

    /// <summary>型が <c>Deadline</c> の判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns><c>Deadline</c> 型なら true</returns>
    internal bool IsDeadline(ITypeSymbol? type) =>
        type is not null && SymbolEqualityComparer.Default.Equals(type, _deadline);

    /// <summary>型が欠如し得る <c>Deadline</c> の判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns><c>Nullable&lt;Deadline&gt;</c> なら true</returns>
    internal bool IsNullableDeadline(ITypeSymbol? type) =>
        type
            is INamedTypeSymbol
            {
                OriginalDefinition.SpecialType: SpecialType.System_Nullable_T
            } nullable
        && IsDeadline(nullable.TypeArguments[0]);

    /// <summary>型が運ぶ Deadline の値の形</summary>
    /// <param name="type">判定する型</param>
    /// <returns>Deadline そのもの・欠如し得る Deadline・値をそのまま運ぶ型引数か待機結果・運ばない型のいずれか</returns>
    internal ParameterShape ShapeOf(ITypeSymbol? type)
    {
        if (IsDeadline(type))
            return ParameterShape.Deadline;

        if (IsNullableDeadline(type))
            return ParameterShape.NullableDeadline;

        return type is ITypeParameterSymbol || IsDeadlineAwaitable(type)
            ? ParameterShape.Carrier
            : ParameterShape.Plain;
    }

    /// <summary>型が Deadline の値を運び得る判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns>Deadline・欠如し得る Deadline・型引数・Deadline を運ぶ待機結果のいずれかなら true</returns>
    internal bool IsDeadlineCarrier(ITypeSymbol? type) => ShapeOf(type) != ParameterShape.Plain;

    /// <summary>symbol が <c>Deadline</c> の member かの判定</summary>
    /// <param name="symbol">判定する symbol</param>
    /// <returns><c>Deadline</c> 自身が宣言する member なら true</returns>
    internal bool IsMember(ISymbol symbol) => IsDeadline(symbol.ContainingType);

    /// <summary>残り時間を計算する <c>Deadline.Remaining</c> の判定</summary>
    /// <param name="method">判定する method</param>
    /// <returns><c>Deadline.Remaining</c> なら true</returns>
    internal bool IsRemaining(IMethodSymbol method) =>
        method is { Name: "Remaining", IsStatic: false } && IsDeadline(method.ContainingType);

    /// <summary>期限を作る <c>Deadline.FromBudget</c> の判定</summary>
    /// <param name="method">判定する method</param>
    /// <returns><c>Deadline.FromBudget</c> なら true</returns>
    internal bool IsFromBudget(IMethodSymbol method) =>
        method is { Name: "FromBudget", IsStatic: true } && IsDeadline(method.ContainingType);

    /// <summary>境界で割り当てた時間枠を返す <c>Deadline.Budget</c> の判定</summary>
    /// <param name="property">判定する property</param>
    /// <returns><c>Deadline.Budget</c> なら true</returns>
    internal bool IsBudget(IPropertySymbol property) =>
        property.Name == "Budget" && IsDeadline(property.ContainingType);

    /// <summary>型が Deadline か型引数を結果に持つ待機の判定</summary>
    /// <param name="type">判定する型</param>
    /// <returns><c>Task&lt;T&gt;</c> か <c>ValueTask&lt;T&gt;</c> で T が Deadline の値を運ぶなら true</returns>
    private bool IsDeadlineAwaitable(ITypeSymbol? type) =>
        type is INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } named
        && named.OriginalDefinition.ToDisplayString()
            is "System.Threading.Tasks.Task<TResult>"
                or "System.Threading.Tasks.ValueTask<TResult>"
        && ShapeOf(named.TypeArguments[0]) != ParameterShape.Plain;
}
