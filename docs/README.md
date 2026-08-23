# 文書案内

利用を始める場合は、最初に[ルートのREADME](../README.md)を読んでください。参照設定、コンパイルできる最小例、依存関係の渡し方を短くまとめています。

目的に応じて次の文書を参照します。

| 文書 | 対象 | 内容 |
| --- | --- | --- |
| [仕様](./spec.md) | Effectを使う開発者 | 実行モデル、依存関係、終了状態、資源、キャンセル、保証範囲 |
| [Analyzer](./analyzers.md) | 診断を調査する開発者 | EFFSYS001からEFFSYS013までの検出対象、対象外、限界、テスト |
| [architecture test](./architecture-tests.md) | リポジトリの検査を導入する開発者 | `EffectSystem.Testing`の参照方法と、各検査APIの完全な利用例 |
| [検証方法](./verification.md) | このリポジトリへ変更を加える開発者 | ビルド、テスト、mutation testの実行方法 |
| [設計判断](./decisions/README.md) | 設計の経緯を確認する開発者 | 採用した設計と制約の記録 |
| [監査報告](./audits/2026-08-17-effect-system-audit.md) | 改善の優先順位を決める開発者 | 2026-08-17時点の型保証、意味論、API、`typemodeling-dotnet`との境界の評価と改善項目 |

現在の配布方法とリリース履歴は、[README](../README.md#動作環境と配布状況)と[CHANGELOG](../CHANGELOG.md)を正とします。開発手順は[CONTRIBUTING](../CONTRIBUTING.md)にあります。
