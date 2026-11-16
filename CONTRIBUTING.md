# CONTRIBUTING

## 開発環境

devenv が .NET SDK と検証入口を管理する。
作業前に [README の開発手順](./README.ja.md#開発)に従い、依存を restore する。

## ブランチ

統合ブランチは `develop`、リリースブランチは `main` である。
変更は `develop` から枝を切り、作業後に `develop` へ戻す。
`main` への直接コミットはしない。

ブランチ名は commit の型と同じ prefix を付ける。

| prefix      | 用途                         |
| ----------- | ---------------------------- |
| `feat/`     | 機能追加                     |
| `fix/`      | バグ修正                     |
| `refactor/` | 挙動を変えない構造改善       |
| `docs/`     | ドキュメント                 |
| `test/`     | テスト                       |
| `style/`    | 挙動に影響しない表記の統一   |
| `chore/`    | 雑務・依存更新・リリース準備 |
| `ci/`       | CI 設定                      |

## コミット

`型: 要約` の一行で書き、型はブランチの prefix に揃える。
要約は変更の目的を日本語の体言止めで書き、本文は付けない。
要約の書き方は、[README](./README.ja.md#アーキテクチャの標準) が宣言する architecture-standard の `principles/documentation/commit-purpose.md` と `principles/documentation/sentence-endings.md` に従う。
一つのコミットには一つの関心のみを含め、無関係な変更は分ける。
`Co-authored-by` などの自動生成痕跡は残さず、`commit-msg` フックが拒否する。

## マージ

フックはマージコミットにも一行の `型: 要約` を求めるため、`develop` へは `--no-ff` でマージし、マージコミットは `chore: <作業名>の枝の統合` と書く。
作業ブランチはマージ後に削除する。

## 検証

検証は、時間の予算で分けた三つの入口で行う。
入口の定義は `devenv.nix`、時間予算の宣言は `tiergate.json` に置く。
変更した C# file は、`devenv shell -- csharpier format --ignore-path .gitignore <files>` で整形する。
`<files>` には今回変更した file の path を渡し、無関係な file の整形を混ぜない。
formatter は `devenv.lock` が固定する Nixpkgs から供給し、個人の global install を前提にしない。
ignore file はこの repository のものを明示し、別 repository の無視対象 directory 内に置いた worktree まで祖先の設定で除外しない。

| 段 | 入口 | 予算 | 実行する時点 | 中身 |
| --- | --- | --- | --- | --- |
| T1 | `devenv shell verify` | 2 分 | commit の前と、作業を止める前 | 警告 0 の build(S3776 を含む analyzer)と、変更の影響を受ける T1 のテスト |
| T2 | `devenv shell verify-push` | 15 分 | push の前。作業機の global の pre-push hook が実行する | `verify`、SelfAuditTests、`EffectSystem.Analysis.Tests`(利用側を模した repository の build で、props の取り込みと診断を弱める設定の拒否を確かめる) |
| T3 | `devenv shell verify-full` | なし | 分析が必要なとき | `EffectSystem.Testing.Tests` 全件、`EffectSystem.Analysis.Tests`、全量の mutation と未検出 mutant の記録 |

変更の範囲は、push の基点から作業木までの差分で決める。
基点は、upstream があればその分岐点、無ければ `origin/develop` との分岐点とする。
影響を受けるテストは project の参照の依存関係から選び、build に入らない文書だけの変更ではテストを実行しない。

analyzer の test は、不変の platform metadata 参照を `PlatformMetadata` で一度だけ作って共有する。
利用側と参照用の compilation、および解析状態は検査ごとに作る。

変更した行の mutation は、独立した `devenv shell mutation-changed-lines` で分析する。
差分を取得できない場合は失敗とし、生存・未被覆を含む元の report と終了状態を保存する。
分析の未実行、未分類、未検出数や score を commit、push、merge、release の承認条件にしない。
未検出は製品の欠陥、test の不足、等価変異、許容する差分、別の property の責任範囲、runner の失敗に分類し、修正した振る舞いを検証するために再実行する。
`verify-full` は、前回の分析から増えた未検出の mutant を git 管理外の `docs/backlog/mutation.md` へ追記する。

関数の複雑さ(S3776)の抑止は、git 管理外の `docs/conformance-baseline.json` に記録した既存の member に限り、新しい抑止を加えない。
違反を解消したら、同じ commit で `SuppressMessage` と台帳の行を削除する。

## 文書

公開する文書は README(英語)・README.ja(日本語)・CHANGELOG(英語)・CONTRIBUTING・LICENSE に限る。
設計メモ、決定の記録、基線台帳、mutation の backlog は git 管理外の `docs/` に置く。
日本語の文書は、architecture-standard の `principles/documentation/sentence-endings.md` に従い、段落と箇条書きを句点で終わる完結した文で書き、一つの文を一行に置く。

## リリース

1. `devenv shell verify-push` を通し、既存の分析で判明した製品の欠陥を修正する。
   mutation の未実行や未検出数は release の承認条件にしない。
2. `develop` で `CHANGELOG.md` に、セマンティックバージョニングに従う該当バージョンの節を追記する。
3. `chore: X.Y.Z のリリース準備` でコミットし、`develop` へマージする。
4. `main` を該当コミットへ進め、`vX.Y.Z` タグを付ける。

registry への配布は行わない。
利用側は checkout したリポジトリのリリースタグを参照する。
