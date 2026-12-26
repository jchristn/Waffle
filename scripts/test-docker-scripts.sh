#!/usr/bin/env bash
# Run the build scripts and the start, update and reset scripts of docker/ against a stand-in for Docker that only writes down its arguments.
# With PowerShell 7 (pwsh) installed, the script behind the .bat files must give the same calls and exit codes.
# Works on a copy, so it needs no Docker and never touches docker/.env. Usage: scripts/test-docker-scripts.sh
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir "$work/bin"
cat > "$work/bin/docker" <<'FAKE'
#!/usr/bin/env bash
printf '%s\n' "$*" >> "$FAKE_LOG"
if [ -n "${FAKE_FAIL:-}" ] && [ "$*" = "$FAKE_FAIL" ]; then exit 9; fi
case "$*" in
  "compose config --format json") printf '{\n  "name": "waffle",\n  "services": {}\n}\n' ;;
  "volume ls"*) echo waffle_server-data ;;
  "ps -a --filter"*) echo waffle-server-1 ;;
esac
FAKE
chmod +x "$work/bin/docker"
export PATH="$work/bin:$PATH"
unset WAFFLE_DATABASE_TYPE COMPOSE_PROFILES COMPOSE_PROJECT_NAME

fail() { echo "FAILED: $*" >&2; exit 1; }

# run <kind> <case> <expected exit code> <input> <action> [arguments]: calls go to <kind>-<case>.log, output to .out.
run() {
  local kind="$1" name="$2" expected="$3" input="$4" action="$5" code=0
  shift 5
  local folder="$work/$kind stack $name/docker" script="$action.sh"
  if [ ! -d "$folder" ]; then
    mkdir -p "$folder"
    # The folder has spaces on purpose. A copy of the caller's own .env must not come along.
    (cd "$root/docker" && tar -cf - --exclude .env --exclude .env.new .) | tar -xf - -C "$folder"
  fi
  export FAKE_LOG="$work/$kind-$name.log"
  : > "$FAKE_LOG"
  if [ "$kind" = sh ]; then
    if [ "$action" = reset ]; then script=factory/reset.sh; fi
    printf '%s\n' "$input" | "$folder/$script" "$@" > "$work/$kind-$name.out" 2>&1 || code=$?
  else
    if [ "${1:-}" = "--postgres" ]; then set -- -Postgres; fi
    printf '%s\n' "$input" | pwsh -NoProfile -File "$folder/common/stack.ps1" "$action" "$@" > "$work/$kind-$name.out" 2>&1 || code=$?
  fi
  [ "$code" -eq "$expected" ] || { cat "$work/$kind-$name.out" >&2; fail "$kind $name ended with $code instead of $expected."; }
}

has() { grep -qF -- "$2" "$1" || { cat "$1" >&2; fail "'$2' is missing in $(basename "$1")."; }; }
has_not() { if grep -qF -- "$2" "$1"; then cat "$1" >&2; fail "'$2' must not be in $(basename "$1")."; fi; }

