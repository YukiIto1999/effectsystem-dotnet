# CONTRIBUTING

## 開発環境

devenv が .NET SDK と Node.js を供給し、Nx が検証 task を管理する。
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
| `build/`    | build と検証の構成           |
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

検証 task は `project.json`、cache の入力は `nx.json`、各入口の一走行の上限(`seconds`)は `tiergate.json` に置く。
上限は終わらない走行と資源の占有を止めるための値であり、上限に達した走行は取り消され、合格として扱わない。
取り消された走行が進行中だった場合は、検査の失敗として直さず、その経過時間を下限に上限を決め直す。
checkout 後と lockfile の変更後は `devenv shell -- npm ci --ignore-scripts` を実行する。
変更した C# file は、`devenv shell -- csharpier format --ignore-path .gitignore <files>` で整形する。
`<files>` には今回変更した file の path を渡し、無関係な file の整形を混ぜない。
formatter は `devenv.lock` が固定する Nixpkgs から供給し、個人の global install を前提にしない。
ignore file はこの repository のものを明示し、別 repository の無視対象 directory 内に置いた worktree まで祖先の設定で除外しない。

| 目的 | 入口 | 上限 | 走らせる時点 | 中身 |
| --- | --- | --- | --- | --- |
| 受入 | `devenv shell -- npm run verify:push` | 15 分 | 完了の報告、`develop` への統合、release のうち最初の時点の前に、送る内容に対して一度 | `verify` の中身、Testing API のテスト全件、analyzer の取り込みを確かめる結合テスト、lock file の依存の既知脆弱性の照合、全 file の csharpier の整形の照合 |
| 作業中の確認 | `devenv shell -- npm run verify` | 310 秒 | 編集の途中で、Testing API と結合テストを除く検査を確かめたいとき | solution の build、runtime と analyzer の Small test、SelfAuditTests |
| 分析 | `devenv shell -- npm run mutation:select` | 30 分 | 作業の終わりに一回 | `origin/develop` との分岐点から変更した行の mutation |
| 分析 | `devenv shell -- npm run mutation:full` | 21330 秒 | 全対象の弱点を問うとき | 指定した全対象の mutation |

受入を決めるのは `verify:push` の一回の合格であり、同じ内容に対して重ねて走らせず、続けて合格する回数を条件にしない。
commit ごとに受入の入口を待たず、commit はその変更が触れた検査が通った内容で作る。
依存の既知脆弱性は、`packages.lock.json` と `package-lock.json` を OSV と照合する `scan-dependencies` だけで判定し、NuGet の audit は使わない。
`scan-dependencies` の結果は lock file が変わるまで再利用するので、依存を変えない変更では照合を待たない。
配布中の版に後から公開された既知脆弱性は、GitHub Actions の定時の workflow(`.github/workflows/osv-scheduled.yml`、毎週月曜)が見つける。
workflow は最新のリリースタグを取り出し、`devenv.lock` が固定する TypeModeling の commit を兄弟に置いて `dotnet restore --use-lock-file` で依存を解決し、その版の `packages.lock.json` を OSV と照合する。
lock file を commit していない版も、restore が書き出す解決の結果で照合する。
この照合は変更を止めず、検出は修正の版のリリースで返す。
package を足すか版を変えたときは、`dotnet restore` が書き換えた `packages.lock.json` を同じ commit に含める。
受入は `--locked-mode` で restore し、食い違う lock file を受け入れない。

受入は送る候補として HEAD の commit を受け入れ、作業ツリーの未 commit の変更は含めない。
`verify:push` は候補を受入専用の worktree(`.devenv/state/accept/effectsystem-dotnet`)へ取り出し、`devenv.yaml` の `typemodeling-dotnet` が固定する TypeModeling の commit の写しを、同じ親の下へ `typemodeling-dotnet` の名で兄弟として置く。
その worktree で依存を restore し、`verify:push:run` で `verify-push` を上限付きで走らせる。
build は隣の `typemodeling-dotnet` を相対の path で参照するので、受入の合否は隣の live checkout の版によらず、固定した版で決まる。
作業中の確認 `verify` と分析は、共同開発のため、隣の live checkout の TypeModeling で build する。
写しは固定した commit が変わったときだけ作り直し、受入専用の worktree と写しの build の出力は走行をまたいで使い回し、worktree の追跡外で無視されない file は走行の前に消す。
二つの受入が同じ置き場を同時に使わないよう、`verify:push` は錠を取る。

solution の build は cache せず、毎回 MSBuild の依存評価を通して、隣接する TypeModeling の変更も反映する。
`--no-restore` の build は git 管理外の restore の成果物、隣接する TypeModeling の checkout、MSBuild の設定を読み、それらを Nx の鍵に完全には表せないためである。
Nx は build が出力した各 test project の実行ファイル一式を入力として、runtime、analyzer、Testing API のテスト結果を再利用する。
Nx は wildcard を含む `outputs` の file を `dependentTasksOutputFiles` の鍵に拾わず、実行ファイルが変わっても古い結果を再利用するので、build の `outputs` は各 test project の出力の directory を literal で宣言する。
SelfAuditTests は、`dependentTasksOutputFiles` を入力に持つ target ごとに、依存の target の `outputs` がその directory を wildcard 無しで名指すことを確かめる。
SelfAuditTests は、DLL に埋め込んだ source の path から検査する checkout を決め、Git の `.csproj` の棚卸しと solution の build し直しを含む。
worktree と clone の間で共有する Nx の local cache から別の checkout の合格を再利用しうるので、SelfAuditTests は cache しない。
利用側の repository を組み立てて build する結合テストも、workspace 外の入力を網羅できないため cache しない。
受入は影響範囲で検査を省かず全ての test suite を走らせるので、cache を使わずに全量を再実行する入口は置かない。

