#!/usr/bin/env bash
# Build waffle from this checkout and install it as a .NET global tool, so 'waffle' runs from any
# folder. Adds ~/.dotnet/tools to PATH in your shell profile when it is missing. Fails if waffle is
# already installed; use reinstall.sh to replace it.
# Usage: ./scripts/wsl2/install.sh [net8.0|net10.0]   (default net10.0)
# For WSL 2 (also works on WSL 1).
set -euo pipefail

SCRIPT_DIR="$(CDPATH='' cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(CDPATH='' cd -- "$SCRIPT_DIR/../.." && pwd)"
# shellcheck source=../common/waffle-tool.sh
. "$SCRIPT_DIR/../common/waffle-tool.sh"

waffle_require_platform wsl2
waffle_install "$@"
