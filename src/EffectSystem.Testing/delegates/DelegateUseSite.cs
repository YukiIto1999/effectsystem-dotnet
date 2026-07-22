namespace EffectSystem.Testing.Delegates;

/// <summary>台帳照合する走査外 delegate 参照</summary>
/// <param name="Key"><c>Kind::ContainingType::Member`Arity(ParameterCount)[::Name]</c> 形式の key</param>
/// <param name="Display">参照元位置を添えた違反表示</param>
internal sealed record DelegateUseSite(string Key, string Display);
