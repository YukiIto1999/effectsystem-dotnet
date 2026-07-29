# EffectSystem

EffectSystemは、処理に必要な依存関係、予期される失敗、成功時の値を型で表すC#ライブラリです。処理は`EffectRuntime`へ渡すまで実行されません。

`Effect<TRequirements, TFailure, TValue>`を組み立ててからアプリケーションの起動箇所で実行するため、依存関係と失敗の扱いをメソッドの型から確認できます。Roslyn Analyzerは、時刻やI/Oの直接利用、依存関係の迂回、実行箇所など、型だけでは表せない規則をビルド時に検査します。

## 動作環境と配布状況

ランタイムとTesting APIは.NET 10を対象にしています。Analyzerは`netstandard2.0`を対象にしています。

現在のリリースは`v0.1.0`です。NuGetなどのパッケージレジストリには公開していません。利用するリポジトリと同じワークスペースにリリースタグをチェックアウトし、`ProjectReference`で参照してください。

## ProjectReferenceで参照する

アプリケーションのプロジェクトからランタイムと二つのAnalyzerを参照します。次の相対パスは、利用するプロジェクトの配置に合わせて変更してください。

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

`EffectSystem.Analyzers`はEffectの利用規則を検査します。`TypeModeling.Analyzers`は`EffectExit`などの閉じた型階層に対する網羅的な`switch`を検査します。`Effect`を使うすべてのプロジェクトに両方を指定してください。

## 最小例

次のプログラムは、成功するEffectを作り、成功値を`Map`で変換してから実行します。`EffectExit`の四つの結果を、`default`や破棄パターンを使わずに処理しています。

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

`Succeed`と`Map`は処理の記述を返すだけです。処理が実行されるのは`runtime.Run`の呼び出し時です。

## Effectの型引数

`Effect<TRequirements, TFailure, TValue>`の型引数には、次の情報を指定します。

| 型引数 | 表すもの |
| --- | --- |
| `TRequirements` | 実行時に必要な依存関係。`IEffectRequirements`を継承した型で表す |
| `TFailure` | 呼び出し側が処理する、予期される失敗の型 |
| `TValue` | 成功時に返す値の型 |

依存関係がない処理には`NoRequirements`を使います。失敗、予期しない例外、キャンセルは別の終了状態です。`TFailure`に例外やキャンセルを混ぜる必要はありません。

## 依存関係を実行時に渡す

依存関係ごとに`IEffectRequirements`を継承するインターフェースを定義し、Effectを返すメソッドの制約に指定します。次の例では、既存の`IClock`と`IRequireClock`を使って現在時刻を要求しています。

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

`Clock.Now`はEffectを作る時点では`IClock.Now`を呼びません。`EffectRuntime`がEffectを実行するときに、`ClockRequirements`から`IClock`を取得します。本番では`SystemClock`を、テストでは固定値を返す`IClock`実装を渡せます。

## Neverを利用側の失敗型へ広げる

予期される失敗がないEffectは、失敗型に`TypeModeling.Domain.Never`を使います。別のEffectと合成するときは`WidenFailure`で利用側の失敗型へ変換します。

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

`WidenFailure`は要求型と実行タイミングを変えません。引数の`EffectContext`は変換後の失敗型をC#に推論させるために使います。

## Analyzerとarchitecture testを導入する

Analyzerは`Domain`、`Application`、`Infrastructure`、`Composition`という名前空間の区分を使って検査範囲を決めます。Composition Rootは、依存関係を組み立ててアプリケーションを起動する箇所です。`EffectRuntime.Run`はComposition Rootに置いてください。

Analyzerだけでは、参照先ライブラリの実装、ソリューション全体の型階層、Analyzer参照の欠落をすべて確認できません。architecture test用プロジェクトから`EffectSystem.Testing`を参照し、コンパイル済みコード、ソースコード、ソリューション構造を検査します。許可項目は空から始め、検査結果を確認した項目だけを理由とともに追加します。

導入例と各検査の役割は[architecture test](./docs/architecture-tests.md)に、各診断の検出範囲は[Analyzerの診断一覧](./docs/analyzers.md)に記載しています。

## 詳細文書

- [文書案内](./docs/README.md)
- [EffectSystemの仕様](./docs/spec.md)
- [Analyzerの診断一覧](./docs/analyzers.md)
- [architecture testの導入](./docs/architecture-tests.md)
- [検証方法](./docs/verification.md)
- [設計判断](./docs/decisions/README.md)
- [変更履歴](./CHANGELOG.md)
- [コントリビューション](./CONTRIBUTING.md)
