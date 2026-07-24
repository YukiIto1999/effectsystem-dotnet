namespace EffectSystem.Domain;

/// <summary><c>Effect</c> の実行に必要な依存関係を提供する型を示すマーカーインターフェース</summary>
/// <remarks>依存関係を公開するインターフェースに継承させ、ジェネリック制約で処理ごとの依存関係を指定する</remarks>
public interface IEffectRequirements;
