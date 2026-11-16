{ pkgs, lib, inputs, ... }:

let
  t1Tests = [
    "tests/EffectSystem.Tests/EffectSystem.Tests.csproj"
    "tests/EffectSystem.Analyzers.Tests/EffectSystem.Analyzers.Tests.csproj"
  ];
  t3Tests = [
    "tests/EffectSystem.Testing.Tests/EffectSystem.Testing.Tests.csproj"
    "tests/EffectSystem.Analysis.Tests/EffectSystem.Analysis.Tests.csproj"
  ];

  # 実行時にリポジトリ自身の solution を読んで検査するテスト project。参照の依存関係に現れない影響を受ける
  repositoryAuditTests = [
    "tests/EffectSystem.Testing.Tests/EffectSystem.Testing.Tests.csproj"
    "tests/EffectSystem.Analysis.Tests/EffectSystem.Analysis.Tests.csproj"
  ];

  # mutation の対象 project と、その振る舞いを固定するテスト project の対
  mutationTargets = [
    {
      project = "src/EffectSystem/EffectSystem.csproj";
      tests = "tests/EffectSystem.Tests/EffectSystem.Tests.csproj";
    }
    {
      project = "src/EffectSystem.Analyzers/EffectSystem.Analyzers.csproj";
      tests = "tests/EffectSystem.Analyzers.Tests/EffectSystem.Analyzers.Tests.csproj";
    }
    {
      project = "src/EffectSystem.Testing/EffectSystem.Testing.csproj";
      tests = "tests/EffectSystem.Testing.Tests/EffectSystem.Testing.Tests.csproj";
    }
  ];

  bashWords = values: lib.concatMapStringsSep " " lib.escapeShellArg values;
  commaList = values: lib.escapeShellArg (lib.concatStringsSep "," values);

  # 変異しても観測できる振る舞いが変わらない ConfigureAwait の引数を、等価変異として母数から外す
  mutationOptions = "--with-baseline --ignore-methods ConfigureAwait --concurrency 2";
