# EffectSystemの仕様

この文書は、EffectSystemの公開された動作と保証範囲を定めます。公開APIの実装は[`src/EffectSystem`](../src/EffectSystem/)に、Analyzerは[`src/EffectSystem.Analyzers`](../src/EffectSystem.Analyzers/)にあります。

## 実行モデル

`Effect<TRequirements, TFailure, TValue>`は、依存関係と`CancellationToken`を受け取り、`EffectExit<TFailure, TValue>`を非同期に返す処理を保持する`readonly struct`です。Effectを生成または合成しただけでは、保持された処理は実行されません。

Effectの生成には`EffectContext<TRequirements, TFailure>`を使います。

| メソッド | 動作 |
| --- | --- |
| `Succeed` | 指定した値で成功するEffectを返す |
| `Fail` | 指定した`TFailure`で失敗するEffectを返す |
| `Defect` | 指定した例外を予期しない欠陥として返す |
| `Sync` | 同期処理の評価を実行時まで遅らせる |
| `Try` | 非同期処理を実行し、例外を`TFailure`へ変換する |
| `AcquireRelease` | 資源の取得、利用、解放を一つのEffectにする |
| `Access` | 実行環境から依存関係を読み、`NoRequirements`のEffectを実行する |
| `Traverse` | 各要素のEffectを入力順に実行し、成功値を集める |

Effectの合成には拡張メソッドを使います。

- `Map`は成功値だけを変換します。
- `Bind`は前段が成功した場合だけ次のEffectを実行します。
- `MapFailure`は`Failed`の値だけを変換します。
- `Recover`は`Failed`の場合だけ回復用のEffectを実行します。
- `Zip`は二つのEffectを順番に実行し、両方の成功値を返します。
- `Timeout`は指定時間を超えたことによるキャンセルを`Failed`へ変換します。
- `Provide`は依存関係を先に渡し、要求型を`NoRequirements`に変えます。
- `WidenFailure`は`Never`を失敗型に持つEffectを、利用側の失敗型へ変えます。

`Select`は`Map`、`SelectMany`は`Bind`と`Map`に対応するため、LINQのquery式でも合成できます。`Map`、`Bind`、`Select`、`SelectMany`、`Zip`は、前段が成功しなかった場合に`Failed`、`Defected`、`Canceled`を保ったまま後段を打ち切ります。

実行は`EffectRuntime<TRequirements>.Run`で行います。Composition Root、つまり依存関係を構築してアプリケーションを起動する箇所で、要求を満たす値とEffectを渡します。`Run`から外へ送出された`OperationCanceledException`は`Canceled`に、それ以外の例外は`Defected`に変換されます。

同じEffectを複数回`Run`へ渡した場合、保持された処理も複数回実行されます。Effectは実行結果をキャッシュしません。

## 依存関係

`TRequirements`は`IEffectRequirements`を実装する必要があります。依存関係ごとに`IRequireClock`のようなインターフェースを定義し、Effectを返すメソッドの型制約に指定します。

```csharp
using EffectSystem.Application;
using EffectSystem.Domain;

static Effect<TRequirements, TFailure, DateTimeOffset>
    ReadCurrentTime<TRequirements, TFailure>()
    where TRequirements : IRequireClock =>
    Clock.Now<TRequirements, TFailure>();
```

このシグネチャは、現在時刻を読むために`IRequireClock`が必要だと示します。複数の依存関係が必要な場合は、同じ型引数に複数の制約を指定します。依存関係がない場合は`NoRequirements`を使います。

`EffectContext.Access`は、実行環境から依存関係を読み、その依存関係が返す`Effect<NoRequirements, TFailure, TValue>`を現在の要求型へ接続します。`Clock.Now`と`IdMint.Mint`はこの形で実装されています。

`[EffectEnvironment]`を付けた`partial`型は、実装する`IRequire*`インターフェースのプロパティとコンストラクターをSource Generatorで生成できます。生成を使わず、`IRequire*`を手作業で実装しても構いません。

依存関係の具象実装はComposition Rootで構築します。`Domain`や`Application`の名前空間で`IServiceProvider`から依存関係を取得すると、必要な依存関係がEffectの型に現れません。

## 失敗と実行結果

`EffectExit<TFailure, TValue>`には四つの状態があります。

| 状態 | 意味 |
| --- | --- |
| `Succeeded` | 処理が成功し、`TValue`を返した |
| `Failed` | 呼び出し側が処理できる`TFailure`で終了した |
| `Defected` | 予期しない例外または不正な状態で終了した |
| `Canceled` | 処理がキャンセルされた |

呼び出し側は四状態を網羅する`switch`式で結果を処理します。`default`と破棄パターンを置かないため、状態が追加されたときに未処理の分岐をビルドで検出できます。

`EffectContext.Try`は、処理本体が送出した`OperationCanceledException`を`Canceled`へ変換します。それ以外の例外は`onError`に渡し、戻り値を`Failed`にします。`onError`自身が例外を送出した場合、その例外は`EffectRuntime`で`Defected`になります。

`Recover`が処理するのは`Failed`だけです。`Defected`と`Canceled`はそのまま返します。回復できる業務上の失敗を`TFailure`に置き、プログラムの欠陥やキャンセルとは分けてください。

