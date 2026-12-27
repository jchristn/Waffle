#!/usr/bin/env bash
# Try the installers of a release: they are served from this computer, install the program, enroll it as a runner at a new
# server, replace it, refuse a changed download, and remove everything. All of it happens below a temporary home folder.
# Usage: scripts/test-installers.sh <folder with the files of package-native.sh>
# With WAFFLE_TEST_SERVICE=1 the runner is also started at login for real, which changes the current user account.
# Needs the .NET SDK and Python. On Windows it runs in Git Bash, and changes the PATH of the user for a moment.
set -euo pipefail
[ $# -eq 1 ] || { sed -n '2,6s/^# //p' "$0" >&2; exit 2; }
root="$(cd "$(dirname "$0")/.." && pwd)"
dist="$(cd "$1" && pwd)"
service="${WAFFLE_TEST_SERVICE:-0}"
python="$(command -v python3 || command -v python)"
windows=0
case "$(uname -s)" in MINGW*|MSYS*) windows=1 ;; esac
work="$(mktemp -d)"
files_pid="" server_pid="" remove_service=0
# shellcheck disable=SC2329,SC2119 # The trap calls it.
stop() {
  if [ "$remove_service" -eq 1 ]; then remove > /dev/null 2>&1 || true; fi
  for pid in $files_pid $server_pid; do kill "$pid" 2>/dev/null || true; wait "$pid" 2>/dev/null || true; done
  rm -rf "${work:?}" || true
}
trap stop EXIT
fail() { echo "FAILED: $*" >&2; [ ! -f "$work/last.log" ] || cat "$work/last.log" >&2; exit 1; }
pass() { echo "ok  $*"; }

await() {
  local found=""
  for _ in $(seq 1 300); do
    found="$(grep -m1 -oE 'http://127\.0\.0\.1:[0-9]+' "$1" 2>/dev/null || true)"
    if [ -n "$found" ]; then echo "$found"; return 0; fi
    kill -0 "$2" 2>/dev/null || break
    sleep 0.1
  done
  cat "$1" >&2
  return 1
}

# The files of a release.
mkdir "$work/release" "$work/home" "$work/data"
cp "$dist"/waffle-* "$work/release/"
"$root/scripts/make-installers.sh" "$work/release"
hash_all() { (cd "$work/release" && "$python" -c 'import hashlib,os
for n in sorted(os.listdir(".")):
    if n != "SHA256SUMS": print(hashlib.sha256(open(n,"rb").read()).hexdigest() + "  " + n)' > ../sums && mv ../sums SHA256SUMS); }
hash_all
"$python" -u -c 'import functools,http.server,sys
s=http.server.ThreadingHTTPServer(("127.0.0.1",0),functools.partial(http.server.SimpleHTTPRequestHandler,directory=sys.argv[1]))
print("http://127.0.0.1:%d" % s.server_port, flush=True); s.serve_forever()' "$work/release" > "$work/files.log" 2>&1 &
files_pid=$!
files="$(await "$work/files.log" "$files_pid")"

# A new server.
dotnet build "$root/src/Waffle.Server" -v quiet -nologo
echo "{}" > "$work/data/waffle.json"
(
  cd "$work/data"
  exec env WAFFLE_REST_PORT=0 WAFFLE_LOGGING_CONSOLE=false WAFFLE_CONTENT_DIRECTORY="content" WAFFLE_DATABASE_TYPE=sqlite \
    WAFFLE_DATABASE_FILENAME="waffle.db" WAFFLE_SETTINGS="waffle.json" dotnet "$root/src/Waffle.Server/bin/Debug/net10.0/Waffle.Server.dll"
) > "$work/server.log" 2>&1 &
server_pid=$!
server="$(await "$work/server.log" "$server_pid")"
token() {
  "$python" -c 'import json,sys,urllib.request as u
def call(path, body, key=None):
    r=u.Request(sys.argv[1]+"/api/v1/"+path,data=json.dumps(body).encode(),headers={"Content-Type":"application/json",**({"Authorization":"Bearer "+key} if key else {})})
    return json.load(u.urlopen(r))
login=call("auth/login",{"email":"admin@waffle","password":"password"})
print(call("runner-enrollments?tenantId="+login["user"]["tenantId"],{"name":"installed "+sys.argv[2]},login["token"])["token"])' "$server" "$1" | tr -d '\r'
}

export WAFFLE_DOWNLOAD_URL="$files"
unset WAFFLE_CONFIG_DIR XDG_CONFIG_HOME XDG_DATA_HOME ZDOTDIR WAFFLE_SERVER WAFFLE_RUNNER_TOKEN
if [ "$windows" -eq 1 ]; then
  LOCALAPPDATA="$(cygpath -w "$work/home")"
  APPDATA="$(cygpath -w "$work/home/config")"
  mkdir "$work/home/config"
  export LOCALAPPDATA APPDATA
  app="$work/home/Programs/Waffle/app"
  command="$app/waffle.exe"
  settings="$work/home/config/waffle"
  # As in the documents: the script comes from the server and is not saved.
  run() {
    local line="& ([scriptblock]::Create((irm $files/$1.ps1)))"
    shift
    for argument in "$@"; do case "$argument" in -*) line="$line $argument" ;; *) line="$line '$argument'" ;; esac; done
    powershell -NoProfile -ExecutionPolicy Bypass -Command "$line"
  }
  install() { run install "$@"; }
  runner() { run install-runner "$@"; }
  remove() { run uninstall "$@"; }
  o_server=-Server o_token=-Token o_labels=-Labels o_replace=-Replace o_no_service=-NoService o_delete=-DeleteSettings o_help=-Help
