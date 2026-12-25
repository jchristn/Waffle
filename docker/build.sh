#!/usr/bin/env bash
# Build the two Waffle images. Without --push they are built for this computer and stay on it.
# With --push they are built for amd64 and arm64 and sent to the registry you are signed in to, with the tag "latest" too.
# Usage: docker/build.sh [--push] <tag>     for example docker/build.sh v0.2.0
# BUILDER names the buildx builder for --push. The default is the one in use.
set -euo pipefail
cd "$(dirname "$0")/.."
push=0
if [ "${1:-}" = "--push" ]; then
  push=1
  shift
fi
if [ $# -ne 1 ] || ! printf '%s' "$1" | grep -qE '^[A-Za-z0-9_][A-Za-z0-9_.-]{0,127}$'; then
  sed -n '2,5s/^# //p' "$0" >&2
  exit 2
fi
tag="$1"

build() {
  local image="$1"
  shift
  if [ "$push" -eq 1 ]; then
    docker buildx build ${BUILDER:+--builder "$BUILDER"} --platform linux/amd64,linux/arm64 -t "$image:$tag" -t "$image:latest" --push "$@"
  else
    docker build -t "$image:$tag" "$@"
  fi
}

build jchristn77/waffle-server -f src/Waffle.Server/Dockerfile .
build jchristn77/waffle-dashboard dashboard
