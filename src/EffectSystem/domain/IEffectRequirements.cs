namespace EffectSystem.Domain;

/// <summary><c>Effect</c> の実行に必要な依存関係を提供する型を示すマーカーインターフェース</summary>
/// <remarks>依存関係を公開するインターフェースに継承させ、ジェネリック制約での処理ごとの依存関係の指定</remarks>
public interface IEffectRequirements;