else
  export HOME="$work/home" SHELL=/bin/zsh
  echo "# mine" > "$HOME/.zshrc"
  app="$HOME/.local/share/waffle/app"
  command="$HOME/.local/bin/waffle"
  settings="$HOME/.config/waffle"
  # As in the documents: the script comes from the server and is read from a pipe.
  piped() { local name="$1"; shift; curl -fsSL "$files/$name.sh" | sh -s -- "$@"; }
  install() { piped install "$@"; }
  runner() { piped install-runner "$@"; }
  # shellcheck disable=SC2120 # quiet passes the arguments.
  remove() { piped uninstall "$@"; }
  o_server=--server o_token=--token o_labels=--labels o_replace=--replace o_no_service=--no-service o_delete=--delete-settings o_help=--help
fi
quiet() { "$@" > "$work/last.log" 2>&1; }

quiet install "$o_help" || fail "the help"
[ ! -e "$app" ] || fail "the help installs something"
if quiet install --wrong value; then fail "an unknown option was accepted"; fi
if quiet runner; then fail "a runner without a server was accepted"; fi
[ ! -e "$app" ] || fail "a wrong call installs something"
pass "wrong calls change nothing"

quiet install || fail "the installation"
"$command" --version | grep -q "$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/src/Directory.Build.props")" || fail "the version"
(cd "$work" && "$command" pack list > "$work/last.log" 2>&1) || fail "the packs"
for pack in "$root"/packs/*/; do grep -q "$(basename "$pack")" "$work/last.log" || fail "the pack $(basename "$pack") is missing"; done
if [ "$windows" -eq 0 ]; then
  quiet install || fail "a second installation"
  [ "$(grep -c 'Waffle installer' "$HOME/.zshrc")" -eq 1 ] || fail "PATH was not written once"
fi
pass "the tool is installed, finds its packs, and can be installed again"

# A changed download must not replace what works.
for file in "$work"/release/waffle-*.tar.gz "$work"/release/waffle-*.zip; do
  if [ -f "$file" ]; then cp "$file" "$work/keep"; echo changed >> "$file"; if quiet install; then fail "a changed download was installed"; fi; cp "$work/keep" "$file"; fi
done
grep -q "checksum" "$work/last.log" || fail "the reason of the refusal"
"$command" --version > /dev/null || fail "the refused download broke the program"
pass "a changed download is refused"

quiet runner "$o_server" "$server" "$o_token" "$(token one)" "$o_labels" "a,b" "$o_no_service" || fail "the enrollment"
"$command" runner status > "$work/last.log" 2>&1 || fail "the status after the enrollment"
grep -q "installed one" "$work/last.log" || fail "the name of the runner"
quiet runner "$o_no_service" || fail "an update of an enrolled runner"
if quiet runner "$o_server" "$server" "$o_token" "$(token two)" "$o_no_service"; then fail "an enrollment was replaced without being asked"; fi
quiet runner "$o_server" "$server" "$o_token" "$(token three)" "$o_replace" "$o_no_service" || fail "a replaced enrollment"
"$command" runner status | grep -q "installed three" || fail "the name of the replaced runner"
pass "a runner is enrolled, updated and replaced"

if [ "$service" = 1 ]; then
  remove_service=1
  quiet runner || fail "the service"
  online=0
  for _ in $(seq 1 60); do
    if "$command" runner status 2>/dev/null | grep -qE '^Link +connected'; then online=1; break; fi
    sleep 0.5
  done
  "$command" runner status > "$work/last.log" 2>&1 || true
  [ "$online" -eq 1 ] || fail "the service did not connect"
  pass "the service of the runner connects"
fi

quiet remove || fail "the removal"
remove_service=0
[ ! -e "$app" ] && [ ! -e "$command" ] || fail "the program is still there"
[ -d "$settings/runner" ] || fail "the settings were deleted without being asked"
if [ "$windows" -eq 0 ]; then [ "$(cat "$HOME/.zshrc")" = "# mine" ] || fail "the profile of the shell was not restored"; fi
touch "$settings/not-ours"
quiet remove "$o_delete" || fail "the removal of the settings"
[ ! -e "$settings/runner" ] || fail "the settings are still there"
[ -e "$settings/not-ours" ] || fail "a file of somebody else was deleted"
quiet remove || fail "a removal with nothing to remove"
pass "everything is removed, the settings only when asked"
echo "The installers work."
