using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>一つのローカル変数か引数への本体の中の全ての書込み</summary>
internal sealed class VariableWrites
{
    /// <summary>書込みを持たない変数の要約</summary>
    /// <value>書込みの無い要約</value>
    internal static VariableWrites NoWrites { get; } = new([], null);

    /// <summary>method の本体で宣言した場合は <c>null</c> となる変数を宣言した関数</summary>
    private readonly IOperation? _declaringFunction;

    /// <summary>書込みの要約の構築</summary>
    /// <param name="items">本体の中の全ての書込み</param>
    /// <param name="declaringFunction">method の本体なら <c>null</c> となる変数を宣言した匿名関数か local function</param>
    internal VariableWrites(IReadOnlyList<VariableWrite> items, IOperation? declaringFunction)
    {
        Items = items;
        _declaringFunction = declaringFunction;
        HasUntrackedWrite = items.Any(write => !write.Flowable);
        HasWriteOutsideDeclaringFunction = items.Any(write =>
            !ReferenceEquals(
                DeadlineOperationFacts.EnclosingFunction(write.Site),
                declaringFunction
            )
        );
    }

    /// <summary>本体の中の全ての書込み</summary>
    /// <value>書込みの一覧</value>
    internal IReadOnlyList<VariableWrite> Items { get; }

    /// <summary>到達定義で位置を追えない書込みを含む真偽</summary>
    /// <value>複合代入・参照渡し・参照の別名・増減・分解のいずれかを含む場合に true</value>
    internal bool HasUntrackedWrite { get; }

    /// <summary>宣言した関数の外の入れ子の関数からの書込みを含む真偽</summary>
    /// <value>捕捉して書き換える関数がある場合に true</value>
    internal bool HasWriteOutsideDeclaringFunction { get; }

    /// <summary>変数を宣言した関数</summary>
    /// <value>method の本体で宣言した場合は null となる匿名関数か local function</value>
    internal IOperation? DeclaringFunction => _declaringFunction;

    /// <summary>到達する定義だけでは参照の値を決められない変数かの判定</summary>
    /// <param name="reference">変数の参照</param>
    /// <returns>位置を追えない書込み・入れ子の関数からの書込み・関数をまたぐ参照・ループをまたぐ書込みのいずれかがある場合に true</returns>
    internal bool IsFlowInsensitiveAt(IOperation reference) =>
        HasUntrackedWrite
        || HasWriteOutsideDeclaringFunction
        || !ReferenceEquals(DeadlineOperationFacts.EnclosingFunction(reference), _declaringFunction)
        || IsLoopCarriedAt(reference);

    /// <summary>参照を含むループの中で書き込まれ前の反復の値が届き得る判定</summary>
    /// <param name="reference">変数の参照</param>
    /// <returns>参照を含むループの中に書込みがある場合に true</returns>
    private bool IsLoopCarriedAt(IOperation reference)
    {
        for (
            var current = reference.Parent;
            current is not null && !ReferenceEquals(current, _declaringFunction);
            current = current.Parent
        )
        {
            if (
                current is ILoopOperation loop
                && Items.Any(write => loop.Syntax.Span.Contains(write.Site.Syntax.Span))
            )
            {
                return true;
            }
        }

        return false;
    }
}
