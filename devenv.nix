{ pkgs, inputs, config, ... }:
{
  packages = [
    pkgs.dotnet-sdk_10
    pkgs.csharpier
    pkgs.nodejs_24
    pkgs.git
    pkgs.jq
    pkgs.coreutils
    # 既知脆弱性の判定。lock file を OSV と照合する(標準 tools/build/osv-scanner.md)
    pkgs.osv-scanner
  ];

  env = {
    DOTNET_CLI_TELEMETRY_OPTOUT = "1";
    DOTNET_NOLOGO = "1";
    NX_DAEMON = "false";
    MUTATION_DOTNET_SOURCE = "${inputs.mutation-dotnet}";
    MUTATION_TYPEMODELING_SOURCE = "${inputs.mutation-dotnet-upstream}";
    MUTATION_TOOLS_ROOT = "${config.devenv.root}/.mutation-tools/${builtins.baseNameOf (toString inputs.mutation-dotnet)}-${builtins.baseNameOf (toString inputs.mutation-dotnet-upstream)}";
  };

  # 受入。送る候補(HEAD の commit)を受入専用の worktree へ取り出し、devenv.yaml で固定した typemodeling-dotnet の写しを
  # 同じ親の下へ兄弟として置き、その中で verify-push を走らせる。build は隣の typemodeling-dotnet を相対の path で参照するので、
  # 受入の合否は隣の live checkout の版によらない。作業中の verify は隣の live checkout のまま走らせる。
  # 写しは固定した commit が変わったときだけ作り直し、worktree と写しの build の出力は走行をまたいで使い回す。
  # worktree の追跡外で無視されない file は走行の前に消す。二つの受入が同じ置き場を同時に使わないよう錠を取り、
  # 走行の後も残る build server が錠を持ち続けないよう、長く走る command には錠の fd を渡さない
  scripts.verify-push-pinned.exec = ''
    set -euo pipefail
    candidate=$(git rev-parse --verify 'HEAD^{commit}')
    accept="$DEVENV_STATE/accept"
    tree="$accept/effectsystem-dotnet"
    pinned="$accept/typemodeling-dotnet"
    mkdir -p "$accept"
    exec 9>"$accept/lock"
    ${pkgs.util-linux}/bin/flock 9
    if [ "$(cat "$pinned.rev" 2>/dev/null)" != "${inputs.typemodeling-dotnet.rev}" ]; then
      rm -rf "$pinned" "$pinned.rev"
      cp -R --no-preserve=mode ${inputs.typemodeling-dotnet} "$pinned"
      echo "${inputs.typemodeling-dotnet.rev}" >"$pinned.rev"
    fi
    git worktree prune
    [ -e "$tree/.git" ] || git worktree add --quiet --detach "$tree" "$candidate"
    git -C "$tree" checkout --quiet --detach --force "$candidate"
    git -C "$tree" clean -ffdq
    echo "verify:push: 送る候補 $candidate を $tree で、typemodeling-dotnet ${inputs.typemodeling-dotnet.rev} の写し $pinned を隣に置いて受け入れる" >&2
    cd "$tree"
    lock_digest=$(sha256sum package-lock.json)
    if [ "$(cat node_modules/.accept-package-lock 2>/dev/null)" != "$lock_digest" ]; then
      npm ci --ignore-scripts 9>&-
      echo "$lock_digest" >node_modules/.accept-package-lock
    fi
    # commit した packages.lock.json と食い違う restore は受け入れない
    dotnet restore EffectSystem.slnx --locked-mode 9>&-
    npm run verify:push:run 9>&-
  '';
}
