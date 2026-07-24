# 検証方法

このリポジトリはdevenvで.NET SDKと検証コマンドを固定しています。リポジトリのルートで実行してください。

## 一括検証

```bash
devenv shell verify
```

`verify`の定義は[`devenv.nix`](../devenv.nix)にあります。現在は次の順で実行します。

1. `DOTNET_PROCESSOR_COUNT=1 dotnet build EffectSystem.slnx --no-restore`
2. 三つのテストアセンブリを一つずつ直接実行
3. `dotnet stryker --skip-version-check`

対象のテストアセンブリは次の三つです。

```text
tests/EffectSystem.Tests/bin/Debug/net10.0/EffectSystem.Tests.dll
tests/EffectSystem.Analyzers.Tests/bin/Debug/net10.0/EffectSystem.Analyzers.Tests.dll
tests/EffectSystem.Testing.Tests/bin/Debug/net10.0/EffectSystem.Testing.Tests.dll
```

Strykerの実行中だけ`EffectSystem.slnx`を一時的に別名へ移します。MTP preview runnerが設定したテストプロジェクトを無視してsolution全体を探索するためです。終了時にはshellの`trap`で元の名前へ戻します。

## ビルドだけを実行する

依存関係を復元済みなら、`verify`と同じビルドを次のコマンドで実行できます。

```bash
DOTNET_PROCESSOR_COUNT=1 dotnet build EffectSystem.slnx --no-restore
```

復元が必要な場合は、先に次を実行します。

```bash
dotnet restore EffectSystem.slnx
```

## sandboxで直列ビルドする

プロセス数やMSBuildの並列実行が制限されたsandboxでは、ビルドサーバーを無効にしてMSBuildを直列実行します。出力先を`/tmp`の専用ディレクトリへ移すと、並行するworktreeとの競合も避けられます。

```bash
artifacts_dir="$(mktemp -d /tmp/effectsystem-build.XXXXXX)"
dotnet_bin="$(command -v dotnet)"

"$dotnet_bin" restore EffectSystem.slnx \
  -p:UseArtifactsOutput=true \
  -p:ArtifactsPath="$artifacts_dir/" \
  -p:NuGetAudit=false

DOTNET_PROCESSOR_COUNT=1 "$dotnet_bin" build EffectSystem.slnx \
  --disable-build-servers \
  -m:1 \
  --no-restore \
  -p:UseArtifactsOutput=true \
  -p:ArtifactsPath="$artifacts_dir/" \
  -p:NuGetAudit=false
```

`DOTNET_PROCESSOR_COUNT=1`は`devenv.nix`の`verify`でも使っています。`-m:1`はMSBuildの同時node数を1にします。`UseArtifactsOutput`はビルド出力を指定したディレクトリへ集約します。`EffectSystem.Testing.Tests.csproj`も、TypeModelingへの推移参照を直列に評価するため`BuildInParallel`を`false`に設定しています。

## テストを個別に実行する

ビルド後は、`verify`と同じ順番でテストアセンブリを直接実行できます。

```bash
dotnet tests/EffectSystem.Tests/bin/Debug/net10.0/EffectSystem.Tests.dll \
  --no-ansi --disable-logo --no-progress

dotnet tests/EffectSystem.Analyzers.Tests/bin/Debug/net10.0/EffectSystem.Analyzers.Tests.dll \
  --no-ansi --disable-logo --no-progress

dotnet tests/EffectSystem.Testing.Tests/bin/Debug/net10.0/EffectSystem.Testing.Tests.dll \
  --no-ansi --disable-logo --no-progress
```

個別実行は、失敗箇所の切り分けとsandboxでの検証に使います。一括検証の代わりに個別実行した場合は、mutation testを実行していないことを結果に明記してください。

## mutation testだけを実行する

`verify`と同じ条件を再現する場合は、solutionを一時的に退避してからStrykerを実行します。手作業での退避は戻し忘れが起きるため、通常は`devenv shell verify`を使ってください。

Strykerの対象と閾値は[`stryker-config.json`](../stryker-config.json)が正本です。現在の対象プロジェクトは`src/EffectSystem/EffectSystem.csproj`、テストプロジェクトは`tests/EffectSystem.Tests/EffectSystem.Tests.csproj`です。

この文書はコマンドと検査対象を示すもので、実行結果を保証しません。変更ごとの合否は、その変更に対して実行したコマンドの出力で判断してください。
