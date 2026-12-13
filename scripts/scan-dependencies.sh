#!/usr/bin/env bash
set -euo pipefail

# 照合する lock file は git が追跡するものを明示して渡す。
# 受入の worktree は外側の checkout が無視する .devenv の下にあり、osv-scanner の再帰の走査は .gitignore に従ってその木を丸ごと飛ばすため
args=()
while IFS= read -r -d '' lockfile; do
  args+=(--lockfile "$lockfile")
done < <(git ls-files -z -- '*packages.lock.json' package-lock.json)
osv-scanner scan source "${args[@]}"
