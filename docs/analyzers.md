# Analyzerの診断一覧

`EffectSystem.Analyzers`はEFFSYS001からEFFSYS013までを警告として報告します。Analyzerを使うプロジェクトでは、警告をエラーとして扱う設定を推奨します。

多くの診断は名前空間を層の判定に使います。`Domain`または`Application`という部分を含む名前空間が中心の検査対象です。外側に`Infrastructure`または`Composition`という部分がある場合は対象外です。EFFSYS002は`Infrastructure`も検査します。

各診断の「限界」には、その診断だけでは保証できない範囲を記載しています。architecture testで補う検査は[architecture testの導入](./architecture-tests.md)を参照してください。

## EFFSYS001: 外部状態を直接使っている

### 検出対象

`Domain`と`Application`で、既知の時刻、乱数、識別子生成、ファイルシステム、データベース、外部通信APIを直接呼ぶコードを検出します。可変なstaticフィールドやプロパティへの書き込み、staticイベントの購読、`Stream`、`Socket`、`WaitHandle`、`SafeHandle`などのOS資源を取得する構築やfactoryも対象です。

### 対象外

`Infrastructure`と`Composition`、`MemoryStream`のようにOS資源を取得しないメモリ内処理は対象外です。基準パスを明示する`Path.GetFullPath(path, basePath)`のように、作業ディレクトリなどの暗黙の状態を読まないoverloadも対象外です。

### 限界

既知のAPI一覧と型の継承関係による早期検出です。未知のライブラリにある副作用を自動では判定しません。コンパイル済みアセンブリには`MetadataCalleeConformance`を追加してください。

### 主要テスト

- [`Effsys001NondeterminismTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys001/Effsys001NondeterminismTests.cs)
- [`Effsys001ExternalCommunicationTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys001/Effsys001ExternalCommunicationTests.cs)
- [`Effsys001StreamAcquisitionTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys001/Effsys001StreamAcquisitionTests.cs)
- [`Effsys001StaticEventTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys001/Effsys001StaticEventTests.cs)

## EFFSYS002: Effectを境界の外で実行している

### 検出対象

`Domain`または`Application`という部分を持つ名前空間と、完全修飾名に`.Infrastructure`を含む名前空間からの`EffectRuntime.Run`呼び出しを検出します。同じコンパイルから参照できる内部APIの`Effect.Run`も対象です。

### 対象外

`Composition`からの実行と、EffectSystem自身による`Effect`の実装は対象外です。ただし、名前空間の完全修飾名に`.Infrastructure`も含まれる場合は、`Composition`を含んでいても検出対象です。

### 限界

呼び出し元の名前空間で境界を判定します。ルート名前空間が`Infrastructure`だけの場合は`.Infrastructure`という文字列を含まないため検出しません。reflectionや`dynamic`を通した実行も検出しません。Composition Root以外のコードを`Composition`名前空間へ置くと、診断だけでは不適切な実行箇所を区別できません。

### 主要テスト

- [`Effsys002RuntimeBoundaryTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/Effsys002RuntimeBoundaryTests.cs)

## EFFSYS003: 宣言していない依存関係を使っている

### 検出対象

`IEffectRequirements`の値を、型制約にない`IRequire*`へ変換するcast、`is`、`as`、型パターンを検出します。`Bind`と`SelectMany`が返すEffectで要求型を広げる経路、`Access`内で保証されていない依存関係を使う経路も調べます。同じコンパイルにあるメソッド、ローカル関数、プロパティgetterをたどります。

### 対象外

型制約で宣言済みの依存関係だけを使う処理、`NoRequirements`から依存関係を復元しない処理、依存関係ではない値のインターフェースは対象外です。`Infrastructure`と`Composition`も対象外です。

### 限界

メソッド本体の追跡は同じコンパイル内に限られます。参照先アセンブリのメソッド本体、reflection、`dynamic`を通る経路は完全には追跡しません。`Bind`と`Access`の追跡は早期警告であり、型の制約を正しく保つことが基本です。

### 主要テスト

- [`Effsys003CastTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys003/Effsys003CastTests.cs)
- [`Effsys003BindTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys003/Effsys003BindTests.cs)
- [`Effsys003AccessTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys003/Effsys003AccessTests.cs)
- [`Effsys003ReferenceAssemblyTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys003/Effsys003ReferenceAssemblyTests.cs)

## EFFSYS004: 捕捉した依存関係で要求型を迂回している

### 検出対象

`Domain`と`Application`で、フィールド、プロパティ、引数、ローカル変数にある依存関係のインターフェースをlambdaやローカル関数が捕捉し、`NoRequirements`のEffectから使う経路を検出します。デリゲートを返すhelper、フィールドやプロパティに格納したデリゲート、同じコンパイルにある呼び出し先も追跡します。

### 対象外

依存関係を`TRequirements`の制約に宣言して`EffectContext.Access`から読む処理は対象外です。同期的な値変換や比較だけを表すインターフェースも、依存関係のインターフェースとは区別します。

### 限界

呼び出し先の追跡は同じコンパイル内です。参照先アセンブリ、reflection、`dynamic`、実行時に組み替えられるデリゲートの全経路は検出できません。

### 主要テスト

- [`Effsys004CapturedMaterialTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys004/Effsys004CapturedMaterialTests.cs)
- [`Effsys004ConditionalFlowTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys004/Effsys004ConditionalFlowTests.cs)
- [`Effsys004DelegateMemberTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys004/Effsys004DelegateMemberTests.cs)