in
{
  packages = [
    pkgs.dotnet-sdk_10
    pkgs.csharpier
    pkgs.just
    pkgs.git
    pkgs.jq
  ];

  env = {
    DOTNET_CLI_TELEMETRY_OPTOUT = "1";
    DOTNET_NOLOGO = "1";
  };

  # push する範囲の比較の基点。upstream があればその分岐点、無ければ統合ブランチ origin/develop との分岐点
  scripts.verify-base.exec = ''
    set -euo pipefail
    if upstream=$(git rev-parse --abbrev-ref --symbolic-full-name '@{upstream}' 2>/dev/null); then
      git merge-base HEAD "$upstream"
    elif ! git merge-base HEAD origin/develop; then
      echo "verify-base: push する範囲の基点を解決できない" >&2
      exit 1
    fi
  '';

  # 基点から作業木までに変わった file。未追跡の file を含む
  scripts.verify-changed.exec = ''
    set -euo pipefail
    git diff --name-only --no-renames "$1" --
    git ls-files --others --exclude-standard
  '';

  # 基点からの変更が build に及ぶ範囲の区分
  # none は build に入らない文書だけの変更
  # projects は src と tests の中だけの変更
  # whole は project に属さない build の入力か検証入口の定義の変更
  scripts.verify-scope.exec = ''
    set -euo pipefail
    listed=$(verify-changed "$1")
    scope=none
    while IFS= read -r file; do
      case $file in
      "" | docs/* | LICENSE | .gitignore) ;;
      src/* | tests/*) scope=projects ;;
      */*) echo whole && exit 0 ;;
      *.md) ;;
      *) echo whole && exit 0 ;;
      esac
    done <<<"$listed"
    echo "$scope"
  '';

  # 変更の影響を受けるテスト project。project の参照の依存関係から決め、build に入らない文書だけの変更は除く
  scripts.verify-affected.exec = ''
    set -euo pipefail
    assigned=" ${bashWords (t1Tests ++ t3Tests)} "
    auditing=" ${bashWords repositoryAuditTests} "

    listed=$(git ls-files --cached --others --exclude-standard 'tests/*.csproj')
    projects=()
    [ -z "$listed" ] || mapfile -t projects <<<"$listed"
    for project in "''${projects[@]}"; do
      if [[ $assigned != *" $project "* ]]; then
        echo "verify-affected: $project が段に割り当てられていない(devenv.nix の t1Tests・t3Tests)" >&2
        exit 1
      fi
    done

    listed=$(verify-changed "$1")
    changed=()
    [ -z "$listed" ] || mapfile -t changed <<<"$listed"

    scope=$(verify-scope "$1")

    # テスト project とその参照先を辿った、リポジトリ内の project directory の一覧
    project_dirs() {
      local -a pending=("$1")
      local -A visited=()
      local project dir ref
      while ((''${#pending[@]})); do
        project=''${pending[-1]}
        unset 'pending[-1]'
        [[ -z ''${visited[$project]-} ]] || continue
        visited[$project]=1
        dir=$(dirname "$project")
        printf '%s/\n' "$dir"
        while read -r ref; do
          ref=$(realpath -m --relative-to=. "$dir/$ref")
          # 隣接 checkout の参照先は、このリポジトリの差分に現れない
          [[ $ref == ../* ]] || pending+=("$ref")
        done < <(grep -oP '<ProjectReference\s+Include="\K[^"]+' "$project" || true)
      done
    }

    for project in "''${projects[@]}"; do
      if [ "$scope" = whole ] || { [ "$scope" = projects ] && [[ $auditing == *" $project "* ]]; }; then
        echo "$project"
        continue
      fi
      dirs=$(project_dirs "$project")
      for file in "''${changed[@]}"; do
        while read -r dir; do
          if [[ $file == "$dir"* ]]; then
            echo "$project"
            continue 3
          fi
        done <<<"$dirs"
      done
    done
  '';

  scripts.verify-tests.exec = ''
    set -euo pipefail
    case $1 in
    t1) tier=" ${bashWords t1Tests} " ;;
    t3) tier=" ${bashWords t3Tests} " ;;
    *)
      echo "verify-tests: 段は t1 か t3" >&2
      exit 64
      ;;
    esac

    if [ "$1" = t3 ]; then
      affected=$(printf '%s\n' ${bashWords t3Tests})
    else
      base=$(verify-base)
      affected=$(verify-affected "$base")
    fi
    [ -n "$affected" ] || exit 0
    while read -r project; do
      [[ $tier == *" $project "* ]] || continue
      name=$(basename "$project" .csproj)
      dotnet "$(dirname "$project")/bin/Debug/net10.0/$name.dll" --no-ansi --disable-logo --no-progress </dev/null
    done <<<"$affected"
  '';

  # mutation-dotnet と、その build が兄弟 directory として参照する typemodeling-dotnet を、
  # devenv.yaml で release タグの commit ID に固定した source から一度だけ build して実行する
  scripts.mutation-dotnet.exec = ''
    set -euo pipefail
    root=$DEVENV_STATE/mutation-dotnet/${inputs.mutation-dotnet.rev}-${inputs.typemodeling-dotnet.rev}
    mkdir -p "$(dirname "$root")"
    exec 9>"$root.lock"
    flock 9
    if [ ! -e "$root/built" ]; then
      rm -rf "$root"
      mkdir -p "$root"
      cp -R --no-preserve=mode ${inputs.mutation-dotnet} "$root/mutation-dotnet"
      cp -R --no-preserve=mode ${inputs.typemodeling-dotnet} "$root/typemodeling-dotnet"
      dotnet build "$root/mutation-dotnet/src/Mutation.Cli/Mutation.Cli.csproj" \
        --configuration Release --nologo --verbosity quiet
      touch "$root/built"
    fi
    flock -u 9
    exec dotnet "$root/mutation-dotnet/src/Mutation.Cli/bin/Release/net10.0/Mutation.Cli.dll" "$@"
  '';

  # T1: build 時の検査と、変更の影響を受ける T1 のテスト
  scripts.verify.exec = ''
    set -euo pipefail
    DOTNET_PROCESSOR_COUNT=1 dotnet build EffectSystem.slnx --no-restore
    verify-tests t1
  '';

  scripts.verify-push.exec = ''
    set -euo pipefail
    verify
    dotnet tests/EffectSystem.Testing.Tests/bin/Debug/net10.0/EffectSystem.Testing.Tests.dll \
      --no-ansi --disable-logo --no-progress \
      --treenode-filter '/*/EffectSystem.Testing.Tests/SelfAuditTests/*'
    dotnet tests/EffectSystem.Analysis.Tests/bin/Debug/net10.0/EffectSystem.Analysis.Tests.dll \
      --no-ansi --disable-logo --no-progress
  '';

  # 変更した行の mutation 分析。未検出数と終了状態を保存し、受入検証とは分離する
  scripts.mutation-changed-lines.exec = ''
    set -euo pipefail

    base=$(verify-base)
    scope=$(verify-scope "$base")
    projects=()
    tests=()
    for target in ${bashWords (map (target: "${target.project}:${target.tests}") mutationTargets)}; do
      project=''${target%%:*}
      changed=$(git diff --name-only --no-renames --diff-filter=d "$base" -- "$(dirname "$project")/*.cs")
      if [ "$scope" = whole ] || [ -n "$changed" ]; then
        projects+=("$project")
        tests+=("''${target#*:}")
      fi
    done
    if ((''${#projects[@]} == 0)); then
      echo "mutation-changed-lines: 基点 $base から変更した C# の file が無く、変更した行の mutant は 0 件"
      exit 0
    fi

    mutation-dotnet run \
      --project "$(IFS=,; echo "''${projects[*]}")" \
      --test-project "$(IFS=,; echo "''${tests[*]}")" \
      --since "$base" --changed-lines ${mutationOptions} \
      --output .mutation-output/push
    mutation-dotnet changed-lines --report .mutation-output/push/reports/mutation-report.json --since "$base"
  '';

  scripts.verify-full.exec = ''
    set -euo pipefail
    verify
    verify-tests t3
    output=.mutation-output/full
    mutation-dotnet run \
      --project ${commaList (map (target: target.project) mutationTargets)} \
      --test-project ${commaList (map (target: target.tests) mutationTargets)} \
      ${mutationOptions} \
      --output "$output"

    report=$output/reports/mutation-report.json
    total=$(jq '[.files[].mutants[]] | length' "$report")
    if ((total == 0)); then
      echo "verify-full: 変異の生成が 0 件で、対象の指定が外れている" >&2
      exit 1
    fi

    # 未検出の mutant を、file・演算子・置換・元の行の内容で識別する
    jq -r --arg top "$(git rev-parse --show-toplevel)/" '
      .projectRoot as $root
      | .files | to_entries[]
      | (($root + "/" + .key) | ltrimstr($top)) as $file
      | (.value.source | split("\n")) as $lines
      | .value.mutants[]
      | select(.status == "Survived" or .status == "NoCoverage")
      | [$file, .mutatorName, (.replacement // ""), ($lines[.location.start.line - 1] | gsub("^\\s+|\\s+$"; ""))]
      | @tsv
    ' "$report" | sort >"$output/undetected.current.tsv"
    touch "$output/undetected.tsv"
    comm -13 "$output/undetected.tsv" "$output/undetected.current.tsv" >"$output/undetected.new.tsv"

    added=$(wc -l <"$output/undetected.new.tsv")
    echo "verify-full: mutant $total 件、未検出 $(wc -l <"$output/undetected.current.tsv") 件、前回の T3 から増えた未検出 $added 件"
    if ((added > 0)); then
      mkdir -p docs/backlog
      {
        printf '\n## %s verify-full(%s)\n\n' "$(date +%F)" "$(git rev-parse --short HEAD)"
        awk -F '\t' '{ printf "- `%s` %s -> `%s`: `%s`\n", $1, $2, $3, $4 }' "$output/undetected.new.tsv"
      } >>docs/backlog/mutation.md
      echo "verify-full: 増えた未検出を docs/backlog/mutation.md へ追記した"
    fi
    mv "$output/undetected.current.tsv" "$output/undetected.tsv"
  '';
}
