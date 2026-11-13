using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>delegate の呼出しの実引数の式とその式を含む本体を呼び出した文脈</summary>
/// <param name="Operands">呼出しの実引数の式</param>
/// <param name="Context">式を含む本体を内側から外側へ呼び出した呼出し文脈の連鎖で連鎖の末尾の呼出しを含む単位の呼出しが決まるまで未束縛なら末尾が <c>null</c> となる連鎖</param>
internal readonly record struct CallOrigin(
    ImmutableArray<CallArgument> Operands,
    DelegateFrame? Context
)
{
    /// <summary>連鎖の末尾の呼出しか呼出し自身の式</summary>
    /// <param name="call">連鎖が空の場合に実引数の式を含む本体の呼出し</param>
    /// <returns>未束縛の呼出し文脈が属する単位の本体にある operation</returns>
    internal IOperation OwnerOperation(IOperation call) =>
        DelegateFrame.Outermost(Context)?.Call ?? call;

    /// <summary>二つの由来の一致の判定</summary>
    /// <param name="other">比較する由来</param>
    /// <returns>同じ式を同じ順に持ち同じ呼出しの連鎖を持つ場合に true</returns>
    public bool Equals(CallOrigin other) =>
        Operands.SequenceEqual(other.Operands) && DelegateFrame.Same(Context, other.Context);

    /// <inheritdoc />
    public override int GetHashCode() => Operands.Length;
}
