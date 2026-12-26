#!/usr/bin/env bash
# Pull the published images and replace the containers. The data stays.
# Run "git pull" first. Usage: docker/update.sh
set -euo pipefail
if [ $# -gt 0 ]; then
  sed -n '2,3s/^# //p' "$0" >&2
  exit 2
fi
cd "$(dirname "$0")"
docker compose pull
docker compose down
docker compose up -d --wait
docker compose ps -a
