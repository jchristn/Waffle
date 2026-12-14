#!/usr/bin/env bash
# Uninstall the waffle global tool. Succeeds with a message when waffle is not installed. Settings,
# saved models and results are left in place.
# Usage: ./scripts/wsl2/uninstall.sh
# For WSL 2 (also works on WSL 1).
set -euo pipefail

SCRIPT_DIR="$(CDPATH='' cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(CDPATH='' cd -- "$SCRIPT_DIR/../.." && pwd)"
# shellcheck source=../common/waffle-tool.sh
. "$SCRIPT_DIR/../common/waffle-tool.sh"

waffle_require_platform wsl2
waffle_uninstall "$@"
