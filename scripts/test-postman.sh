#!/usr/bin/env bash
# Run the Postman collection with Newman against a new server and an example model, both on free ports.
# The server keeps its data in a temporary folder. Only the processes that this script starts are stopped.
# Usage: scripts/test-postman.sh [--no-model] [extra newman arguments]
#   --no-model  Run without a model, to see that the collection also works then.
# Needs the .NET SDK and Node.js. npx downloads Newman into its own cache; nothing is installed globally.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
newman="newman@6.2.3"
model=1
if [ "${1:-}" = "--no-model" ]; then
  model=0
  shift
fi

work="$(mktemp -d)"
server_pid=""
model_pid=""
# shellcheck disable=SC2329 # The trap calls it.
stop() {
  # Closing the input ends the model.
  exec 9>&- || true
  if [ -n "$server_pid" ] && kill -0 "$server_pid" 2>/dev/null; then kill "$server_pid" 2>/dev/null || true; fi
  if [ -n "$server_pid" ]; then wait "$server_pid" 2>/dev/null || true; fi
  if [ -n "$model_pid" ]; then wait "$model_pid" 2>/dev/null || true; fi
  rm -rf "$work"
}
trap stop EXIT

# Print the first match of a pattern in a file, once the process that writes it has done so.
await() {
  local file="$1" pattern="$2" pid="$3" found=""
  for _ in $(seq 1 300); do
    found="$(grep -m1 -oE "$pattern" "$file" 2>/dev/null || true)"
    if [ -n "$found" ]; then
      echo "$found"
      return 0
    fi
    if ! kill -0 "$pid" 2>/dev/null; then break; fi
    sleep 0.1
  done
  echo "It did not start:" >&2
  cat "$file" >&2
  return 1
}

dotnet build "$root/src/Test.Automated" -f net10.0 -v quiet -nologo
dotnet build "$root/src/Waffle.Server" -v quiet -nologo

# The model also writes the zip files for the upload requests into the folder that Newman reads files from.
mkfifo "$work/hold"
"$root/src/Test.Automated/bin/Debug/net10.0/Test.Automated" --example-model "$work" < "$work/hold" > "$work/model.log" 2>&1 &
model_pid=$!
exec 9> "$work/hold"
read -r endpoint key <<< "$(await "$work/model.log" 'http://[^ ]+ .+' "$model_pid")"
if [ "$model" -eq 0 ]; then endpoint="http://127.0.0.1:9/v1"; fi

mkdir "$work/data"
# A settings file that is named has to exist.
echo "{}" > "$work/data/waffle.json"
(
  cd "$work/data"
  exec env WAFFLE_REST_PORT=0 WAFFLE_LOGGING_CONSOLE=false WAFFLE_CONTENT_DIRECTORY="$work/data/content" \
    WAFFLE_DATABASE_TYPE=sqlite WAFFLE_DATABASE_FILENAME="$work/data/waffle.db" WAFFLE_SETTINGS="$work/data/waffle.json" \
    dotnet "$root/src/Waffle.Server/bin/Debug/net10.0/Waffle.Server.dll"
) > "$work/server.log" 2>&1 &
server_pid=$!
url="$(await "$work/server.log" 'http://[^ ]+' "$server_pid")"
echo "Server: $url  Model: $endpoint"

status=0
npx --yes "$newman" run "$root/Waffle.postman_collection.json" --working-dir "$work" \
  --env-var "baseUrl=$url" --env-var "modelEndpoint=$endpoint" --env-var "modelName=example-model" --env-var "judgeModel=judge" \
  --env-var "modelKey=$key" --env-var "allowRestart=true" "$@" || status=$?

# The last request restarts the server. Without a supervisor it ends with the code that asks for a restart.
if [ "$status" -eq 0 ]; then
  code=0
  for _ in $(seq 1 100); do
    kill -0 "$server_pid" 2>/dev/null || break
    sleep 0.1
  done
  if kill -0 "$server_pid" 2>/dev/null; then
    echo "The server did not stop after the restart request." >&2
    exit 1
  fi
  wait "$server_pid" || code=$?
  server_pid=""
  if [ "$code" -ne 75 ]; then
    echo "The server ended with the code $code instead of 75:" >&2
    cat "$work/server.log" >&2
    exit 1
  fi
fi
exit "$status"