`WidenFailure`は`Effect<TRequirements, Never, TValue>`を`Effect<TRequirements, TFailure, TValue>`へ変換します。要求型は変わらず、変換時にEffectを実行しません。通常は作れない`Failed<Never>`を受け取った場合は`InvalidOperationException`を持つ`Defected`へ変換します。

## 資源とキャンセル

`AcquireRelease`は、取得用Effectが成功した場合に限り`use`を実行します。取得に成功した後は、`use`が成功、失敗、欠陥、キャンセルのどれで終わっても`release`を一度実行します。取得に失敗した場合は、資源がないため`release`を呼びません。

`release`は`CancellationToken`を受け取りません。解放処理が例外を送出すると、その例外は`EffectRuntime`で`Defected`になります。

`EffectRuntime.Run`へ渡した`CancellationToken`はEffectに伝播します。キャンセルは協調的です。Effect内の処理がトークンを監視しない場合、トークンをキャンセルしても処理は停止しません。

`Timeout`は外側のトークンと時間制限用のトークンを連結します。処理が`Canceled`を返した時点で、時間制限用トークンだけがキャンセル要求済みなら、`onTimeout`が返す`Failed`へ変換します。外側のトークンもキャンセル要求済みの場合は`Canceled`のまま返します。

`Traverse`は逐次実行です。並列実行APIは提供していません。途中の要素が成功以外で終わると、それ以降の要素を実行しません。

## Analyzerが保証する範囲

AnalyzerはC#のソースとRoslynの型情報を使い、次の規則をビルド時に検査します。

- `Domain`と`Application`で、既知の時刻、乱数、I/O、可変なグローバル状態を直接使わないこと
- `EffectRuntime.Run`を`Domain`、`Application`、`Infrastructure`から呼ばないこと
- 宣言していない依存関係へ型変換したり、クロージャーで依存関係を隠したりしないこと
- `[EffectEnvironment]`を付けた型が生成条件を満たすこと
- `default(Effect<...>)`などの未構築値を作らないこと
- Effectの型を`object`などへ消去し、後から復元しないこと
- `Domain`と`Application`で依存関係の実体や副作用を起こすデリゲートを保持しないこと
- `Domain`と`Application`で`Sync`、`Try`、`AcquireRelease`から処理本体を直接作らないこと
- `Domain`と`Application`に再代入可能なフィールドなどを置かないこと
- `Domain`と`Application`で副作用を起こすデリゲートを呼び出したり、別のメソッドへ渡したりしないこと

名前空間の区分は、完全修飾名を`.`で分けた各部分で判定します。`Domain`または`Application`を含む名前空間を検査対象とし、外側に`Infrastructure`または`Composition`がある場合は除外します。詳しい検出対象と例外は[Analyzerの診断一覧](./analyzers.md)にあります。

Analyzerは生成コードを解析しません。一部の診断は同じコンパイルにあるメソッドやプロパティだけを追跡します。参照先アセンブリの実装、reflectionや`dynamic`を使う経路、コンパイル後に追加される型までは完全に検査できません。

## 利用するリポジトリで追加する検査

Analyzerの対象外を補うため、利用するリポジトリにはarchitecture testを追加します。

- `MetadataCalleeConformance`で、出荷アセンブリから呼ばれる外部APIをコンパイル済みILから検査します。
- `DelegateLedgerConformance`で、値を返すデリゲートの宣言と参照をソースから検査します。
- `PurePolicyConformance`で、同期的な値変換や比較を担うインターフェースの宣言、利用、実装箇所を検査します。
- `ReflectionTerminationConformance`と`UnsafeTerminationConformance`で、静的解析を回避できるAPIの利用を検査します。
- `SolutionClosureConformance`で、閉じた型階層の外部派生とソリューション内プロジェクトの不足を検査します。
- `AnalyzerAttachmentConformance`と`EffectUsageDetector`で、Effectを使うプロジェクトのAnalyzer参照と診断抑止を検査します。

各検査は違反の文字列を返します。テストでは、違反が一件でもあれば失敗にしてください。許可リストは検査結果を消すための一括除外ではありません。各項目の決定性と副作用をレビューし、対象を限定した項目だけを残します。導入コードは[architecture testの導入](./architecture-tests.md)にあります。

## 非対応と限界

EffectSystemは依存性注入コンテナーではありません。依存関係の生成とライフタイム管理はComposition Rootが担当します。

分散トランザクション、再試行、同時実行数の制御、スケジューリング、ログ記録は提供していません。必要な処理は利用側のadapterでEffectとして定義し、既存の`Map`や`Bind`で合成します。

`Effect`は`readonly struct`のため、C#では`default(Effect<...>)`を構築できます。EFFSYS008がソース上の代表的な生成を検出し、実行時にも未構築値を拒否しますが、Analyzerが参照先アセンブリ内部のgeneric処理まで追跡するわけではありません。

`EffectExit`の派生型は基底型の内側に定義されていますが、C#のrecordが生成するcopy constructorを使ったアセンブリ外からの派生を型だけで完全には防げません。`SolutionClosureConformance.ClosedHierarchyViolations`をCIで実行してください。

EFFSYS001の対象APIは、既知のAPI一覧と型の構造規則に基づきます。未知の外部APIまで自動で副作用の有無を判定しません。出荷アセンブリに対する`MetadataCalleeConformance`が必要です。

NuGetパッケージは公開していません。現在はリリースタグのチェックアウトを`ProjectReference`で参照する方式だけを文書化しています。
