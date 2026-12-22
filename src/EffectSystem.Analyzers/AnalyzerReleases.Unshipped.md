; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md
; EFFSYS001: ファイル、ストリーム、ソケット、データベース、可変な静的状態を扱うAPIの検出を追加
; EFFSYS001: Guid、Path、filesystem情報、static eventのうち、実行環境や外部状態に依存する操作の検出を追加
; EFFSYS003: 未宣言の依存関係へのcastと、BindやAccessを介した要求型の欠落を検出
; EFFSYS003/EFFSYS004: 同じcompilation内のmethod、property、delegateの参照先を追跡
; EFFSYS003/EFFSYS004/EFFSYS010/EFFSYS012: 依存関係を提供するinterfaceと、列挙、比較、値変換に使うinterfaceの判定を共通化
; EFFSYS008: Effectがdefault値になる宣言と、同じcompilation内のgenericな初期化経路を検出
; EFFSYS009: 変換によってEffect型を失う、または復元する処理を検出
; EFFSYS010: 依存関係を提供するinterfaceと副作用を実行できるdelegateを保持する宣言を検出
; EFFSYS010: IOrderedEnumerable<T>、.NETのcomparer、条件を満たす利用側定義の比較や値変換のinterfaceを許可
; EFFSYS011: EffectContextの低水準な生成APIと、実行delegateを受け取るEffect constructorの利用を検出
; EFFSYS012: field、property、event、primary constructorによる可変状態の保持を検出
; EFFSYS013: 副作用を実行できるdelegateの呼び出しと、別のmethodへの受け渡しを検出
; EFFSYS014: DeadlineのremainingとBudgetから導いた遅延でtimeoutを作る箇所を、全ての非test層で、同じcompilationのsourceの到達する定義とhelperの引数、戻り値、memberへの書込み、既知のdelegateまで追って検出
; EFFSYS015: 受け取ったDeadlineを下流へ渡すとき、構築、default、with、別の値、相対時間からの再構築、引数への再代入とhelperの戻り値で置き換える箇所を検出

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
EFFSYS003 | Effect | Warning | 未宣言の依存関係へのcastと、要求型が欠落するEffectの合成を報告する
EFFSYS004 | Effect | Warning | 捕捉したinterfaceを介して依存関係の宣言を回避した場合に報告する
EFFSYS005 | Effect | Warning | EffectEnvironmentをpartialにしていない宣言を報告する
EFFSYS006 | Effect | Warning | EffectEnvironmentが必要な依存関係のinterfaceを実装していない場合に報告する
EFFSYS007 | Effect | Warning | 必要な依存関係を表すinterface間でproperty名が衝突した場合に報告する
EFFSYS008 | Effect | Warning | Effectがdefault値になる可能性がある初期化を報告する
EFFSYS009 | Effect.EarlyWarning | Warning | 変換によってEffect型を失う、または復元する処理を報告する
EFFSYS010 | Effect | Warning | 依存関係を提供するinterfaceや副作用を実行できるdelegateを保持する宣言を報告する
EFFSYS011 | Effect | Warning | 低水準なEffect生成APIを副作用を許可しないコードから利用した場合に報告する
EFFSYS012 | Effect | Warning | 副作用を許可しないコードが可変状態を保持する宣言を報告する
EFFSYS013 | Effect | Warning | 副作用を実行できるdelegateの呼び出しを報告する
EFFSYS014 | Effect | Warning | Deadlineから導いた遅延でtimeoutを作る箇所を報告する。EffectRuntime.Runの所有する通知機構と、自分で作ったDeadlineから作るtimeoutでRunへ到達しないと証明できる外側の入口は対象外
EFFSYS015 | Effect | Warning | 受け取ったDeadlineをそのまま下流へ渡さず別の期限へ置き換える箇所を報告する
EFFSYS016 | Effect | Error | EffectSystemの診断をNoWarn、editorconfig、#pragma、SuppressMessageで弱める設定を報告する。NotConfigurableで、設定では下げられない
