#!/usr/bin/env bash
# Bring the stack to the version of this checkout: new images, new containers, same data.
# Run "git pull" first. Usage: docker/update.sh
set -euo pipefail
if [ $# -gt 0 ]; then
  sed -n '2,3s/^# //p' "$0" >&2
  exit 2
fi
cd "$(dirname "$0")"
docker compose pull --ignore-buildable
docker compose build --pull
docker compose down
docker compose up -d --wait
docker compose ps -a
