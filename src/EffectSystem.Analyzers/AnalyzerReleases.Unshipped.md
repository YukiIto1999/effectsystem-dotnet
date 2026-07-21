; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md
; EFFSYS001: 原始効果を外部通信、永続化、可変グローバル状態まで拡張
; EFFSYS001: FileInfo、DirectoryInfo、Path.GetTempFileName、StreamReader、StreamWriter の I/O を追加
; EFFSYS001: FileInfo、DirectoryInfo、FileSystemInfo の filesystem 状態 property を追加
; EFFSYS001: Dapper SqlMapper の IDbConnection extension method を永続化 I/O に追加
; Early warning EFFSYS004: method group が指す同一 compilation の通常 method とその callee を再帰走査し、property 経由の依存使用を追加
; Early warning EFFSYS004: delegate-valued field と property の initializer、assignment、getter から delegate local と method group を不動点まで解決
; Early warning EFFSYS004: conditional、coalesce、switch arm、分岐から到達する delegate local と delegate 返却 helper を不動点まで解決
; Early warning EFFSYS003: Bind と SelectMany の lambda および同一 compilation の method group による要求型消去と Access の未保証能力使用を検出
; Early warning EFFSYS003: method group から到達する同一 compilation の callee と property getter を不動点まで追跡
; Early warning EFFSYS003: Bind lambda から到達する同一 compilation の Effect 返却 helper と property getter を不動点まで追跡
; EFFSYS003: 純粋核の IEffectRequirements 値から未宣言の IRequire 能力への conversion、is、as、型 pattern と、object、dynamic、ValueType、非実装 base から dependency-interface への復元を switch arm と switch 文 case 節の recursive・type pattern を含む局所操作で禁止
; EFFSYS010: 純粋核の dependency-interface 型と void、Task、ValueTask 返し delegate 型の field、auto-property、parameter、local 宣言を禁止し、interface 自身の契約 member、R 由来値、framework value-interface を除外
; EFFSYS002: EffectRuntime.Run に加えて Effect.Run の直接呼び出しを純粋核と Infrastructure で禁止し、Composition と Effect 定義コードを除外
; EFFSYS011: 純粋核の EffectContext<...>.Sync、EffectContext<...>.Try、EffectContext<...>.AcquireRelease の呼び出し・method group 参照と、run delegate を受け取る Effect constructor 呼び出しを禁止し、Effect 定義コードと test project を除外
; EFFSYS012: 純粋核の durable storage(field static/instance・auto-property・event・class/struct primary-ctor capture)を対象に、static は不変型・instance は再代入不可を要求。primary-ctor parameter は assignment・compound・coalesce assignment・increment/decrement・ref/out の書込だけを検出し、不変型免除を適用しない。ClosedUnion不変認識・可変framework型を可変扱い・freeze-factory例外
; EFFSYS013: 純粋核の effect-shaped delegate invocation を単一 target signature で禁止し、Effect 定義コードと test project を除外
; Early warning EFFSYS009: 純粋核で片側だけが Effect となる型確定済み変換による型消去と復元を best-effort で検出
; EFFSYS008: 未初期化 field と auto-property、および同一 compilation の generic default、new T()、local、array、field storage の Effect 具体化を best-effort 早期警告として追加。一次防御は Effect の実行時 guard
; EFFSYS001: 取得系構造規則を追加。個別型の列挙でなく、object creation または factory の構築/返却型が Stream、TextReader、TextWriter、Socket、WaitHandle、SafeHandle(基底・再帰)へ派生する場合に発火(NamedPipeClientStream の constructor や MemoryMappedFile.CreateViewStream() の factory を1規則へ畳む)。System.IO.MemoryStream は OS リソースを取得しない純粋バッファとして除外。既存の個別型列挙は overlay として残置。閉性は PureCoreMetadataCalleeLedgerTests(閉世界台帳)が担い、本規則は deny overlay + IDE 早期診断へ降格(d-effect-companion-design.md §37)
; EFFSYS013: 直接 invoke に加え、純粋核で effect-shaped delegate 型の式が invocation または object-creation の引数として higher-order callee(Array.ForEach、List<T>.ForEach、ParallelEnumerable.ForAll 等の不透明 carrier 経由を含む)へ転送される場合を、単一 argument operation の静的型判定(callee 非列挙)で禁止
; EFFSYS001: 純粋核の static event(System.Console.CancelKeyPress 等)への += / -= 購読を、event 宣言型の static invocation list を変異させる可変グローバル状態として発火(IsMutableStaticProperty の static property setter と同じ分界・同じ scope=IsPureCore のみ。primitive-effect 規則ゆえ delegate material 規則の Effect 定義/test 除外は適用しない)。instance event 購読は非対象で、未掲載 metadata 型上の event は PureCoreMetadataCalleeLedgerTests の閉世界台帳が event accessor の containing type を default-deny して担う
; EFFSYS001: Guid.CreateVersion7 の deny を全 overload へ拡張(旧 Parameters.Length==0 guard を撤去。DateTimeOffset 版も採番+暗号 RNG=非決定)。Path の deny に GetRandomFileName・GetTempPath・GetFullPath(1引数=CWD 依存。2引数は基準明示ゆえ純粋)を追加。混在型の member 純度は閉世界台帳(PureCoreMetadataCalleeLedgerTests の member 粒度 allow-list=default-deny)が担い、本追補も deny-list ゆえ完全性を主張しない IDE DX 早期診断である(d-effect-companion-design.md §41)

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
EFFSYS003 | Effect | Warning | 純粋核の未宣言能力 cast の禁止と Bind・Access 経路に対する要求型消去の早期警告
EFFSYS004 | Effect | Warning | 純粋核で捕捉した interface 型依存による NoRequirements 迂回の禁止
EFFSYS005 | Effect | Warning | EffectEnvironment 型の partial 宣言
EFFSYS006 | Effect | Warning | EffectEnvironment 型による IRequire 能力の実装
EFFSYS007 | Effect | Warning | IRequire 能力が宣言する property の衝突禁止
EFFSYS008 | Effect | Warning | default、暗黙の parameterless 構築、未初期化の配列、field、auto-propertyを警告。同一 compilation の generic zero-init flow は best-effort 早期警告であり、一次防御は Effect の実行時 guard
EFFSYS009 | Effect.EarlyWarning | Warning | 片側だけが Effect となる型確定済みの明示・暗黙変換による型消去と復元の best-effort 早期警告
EFFSYS010 | Effect | Warning | 純粋核で dependency-interface 型または void、Task、ValueTask 返し delegate 型の能力 material を保持する宣言の禁止
EFFSYS011 | Effect | Warning | 純粋核での raw-thunk factory 呼び出し・method group 参照と run delegate を受け取る Effect constructor 呼び出しの禁止
EFFSYS012 | Effect | Warning | 純粋核の durable storage(field・auto-property・event・class/struct primary-ctor capture)の可変状態保持を禁止。primary-ctor parameter は読取を許可し、coalesce assignment を含む書込だけを検出する
EFFSYS013 | Effect | Warning | 純粋核での void、Task、ValueTask、Task<T>、ValueTask<T> 返し delegate invocation の禁止
