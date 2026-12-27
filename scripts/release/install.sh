#!/bin/sh
# Install the waffle command line tool for the current user, or with it a runner of a Waffle server.
# For macOS, Linux and WSL. Needs no administrator rights, no .NET and no copy of the repository.
# Usage: sh install.sh [options]           the tool
#        sh install-runner.sh [options]    the tool, enrolled as a runner and started now and at each login
# --help lists the options.
set -eu

VERSION='@VERSION@'
MODE='@MODE@'
MARK='# Added by the Waffle installer'

say() { printf '%s\n' "$*"; }
die() { printf 'Error: %s\n' "$*" >&2; exit 1; }
has() { command -v "$1" >/dev/null 2>&1; }

usage() {
  if [ "$MODE" = runner ]; then say "Usage: install-runner.sh --server <url> --token <token> [options]"; else say "Usage: install.sh [options]"; fi
  say "Installs waffle $VERSION for the current user."
  say "  --bin-dir <folder>    Folder for the command. Default: ~/.local/bin"
  say "  --no-path             Do not add that folder to PATH in the profile of your shell."
  if [ "$MODE" = runner ]; then
    say "  --server <url>        Address of the Waffle server. Default: WAFFLE_SERVER."
    say "  --token <token>       One-time token from the Runners page. Default: WAFFLE_RUNNER_TOKEN."
    say "  --name <name>         Name of the runner, when the server has none for it."
    say "  --labels <a,b>        Labels that help the server to choose a runner."
    say "  --replace             Replace an earlier enrollment of this computer."
    say "  --allow-insecure      Allow http to another computer. The credential then travels unprotected."
    say "  --no-service          Only enroll. Start it yourself with: waffle runner run"
  fi
}

platform() {
  system="$(uname -s)"
  machine="$(uname -m)"
  case "$system" in
    Darwin)
      # A shell under Rosetta says x86_64 on a computer with Apple silicon.
      if [ "$(sysctl -n sysctl.proc_translated 2>/dev/null || echo 0)" = 1 ]; then machine=arm64; fi
      system=osx ;;
    Linux)
      if has ldd && ldd --version 2>&1 | grep -qi musl; then die "This system uses musl. The program needs glibc, so install it from the source code."; fi
      system=linux ;;
    *) die "$system is not supported. On Windows use install.ps1 in PowerShell." ;;
  esac
  case "$machine" in
    x86_64|amd64) echo "$system-x64" ;;
    arm64|aarch64) echo "$system-arm64" ;;
    *) die "There is no program for $machine." ;;
  esac
}

# download <name> <file>
download() {
  if has curl; then
    case "$source_url" in
      https:*) curl -fsSL --proto '=https' --retry 2 -o "$2" "$source_url/$1" ;;
      *) curl -fsSL -o "$2" "$source_url/$1" ;;
    esac || die "Could not download $source_url/$1"
  elif has wget; then
    wget -q -O "$2" "$source_url/$1" || die "Could not download $source_url/$1"
  else
    die "curl or wget is needed."
  fi
}

checksum() {
  if has sha256sum; then sha256sum "$1" | cut -d ' ' -f 1
  elif has shasum; then shasum -a 256 "$1" | cut -d ' ' -f 1
  else die "sha256sum or shasum is needed to check the download."; fi
}

add_to_path() {
  case ":$PATH:" in *":$bin:"*) return 0 ;; esac
  case "${SHELL:-}" in
    */zsh) profile="${ZDOTDIR:-$HOME}/.zshrc" ;;
    */bash) if [ "$(uname -s)" = Darwin ]; then profile="$HOME/.bash_profile"; else profile="$HOME/.bashrc"; fi ;;
    */fish) say "Add the command to your PATH: fish_add_path \"$bin\""; return 0 ;;
    *) profile="$HOME/.profile" ;;
  esac
  if ! grep -qF "$MARK" "$profile" 2>/dev/null; then
    # shellcheck disable=SC2016 # The profile expands PATH, not this script.
    printf 'export PATH="%s:$PATH" %s\n' "$bin" "$MARK" >> "$profile"
  fi
  say "Added $bin to PATH in $profile. Open a new terminal to use the command."
}