kinds=(sh)
if command -v pwsh > /dev/null; then kinds+=(ps1); else echo "pwsh is not installed, so the PowerShell script is not checked."; fi
for kind in "${kinds[@]}"; do
  run "$kind" start 0 "" start
  env="$work/$kind stack start/docker/.env"
  grep -qE '^WAFFLE_SECURITY_MASTER_KEY=[0-9a-f]{64}$' "$env" || fail "$kind: no master key of 64 hexadecimal digits."
  grep -qE '^WAFFLE_DATABASE_PASSWORD=[0-9a-f]{64}$' "$env" || fail "$kind: no database password."
  if grep -q $'\r' "$env"; then fail "$kind: .env has CRLF line endings."; fi
  has "$work/$kind-start.out" "http://127.0.0.1:8841"

  # A second start keeps the keys and everything somebody wrote, whatever its characters.
  printf '# caf\303\251\nWAFFLE_DASHBOARD_PORT="9000"\n' >> "$env"
  cp "$env" "$work/before"
  run "$kind" start 0 "" start
  cmp "$work/before" "$env" || fail "$kind: a second start changed .env."
  has "$work/$kind-start.out" "http://127.0.0.1:9000"

  run "$kind" start 0 "" start --postgres
  has "$env" "WAFFLE_DATABASE_TYPE=postgresql"
  has "$env" "COMPOSE_PROFILES=postgres"
  has "$env" "$(printf '# caf\303\251')"
  [ "$(grep -c '^WAFFLE_DATABASE_TYPE=' "$env")" -eq 1 ] || fail "$kind: a setting is there twice."

  run "$kind" update 0 "" update
  has_not "$work/$kind-update.log" "-v"
  printf 'compose pull\ncompose down\ncompose up -d --wait\ncompose ps -a\n' | cmp - "$work/$kind-update.log" || fail "$kind: an update makes other calls."
  has_not "$work/$kind-start.log" "build"

  # Every answer but RESET leaves the data alone.
  for answer in "" reset yes "RESET now"; do
    run "$kind" refused 1 "$answer" reset
    has_not "$work/$kind-refused.log" "down"
    has "$work/$kind-refused.out" "waffle_server-data"
    has "$work/$kind-refused.out" "waffle-server-1"
    has "$work/$kind-refused.out" "Nothing was changed."
  done
  run "$kind" reset 0 RESET reset
  has "$work/$kind-reset.log" "compose --profile postgres down -v"

  # A failure of Docker ends the script with its exit code, and nothing follows.
  export FAKE_FAIL="compose up -d --wait"
  run "$kind" startfails 9 "" start
  has_not "$work/$kind-startfails.out" "Waffle is ready"
  has "$work/$kind-startfails.out" "--local v0.2.0"
  FAKE_FAIL="compose pull"
  run "$kind" updatefails 9 "" update
  has_not "$work/$kind-updatefails.log" "compose down"
  FAKE_FAIL="compose --profile postgres down -v"
  run "$kind" resetfails 9 RESET reset
  has_not "$work/$kind-resetfails.log" "compose up"
  unset FAKE_FAIL
done

run sh usage 2 "" start --wrong
run sh usage 2 "" start --postgres more
run sh usage 2 "" update more
run sh usage 2 "" reset more
[ ! -s "$work/sh-usage.log" ] || fail "a wrong argument still called Docker."

if [ "${#kinds[@]}" -eq 2 ]; then
  for name in start update refused reset startfails updatefails resetfails; do
    # They list the volumes at another moment and with other options, which changes nothing.
    diff <(grep -v '^volume ls' "$work/sh-$name.log") <(grep -v '^volume ls' "$work/ps1-$name.log") || fail "sh and ps1 call Docker differently: $name."
  done
fi

# The build scripts publish to a registry, so they run from a copy and only with the stand-in.
mkdir "$work/build scripts"
cp "$root"/build-*.sh "$work/build scripts/"
unset BUILDER PLATFORMS
# build <expected exit code> <script> [arguments]: calls go to build.log.
build() {
  local expected="$1" script="$2" code=0
  shift 2
  export FAKE_LOG="$work/build.log"
  : > "$FAKE_LOG"
  "$work/build scripts/$script.sh" "$@" > "$work/build.out" 2>&1 || code=$?
  [ "$code" -eq "$expected" ] || { cat "$work/build.out" >&2; fail "$script $* ended with $code instead of $expected."; }
}
for script in build-server build-dashboard build-all; do
  for wrong in "" "--local" "a/b" "a b" "-x" "v1 v2"; do
    # shellcheck disable=SC2086 # "v1 v2" and "a b" are two arguments on purpose.
    build 2 "$script" $wrong
    [ ! -s "$work/build.log" ] || fail "$script $wrong called Docker."
  done
  build 2 "$script" "a b"
  build 0 "$script" --local v9.9.9
  has "$work/build.log" ":v9.9.9 "
  for word in push buildx latest pull; do has_not "$work/build.log" "$word"; done
  build 0 "$script" v9.9.9
  has "$work/build.log" "--platform linux/amd64,linux/arm64"
  has "$work/build.log" "--push"
  has "$work/build.log" "--label org.opencontainers.image.version=9.9.9 "
  has "$work/build.log" "--annotation index:org.opencontainers.image.source=https://github.com/jchristn/Waffle"
done
[ "$(grep -c '^buildx build' "$work/build.log")" -eq 2 ] || fail "build-all does not build both images."
export FAKE_FAIL="build -t jchristn77/waffle-server:v9.9.9 -f src/Waffle.Server/Dockerfile ."
build 9 build-all --local v9.9.9
has_not "$work/build.log" waffle-dashboard
unset FAKE_FAIL
echo "The Docker scripts work: ${kinds[*]}."