## EFFSYS005: EffectEnvironmentをpartialで宣言していない

### 検出対象

`[EffectEnvironment]`を付けた型、またはその型を囲む型に`partial`がない場合に検出します。複数の宣言部分がある型では、すべての部分に`partial`が必要です。

### 対象外

`[EffectEnvironment]`を使わず、`IRequire*`を手作業で実装する型は対象外です。

### 限界

Source Generatorがコードを追加できる宣言形だけを検査します。診断がある場合は環境コードを生成しません。

### 主要テスト

- [`Effsys005Tests`](../tests/EffectSystem.Analyzers.Tests/generation/Effsys005Tests.cs)

## EFFSYS006: EffectEnvironmentに要求インターフェースがない

### 検出対象

`[EffectEnvironment]`を付けた型が、`IEffectRequirements`を継承し、名前が`IRequire`で始まるインターフェースを一つも実装していない場合に検出します。

### 対象外

一つ以上の`IRequire*`を直接または継承関係から実装する型は対象外です。

### 限界

インターフェースの名前と継承関係を生成対象の判定に使います。`IEffectRequirements`だけを直接実装しても生成対象の要求インターフェースにはなりません。

### 主要テスト

- [`Effsys006Tests`](../tests/EffectSystem.Analyzers.Tests/generation/Effsys006Tests.cs)

## EFFSYS007: 要求インターフェースのプロパティが衝突している

### 検出対象

一つの`[EffectEnvironment]`型が実装する複数の`IRequire*`に、同名で互換性のないプロパティがある場合に検出します。型、参照種別、getterとsetterの有無、引数数を比較します。

### 対象外

同名でもシグネチャが一致するプロパティは一つにまとめて生成するため、対象外です。異なる名前のプロパティも衝突しません。

### 限界

プロパティのシグネチャだけを比較します。同じ型と名前でも意味が異なる依存関係は区別できないため、要求インターフェース側で別の名前を付けてください。

### 主要テスト

- [`Effsys007Tests`](../tests/EffectSystem.Analyzers.Tests/generation/Effsys007Tests.cs)

## EFFSYS008: 未構築のEffectを生成している

### 検出対象

`default(Effect<...>)`、引数なしの`new Effect<...>()`、要素を初期化していないEffect配列、初期化子のないEffect型のフィールドと自動プロパティを検出します。同じコンパイルにあるgeneric処理から`default(T)`や`new T()`がEffectとして具体化される経路も調べます。

### 対象外

`EffectContext`の生成メソッドから作ったEffectは対象外です。参照先アセンブリにあるgenericメソッドの本体は解析しません。

### 限界

generic処理と格納先の追跡は早期警告です。すべてのゼロ初期化経路をコンパイル時に検出するものではありません。未構築のEffectを操作または実行した場合は、ランタイム側も`InvalidOperationException`で拒否します。

### 主要テスト

