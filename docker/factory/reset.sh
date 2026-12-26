#!/usr/bin/env bash
# Delete everything this stack stored and start again with factory settings. docker/.env and its keys stay.
# Lists what it deletes and asks first. Usage: docker/factory/reset.sh     unattended: echo RESET | docker/factory/reset.sh
set -euo pipefail
if [ $# -ne 0 ]; then
  sed -n '2,3s/^# //p' "$0" >&2
  exit 2
fi
cd "$(dirname "$0")/.."
# shellcheck source=../common/env.sh
. common/env.sh
prepare
project="$(docker compose config --format json | sed -n 's/^  "name": "\(.*\)",*$/\1/p')"
[ -n "$project" ] || { echo "The name of the Compose project could not be read." >&2; exit 1; }
volumes="$(docker volume ls -q --filter "label=com.docker.compose.project=$project")"
echo "This deletes all data of the Compose project \"$project\": users, endpoint keys, runs, reports, metrics, traces and logs."
echo "Containers:"
docker ps -a --filter "label=com.docker.compose.project=$project" --format '  {{.Names}}'
echo "Volumes:"
[ -z "$volumes" ] || printf '%s\n' "$volumes" | sed 's/^/  /'
printf 'Type RESET to continue: '
read -r answer || answer=""
[ "$answer" = "RESET" ] || { echo "Nothing was changed."; exit 1; }
docker compose --profile postgres down -v
exec ./start.sh
