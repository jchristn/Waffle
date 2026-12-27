#!/bin/sh
# Remove what install.sh and install-runner.sh installed: the service of the runner, the program, the command and the
# line in the profile of your shell. For macOS, Linux and WSL.
# Usage: sh uninstall.sh [--bin-dir <folder>] [--delete-settings]
set -eu

MARK='# Added by the Waffle installer'

say() { printf '%s\n' "$*"; }
die() { printf 'Error: %s\n' "$*" >&2; exit 1; }

main() {
  bin="${HOME:?}/.local/bin" settings=0
  while [ $# -gt 0 ]; do
    case "$1" in
      --help|-h)
        say "Usage: uninstall.sh [--bin-dir <folder>] [--delete-settings]"
        say "  --bin-dir <folder>    Folder that was given to the installer. Default: ~/.local/bin"
        say "  --delete-settings     Also delete the enrollment and unsent results of the runner, your profiles and journals."
        exit 0 ;;
      --delete-settings) settings=1; shift ;;
      --bin-dir) if [ $# -lt 2 ] || [ -z "$2" ]; then die "--bin-dir needs a value."; fi; bin="$2"; shift 2 ;;
      *) die "Unknown option $1. --help lists the options." ;;
    esac
  done
  data="${XDG_DATA_HOME:-$HOME/.local/share}/waffle"
  config="${WAFFLE_CONFIG_DIR:-${XDG_CONFIG_HOME:-$HOME/.config}/waffle}"
  found=0

  # Only a service that starts this program. One of another installation stays. The service names the folder without links.
  real="$(cd "$data/app" 2>/dev/null && pwd -P || echo "$data/app")"
  for file in "$HOME/Library/LaunchAgents/eval.waffle.runner.plist" "${XDG_CONFIG_HOME:-$HOME/.config}/systemd/user/waffle-runner.service"; do
    if [ -x "$data/app/waffle" ] && grep -qF -e "$data/app/waffle" -e "$real/waffle" "$file" 2>/dev/null; then
      "$data/app/waffle" runner uninstall-service || die "The service of the runner was not removed, so nothing else was."
      found=1
    fi
  done
  if [ "$(readlink "$bin/waffle" 2>/dev/null || true)" = "$data/app/waffle" ]; then rm -f "${bin:?}/waffle"; found=1; fi
  if [ -d "$data/app" ]; then
    rm -rf "${data:?}/app"
    found=1
    say "Removed $data/app"
  fi
  rmdir "$data" 2>/dev/null || true
  for profile in "${ZDOTDIR:-$HOME}/.zshrc" "$HOME/.bash_profile" "$HOME/.bashrc" "$HOME/.profile"; do
    if grep -qF "$MARK" "$profile" 2>/dev/null; then
      copy="$(mktemp)"
      grep -vF "$MARK" "$profile" > "$copy" || true
      # Written into the file, so that its rights and links stay.
      cat "$copy" > "$profile"
      rm -f "${copy:?}"
      say "Removed the PATH line from $profile"
    fi
  done
  if [ "$settings" -eq 1 ]; then
    # By name, so that nothing else in the folder is lost.
    rm -rf "${config:?}/runner" "${config:?}/journals" "${config:?}/run-profiles"
    rm -f "${config:?}/profiles.json" "${config:?}/settings.json"
    rmdir "$config" 2>/dev/null || true
    say "Deleted the settings in $config"
  elif [ -d "$config" ]; then
    say "Your settings stay in $config. --delete-settings deletes them too."
  fi
  if [ "$found" -eq 1 ]; then say "Waffle is removed."; else say "There was no installation of Waffle by its installer."; fi
}

main "$@"
