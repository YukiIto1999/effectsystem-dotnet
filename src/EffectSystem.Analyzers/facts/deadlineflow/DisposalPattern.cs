using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>using が compiler の選択で起動する解放 pattern の method の束縛</summary>
internal static class DisposalPattern
{
    /// <summary>非同期の解放 pattern の method の名前</summary>
    private const string AsynchronousName = "DisposeAsync";

    /// <summary>同期の解放 pattern の method の名前</summary>
    private const string SynchronousName = "Dispose";

    /// <summary>資源の解放で compiler が選ぶ pattern の method の束縛</summary>
    /// <param name="resource">資源の参照と束縛位置</param>
    /// <param name="declared">compiler が解放 pattern を探す資源の静的な型</param>
    /// <param name="asynchronous">await using の真偽</param>
    /// <param name="pattern">pattern が選ばれず interface の解放を呼ぶ場合に <c>null</c> となる選ばれた解放 method</param>
    /// <returns>pattern の有無を確定できた場合に true</returns>
    /// <remarks>
    /// 同期の解放で pattern を探す ref struct
    /// 非同期の解放で pattern を探す全ての型
    /// 到達可能性を判定する資源の値を同じ文脈で束縛し直す compiler の member 検索と overload の解決
    /// </remarks>
    internal static bool TrySelect(
        ResourceReceiver resource,
        ITypeSymbol declared,
        bool asynchronous,
        out IMethodSymbol? pattern
    )
    {
        pattern = null;
        if (!asynchronous && !declared.IsRefLikeType)
            return true;

        if (resource.Model is not { } model || resource.Reference is not { } reference)
            return false;

        var receiver = SyntaxFactory.ParenthesizedExpression(reference);
        var bound = model
            .GetSpeculativeTypeInfo(
                resource.Position,
                receiver,
                SpeculativeBindingOption.BindAsExpression
            )
            .Type;
        if (!SymbolEqualityComparer.Default.Equals(bound, declared))
            return false;

        var call = SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                receiver,
                SyntaxFactory.IdentifierName(asynchronous ? AsynchronousName : SynchronousName)
            )
        );
        var selected = model
            .GetSpeculativeSymbolInfo(
                resource.Position,
                call,
                SpeculativeBindingOption.BindAsExpression
            )
            .Symbol;
        return Classify(selected, asynchronous, out pattern);
    }

    /// <summary>束縛した呼出し先の解放 pattern としての分類</summary>
    /// <param name="selected">資源の解放の呼出しを束縛した symbol</param>
    /// <param name="asynchronous">await using の真偽</param>
    /// <param name="pattern">pattern が選ばれなければ <c>null</c> となる選ばれた解放 method</param>
    /// <returns>pattern の有無を確定できた場合に true</returns>
    /// <remarks>
    /// 呼出し先が無いか呼び出せない場合に interface へ戻る compiler の規則
    /// 拡張 method と delegate の呼出しを pattern として扱わない compiler の規則
    /// 同期の解放で戻り値を持つ method を pattern として扱わない compiler の規則
    /// </remarks>
    private static bool Classify(ISymbol? selected, bool asynchronous, out IMethodSymbol? pattern)
    {
        pattern = null;
        switch (selected)
        {
            case null:
            case IMethodSymbol { ReducedFrom: not null }:
            case IMethodSymbol { MethodKind: not MethodKind.Ordinary }:
                return true;
            case IMethodSymbol { IsStatic: false } method:
                pattern = asynchronous || method.ReturnsVoid ? method : null;
                return true;
            default:
                return false;
        }
    }
}
