#!/usr/bin/env bash
set -euo pipefail
# 前回の記録と照合順を揃えるため、sort と comm を実行環境の locale に依らないバイト順で動かす
export LC_ALL=C

output=$1
report=$output/reports/mutation-report.json
total=$(jq '[.files[].mutants[]] | length' "$report")
if ((total == 0)); then
  echo "mutation-full: no mutants were generated for the supplied targets" >&2
  exit 1
fi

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
echo "mutation-full: $total mutants; $(wc -l <"$output/undetected.current.tsv") undetected; $added new findings"
if ((added > 0)); then
  mkdir -p docs/backlog
  {
    printf '\n## %s mutation-full(%s)\n\n' "$(date +%F)" "$(git rev-parse --short HEAD)"
    awk -F '\t' '{ printf "- `%s` %s -> `%s`: `%s`\n", $1, $2, $3, $4 }' "$output/undetected.new.tsv"
  } >>docs/backlog/mutation.md
fi
mv "$output/undetected.current.tsv" "$output/undetected.tsv"

# run が判定の無い mutant を残して終わった(exit-status が 3)報告は、未検出を記録したうえで完了していない分析として 3 で終える
if [ "$(cat "$output/exit-status")" = 3 ]; then
  echo "mutation-full: some mutants have no verdict (run.state: unjudged)" >&2
  exit 3
fi
