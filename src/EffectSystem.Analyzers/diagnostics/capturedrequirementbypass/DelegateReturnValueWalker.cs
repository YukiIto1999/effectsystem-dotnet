using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;

/// <summary>delegate 返却本体の返却値走査器</summary>
/// <param name="visitReturnedValue">返却値を解析する処理</param>
internal sealed class DelegateReturnValueWalker(
    Action<IOperation> visitReturnedValue) : OperationWalker
{
    /// <summary>delegate 返却値の解析処理への通知</summary>
    /// <param name="operation">return operation</param>
    public override void VisitReturn(IReturnOperation operation)
    {
        if (operation.ReturnedValue is { } returnedValue)
            visitReturnedValue(returnedValue);
    }

    /// <summary>入れ子の匿名関数本体に対する走査の打切り</summary>
    /// <param name="operation">anonymous function operation</param>
    public override void VisitAnonymousFunction(
        IAnonymousFunctionOperation operation)
    {
        // lambda/local function 本体へ降下しない
    }

    /// <summary>入れ子の local function 本体に対する走査の打切り</summary>
    /// <param name="operation">local function operation</param>
    public override void VisitLocalFunction(ILocalFunctionOperation operation)
    {
        // lambda/local function 本体へ降下しない
    }
}
