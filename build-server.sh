#!/usr/bin/env bash
# Build the image jchristn77/waffle-server for amd64 and arm64 and PUBLISH it to Docker Hub as <tag> and latest,
# then pull both tags to this computer. With --local, build it for this computer only and publish nothing.
# Usage: ./build-server.sh [--local] <tag>     for example ./build-server.sh v0.2.0
# BUILDER names the buildx builder (default cloud-jchristn77-jchristn77), PLATFORMS the platforms.
set -euo pipefail
cd "$(dirname "$0")"
local_only=0
if [ "${1:-}" = "--local" ]; then
  local_only=1
  shift
fi
if [ $# -ne 1 ] || ! printf '%s' "$1" | grep -qE '^[A-Za-z0-9_][A-Za-z0-9_.-]{0,127}$'; then
  sed -n '2,5s/^# //p' "$0" >&2
  exit 2
fi
tag="$1"
image="jchristn77/waffle-server"
if [ "$local_only" -eq 1 ]; then
  docker build -t "$image:$tag" -f src/Waffle.Server/Dockerfile .
  echo "Built $image:$tag for this computer."
  exit 0
fi
docker buildx build --builder "${BUILDER:-cloud-jchristn77-jchristn77}" --platform "${PLATFORMS:-linux/amd64,linux/arm64}" \
  --label "org.opencontainers.image.version=${tag#v}" --label "org.opencontainers.image.revision=$(git rev-parse HEAD 2>/dev/null || echo unknown)" \
  --annotation "index:org.opencontainers.image.title=Waffle server" --annotation "index:org.opencontainers.image.version=${tag#v}" \
  --annotation "index:org.opencontainers.image.description=Tests how language models and agents behave, and scores them. REST API, live events and MCP." \
  --annotation "index:org.opencontainers.image.source=https://github.com/jchristn/Waffle" --annotation "index:org.opencontainers.image.licenses=MIT" \
  -t "$image:$tag" -t "$image:latest" --push -f src/Waffle.Server/Dockerfile .
docker pull "$image:$tag"
docker pull "$image:latest"
echo "Built and published $image:$tag and $image:latest."