- [`Effsys008ConstructionTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys008/Effsys008ConstructionTests.cs)
- [`Effsys008GenericDetectionTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys008/Effsys008GenericDetectionTests.cs)
- [`Effsys008ReferenceAssemblyTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys008/Effsys008ReferenceAssemblyTests.cs)

## EFFSYS009: Effectの型情報を消去または復元している

### 検出対象

`Domain`と`Application`で、Effectから`object`などの別の実行時型への変換、または別の実行時型からEffectへの変換を検出します。明示的なcastと暗黙変換の両方が対象です。

### 対象外

同じEffect型を包むnullable値との変換と、Effect同士の変換は対象外です。`Infrastructure`と`Composition`も対象外です。

### 限界

Roslynが型を確定できる変換だけを扱う早期警告です。reflection、`dynamic`、非genericコレクションを介した全経路は追跡しません。CLRは異なる要求型への不正なunboxを拒否しますが、同じ要求型への復元による設計上の問題までは防ぎません。

### 主要テスト

- [`Effsys009ErasureTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys009/Effsys009ErasureTests.cs)
- [`Effsys009CompilerBackstopTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys009/Effsys009CompilerBackstopTests.cs)

## EFFSYS010: 依存関係や副作用を起こすデリゲートを保持している

### 検出対象

`Domain`と`Application`にあるフィールド、自動プロパティ、引数、ローカル変数、パターン変数を検査します。依存関係を提供するインターフェース、または`void`、`Task`、`ValueTask`を返すデリゲートを保持する宣言が対象です。配列やgeneric型の内側にある対象デリゲートも再帰的に調べます。

### 対象外

`TRequirements`から`Access`内で得た値と、Effectの合成に由来するcallback引数は対象外です。`IOrderedEnumerable<T>`などの値を運ぶインターフェース、.NETの比較インターフェース、同期的な値変換だけを持つプロジェクト内のインターフェースも対象外です。

### 限界

インターフェースの分類はメンバーのシグネチャと定義元を使います。プロジェクト内で定義した同期的な値変換インターフェースについて、実装型と利用箇所が許可した範囲にあるかは`PurePolicyConformance`で別に検査します。

### 主要テスト

- [`Effsys010DeclarationTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys010/Effsys010DeclarationTests.cs)
- [`Effsys010InterfaceContractClassifierTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys010/Effsys010InterfaceContractClassifierTests.cs)
- [`Effsys010NestedCarrierMaterialTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys010/Effsys010NestedCarrierMaterialTests.cs)
- [`Effsys010CallbackTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys010/Effsys010CallbackTests.cs)

## EFFSYS011: DomainまたはApplicationでEffectの処理本体を作っている

### 検出対象

`Domain`と`Application`からの`EffectContext.Sync`、`Try`、`AcquireRelease`の呼び出しとmethod group参照を検出します。実行用デリゲートを引数に取る内部の`Effect`コンストラクターも対象です。

### 対象外

`Succeed`、`Fail`、`Defect`と、`Map`や`Bind`などの合成処理は対象外です。`Infrastructure`、`Composition`、EffectSystem自身の実装も検査しません。アセンブリ名が`.Tests`を含むか`.Test`で終わる場合と、アセンブリ名が`EffectSystem.Integration`の場合も対象外です。

### 限界

既知の生成APIへの直接参照を検査します。別のメソッドで包んだ処理本体の実装を参照先アセンブリまで追跡しません。出荷アセンブリから呼ばれるAPIは`MetadataCalleeConformance`でも検査してください。

### 主要テスト

- [`Effsys011FactoryCallTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys011/Effsys011FactoryCallTests.cs)
- [`Effsys011MethodGroupTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys011/Effsys011MethodGroupTests.cs)
- [`Effsys011ScopeTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys011/Effsys011ScopeTests.cs)

## EFFSYS012: 長期間保持する可変状態を宣言している

### 検出対象

`Domain`と`Application`のフィールド、自動プロパティ、イベントを検査します。instanceフィールドは再代入可能な宣言、instance自動プロパティは`set`を持つ宣言が対象です。staticフィールドとstatic自動プロパティは、再代入できる宣言に加えて、保持する値の型が不変と判定できない宣言も対象です。classとstructのprimary constructor引数をメソッドから書き換える処理も検出します。

### 対象外

instanceの`readonly`フィールド、`init`だけを持つinstance自動プロパティ、不変と判定できるstatic値は対象外です。`FrozenJsonOptions.Frozen`で凍結した`JsonSerializerOptions`の公開も対象外です。`Infrastructure`と`Composition`は検査しません。

### 限界

instanceの`readonly`フィールドが参照するオブジェクト内部の変更は、この診断では検出しません。不変型の判定は既知のframework型、readonly値型、閉じた型階層などの構造に基づきます。メソッド内部だけに存在する一時的な可変値は長期間保持されないため対象外です。

### 主要テスト

- [`Effsys012InstanceStorageTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys012/Effsys012InstanceStorageTests.cs)
- [`Effsys012StaticStorageTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys012/Effsys012StaticStorageTests.cs)
- [`Effsys012PrimaryConstructorTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys012/Effsys012PrimaryConstructorTests.cs)
- [`Effsys012FrozenJsonTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys012/Effsys012FrozenJsonTests.cs)

## EFFSYS013: 副作用を起こすデリゲートを実行または転送している

### 検出対象

`Domain`と`Application`で、`void`、`Task`、`ValueTask`、`Task<T>`、`ValueTask<T>`を返すデリゲートを直接呼び出す処理を検出します。そのデリゲートを別のメソッドやコンストラクターの引数へ渡す処理も、呼び出し先を限定せずに検出します。

### 対象外

値を同期的に返すデリゲートと、Effectを返すデリゲートは対象外です。`Infrastructure`、`Composition`、EffectSystem自身の実装も検査しません。アセンブリ名が`.Tests`を含むか`.Test`で終わる場合と、アセンブリ名が`EffectSystem.Integration`の場合も対象外です。

### 限界

各式の静的なデリゲート型で判定します。`object`や`dynamic`へ型を消去してから実行する経路は検出しません。値を同期的に返すデリゲートの宣言と参照は、`DelegateLedgerConformance`で検査します。

### 主要テスト

- [`Effsys013InvocationTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys013/Effsys013InvocationTests.cs)
- [`Effsys013ArgumentTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys013/Effsys013ArgumentTests.cs)
- [`Effsys013InvocationScopeTests`](../tests/EffectSystem.Analyzers.Tests/diagnostics/effsys013/Effsys013InvocationScopeTests.cs)
