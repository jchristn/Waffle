#!/usr/bin/env bash
# Build the images of the server and the dashboard and PUBLISH them to Docker Hub. With --local, publish nothing.
# Usage: ./build-all.sh [--local] <tag>     for example ./build-all.sh v0.2.0
set -euo pipefail
cd "$(dirname "$0")"
./build-server.sh "$@"
./build-dashboard.sh "$@"
