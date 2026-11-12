[English](README.md) | [日本語](README.ja.md)

# EffectSystem

EffectSystem は、処理に必要な依存関係、予期される失敗、成功時の値を型で表す C# ライブラリ。処理は `EffectRuntime` へ渡すまで実行されない。

## 問題

素の C# では、メソッドの型からは、どの依存へ届くか、呼び出し側が処理すべき失敗は何か、処理がいつ走るかが読めない。時刻や I/O はどこにでも紛れ込み、失敗の扱いは慣習に散り、テストは隠れた状態に依存する。

## 提供するもの

- `Effect<TRequirements, TFailure, TValue>` は、依存関係・予期される失敗・成功値をすべて型引数に持つ処理の記述。組み立ててからアプリケーションの起動箇所で実行するため、依存と失敗の扱いをメソッドの型から確認できる
- `EffectRuntime` は実行機。失敗・予期しない例外・キャンセルは `EffectExit` の別の終了状態で、`TFailure` に例外やキャンセルを混ぜる必要がない
- Roslyn Analyzer は、時刻や I/O の直接利用、依存関係の迂回、実行箇所など、型だけでは表せない規則を build 時に検査する
- `EffectSystem.Testing` は、コンパイル済み参照、ソリューション全体の型階層、Analyzer 参照の欠落という Analyzer に見えない範囲を architecture test で検査する

## 動作要件と配布

ランタイムと Testing API は .NET 10、Analyzer は `netstandard2.0` を対象にする。現在のリリースは `v0.1.0`。registry には公開せず、利用側リポジトリと同一 workspace にリリースタグを checkout し、`ProjectReference` で参照する。

## 取り込み

利用する project からランタイムと二つの Analyzer を参照する。相対パスは配置に合わせて変更する。

```xml
<ItemGroup>
  <ProjectReference Include="../effectsystem-dotnet/src/EffectSystem/EffectSystem.csproj" />
  <ProjectReference Include="../effectsystem-dotnet/src/EffectSystem.Analyzers/EffectSystem.Analyzers.csproj"
                    OutputItemType="Analyzer"
                    ReferenceOutputAssembly="false" />
  <ProjectReference Include="../typemodeling-dotnet/src/TypeModeling.Analyzers/TypeModeling.Analyzers.csproj"
                    OutputItemType="Analyzer"
                    ReferenceOutputAssembly="false" />
</ItemGroup>
```

`EffectSystem.Analyzers` は Effect の利用規則を、`TypeModeling.Analyzers` は `EffectExit` などの閉じた型階層への網羅的な `switch` を検査する。`Effect` を使うすべての project に両方を指定する。

## 最小例

成功する Effect を作り、成功値を `Map` で変換してから実行する。`EffectExit` の四つの結果を、`default` や破棄パターンを使わずに処理する。

```csharp
using EffectSystem.Domain;

var context = new EffectContext<NoRequirements, string>();
Effect<NoRequirements, string, int> effect =
    context.Succeed(20).Map(value => value + 1);

var runtime = new EffectRuntime<NoRequirements>(NoRequirements.Shared);
EffectExit<string, int> exit =
    await runtime.Run(effect, CancellationToken.None);

var message = exit switch
{
    EffectExit<string, int>.Succeeded succeeded =>
        $"成功: {succeeded.Value}",
    EffectExit<string, int>.Failed failed =>
        $"予期される失敗: {failed.Failure}",
    EffectExit<string, int>.Defected defected =>
        $"予期しない例外: {defected.Exception.Message}",
    EffectExit<string, int>.Canceled =>
        "キャンセル",
};

Console.WriteLine(message);
```

`Succeed` と `Map` は処理の記述を返すだけで、実行は `runtime.Run` の呼び出し時。

## Effect の型引数

| 型引数 | 表すもの |
| --- | --- |
| `TRequirements` | 実行時に必要な依存関係。`IEffectRequirements` を継承した型で表す |
| `TFailure` | 呼び出し側が処理する、予期される失敗の型 |
| `TValue` | 成功時に返す値の型 |

依存関係がない処理には `NoRequirements` を使う。失敗・予期しない例外・キャンセルは別の終了状態のため、`TFailure` に混ぜる必要はない。

## 依存関係を実行時に渡す

依存関係ごとに `IEffectRequirements` を継承するインターフェースを定義し、Effect を返すメソッドの制約に指定する。次の例は既存の `IClock` と `IRequireClock` で現在時刻を要求する。

```csharp
using EffectSystem.Application;
using EffectSystem.Domain;

var requirements = new ClockRequirements(
    new FixedClock(new DateTimeOffset(
        2026, 7, 29, 12, 0, 0, TimeSpan.Zero)));
var runtime = new EffectRuntime<ClockRequirements>(requirements);

Effect<ClockRequirements, string, string> effect =
    CurrentTime<ClockRequirements>();
EffectExit<string, string> exit =
    await runtime.Run(effect, CancellationToken.None);

static Effect<TRequirements, string, string> CurrentTime<TRequirements>()
    where TRequirements : IRequireClock =>
    Clock.Now<TRequirements, string>()
        .Map(value => value.ToString("O"));

sealed class ClockRequirements(IClock clock) : IRequireClock
{
    public IClock Clock { get; } = clock;
}

sealed class FixedClock(DateTimeOffset value) : IClock
{
    public DateTimeOffset Now() => value;
}
```

