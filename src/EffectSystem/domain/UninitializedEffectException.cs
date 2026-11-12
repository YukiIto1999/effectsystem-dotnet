namespace EffectSystem.Domain;

/// <summary>実行関数を持たない <c>Effect</c> の操作を表す欠陥</summary>
/// <remarks>
/// <c>default(Effect)</c>、配列の既定要素、初期化されていない field、generic の既定値など、生成関数を経ない値の実行または合成で送出。
/// <see cref="EffectRuntime{TRequirements}"/> は実行時に送出された場合、この例外を持つ <c>Defected</c> を返却。
/// </remarks>
public sealed class UninitializedEffectException : Exception
{
    /// <summary>未初期化の <c>Effect</c> が操作されたことを示す欠陥の構築</summary>
    internal UninitializedEffectException()
        : base("default(Effect) は実行できない。効果の生成には EffectContext の生成関数を用いる。")
    {
    }
}