analyzer の test は、不変の platform metadata 参照を `PlatformMetadata` で一度だけ作って共有する。
利用側と参照用の compilation、および解析状態は検査ごとに作る。

mutation の分析は受入と別の走行であり、上限、取り消し、終了状態を受入と共有しない。
分析の入口は `nice -n 19` で起動し、受入と作業中の確認より低い優先度で走らせる。
開発機では、利用者の環境の低優先度の枠(`systemd-run --user --scope -p CPUWeight=idle` など)の中で起動する。
mutation の対象とテストの対は Nx の task に宣言し、変更箇所の選択は mutation-dotnet の `--since` と `--changed-lines` に委ねる。
project 独自の差分 planner は置かない。
変更行だけの分析であり、未変更の caller や test だけの変更から届く影響範囲は分析済みとしない。
変更行の分析は作業の終わりに一回走らせ、その変更が持ち込んだ未検出を完了の報告の前に読む。
分析が終わっていなければ、完了の報告を待たせず、分析を未完了と報告する。
全対象の分析は、未検出を file、mutator、置換、元の行の組を鍵に `.mutation-output/full/undetected.tsv` へ残し、前回に無かった組を commit の識別子を添えて git 管理外の `docs/backlog/mutation.md` へ追記する。
後で同じ箇所を変える変更は、その差分に重なる未検出だけを完了の報告で扱う。
生の report と終了状態は `.mutation-output/` と Nx の実行記録で確認する。
`exit-status` が `running` のままなら、終了コードを記録する前に中断されており、完了した分析として扱わない。
変更行の分析は同じ比較元で `run` と `changed-lines` を続けて実行し、生の終了コードをそれぞれ `selected/exit-status` と `selected/changed-lines-exit-status` に残す。
後者が `not-run` なら生成段が成功しておらず、`running` なら報告の判定が完了していない。
`exit-status` が 3 なら、`run` は終わったが判定の無い mutant が残っており(`run.state` が `unjudged`)、報告の判定と未検出の記録は続け、入口は未検出が無ければ状態 3 で終わる。
`exit-status` が 129、130、143 なら、`run` は `SIGHUP`、`SIGINT`、`SIGTERM` で中断して部分の報告を書いており、その報告は判定せず、完了した分析として扱わない。
分析の未実行、未分類、未検出数や score を commit、push、merge、release の承認条件にしない。
未検出は製品の欠陥、test の不足、等価変異、許容する差分、別の property の責任範囲、runner の失敗に分類する。

テストの置き場(`tests/`)の外にある判定器は、root の `.gitattributes` に `judge` 属性で宣言する。
同じ変更で変えた判定器は、比較元の宣言で `git --attr-source=<比較元> diff --name-status <比較元> -- ':(attr:judge)'` から挙げ、`tests/` と `.gitattributes` 自体の変更と合わせて出所を示す。
`Directory.Build.props`、`EffectSystem.Analysis.props`、`EffectSystem.Solution.targets` は、判定器と build の設定や利用側へ配る内容が混在するので宣言しない。
これらを変えたら、差分から判定器の変更として挙げて出所を示す。

関数の複雑さ(S3776)の抑止は、git 管理外の `docs/conformance-baseline.json` に記録した既存の member に限り、新しい抑止を加えない。
違反を解消したら、同じ commit で `SuppressMessage` と台帳の行を削除する。

## 文書

公開する文書は README(英語)・README.ja(日本語)・CHANGELOG(英語)・CONTRIBUTING・LICENSE に限る。
設計メモ、基線台帳、mutation の backlog は git 管理外の `docs/` に置く。
判断の理由は commit と、その選択をしたコードの注釈に置き、判断ごとの文書を作らない。
今も効く既定からの逸脱は、README の「Architecture standard」の節の一覧に置く。
日本語の文書は、architecture-standard の `principles/documentation/sentence-endings.md` に従い、段落と箇条書きを句点で終わる完結した文で書き、一つの文を一行に置く。

## リリース

1. `devenv shell -- npm run verify:push` を通し、既存の分析で判明した製品の欠陥を修正する。
   続けて `devenv shell -- npx nx run effectsystem:scan-dependencies --skip-nx-cache` で、lock file を変えていなくても公開後に増えた既知脆弱性を照合し直す。
   mutation の未実行や未検出数は release の承認条件にしない。
2. `develop` で `CHANGELOG.md` に、セマンティックバージョニングに従う該当バージョンの節を追記する。
3. `chore: X.Y.Z のリリース準備` でコミットし、`develop` へマージする。
4. `main` を該当コミットへ進め、`vX.Y.Z` タグを付ける。

registry への配布は行わない。
利用側は checkout したリポジトリのリリースタグを参照する。
