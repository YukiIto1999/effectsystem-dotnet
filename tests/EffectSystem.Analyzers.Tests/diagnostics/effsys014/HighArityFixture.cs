namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>64 を超える序数の引数を追跡対象にする helper の宣言と呼出しの生成</summary>
internal static class HighArityFixture
{
    /// <summary>helper が宣言する引数の総数</summary>
    private const int Arity = 70;

    /// <summary>64 以上であることが目的の追跡対象の引数の 0 始まりの序数</summary>
    private const int Target = 66;

    /// <summary>追跡対象の引数だけを指定した型にした helper の引数宣言列</summary>
    /// <param name="targetType">追跡対象の引数の型</param>
    /// <returns>引数名 <c>tracked</c> を追跡対象とし他は int の引数宣言列</returns>
    internal static string Parameters(string targetType) =>
        string.Join(
            ", ",
            Enumerable
                .Range(0, Arity)
                .Select(index => index == Target ? $"{targetType} tracked" : $"int filler{index}")
        );

    /// <summary>追跡対象の引数だけに式を渡し他は 0 を渡す呼出しの実引数列</summary>
    /// <param name="target">追跡対象の引数へ渡す式</param>
    /// <returns>全ての引数を位置で渡す実引数列</returns>
    internal static string Arguments(string target) =>
        string.Join(
            ", ",
            Enumerable.Range(0, Arity).Select(index => index == Target ? target : "0")
        );
}
