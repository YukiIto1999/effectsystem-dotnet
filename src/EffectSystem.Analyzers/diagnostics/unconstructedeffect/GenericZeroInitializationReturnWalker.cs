using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;
using static EffectSystem.Analyzers.Facts.OperationTraversalFacts;

namespace EffectSystem.Analyzers.Diagnostics.UnconstructedEffect;

/// <summary>ジェネリック型のゼロ初期化値の返却を検出する走査器</summary>
/// <param name="returnType">検査対象の戻り値型</param>
/// <param name="controlFlowGraph">戻り値へ到達するローカル値を解決する制御フロー</param>
/// <param name="initialization">constructor による storage の初期化の判定</param>
internal sealed class GenericZeroInitializationReturnWalker(
    ITypeSymbol returnType,
    ControlFlowGraph controlFlowGraph,
    ConstructorInitialization initialization
) : OperationWalker
{
    /// <summary>ゼロ初期化値へ到達する return の検出状態</summary>
    internal bool Found { get; private set; }

    /// <summary>返却値が generic zero-init へ到達するかの検査</summary>
    /// <param name="operation">return operation</param>
    public override void VisitReturn(IReturnOperation operation)
    {
        if (
            operation.ReturnedValue is { } returnedValue
            && IsGenericZeroInitialization(
                returnedValue,
                new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default)
            )
        )
        {
            Found = true;
        }
    }

    /// <summary>入れ子の匿名関数本体に対する走査の打切り</summary>
    /// <param name="operation">anonymous function operation</param>
    public override void VisitAnonymousFunction(IAnonymousFunctionOperation operation)
    {
        // lambda/local function 本体へ降下しない
    }

    /// <summary>入れ子の local function 本体に対する走査の打切り</summary>
    /// <param name="operation">local function operation</param>
    public override void VisitLocalFunction(ILocalFunctionOperation operation)
    {
        // lambda/local function 本体へ降下しない
    }

    /// <summary>operation が型 parameter のゼロ初期化値を表すかの再帰判定</summary>
    /// <param name="operation">由来を調べる operation</param>
    /// <param name="visitedLocals">循環を防ぐ訪問済み local 集合</param>
    /// <returns>ゼロ初期化値なら true</returns>
    private bool IsGenericZeroInitialization(
        IOperation operation,
        HashSet<ILocalSymbol> visitedLocals
    )
    {
        operation = UnwrapConversionsAndParentheses(operation);

        if (operation is IDefaultValueOperation { Type: ITypeParameterSymbol typeParameter })
            return SymbolEqualityComparer.Default.Equals(typeParameter, returnType);

        if (
            operation is ITypeParameterObjectCreationOperation
            {
                Type: ITypeParameterSymbol createdType,
            }
        )
        {
            return SymbolEqualityComparer.Default.Equals(createdType, returnType);
        }

        if (operation is ILocalReferenceOperation local)
            return visitedLocals.Add(local.Local)
                && HasReachingZeroInitialization(local, visitedLocals);

        if (
            operation is IArrayElementReferenceOperation arrayElement
            && IsZeroInitializedGenericArray(
                arrayElement.ArrayReference,
                CopyVisitedSymbols(visitedLocals)
            )
        )
        {
            return true;
        }

        if (
            operation is IFieldReferenceOperation field
            && SymbolEqualityComparer.Default.Equals(field.Type, returnType)
        )
        {
            return UninitializedEffectMemberAnalysis.IsUninitializedGenericFieldStorage(
                field.Field,
                initialization
            );
        }

        if (operation is IConditionalOperation conditional)
        {
            return IsGenericZeroInitialization(
                    conditional.WhenTrue,
                    CopyVisitedSymbols(visitedLocals)
                )
                || conditional.WhenFalse is { } whenFalse
                    && IsGenericZeroInitialization(whenFalse, CopyVisitedSymbols(visitedLocals));
        }

        if (operation is ISwitchExpressionOperation switchExpression)
            return HasZeroInitializationArm(switchExpression, visitedLocals);

        if (
            operation.Type is ITypeParameterSymbol operationType
            && SymbolEqualityComparer.Default.Equals(operationType, returnType)
        )
            return HasSingleZeroInitializedChild(operation, visitedLocals);

        return false;
    }

    /// <summary>local の到達定義にゼロ初期化値があるかの判定</summary>
    /// <param name="local">由来を調べる local reference</param>
    /// <param name="visitedLocals">訪問済み local 集合</param>
    /// <returns>到達定義にゼロ初期化値があれば true</returns>
    private bool HasReachingZeroInitialization(
        ILocalReferenceOperation local,
        HashSet<ILocalSymbol> visitedLocals
    )
    {
        return ReachingLocalValues(local.Local, controlFlowGraph, local.Syntax.SpanStart)
            .Any(value => IsGenericZeroInitialization(value, CopyVisitedSymbols(visitedLocals)));
    }

    /// <summary>switch expression にゼロ初期化値を返す arm があるかの判定</summary>
    /// <param name="switchExpression">検査する switch expression</param>
    /// <param name="visitedLocals">訪問済み local 集合</param>
    /// <returns>該当 arm があれば true</returns>
    private bool HasZeroInitializationArm(
        ISwitchExpressionOperation switchExpression,
        HashSet<ILocalSymbol> visitedLocals
    )
    {
        return switchExpression.Arms.Any(arm =>
            IsGenericZeroInitialization(arm.Value, CopyVisitedSymbols(visitedLocals))
        );
    }

    /// <summary>単一子の透過 operation がゼロ初期化値を包むかの判定</summary>
    /// <param name="operation">透過候補の operation</param>
    /// <param name="visitedLocals">訪問済み local 集合</param>
    /// <returns>単一子がゼロ初期化値なら true</returns>
    private bool HasSingleZeroInitializedChild(
        IOperation operation,
        HashSet<ILocalSymbol> visitedLocals
    )
    {
        // 型パラメータ値を包む単一子だけを透過操作として追跡する
        var children = operation.ChildOperations.GetEnumerator();
        if (!children.MoveNext())
            return false;

        var child = children.Current;
        return !children.MoveNext() && IsGenericZeroInitialization(child, visitedLocals);
    }

    /// <summary>配列値が未初期化の型 parameter 要素を持つかの判定</summary>
    /// <param name="operation">配列値を表す operation</param>
    /// <param name="visitedLocals">訪問済み local 集合</param>
    /// <returns>未初期化 generic 配列なら true</returns>
    private bool IsZeroInitializedGenericArray(
        IOperation operation,
        HashSet<ILocalSymbol> visitedLocals
    )
    {
        operation = UnwrapConversionsAndParentheses(operation);
        if (operation is ILocalReferenceOperation local && visitedLocals.Add(local.Local))
        {
            return ReachingLocalValues(local.Local, controlFlowGraph, local.Syntax.SpanStart)
                .Any(value =>
                    IsZeroInitializedGenericArray(value, CopyVisitedSymbols(visitedLocals))
                );
        }

        return operation is IArrayCreationOperation creation
            && UnconstructedEffectArrayClassifier.IsZeroInitializedGenericArray(
                creation,
                returnType
            );
    }
}