`Clock.Now` は Effect を作る時点では `IClock.Now` を呼ばない。`EffectRuntime` が実行時に `ClockRequirements` から `IClock` を取得するため、本番では `SystemClock` を、テストでは固定値を返す実装を渡せる。

## Never を利用側の失敗型へ広げる

予期される失敗がない Effect は、失敗型に `TypeModeling.Domain.Never` を使う。別の Effect と合成するときは `WidenFailure` で利用側の失敗型へ変換する。

```csharp
using EffectSystem.Domain;
using TypeModeling.Domain;

var sourceContext = new EffectContext<NoRequirements, Never>();
Effect<NoRequirements, Never, int> source =
    sourceContext.Succeed(42);

var targetContext = new EffectContext<NoRequirements, string>();
Effect<NoRequirements, string, int> widened =
    source.WidenFailure(targetContext);
```

`WidenFailure` は要求型と実行タイミングを変えない。引数の `EffectContext` は変換後の失敗型を C# に推論させるためのもの。

## 資源の解放

`EffectContext.AcquireRelease` は資源を取得し、それを使う Effect の終了後に `release` をちょうど一回呼び出す。
取得が成功しなければ、使用も解放も実行しない。
解放は `CancellationToken` を受け取らないため、取り消された使用が解放を中断することはなく、実行は解放の完了まで待つ。

解放が成功した場合は、使用が返した `EffectExit` をそのまま返すか、使用が送出した例外を元の stack trace を保って再送出する。
解放が例外を送出した場合は、`ResourceReleaseException<TFailure, TValue>` を持つ `Defected` を返す。
型付きの `UseOutcome` は、元の `EffectExit` インスタンスを持つ `ResourceUseOutcome<TFailure, TValue>.Returned` か、元の例外インスタンスを持つ `.Threw` である。
`OperationCanceledException` も元のインスタンスを保持し、`InnerException` には解放の例外を格納する。
診断用の outcome は解放が失敗した場合だけ生成し、資源の後始末では送出された取り消し例外を別の終了へ変換しない。
例外の型引数は `AcquireRelease` 呼び出し時点の型であり、後続の `Map` や `MapFailure` が外側の Effect の型を変えても変化しない。

## 未初期化の Effect

`default(Effect<...>)`、既定のままの配列要素、代入されていない field は実行関数を持たない。合成または実行すると `UninitializedEffectException` を送出し、`EffectRuntime.Run` は `Defected` として返す。Analyzer が build 時に見つけられる場合は報告し、この例外はそれ以外を止める実行時の防御。

## Analyzer と architecture test の導入

Analyzer は `Domain`・`Application`・`Infrastructure`・`Composition` の名前空間の区分で検査範囲を決める。Composition Root は依存関係を組み立ててアプリケーションを起動する箇所で、`EffectRuntime.Run` はそこに置く。

Analyzer だけでは、参照先ライブラリの実装、ソリューション全体の型階層、Analyzer 参照の欠落を確認できない。architecture test 用 project から `EffectSystem.Testing` を参照し、コンパイル済みコード、ソースコード、ソリューション構造を検査する。許可項目は空から始め、確認した項目だけを理由とともに追加する。

## 開発

検証は、時間の予算で分けた三つの入口で行う。定義は `devenv.nix` にある。

- `devenv shell verify`(T1、2 分)は、S3776 による関数の複雑さの上限 15 を含む analyzer の警告をすべてエラーとして build し、変更の影響を受ける速いテストを実行する。
- `devenv shell verify-push`(T2、15 分)は、`verify` と変更した行の mutation testing を実行する。
  変更した行に生存または未被覆の mutant が一件でもあれば失敗する。
  作業機の pre-push hook が実行する。
- `devenv shell verify-full`(T3、予算なし)は、`EffectSystem.Testing.Tests` の全件と、ランタイム、Analyzer、Testing API の全量の mutation testing を実行する。
  gate にはせず、新たに検出されなかった mutant を backlog へ追記する。
  release の準備の前に実行する。

変更の範囲は push の基点から測る。基点は、upstream の分岐点、upstream が無ければ `origin/develop` との分岐点。mutation testing には、`devenv.yaml` で release の commit に固定した [mutation-dotnet](https://github.com/YukiIto1999/mutation-dotnet) を build して使う。Analyzer と構造検査は本リポジトリ自身へも適用する。枝と commit と release の規約は [CONTRIBUTING.md](./CONTRIBUTING.md) に、版の記録は [CHANGELOG.md](./CHANGELOG.md) に置く。

## アーキテクチャの標準

アーキテクチャの標準は `/home/nixos/environment/architecture-standard` にある。
準拠の基準は、常に現在の標準本文である。
適用は、標準の README の適用の4則と利用の手順に従う。
決定の記録は git 管理外の `docs/decisions/` にある。

## ライセンス

MIT
