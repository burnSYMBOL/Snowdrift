#!/bin/bash
# Runs all checks at the same time and saves pictures: ./check.sh <folder>
set -e
out=${1:-dist/checks}; mkdir -p "$out"; out=$(cd "$out" && pwd)
cd "$(dirname "$0")"
dotnet build tools/Checks --artifacts-path .artifacts/checks -v q -nologo -clp:ErrorsOnly
dll=.artifacts/checks/bin/Checks/debug/Checks.dll
pids=()
for part in rules art gpu ui; do dotnet $dll "$out" $part > "$out/$part.log" 2>&1 & pids+=($!); done
bad=0
for p in "${pids[@]}"; do wait $p || bad=1; done
grep -hE "FAIL|info|passed|draws the same|Unhandled|^   at .*Snowdrift" "$out"/{rules,art,gpu,ui}.log | cut -c1-260 || true
exit $bad
