#!/usr/bin/env bash
# Uninstall waffle (when installed), rebuild it from this checkout and install it again. Run it after
# pulling changes. Adds ~/.dotnet/tools to PATH in your shell profile when it is missing.
# Usage: ./scripts/wsl2/reinstall.sh [net8.0|net10.0]   (default net10.0)
# For WSL 2 (also works on WSL 1).
set -euo pipefail

SCRIPT_DIR="$(CDPATH='' cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(CDPATH='' cd -- "$SCRIPT_DIR/../.." && pwd)"
# shellcheck source=../common/waffle-tool.sh
. "$SCRIPT_DIR/../common/waffle-tool.sh"

waffle_require_platform wsl2
waffle_reinstall "$@"
