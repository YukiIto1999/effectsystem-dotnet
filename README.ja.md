[English](README.md) | [日本語](README.ja.md)

# EffectSystem

EffectSystem は、処理に必要な依存関係、予期される失敗、成功時の値を型で表す C# ライブラリ。処理は `EffectRuntime` へ渡すまで実行されない。

## 問題

素の C# では、メソッドの型からは、どの依存へ届くか、呼び出し側が処理すべき失敗は何か、処理がいつ走るかが読めない。時刻や I/O はどこにでも紛れ込み、失敗の扱いは慣習に散り、テストは隠れた状態に依存する。

## 提供するもの

- `Effect<TRequirements, TFailure, TValue>` は、依存関係・予期される失敗・成功値をすべて型引数に持つ処理の記述。組み立ててからアプリケーションの起動箇所で実行するため、依存と失敗の扱いをメソッドの型から確認できる
- `EffectRuntime` は実行機。失敗・予期しない例外・キャンセルは `EffectExit` の別の終了状態で、`TFailure` に例外やキャンセルを混ぜる必要がない
- Roslyn Analyzer は、時刻や I/O の直接利用、依存関係の迂回、実行箇所など、型だけでは表せない規則を build 時に検査する
- `EffectSystem.Testing` は、コンパイル済み参照とソリューション全体の型階層という Analyzer に見えない範囲を architecture test で検査する

## 動作要件と配布

