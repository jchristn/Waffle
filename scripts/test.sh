#!/usr/bin/env bash
# Build, then run every test suite on net8.0 and net10.0, split over several processes.
# Usage: scripts/test.sh [shards per framework, default 4] [extra Test.Automated arguments]
set -euo pipefail
cd "$(dirname "$0")/.."
shards="${1:-4}"
[ $# -gt 0 ] && shift
logs="$(mktemp -d)"
trap 'rm -rf "$logs"' EXIT
dotnet build src/Waffle.sln -v quiet -nologo
pids=()
names=()
for tfm in net8.0 net10.0; do
  for ((i = 1; i <= shards; i++)); do
    "src/Test.Automated/bin/Debug/$tfm/Test.Automated" --no-color --shard "$i/$shards" "$@" > "$logs/$tfm-$i.log" 2>&1 &
    pids+=($!)
    names+=("$tfm-$i")
  done
done
failed=0
for n in "${!pids[@]}"; do
  if ! wait "${pids[$n]}"; then
    failed=1
    echo "=== ${names[$n]} failed"
    grep -A6 -E ' FAIL |[Ee]xception|Unhandled' "$logs/${names[$n]}.log" | head -80 || true
  fi
done
for tfm in net8.0 net10.0; do
  cat "$logs/$tfm"-*.log | awk -v t="$tfm" '/^Total:/ { a += $2; p += $4; f += $6; s += $8 } END { printf "%s: %d total, %d passed, %d failed, %d skipped\n", t, a, p, f, s }'
done
# An empty shard is no error, but shards that ran nothing at all prove nothing.
for tfm in net8.0 net10.0; do
  ran="$(cat "$logs/$tfm"-*.log | awk '/^Total:/ { n += $4 + $6 } END { print n + 0 }')"
  if [ "$ran" -eq 0 ]; then echo "$tfm: no test ran." >&2; failed=1; fi
done
exit $failed
