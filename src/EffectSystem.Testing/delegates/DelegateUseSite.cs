namespace EffectSystem.Testing.Delegates;

/// <summary>許可リストと照合する、検査対象ソース外のデリゲート参照</summary>
/// <param name="Key"><c>Kind::ContainingType::Member`Arity(ParameterCount)[::Name]</c> 形式の key</param>
/// <param name="Display">参照元位置を添えた違反表示</param>
internal sealed record DelegateUseSite(string Key, string Display);