ランタイムと Testing API は .NET 10、Analyzer は `netstandard2.0` を対象にする。
現在のリリースは `v0.7.0` である。
registry には公開せず、利用側リポジトリと同一 workspace にリリースタグを checkout し、`ProjectReference` で参照する。
隣接する `typemodeling-dotnet` か、`TypeModelingCheckout` で指す別の置き場([TypeModeling を別の名で置く](#typemodeling-を別の名で置く))に、TypeModeling `v0.6.0` を checkout する。

## 取り込み

repository の全ての project を覆う `Directory.Build.props` から、analysis props を 1 か所で import する。相対パスは配置に合わせて変更する。

```xml
<Project>
  <Import Project="../effectsystem-dotnet/EffectSystem.Analysis.props" />
</Project>
```

この import は、その `Directory.Build.props` の下にある全ての C# project に `EffectSystem.Analyzers` と `TypeModeling.Analyzers` を届けるので、project ごとに Analyzer への参照を書かない。
`EffectSystem.Analysis.props` は、TypeModeling の checkout(既定は隣の `typemodeling-dotnet`)から `TypeModeling.Analysis.props` を取り込む。別に import しない。
`Effect` を使う project は、ランタイムを従来どおり参照する。

```xml
<ItemGroup>
  <ProjectReference Include="../effectsystem-dotnet/src/EffectSystem/EffectSystem.csproj" />
</ItemGroup>
```

`EffectSystem.Analyzers` は Effect の利用規則を、`TypeModeling.Analyzers` は `EffectExit` などの閉じた型階層への網羅的な `switch` を検査する。
analysis が欠けるか弱められると、build は error で失敗する。

| ID | 原因 |
|---|---|
| EFFSYS201 | `EffectSystem.Analyzers` の project が checkout に無い |
| EFFSYS202 | `EffectSystem.Analyzers` が project の Analyzer に含まれない。たとえば `ProjectReference` や `Analyzer` の item を外している |
| EFFSYS016 | EffectSystem の診断の重大度を下げる設定や、診断を抑止する設定がある |
| EFFSYS203 | solution の C# project か、solution の project が参照する C# project が `EffectSystem.Analysis.props` を取り込んでいない(下の説明) |
| TYPMOD201、TYPMOD202、TYPMOD203、TYPMOD204、TYPMOD022 | TypeModeling についての同じ条件。`RunAnalyzers=false` を含む |

EFFSYS016 は、`.editorconfig` や global config で重大度を下げる設定、`dotnet_analyzer_diagnostic.severity` と `dotnet_analyzer_diagnostic.category-Effect.severity` を `none`、`silent`、`suggestion` にする設定、`NoWarn`、`restore` しない `#pragma warning disable`、assembly 全体の `SuppressMessage` を報告する。
この診断は `NotConfigurable` なので、`NoWarn`、`.editorconfig`、ruleset、`#pragma` では抑止できない。

build は、build する構成だけを判定する。`Release` だけにある欠陥は、`Release` を build した時に見つかる。いずれの project の `Release` の build も、`Release` で Analyzer が attach され、止められず、弱められていない場合にだけ通る。出荷する構成は、それぞれ build する。

`Directory.Build.props` を取り込まない project(SDK の props より前か global property で `ImportDirectoryBuildProps` を `false` にしたもの)や、最も近い `Directory.Build.props` が親を import しない project には、この import が届かず、その project 自身は検出できない。
solution の build で検出するには、solution の隣に `Directory.Solution.targets` を置いて、solution の検査を import する。この検査は、隣の checkout の TypeModeling の solution の検査も取り込むので、そちらは別に import しない。

```xml
<Project>
  <Import Project="../effectsystem-dotnet/EffectSystem.Solution.targets" />
</Project>
```

solution の `dotnet build` は、何かを build する前に、props が届かなかった C# project を挙げて、EFFSYS203(TypeModeling の props には TYPMOD204)で失敗する。
検査は solution に載っている C# project から始め、取り込みが届いた project の `ProjectReference` を、project が build する target framework ごとにたどる。
solution に載せていなくても、載っている project が直接または他の project を経て参照する project は検査され、エラーはその project を参照元と合わせて挙げる。
analyzer だけを届ける参照(`OutputItemType="Analyzer"`)はたどらない。
TypeModeling の checkout にある project は、solution に載っていても参照されるだけでも、利用側の code ではなく、TypeModeling の props が届くので、たどらず、届いていないとも数えない。
solution でなく単独の `.csproj` を build した場合と、載っている project のどれからも参照されない project は検査されない。

### TypeModeling を別の名で置く

EffectSystem は、TypeModeling の置き場を MSBuild の property `TypeModelingCheckout` で受ける。
値は絶対 path か、EffectSystem の checkout の root からの相対 path である。
既定は隣の checkout を指す `../typemodeling-dotnet` なので、隣に置く配置では設定は要らない。
runtime と Testing の project はこの置き場の TypeModeling を参照し、`EffectSystem.Analysis.props` はここから `TypeModeling.Analysis.props` を、`EffectSystem.Solution.targets` はここから `TypeModeling.Solution.targets` を取り込む。

二つを別の名で置く場合(たとえば改変の無い写しを `libs/effectsystem` と `libs/typemodeling` に置く場合)は、EffectSystem の checkout を置いた directory に `EffectSystem.Layout.props` という名の file を置き、その中で property を宣言する。

```xml
<!-- libs/EffectSystem.Layout.props -->
<Project>
  <PropertyGroup>
    <TypeModelingCheckout>$(MSBuildThisFileDirectory)typemodeling</TypeModelingCheckout>
  </PropertyGroup>
</Project>
```

EffectSystem の checkout の project は、その checkout 自身の `Directory.Build.props` の下で build され、利用側の `Directory.Build.props` は届かない。
そのため `EffectSystem.Analysis.props` と `EffectSystem.Solution.targets` がこの file を自ら取り込み、checkout は改変しないで済む。
import の前か global property で宣言した `TypeModelingCheckout` は、この file より優先する。

## 最小例

成功する Effect を作り、成功値を `Map` で変換してから実行する。`EffectExit` の四つの結果を、`default` や破棄パターンを使わずに処理する。

```csharp
using EffectSystem.Domain;

var context = new EffectContext<NoRequirements, string>();
Effect<NoRequirements, string, int> effect =
    context.Succeed(20).Map(value => value + 1);

var timeProvider = TimeProvider.System;
var deadline = Deadline.FromBudget(timeProvider, TimeSpan.FromSeconds(10));
var runtime = new EffectRuntime<NoRequirements>(
    NoRequirements.Shared, timeProvider, new ConsoleDeadlineDiagnostics());
EffectExit<string, int> exit =
    await runtime.Run(effect, deadline, _ => "期限超過", CancellationToken.None);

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

sealed class ConsoleDeadlineDiagnostics : IDeadlineDiagnostics
{
    public void RecordOverrun(Deadline deadline, TimeSpan overrun) =>
        Console.Error.WriteLine($"Deadline of {deadline.Budget} exceeded by {overrun}.");
}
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
var timeProvider = TimeProvider.System;
var deadline = Deadline.FromBudget(timeProvider, TimeSpan.FromSeconds(10));
var runtime = new EffectRuntime<ClockRequirements>(
    requirements, timeProvider, new ConsoleDeadlineDiagnostics());

Effect<ClockRequirements, string, string> effect =
    CurrentTime<ClockRequirements>();
EffectExit<string, string> exit =
    await runtime.Run(effect, deadline, _ => "期限超過", CancellationToken.None);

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

sealed class ConsoleDeadlineDiagnostics : IDeadlineDiagnostics
{
    public void RecordOverrun(Deadline deadline, TimeSpan overrun) =>
        Console.Error.WriteLine($"Deadline of {deadline.Budget} exceeded by {overrun}.");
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

逆向きには、`Recover` が handler の失敗型の Effect を返す。全ての失敗を処理する handler は、失敗型が `Never` の Effect を返す。

```csharp
var context = new EffectContext<NoRequirements, string>();
Effect<NoRequirements, Never, int> recovered =
    context.Fail<int>("missing").Recover(failure =>
        new EffectContext<NoRequirements, Never>().Succeed(failure.Length));
```

## 期限と取り消し

request・message・job の境界で `Deadline.FromBudget(timeProvider, budget)` を一度だけ呼び出す。
期限は時計の単調な時刻(`TimeProvider.GetTimestamp`)を記録し、`budget` を `Budget` として保持する。
`Remaining(timeProvider)` はその時刻からの経過時間を引き、期限に達した時点から 0 以下となる符号付きの残り時間を返す。
経過時間は時刻の差と `TimestampFrequency` から整数の正確な計算で換算して tick に切り捨てるので、時刻の周波数によらず、残り時間は期限ちょうどに 0 となる。
`TimeSpan` で表せない残り時間は `-TimeSpan.MaxValue` から `TimeSpan.MaxValue` までに留めるので、符号を反転しても桁あふれしない。
単調な時刻は別の時計では意味を持たないため、期限を作った `TimeProvider` を渡す。
その時計の `GetTimestamp` は、`TimeProvider.System` のように単調で、壁時計の補正に従わない必要がある。
この条件を満たせば、NTP の補正や手動の時刻変更で壁時計が前後に動いても、残り時間と期限の発火は変わらない。
時刻が壁時計に従う時計はこの条件を満たさない。
たとえば `Microsoft.Extensions.TimeProvider.Testing` の `FakeTimeProvider` は `GetUtcNow` の tick を時刻として返すので、`AdjustTime` は残り時間も動かす。
時刻が戻るか飛ぶ時計でも、`Remaining` は上の範囲で定まった値を返すが、その値は時計と共に飛ぶ。
時刻が戻れば残り時間は延び、先へ飛べば縮むか期限を超過する。
期限は壁時計の時刻を持たないため、プロセスの境界を越えるときは `Remaining(timeProvider)` を送り、受け側が自分の時計で `Deadline.FromBudget` を呼び出す。
この相対の時間枠は送信中とキューで待つ間の時間を含まないので、受け側の期限は送り手の期限よりその分だけ遅れて終わる。
配送やキューで待つ時間も期限から差し引く必要がある経路では、絶対の有効期限の時刻を送り、受け側が `Deadline.FromBudget(timeProvider, expiresAt - timeProvider.GetUtcNow() - skew)` で時間枠に換算する。
`skew` には送り手と受け手の時計のずれの最大値を置く。
0.7.0 で `Deadline.At`、コンストラクター `new Deadline(at)`、位置指定の record が持っていた `Deconstruct(out DateTimeOffset at)` を撤去した。
時刻を読んでいたコードは `Budget` か `Remaining(timeProvider)` を読み、時刻 `at` から期限を作っていたコードは `Deadline.FromBudget(timeProvider, at - timeProvider.GetUtcNow())` を呼び出す。
runtime の構築には時計と `IDeadlineDiagnostics` の実装が必須であり、既定値はない。
`Run(effect, deadline, onDeadlineExceeded, cancellationToken)` へ同じ期限を渡し、取り消し token は最後の引数に置く。

runtime が期限用の timer と Effect が観測する唯一の取り消し元を所有して親の token をその取り消し元へ中継し、既に期限切れなら Effect を開始しない。
長い期限は native timer の上限以内の区間へ分けて再設定するため、期限を変更せず、時間枠の最大値も狭めない。
期限と親の取り消しはどちらもその取り消し元が所有する `CancelAsync` の task で通知するため、Effect の callback が例外を送出しても、親の token の `Cancel`・`CancelAsync`・`CancelAfter` の呼出側や native timer の thread へ漏れない。
runtime は親の token の中継を止め、所有する通知の完了と資源の解放を待ってから返す。
callback の欠陥は、元の終了を `UseOutcome` に保持する `Defected(ResourceReleaseException<TFailure, TValue>)` として返る。
解放の開始後に要求された親の取り消しは、完了した Effect へ通知しない。
時計の観測と timer の操作は所有者の排他区間外で実行し、再設定の欠陥による停止を期限超過とは分類せず、親の取り消しと重なっても欠陥とする。
全ての combinator は同じ期限を下流へ渡す。
`Try` の body は `(requirements, deadline, cancellationToken)` を受け取って `ValueTask<TValue>` を返す。
body の呼び出し前に取り消しを確認し、送出された `OperationCanceledException` の帰属判定は runtime に委ねる。
依存先ごとの時間上限は adapter 自身で分類し、全ての取り消し例外を呼び出し側の取り消しとみなさない。

取り消し終了か取り消し例外では、runtime の再設定の欠陥があれば元の例外の `Defected` を返す。
それがなく親の token が取り消されていれば、期限超過と重なっても親を優先する。
親が取り消されていない場合だけ、runtime が所有する期限の取り消しを `Failed(onDeadlineExceeded(deadline))` へ写す。
どちらの取り消し元にも帰属しなければ `Defected(UnattributedCancellationException)` を返し、例外が送出されていれば元のインスタンスを保持する。
返却済みの `Succeeded`・`Failed`・`Defected` は後から観測した取り消しや期限超過で置き換えず、終了時の超過を `RecordOverrun` で記録する。
終了時の時計の観測か診断処理が例外を送出した場合は `Defected(DeadlineDiagnosticsException<TFailure, TValue>)` を返し、`CompletedExit` に元の終了インスタンスを、`InnerException` に観測か診断処理の例外を保持する。
相対時間の `EffectTimeout.Timeout` は削除したため、hop ごとに上限を引き直さず、境界で期限を一度だけ作る。

## 資源の解放

`EffectContext.AcquireRelease` は資源を取得し、それを使う Effect の終了後に `release` をちょうど一回呼び出す。
取得が成功しなければ、使用も解放も実行しない。
解放は `(resource, deadline)` を受け取って `ValueTask` を返す。
`CancellationToken` は受け取らないため、取り消された使用が解放を中断することはなく、実行は解放の完了まで待つ。

解放が成功した場合は、使用が返した `EffectExit` をそのまま返すか、使用が送出した例外を元の stack trace を保って再送出し、送出された取り消し例外は同じインスタンスのまま runtime の帰属判定へ渡す。
解放が例外を送出した場合は、`ResourceReleaseException<TFailure, TValue>` を持つ `Defected` を返す。
型付きの `UseOutcome` は、元の `EffectExit` インスタンスを持つ `ResourceUseOutcome<TFailure, TValue>.Returned` か、元の例外インスタンスを持つ `.Threw` である。
`OperationCanceledException` も元のインスタンスを保持し、`InnerException` には解放の例外を格納する。
診断用の outcome は解放が失敗した場合だけ生成し、資源の後始末では送出された取り消し例外を別の終了へ変換しない。
例外の型引数は `AcquireRelease` 呼び出し時点の型であり、後続の `Map` や `MapFailure` が外側の Effect の型を変えても変化しない。

domain と application のコードがこの形で範囲を開いてよいのは、資源が `IAsyncDisposable` の要求で、解放が `resource.DisposeAsync()` を返すだけで、使用が範囲の中で働く Effect の `Provide` へ資源を渡すだけの場合である。

```csharp
fx.AcquireRelease(
    requirements.Scopes.Open(),
    static (scope, _) => scope.DisposeAsync(),
    scope => SaveAndCommit(order).Provide(scope));
```

それ以外の `AcquireRelease`（EFFSYS011）、その解放の delegate（EFFSYS013）、能力を持つ callback の引数（EFFSYS010）は、そのコードでは引き続き報告される。

runtime が所有する期限用 timer や取り消し通知の解放に失敗した場合も、同じ例外を使う。
この場合の型引数は `Run` の型であり、`UseOutcome.Returned` に実行の終了を保持する。
通知と解放で独立した欠陥が重なった場合は `AggregateException` にまとめ、callback が送出した例外も元のインスタンスのまま保持する。
所有者の欠陥が同じ `Defected` の例外として既に表されていれば、解放で別の欠陥が加わらない限り再度包まない。

## 要素を並行に走査する

`EffectContext.Traverse(items, body)` は、各要素の Effect を順に実行し、成功でない最初の結果で止まる。
`EffectContext.TraverseConcurrent(items, maxConcurrency, body)` は、それらを同時に最大 `maxConcurrency` 個まで並行に実行し、成功値を完了順でなく入力順に並べて返す。

```csharp
var context = new EffectContext<NoRequirements, string>();
int[] pages = [1, 2, 3, 4, 5];
Effect<NoRequirements, string, IReadOnlyList<int>> doubled =
    context.TraverseConcurrent(pages, 2, page => context.Succeed(page * 2));
```

他の combinator と同じく記述を返すだけで、構築では `items` を列挙せず、`body` も呼ばない。
1 未満の `maxConcurrency` は、Effect を構築した時点で `ArgumentOutOfRangeException` を送出する。
実行ごとに `items` を一度だけ列挙し、走っている子が終わるたびに次の子を入力順に始める。
要素が無ければ空の list で成功する。
上限は未完了の非同期の処理の数を限るもので、thread の数ではない。
走査は自ら何も schedule せず、子は自分を始めた thread の上で、最初に完了していない `await` まで走る。
全ての子は、同じ期限と、走査が所有する一つの取り消しの token を受け取る。
走査が受け取った token の取り消しは、その token へ中継する。

成功以外で終えた子が出た時点で、走査は次の子を始めず、走っている子をその token で取り消し、終わるのを待つ。
走査は始めた全ての子が終わってから返り、次の順で終了を決める。

1. 欠陥で終えた子があれば `Defected` を返す。
   例外はその子の例外で、複数なら全ての例外を入力順に持つ `AggregateException` である。
2. 成功以外で最初に終えた子が兄弟を止める前に走査が受け取った token が取り消され、中断した子があれば `Canceled` を返す。
   兄弟を止めた後に届いた取り消しはどの子も中断させていないため、その停止で始めなかった子や取り消された子を数えない。
   runtime は他の Effect と同じく、それを呼び出し側か期限に帰属させる。
3. それ以外で成功しなかった子があれば、成功以外で最初に終えた子の終了を返す。
   取り消された兄弟が後から返した失敗では置き換えない。
4. 全ての子が成功すれば、全ての値を入力順に持つ `Succeeded` を返す。

例外を送出した子は欠陥とし、`OperationCanceledException` を送出した子は取り消しとする。
呼び出し側も走査も要求していない取り消しで走査が終わる場合は、成功以外で最初に終えた子の取り消し例外を runtime へ渡す。
runtime は `Traverse` と同じく、元の例外を持つ `Defected(UnattributedCancellationException)` を返す。
走査は子の取り消しを `CancelAsync` で伝えるので、callback が送出した例外は、失敗した子にも、受け取った token を取り消した呼び出し側にも届かない。
走査はその通知の完了を待ってから返る。
callback が例外を送出した場合は、runtime 自身の通知と同じく、走査の終了を `UseOutcome` に保つ `Defected(ResourceReleaseException<TFailure, IReadOnlyList<TValue>>)` を返す。

## 未初期化の Effect

`default(Effect<...>)`、既定のままの配列要素、代入されていない field は実行関数を持たない。
合成または実行すると `UninitializedEffectException` を送出し、`EffectRuntime.Run` は `Defected` として返す。
Analyzer が build 時に見つけられる場合は報告し、この例外はそれ以外を止める実行時の防御となる。

EFFSYS008 は、class の instance field と自動 property に宣言時の初期化子がなくても、全 constructor の正常終了経路で使用や instance の公開より前に代入されることを証明できれば許可する。
constructor の委譲と compiler が生成する record の複写も調べ、generic field を getter や method 経由で読む場合にも同じ初期化の判定を使う。
`break`・`continue`・`goto` と短絡評価で飛ばされる代入は、初期化と扱わない。
`finally` の代入は、それを実行してから終了する経路の初期化として扱う。
別の instance の field への代入は、自身の初期化として扱わない。
override され得る setter は直接の書込みと扱わず、get-only 自動 property への構築時の代入は getter を呼ばない backing field への書込みとして扱う。
struct と static storage の constructor 内だけでの初期化や、helper method と別 assembly の内部に隠れた代入は、この検査では証明しない。

## Analyzer と architecture test の導入

Analyzer は `Domain`・`Application`・`Infrastructure`・`Composition` の名前空間の区分で検査範囲を決める。
Composition Root は依存関係を組み立ててアプリケーションを起動する箇所で、`EffectRuntime.Run` はそこに置く。
`TimeProvider.CreateTimer` と `ITimer.Change` も原始効果として検査し、利用側の Domain からの直接呼び出しを拒否する。
このライブラリ内の時計の観測と timer の設定も、期限を所有する特定の method だけで許可し、Domain 全体を検査から除外しない。
EFFSYS014 は `Deadline` から別の timeout を作ることを拒否する。
`Deadline.Remaining` か `Deadline.Budget` から導いた遅延が、`CancellationTokenSource` の構築や `CancelAfter`、`Task.WaitAsync`・`Delay`・`Wait`、`TimeProvider.CreateTimer`、`ITimer.Change`、`Timer`、`PeriodicTimer`、`SemaphoreSlim`・`WaitHandle` の時間付き待機、`Thread.Sleep` へ届く形を対象にする。
遅延の由来は、local と引数の到達する定義、算術、`Math.Min`・`Math.Max`、source の見える helper の引数と戻り値、helper が書き込む field と property、既知の delegate を経て追跡する。
helper の引数の個数に上限はない。
条件付き代入は、保存される値だけでなく式の戻り値も追跡し、直接呼び出す delegate、helper に渡す delegate、factory が返す delegate も対象にする。
`??` と `??=` は、左辺か代入先の値が null でないと証明できれば、評価されない右辺と、その例外経路を除く。
null と証明できれば置換後の値だけを残し、証明できなければ両方の候補を残す。
nullable な引数や local の複写を含め、保存された値を後から読むときも、代入を省略した経路で確かめた非 null の条件を保ち、除いた欠如を戻さない。
追跡できない書込み、参照の別名、関数を跨ぐ書込みは、保守的に扱う。
source の見える delegate を返す helper でも、実引数の null・非 null の条件を、書込みを位置で追える local への複写と書込みのない捕捉引数を経て保つ。
実引数が null と確かめられる場合は、右辺による状態の変更を追い、評価を省略する経路を加えない。
捕捉された local が null かどうかの証明は、保守的に扱う。
helper が呼ぶ delegate 引数は、その結果が戻り値・timeout・member への書込み・再構築した `Deadline` のどこへ流れても追う。
delegate 引数への再代入を反映した呼出し先に、実際の引数を束縛する。
既知の callback が捨てた入力の由来は、結果へ伝播させない。
field や primary constructor の引数に保存された delegate は、source で見える呼出し元が渡した実引数から解決する。
source で見える virtual でない factory の method や getter が返す delegate は、factory の引数を呼出し元の値へ束縛して追い、入口が自分で作った `Deadline` の所有も factory を通して保つ。
同じ factory の入れ子や繰り返しの呼出しは、本物の再帰と区別し、深さの上限を設けない。
高階 callback でも、呼出しごとの実引数と closure を作った時点の束縛を区別して追う。
別の delegate を返す callback やカリー化した呼出し、closure の生成前に計算して捕捉した結果も、この束縛を保つ。
delegate の呼出しが返す delegate を解決できない場合は、既知の実引数を結果の由来の候補として残すが、受け取った `Deadline` の同一性は証明しない。
record の positional な delegate property も、constructor と `with` で渡された実引数から解決する。
source に本体がある利用側の演算子と変換は、Roslyn が選んだ method の呼出しとして、被演算子を引数へ束縛して追う。
他の assembly の演算子と変換と、信頼する値型以外の framework の演算子と変換は、被演算子を素通しせず未知の結果とする。
組み込みの演算子と framework の値演算(`TimeSpan`・`DateTimeOffset`・`DateTime`・`Math`・`Nullable<T>`・基本の数値型)は、被演算子の由来をそのまま運ぶ。
test 以外の全ての層を generated code も含めて検査し、EFFSYS001 とは独立に報告する。
例外は、runtime 自身の通知 owner と、自分で作った `Deadline` から timeout を作り `EffectRuntime.Run` へ到達しないと証明できた外側の入口だけである。
外側の入口は、`Domain`・`Application`・`Infrastructure` の区分を持たない名前空間の method を指す。
`Deadline` の所有は、timeout を作る実際の `Deadline` の出所で判定する。
呼出し元から受け取った `Deadline` や field、そこから作り直した `Deadline` は、自分で作った `Deadline` と見なさない。
Run への到達は、source の呼出し、`using`・`foreach`・`await` が暗黙に起動するコード、補間文字列と文字列連結の `ToString`、`dynamic` を含めて探す。
Run に到達しないことの証明でも、`??` と `??=` の左辺が null でないと証明できれば、評価されない右辺を、その中で生成されない lambda の本体も含めて除く。
ほかの入れ子の関数は、従来どおり実行されるものとして保守的に調べる。
program 全体の到達不能性を証明する解析ではない。
property の読み書き、複合代入、分解代入、増減が実際に起動する accessor と演算子を追い、ref を返す property では getter を追う。
暗黙の呼出しには、compiler が選ぶ await の継続登録、foreach の要素変換と解放、using の解放を含む。
解放は、compiler が選んだ pattern の member または解決できた interface 実装を追い、同名の別の解放 method へ置き換えない。
interface を経る暗黙の呼出しは、実装と実行時の受信側の型を確定できる場合だけ証明する。
非 sealed な framework の基底型であることだけでは、実行時の型を確定しない。
async method は framework の async method builder を使う場合だけ証明し、利用側の builder と、暗黙の await が使う extension `GetAwaiter` は証明しない。
`ValueTask` 系の await は、値の由来も証明できる場合だけ例外を与える。
受け取った値、field の読取り、ref の別名の読取り、または書換え可能な ref の別名が作られた変数は、その証明にならない。
暗黙の `MoveNextAsync`・`DisposeAsync` が返す値にも、明示的な await と同じ条件を課す。
framework の呼出しは、明示的な一覧にある member だけを Run へ届かないと扱い、登録済みの callback を起動する `Cancel`・`SetResult`・`Lazy.Value` は含めない。
通常の method 呼出しで interface、virtual、abstract、delegate 引数(呼出し元が渡した実引数でしか決まらない delegate を含む)、`dynamic`、他の assembly を経る呼出し先と、本体を持たない constructor は証明できないものとして、例外を与えない。
framework の collection や comparer が呼ぶ `Equals`・`GetHashCode`・`ToString` は追わない。
adapter が期限と無関係に所有する上限は拒否しない。
EFFSYS015 は受け取った `Deadline` を下流で置き換えることを拒否する。
下流へ渡す `Deadline` は、引数への再代入と helper の戻り値を含む到達する定義が全て呼出し時の値そのままの場合だけ、受け取った `Deadline` と見なす。
到達する定義は、source の順序だけでなく制御の移動と loop の反復も追う。
下流の呼出しより後に書かれた再代入でも、次の反復ではその呼出しへ届き得る。
反復ごとに初期化する local と、前の反復の値を持ち越す変数を区別する。
追跡できない書込みや関数をまたぐ値の流れは、本体全体の書込みを候補とする保守的な判定を残す。
`using` と `foreach` の終了は、内側の `finally` を通過した後に暗黙の解放へ届く値を保つ。
解放時の例外は、本体の中の handler でなく外側の handler へ届く。
iterator の中断では、再開と中断中の破棄の両方の経路を残す。
既知の callback が実引数か捕捉した値をそのまま返す場合も、受け取った `Deadline` は保たれる。
delegate 引数を呼ぶこと自体は置換と見なさない。
構築、`default`、`with`、`FromBudget`、別の `Deadline` の引数、helper や delegate を経て相対時間から作り直す形を対象にする。
nullable な `Deadline` の欠如は、由来を持たない値と区別して扱う。
欠如し得る値の `GetValueOrDefault()` は既定の `Deadline` を返すものとして拒否し、`GetValueOrDefault(deadline)` と欠如し得ない値と guard された `.Value` と受け取った `Deadline` との `??` は許可する。
型引数の helper は、呼び出した実引数を通した場合だけ受け取った `Deadline` を保つ。
無関係な型引数の値と、source で呼出し先を解決できない delegate の結果と、未知の task の待機結果は、未知の `Deadline` として拒否する。
どちらの規則も、同じ compilation の source と署名付き framework の timeout 生成面だけを追う。
他の assembly と dynamic な呼出し先で作られる timeout と置換は検査できない。
build に診断が無いことは、全体の適合の証明ではない。

Analyzer だけでは、参照先ライブラリの実装とソリューション全体の型階層を確認できない。
architecture test 用 project から `EffectSystem.Testing` を参照し、コンパイル済みコード、ソースコード、ソリューション構造を検査する。
許可項目は空から始め、確認した項目だけを理由とともに追加する。

## 開発

初回の検証前と、依存の宣言または TypeModeling の checkout を変更した後は、リポジトリの root で `devenv shell -- dotnet restore EffectSystem.slnx` を実行する。
検証は `--no-restore` で build するため、先に restore を完了させる。

checkout 後と lockfile の変更後は、`devenv shell -- npm ci --ignore-scripts` を実行する。
task graph の正本は `project.json` の Nx 設定であり、devenv は .NET、Node.js、固定した mutation tool の source を供給する。
[mutation-dotnet](https://github.com/YukiIto1999/mutation-dotnet) は、`devenv.yaml` で固定した release の commit から build する。

検証の入口、受入を決める入口、受入と別に走らせる mutation 分析、枝と release の規約は [CONTRIBUTING.md](./CONTRIBUTING.md) に置く。

## アーキテクチャの標準

アーキテクチャの標準は `/home/nixos/environment/architecture-standard` にある。
準拠の基準は、常に現在の標準本文である。
適用は、標準の README の適用の4則と利用の手順に従う。

### 系の性質（architecture-standard の前提の語彙）

- 利用者: 不特定
- 権限の差: なし
- 成果物の流通: 主体の外へ配る
- 到達範囲: 同じ計算機
- 呼び出し元: 同じプロセスだけ
- 永続データ: なし
- 保持の義務: なし
- 個人情報: なし
- 法令や契約の要求: なし
- 外の利用側: いる
- 寿命: 継続する

EffectSystem は自分のプロセスを持たず、利用側のプロセスの中で動くライブラリであり、公開リポジトリのリリースタグで配る。

### 既定からの逸脱

各項目は、エージェントが所有者の確認なしに書いた提案である。

- テストの method の命名: 既定は命名の抑止をテストの entry method だけに絞る。代わりに、テストの project ごとに CA1707 を全体で抑止し、entry 以外の method の名前はレビューで見る。理由は、この repository も依存先も、テストの entry method だけを選んで抑止する suppressor を持たないことである。見直しの契機は、TypeModeling か EffectSystem の analyzer がその suppressor を提供したときである。

## ライセンス

MIT
