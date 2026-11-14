using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>caller と lexical の二つの連鎖が共有する部分を複製も再走査もしない呼出し文脈の構造操作</summary>
internal sealed partial class DelegateFrame
{
    /// <summary>呼出しの繰り返しの判定の結果を一度だけ求めて保持する記録</summary>
    private Reach? _reach;

    /// <summary>連鎖の末尾を別の連鎖へ繋いだ連鎖の作成</summary>
    /// <param name="chain">末尾が未束縛の呼出し文脈の連鎖</param>
    /// <param name="root">末尾の代わりに繋ぐ呼出し文脈</param>
    /// <returns>連鎖の未束縛の末尾と根の本体で作られた匿名関数と local function の lexical を根へ置き換えた連鎖で連鎖が空なら根で共有する部分は共有したまま作る</returns>
    internal static DelegateFrame? Rooted(DelegateFrame? chain, DelegateFrame? root) =>
        Rooted(chain, root, []);

    /// <summary>二つの連鎖の内容の一致の判定</summary>
    /// <param name="first">一方の内側の呼出し文脈</param>
    /// <param name="second">他方の内側の呼出し文脈</param>
    /// <returns>同じ呼出し・呼出し先・実引数の式を同じ順に caller と lexical の外側まで持つ場合に true</returns>
    internal static bool Same(DelegateFrame? first, DelegateFrame? second) =>
        ReferenceEquals(first, second) || Same(first, second, []);

    /// <summary>連鎖が同じ呼出しを一つの経路に二度含まない判定</summary>
    /// <param name="frame">内側の呼出し文脈</param>
    /// <returns>caller と lexical のどの経路でも呼出しが繰り返されない場合に true</returns>
    internal static bool IsAcyclic(DelegateFrame? frame) =>
        frame is null || frame.ReachableCalls() is not null;

    /// <summary>引数を実引数の由来へ置き換える順に並べた呼出し文脈の列挙</summary>
    /// <param name="frame">内側の呼出し文脈</param>
    /// <returns>caller と lexical から届く全ての文脈を一度ずつ含み文脈の実引数の式が参照する引数を宣言した文脈より必ず前に並べた列</returns>
    internal static IReadOnlyList<DelegateFrame> SubstitutionOrder(DelegateFrame? frame)
    {
        var finished = new List<DelegateFrame>();
        if (frame is not null)
            Finish(frame, [], finished);

        finished.Reverse();
        return finished;
    }

    /// <summary>外側の文脈を先に終えた順の記録への追加</summary>
    /// <param name="frame">追加する呼出し文脈</param>
    /// <param name="visited">辿った文脈の記録</param>
    /// <param name="finished">caller と lexical を先に追加し終えた文脈の列</param>
    private static void Finish(
        DelegateFrame frame,
        HashSet<DelegateFrame> visited,
        List<DelegateFrame> finished
    )
    {
        if (!visited.Add(frame))
            return;

        if (frame.Caller is { } caller)
            Finish(caller, visited, finished);

        if (frame.Lexical is { } lexical)
            Finish(lexical, visited, finished);

        finished.Add(frame);
    }

    /// <summary>連鎖の呼出し文脈を根へ繋いだ文脈の作成</summary>
    /// <param name="chain">繋ぎ直す連鎖の呼出し文脈</param>
    /// <param name="root">未束縛の末尾の代わりに繋ぐ呼出し文脈</param>
    /// <param name="done">繋ぎ直した文脈の記録で共有する文脈を一度だけ作るために使う</param>
    /// <returns>連鎖が空なら根</returns>
    private static DelegateFrame? Rooted(
        DelegateFrame? chain,
        DelegateFrame? root,
        Dictionary<DelegateFrame, DelegateFrame> done
    )
    {
        if (chain is null)
            return root;

        if (done.TryGetValue(chain, out var known))
            return known;

        var rooted = new DelegateFrame(
            chain.Call,
            chain.Method,
            chain.Arguments,
            Rooted(chain.Caller, root, done),
            RootedLexical(chain, root, done)
        );
        done[chain] = rooted;
        return rooted;
    }

    /// <summary>呼出し文脈の lexical を根へ繋いだ文脈の作成</summary>
    /// <param name="chain">lexical を繋ぎ直す呼出し文脈</param>
    /// <param name="root">未束縛の末尾の代わりに繋ぐ呼出し文脈</param>
    /// <param name="done">繋ぎ直した文脈の記録</param>
    /// <returns>lexical があればその連鎖を根へ繋ぎ無い匿名関数か local function は根で作られたとして根で他は無しとなる文脈</returns>
    private static DelegateFrame? RootedLexical(
        DelegateFrame chain,
        DelegateFrame? root,
        Dictionary<DelegateFrame, DelegateFrame> done
    )
    {
        if (chain.Lexical is { } lexical)
            return Rooted(lexical, root, done);

        return IsClosure(chain.Method) ? root : null;
    }

    /// <summary>二つの連鎖の内容の一致の判定</summary>
    /// <param name="first">一方の内側の呼出し文脈</param>
    /// <param name="second">他方の内側の呼出し文脈</param>
    /// <param name="compared">比較を始めた文脈の組の記録で同じ組を二度比べないために使う</param>
    /// <returns>同じ内容を外側まで持つ場合に true</returns>
    private static bool Same(
        DelegateFrame? first,
        DelegateFrame? second,
        HashSet<(DelegateFrame, DelegateFrame)> compared
    )
    {
        if (ReferenceEquals(first, second))
            return true;

        if (first is null || second is null)
            return false;

        if (!compared.Add((first, second)))
            return true;

        return ReferenceEquals(first.Call, second.Call)
            && SymbolEqualityComparer.Default.Equals(first.Method, second.Method)
            && first.Arguments.SequenceEqual(second.Arguments)
            && Same(first.Caller, second.Caller, compared)
            && Same(first.Lexical, second.Lexical, compared);
    }

    /// <summary>この文脈から caller と lexical を辿って届く全ての呼出し</summary>
    /// <returns>いずれかの経路で同じ呼出しが繰り返されるなら null で繰り返されなければ自身の呼出しを含む呼出しの集合</returns>
    private HashSet<IOperation>? ReachableCalls()
    {
        if (_reach is { } known)
            return known.Calls;

        var calls = new HashSet<IOperation>();
        var acyclic = Absorb(Caller, calls) && Absorb(Lexical, calls) && calls.Add(Call);
        _reach = new Reach(acyclic ? calls : null);
        return _reach.Calls;
    }

    /// <summary>辿り着く呼出しの集合への取り込み</summary>
    /// <param name="frame">取り込む呼出し文脈</param>
    /// <param name="into">取り込み先の集合</param>
    /// <returns>文脈に呼出しの繰り返しがなければ true</returns>
    private static bool Absorb(DelegateFrame? frame, HashSet<IOperation> into)
    {
        if (frame is null)
            return true;

        if (frame.ReachableCalls() is not { } calls)
            return false;

        into.UnionWith(calls);
        return true;
    }

    /// <summary>匿名関数か local function の判定</summary>
    /// <param name="method">判定する呼出し先</param>
    /// <returns>捕捉した変数を持ち得る入れ子の関数なら true</returns>
    private static bool IsClosure(IMethodSymbol method) =>
        method.MethodKind is MethodKind.AnonymousFunction or MethodKind.LocalFunction;

    /// <summary>呼出しの繰り返しの判定の結果</summary>
    /// <param name="Calls">繰り返しがなければ届く全ての呼出しで繰り返しがあれば <c>null</c></param>
    private sealed record Reach(HashSet<IOperation>? Calls);
}
