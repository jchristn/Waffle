#!/usr/bin/env bash
# Write the installers of a release: install and install-runner for the shell and for PowerShell, and uninstall for both.
# Usage: scripts/make-installers.sh <output folder>
set -euo pipefail
[ $# -eq 1 ] || { sed -n '2,3s/^# //p' "$0" >&2; exit 2; }
root="$(cd "$(dirname "$0")/.." && pwd)"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/src/Directory.Build.props")"
[ -n "$version" ] || { echo "There is no version in src/Directory.Build.props." >&2; exit 1; }
mkdir -p "$1"
for ext in sh ps1; do
  sed -e "s/@VERSION@/$version/" -e 's/@MODE@/tool/' "$root/scripts/release/install.$ext" > "$1/install.$ext"
  sed -e "s/@VERSION@/$version/" -e 's/@MODE@/runner/' "$root/scripts/release/install.$ext" > "$1/install-runner.$ext"
  cp "$root/scripts/release/uninstall.$ext" "$1/uninstall.$ext"
done
echo "Wrote the installers of $version to $1"
