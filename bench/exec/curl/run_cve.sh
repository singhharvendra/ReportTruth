#!/usr/bin/env bash
# Build vulnerable (fix^) and fixed curl with ASan, then run the fix's regression test in
# both, with no network. Output goes to bench/exec/curl/results/<CVE>/{vulnerable,fixed}.log
# Usage: bench/exec/curl/run_cve.sh CVE-2023-38545 <fix_commit> <test_id>
set -euo pipefail
CVE=$1 FIX=$2 TEST=$3
HERE=$(cd "$(dirname "$0")" && pwd)
OUT="$HERE/results/$CVE"; mkdir -p "$OUT"
for variant in vulnerable fixed; do
  commit=$FIX; [ "$variant" = vulnerable ] && commit="$FIX^"
  tag="reporttruth/curl:${CVE,,}-$variant"
  docker build --progress=plain -t "$tag" --build-arg COMMIT="$commit" --build-arg TEST_FROM="$FIX" \
    --build-arg TEST_ID="$TEST" "$HERE" > "$OUT/$variant.build.log" 2>&1
  # Network-less, throwaway, unprivileged, resource-limited run.
  docker run --rm --network none --cap-drop ALL --security-opt no-new-privileges \
    --memory 2g --pids-limit 512 "$tag" > "$OUT/$variant.log" 2>&1 || true
  echo "== $variant =="; grep -E 'built commit|^test 0*'"$TEST"'|TESTDONE|FAILED|OK \(|AddressSanitizer|SUMMARY' "$OUT/$variant.log" | head -12
done
