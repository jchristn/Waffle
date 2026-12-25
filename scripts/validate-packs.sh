#!/usr/bin/env bash
# Prove every task pack: its checks pass on the untouched fixture, and each task fails untouched and passes with its
# reference solution. Packs run in parallel. A pack whose tools are missing fails, unless --docker is given: then the
# Java, PHP and Rust packs run in official images with the packs mounted read only and no network.
#
# Usage: scripts/validate-packs.sh [--docker] [--framework net10.0|net8.0] [pack...]
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
framework="net10.0"
docker=0
packs=()
while [ $# -gt 0 ]; do
  case "$1" in
    --docker) docker=1 ;;
    --framework)
      [ $# -ge 2 ] || { echo "--framework needs a value." >&2; exit 2; }
      framework="$2"
      shift
      ;;
    -h|--help) sed -n '2,6p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; exit 0 ;;
    -*) echo "Unknown option $1." >&2; exit 2 ;;
    *) packs+=("$1") ;;
  esac
  shift
done
if [ ${#packs[@]} -eq 0 ]; then
  for manifest in "$root"/packs/*/waffle-pack.json; do packs+=("$(basename "$(dirname "$manifest")")"); done
fi

work="$(mktemp -d "${TMPDIR:-/tmp}/waffle-packs.XXXXXX")"
prefix="waffle-packs-$$"
started=()
cleanup() {
  # Only containers with this run's own names.
  for name in "${started[@]+"${started[@]}"}"; do docker rm -f "$name" >/dev/null 2>&1 || true; done
  rm -rf "$work"
}
trap cleanup EXIT
trap 'exit 130' INT TERM

image() {
  case "$1" in
    java) echo "eclipse-temurin:21-jdk" ;;
    php) echo "php:8.4-cli" ;;
    rust) echo "rust:1-slim" ;;
  esac
}

needs_docker() { [ "$docker" -eq 1 ] && [ -n "$(image "$1")" ]; }

dotnet build "$root/src/Waffle.Cli/Waffle.Cli.csproj" -f "$framework" -c Release -v quiet -nologo
waffle="$root/src/Waffle.Cli/bin/Release/$framework/Waffle.Cli.dll"

for pack in "${packs[@]}"; do
  if needs_docker "$pack"; then
    # The images have no .NET, so they get a self-contained build for their own architecture.
    case "$(docker version --format '{{.Server.Arch}}')" in
      arm64) rid="linux-arm64" ;;
      amd64) rid="linux-x64" ;;
      *) echo "No Linux build for this Docker architecture." >&2; exit 1 ;;
    esac
    dotnet publish "$root/src/Waffle.Cli/Waffle.Cli.csproj" -f "$framework" -c Release -r "$rid" --self-contained -o "$work/linux" -v quiet -nologo
    break
  fi
done

run() {
  if needs_docker "$1"; then
    docker run --rm --name "$prefix-$1" --network none -e DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 \
      -v "$work/linux:/waffle:ro" -v "$root/packs:/packs:ro" --entrypoint /waffle/Waffle.Cli "$(image "$1")" \
      pack validate "$1" --packs-dir /packs --allow-commands --require-complete
  else
    dotnet "$waffle" pack validate "$1" --packs-dir "$root/packs" --allow-commands --require-complete
  fi
}

pids=()
for pack in "${packs[@]}"; do
  if needs_docker "$pack"; then started+=("$prefix-$pack"); fi
  run "$pack" >"$work/$pack.out" 2>"$work/$pack.err" &
  pids+=($!)
done

failed=()
for i in "${!packs[@]}"; do
  pack="${packs[$i]}"
  if wait "${pids[$i]}"; then
    cat "$work/$pack.out"
  else
    failed+=("$pack")
    cat "$work/$pack.out" "$work/$pack.err"
  fi
done
if [ ${#failed[@]} -gt 0 ]; then
  echo "FAILED: ${failed[*]}" >&2
  exit 1
fi
echo "All ${#packs[@]} packs are valid."
