# 変更履歴

## [Unreleased]

### Added

- `WidenFailure` を追加した。失敗しない `Effect<..., Never, TValue>` を、利用側が扱う失敗型を持つ `Effect` として合成できる
- `PurePolicyConformance` を追加した。利用側が定義した比較や値変換の interface について、実装箇所と利用箇所が許可された範囲に収まっているか検査できる

### Changed

- EFFSYS003、EFFSYS004、EFFSYS010、EFFSYS012 は、列挙、比較、同期的な値変換に使う interface を依存関係として報告しなくなった
- EFFSYS010 は `IOrderedEnumerable<T>` と .NET の `IComparer<T>` 実装を拒否しなくなった

## 0.1.0

tcs-ocr-beta から独立した最初のリリース。

- 依存関係、失敗、成功値を型引数で表す `Effect` と実行APIを追加した
- `Effect` の利用規則を検査する Roslyn Analyzer を追加した
- Analyzerだけでは確認できないプロジェクト構造を検査する Testing API を追加した