main() {
  bin="$HOME/.local/bin"
  path=1 service=1 server="${WAFFLE_SERVER:-}" token="${WAFFLE_RUNNER_TOKEN:-}" name='' labels='' replace='' insecure=''
  while [ $# -gt 0 ]; do
    case "$1" in
      --help|-h) usage; exit 0 ;;
      --no-path) path=0; shift; continue ;;
      --bin-dir) ;;
      --server|--token|--name|--labels) if [ "$MODE" != runner ]; then die "$1 belongs to install-runner.sh."; fi ;;
      --replace|--allow-insecure|--no-service)
        if [ "$MODE" != runner ]; then die "$1 belongs to install-runner.sh."; fi
        case "$1" in --replace) replace=1 ;; --allow-insecure) insecure=1 ;; *) service=0 ;; esac
        shift; continue ;;
      *) die "Unknown option $1. --help lists the options." ;;
    esac
    if [ $# -lt 2 ] || [ -z "$2" ]; then die "$1 needs a value."; fi
    case "$1" in --bin-dir) bin="$2" ;; --server) server="$2" ;; --token) token="$2" ;; --name) name="$2" ;; --labels) labels="$2" ;; esac
    shift 2
  done
  case "$VERSION" in @*) die "This is the source of the installer. Use the one of a release: https://github.com/jchristn/Waffle/releases" ;; esac
  case "$bin" in /*) ;; *) die "--bin-dir needs a complete path." ;; esac
  has tar || die "tar is needed."
  source_url="${WAFFLE_DOWNLOAD_URL:-https://github.com/jchristn/Waffle/releases/download/v$VERSION}"
  data="${XDG_DATA_HOME:-$HOME/.local/share}/waffle"
  app="$data/app"
  rid="$(platform)"

  # A wrong call should fail before anything is installed.
  enrolled=0
  if [ "$MODE" = runner ]; then
    if [ -z "$token" ] && [ -x "$app/waffle" ] && "$app/waffle" runner status >/dev/null 2>&1; then enrolled=1
    elif [ -z "$server" ] || [ -z "$token" ]; then die "--server and --token are needed. The Runners page of the dashboard makes a token."; fi
  fi
  if [ -e "$bin/waffle" ] || [ -L "$bin/waffle" ]; then
    if [ "$(readlink "$bin/waffle" 2>/dev/null || true)" != "$app/waffle" ]; then die "$bin/waffle exists and is not from this installer. Remove it or use --bin-dir."; fi
  fi

  mkdir -p "$data" "$bin"
  work="$(mktemp -d "$data/install.XXXXXX")"
  trap 'rm -rf "${work:?}"' EXIT
  trap 'exit 1' HUP INT TERM
  archive="waffle-$rid.tar.gz"
  say "Downloading waffle $VERSION for $rid"
  download SHA256SUMS "$work/SHA256SUMS"
  download "$archive" "$work/$archive"
  wanted="$(awk -v name="$archive" '{ file = $2; sub(/^\*/, "", file) } file == name { print $1 }' "$work/SHA256SUMS")"
  [ -n "$wanted" ] || die "SHA256SUMS does not name $archive."
  [ "$(checksum "$work/$archive")" = "$wanted" ] || die "The checksum of $archive is wrong. Nothing was installed."
  tar -C "$work" -xzf "$work/$archive"
  "$work/waffle-$rid/waffle" --version >/dev/null || die "The program does not start on this computer. Nothing was changed."

  if [ -d "$app" ]; then mv "$app" "$work/before"; fi
  if ! mv "$work/waffle-$rid" "$app"; then
    if [ -d "$work/before" ]; then mv "$work/before" "$app"; fi
    die "Could not write $app."
  fi
  ln -sf "$app/waffle" "$bin/waffle"
  say "Installed $("$app/waffle" --version) in $app"
  if [ "$path" -eq 1 ]; then add_to_path; fi
  other="$(command -v waffle || true)"
  if [ -n "$other" ] && [ "$other" != "$bin/waffle" ]; then say "Note: $other comes first on your PATH. It is another installation of waffle."; fi

  if [ "$MODE" = runner ]; then
    if [ "$enrolled" -eq 0 ]; then
      set -- runner enroll --server "$server"
      if [ -n "$name" ]; then set -- "$@" --name "$name"; fi
      if [ -n "$labels" ]; then set -- "$@" --labels "$labels"; fi
      if [ -n "$replace" ]; then set -- "$@" --replace; fi
      if [ -n "$insecure" ]; then set -- "$@" --allow-insecure; fi
      # Not as an argument, because other users of the computer can see those.
      WAFFLE_RUNNER_TOKEN="$token" "$app/waffle" "$@" || die "The tool is installed, but the runner was not enrolled."
    fi
    if [ "$service" -eq 1 ]; then
      "$app/waffle" runner install-service || die "The runner is enrolled, but the service was not installed. Start it with: $bin/waffle runner run"
    else
      say "Start the runner with: $bin/waffle runner run"
    fi
  fi
}

# In the last line, so that a download that was cut off does nothing.
main "$@"
