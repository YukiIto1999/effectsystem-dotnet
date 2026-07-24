# ADR 0001: Effectの生成APIにEffectContextを使う

| 状態 | 決定日 |
| --- | --- |
| 採用 | 2026-07-24 |

## 背景

`Effect<TR, TFailure, TValue>`の生成メソッドを直接呼ぶ設計では、C#が型引数を部分的に推論できないため、呼び出すたびに三つの型引数を指定する必要があった。

同名のstatic classへ生成メソッドを置くと、型名とファイル名が衝突する。`Effect`構造体へstatic methodを置く案もCA1000に反する。処理全体で変わらない要求型と失敗型を、成功値の型と同じ場所で毎回指定していたことが原因だった。

## 検討した案

- `Effect`構造体へstatic methodを置く
- 別名の非genericなclassへ生成メソッドを置く
- source generatorで要求型ごとの生成APIを作る
- 要求型と失敗型を保持する値から生成メソッドを呼ぶ

最初の案はCA1000に反し、二つ目は三つの型引数を指定する問題が残る。source generatorは後から追加できるため、公開APIの前提にはしない。

## 決定

要求型と失敗型を保持する空の`readonly struct`として`EffectContext<TRequirements, TFailure>`を定義し、生成メソッドをinstance methodとして提供する。

`TValue`、`TItem`、`TResource`はメソッドの引数から推論する。値を引数に取らない`Fail`と`Defect`だけは、成功値の型を明示する。

## 影響

利用側は要求型と失敗型を一度指定すれば、同じ処理内で成功値だけが異なる`Effect`を生成できる。

当初参照した設計基準はstaticな生成メソッドを求めていたが、このライブラリではC#の型推論とCA1000を優先して`EffectContext`を採用する。この要件を見直すまでは、本ADRを差異の根拠とする。
