using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>foreach が compiler の選択で起動する列挙の member と要素の変換の到達判定</summary>
internal sealed partial class RunReachability
{
    /// <summary>foreach が起動する GetEnumerator・MoveNext・Current・要素の変換・解放が Run へ到達しないことの判定</summary>
    /// <param name="loop">判定する foreach</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>要素の変換を含む compiler が選んだ全ての呼出し先を証明できた場合に true</returns>
    private bool IsEnumerationRunFree(IForEachLoopOperation loop, HashSet<ISymbol> visited)
    {
        var type = loop.Collection.Type;
        if (type is null or IDynamicTypeSymbol)
            return false;

        if (
            loop.Syntax is not CommonForEachStatementSyntax syntax
            || loop.SemanticModel is not { } semanticModel
        )
            return false;

        var selected = semanticModel.GetForEachStatementInfo(syntax);
        var conversionsFree =
            IsOperatorRunFree(selected.CurrentConversion.MethodSymbol, visited)
            && IsOperatorRunFree(selected.ElementConversion.MethodSymbol, visited);
        if (type is IArrayTypeSymbol || type.SpecialType == SpecialType.System_String)
            return conversionsFree;

        if (
            selected.GetEnumeratorMethod is not { } getEnumerator
            || selected.MoveNextMethod is not { } moveNext
            || selected.CurrentProperty?.GetMethod is not { } current
        )
        {
            return false;
        }

        return conversionsFree
            && IsMethodRunFree(getEnumerator.ReducedFrom ?? getEnumerator, visited)
            && IsMethodRunFree(moveNext, visited)
            && (!loop.IsAsynchronous || IsAwaitableRunFree(moveNext.ReturnType, moveNext, visited))
            && IsMethodRunFree(current, visited)
            && IsEnumeratorDisposalRunFree(
                getEnumerator.ReturnType,
                selected.DisposeMethod,
                loop.IsAsynchronous,
                visited
            );
    }
}
