# ADR 0005: Stryker実行中だけsolution fileを退避する

| 状態 | 決定日 |
| --- | --- |
| 採用 | 2026-07-24 |

## 背景

StrykerのMicrosoft Testing Platform対応はpreviewであり、リポジトリのルートにsolution fileがあると、設定したtest projectだけでなくsolution全体からテストを探す。

構造検査のテストはsolutionを実際にビルドする。Strykerがそのテストまで選ぶと、Strykerの中で同じsolutionのビルドが始まり、初回実行が完了しない。

## 検討した案

- solution fileを廃止する
- solutionを使う構造検査を削除する
- Strykerの実行中だけsolution fileを別の場所へ移す

solution fileを廃止すると通常の開発と構造検査の双方に影響する。構造検査を削除すると、ProjectReferenceやAnalyzerの導入漏れを検出できなくなる。

## 決定

検証scriptはStrykerを実行する直前にsolution fileを一時的に退避し、終了時に必ず元へ戻す。処理の理由はscript内のコメントにも残す。

## 影響

通常のビルドとテストはsolution fileを使い続けられる。Strykerが設定したtest projectを正しく尊重するようになった時点で、この一時退避を削除する。
