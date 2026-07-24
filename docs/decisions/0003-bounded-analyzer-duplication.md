# ADR 0003: 二つのAnalyzerにある到達値解析を当面維持する

| 状態 | 決定日 |
| --- | --- |
| 採用 | 2026-07-24 |

## 背景

local変数に代入され得る値を`IOperation`から調べる処理が、EffectSystem.Analyzersとtypemodeling-dotnetのTypeModeling.Analyzersにそれぞれ存在する。通常は重複した処理を共通のライブラリへ移すべきだが、Roslyn Analyzerには単独のassemblyとして読み込めることが求められる。

## 検討した案

- 共通assemblyへ抽出する
- source fileをlinkして共有する
- 二つの実装を同じ構成に揃えて個別に維持する

共通assemblyは配布物と読み込み条件を増やす。source linkはcheckout時のディレクトリ配置にビルドを依存させる。

## 決定

二つの実装は統合せず、同じ責務分割と制御フローに揃えて維持する。片方を変更したときにもう片方を確認できるよう、相互参照のコメントを残す。

## 影響

不具合修正と機能追加は両方の実装を確認する必要がある。Analyzerを単独で配布する必要がなくなった場合は、共通化を再検討する。
