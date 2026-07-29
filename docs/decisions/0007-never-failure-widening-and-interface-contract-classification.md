# ADR 0007: Neverの失敗型を広げ、interfaceを用途で分類する

| 状態 | 決定日 |
| --- | --- |
| 採用 | 2026-07-29 |

## 背景

失敗しないportは`Effect<NoRequirements, Never, TValue>`を返す。これを業務上の失敗型を持つuse caseから`EffectContext.Access`で使うと、内側と外側の失敗型が一致しない。

利用側は`Never`を別の失敗型へ変換する到達不能な関数を`MapFailure`へ渡していた。portが失敗しないことは型で表せているため、この関数を各プロジェクトで書く必要はない。

EFFSYS010には別の誤検出もあった。`IOrderedEnumerable<T>`と`IComparer<T>`を、依存関係を提供するinterfaceとして拒否していた。前者はLINQの並べ替え結果、後者は比較方法を表すinterfaceであり、外部I/Oや実行環境への依存を提供しない。

## 検討した案

- 利用側が`MapFailure`と到達不能な変換関数を使い続ける
- 誤検出した.NETの型だけを例外として追加する
- 戻り値を持つinterfaceをすべて許可する
- 失敗型を広げるAPIを追加し、interfaceを用途とmember構成で分類する

.NETの型を個別に追加する方法では、利用側が定義した比較や値変換のinterfaceを扱えない。戻り値だけで判定すると、同期I/Oを行うportまで許可してしまう。

## 決定

`EffectFailureHandling.WidenFailure`を追加する。要求型と成功値の型を保ち、`EffectContext`から新しい失敗型を推論する。通常は存在しない`Failed<Never>`を受け取った場合は、業務上の失敗へ変換せずdefectとして扱う。

Analyzerはinterfaceを次の用途に分け、EFFSYS003、EFFSYS004、EFFSYS010、EFFSYS012で同じ判定を使う。

- 実行環境や外部I/Oなどの依存関係を提供するinterface
- 列挙や並べ替えの結果を表すinterface
- 比較や値変換を行い、副作用を実行できるmemberを持たないinterface

.NETのinterfaceはassemblyを含むシンボルの同一性で判定する。利用側が定義する比較や値変換のinterfaceは、internalな`.Domain` namespaceにあり、同期的な値変換だけを宣言する場合に許可する。条件に合わないinterfaceは、依存関係を提供するものとして扱う。

利用側が独自の比較や値変換のinterfaceを使う場合は、`PurePolicyConformance`で次の点を検査する。

- solutionから`ProjectReference`で到達できる全project
- interfaceの実装、継承、friend assembly
- interfaceと実装の宣言箇所、生成箇所、利用箇所
- 例外として認める箇所と、その理由

method本体が許可された命令だけを使うことは、既存のIL検査で別に確認する。

## 影響

失敗しないportを業務上の失敗型を持つuse caseへ、到達不能な変換関数なしで組み込める。

LINQの並べ替え結果と.NETのcomparerはEFFSYS010に拒否されない。利用側が独自の比較や値変換のinterfaceを定義する場合は、`PurePolicyConformance`とIL検査をプロジェクトのテストへ追加する必要がある。
