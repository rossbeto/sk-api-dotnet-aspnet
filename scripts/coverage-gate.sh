#!/usr/bin/env bash
# Fail when the line coverage in the Cobertura report of `make test` is under the minimum.
#   scripts/coverage-gate.sh 80
set -euo pipefail
cd "$(dirname "$0")/.."
minimum=${1:-80}
report=TestResults/coverage.cobertura.xml
[ -f "$report" ] || { echo "no coverage report ($report): run make test" >&2; exit 1; }
rate=$(sed -n 's/.*<coverage[^>]* line-rate="\([0-9.]*\)".*/\1/p' "$report" | head -1)
percent=$(awk -v r="$rate" 'BEGIN { printf "%.1f", r * 100 }')
echo "coverage: lines ${percent}% (minimum ${minimum}%) from $report"
awk -v p="$percent" -v m="$minimum" 'BEGIN { exit (p + 0 >= m + 0) ? 0 : 1 }'
