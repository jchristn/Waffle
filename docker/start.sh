#!/usr/bin/env bash
# Build the Waffle images from this checkout and start the stack. Creates docker/.env with new keys on first use.
# Usage: docker/start.sh [--postgres]
#   --postgres   keep the data in PostgreSQL instead of SQLite. Data does not move from one to the other.
set -euo pipefail
cd "$(dirname "$0")"
# shellcheck source=common/env.sh
. common/env.sh
if [ $# -gt 1 ] || { [ $# -eq 1 ] && [ "$1" != "--postgres" ]; }; then
  sed -n '2,4s/^# //p' "$0" >&2
  exit 2
fi
prepare
if [ $# -eq 1 ]; then
  store WAFFLE_DATABASE_TYPE postgresql
  store COMPOSE_PROFILES postgres
fi
docker compose up -d --build --wait
docker compose ps -a
port="$(value WAFFLE_DASHBOARD_PORT)"
echo
echo "Waffle is ready: http://127.0.0.1:${port:-8841}"
echo "After a first start or a reset, sign in as admin@waffle with the password \"password\"."
echo "Keep a copy of docker/.env. Without its master key, stored endpoint keys cannot be read."
