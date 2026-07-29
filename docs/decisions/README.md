# 設計判断

このディレクトリには、公開API、検査方法、開発手順に影響する設計判断を記録します。現在採用している判断は次のとおりです。

| ADR | 判断 | 状態 | 決定日 |
| --- | --- | --- | --- |
| [0001](0001-effect-context.md) | Effectの生成APIにEffectContextを使う | 採用 | 2026-07-24 |
| [0002](0002-timeout-cancellation-ledger.md) | Timeoutで使うキャンセルAPIを内部検査の許可対象にする | 採用 | 2026-07-24 |
| [0003](0003-bounded-analyzer-duplication.md) | 二つのAnalyzerにある到達値解析を当面維持する | 採用 | 2026-07-24 |
| [0004](0004-symbol-identity-ledger-keys.md) | delegateの許可対象をシンボル識別子で管理する | 採用 | 2026-07-24 |
| [0005](0005-stryker-solution-shadow.md) | Stryker実行中だけsolution fileを退避する | 採用 | 2026-07-24 |
| [0006](0006-deferred-conventions-analyzer-and-ci.md) | XMLドキュメントの書式検査とCIの導入を保留する | 採用 | 2026-07-24 |
| [0007](0007-never-failure-widening-and-interface-contract-classification.md) | Neverの失敗型を広げ、interfaceを用途で分類する | 採用 | 2026-07-29 |
