namespace EffectSystem.Testing.Delegates;

/// <summary>許可リストと照合するデリゲートの宣言</summary>
/// <param name="Key"><c>Kind::ContainingType::Member`Arity(ParameterCount)[::Name]</c> 形式の key</param>
/// <param name="Display">source 位置付き delegate 戻り値型の違反表示</param>
internal sealed record DelegateDeclaration(string Key, string Display);
