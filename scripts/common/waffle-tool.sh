#!/usr/bin/env bash
# Shared steps for the install, uninstall and reinstall scripts in scripts/macos, scripts/linux,
# scripts/wsl and scripts/wsl2. Source it; don't run it.
#
# The scripts build the Waffle.Eval.Cli package from this checkout, install it as a .NET global tool
# (command: waffle, in ~/.dotnet/tools) and make sure ~/.dotnet/tools is on PATH in new shells.
# The package is built under artifacts/tool-packages/<framework>.

WAFFLE_PACKAGE_ID="Waffle.Eval.Cli"
WAFFLE_TOOLS_DIR="$HOME/.dotnet/tools"
WAFFLE_PROFILE_BEGIN="# >>> .NET global tools (added by Waffle's install script) >>>"
WAFFLE_PROFILE_END="# <<< .NET global tools <<<"
WAFFLE_ORIGINAL_PATH="$PATH"
WAFFLE_ORIGINAL_DOTNET_ROOT="${DOTNET_ROOT:-}"

die() { echo "Error: $*" >&2; exit 1; }

# Prints 1 for WSL 1, 2 for WSL 2, or 0 when not running under WSL.
waffle_wsl_version() {
    if [ -z "${WSL_DISTRO_NAME:-}" ] && [ ! -d /run/WSL ] && ! ls /proc/sys/fs/binfmt_misc/WSLInterop* >/dev/null 2>&1; then
        echo 0; return 0
    fi
    case "$(uname -r 2>/dev/null || true)" in
        *microsoft-standard*|*WSL2*) echo 2; return 0 ;;
        *Microsoft*) echo 1; return 0 ;;
    esac
    if grep -qi 'wsl2\|microsoft-standard' /proc/version 2>/dev/null; then echo 2
    elif grep -qi microsoft /proc/version 2>/dev/null; then echo 1
    else echo 0
    fi
}

# Refuses to run on the wrong platform. $1 is macos, linux, wsl or wsl2.
waffle_require_platform() {
    WAFFLE_PLATFORM="$1"
    local wrong="Use scripts/macos on macOS, scripts/linux on Linux, scripts/wsl2 (or scripts/wsl) on WSL, or scripts\\windows on Windows."
    case "$1" in
        macos)
            [ "$(uname -s)" = Darwin ] || die "This script is for macOS. $wrong" ;;
        linux)
            [ "$(uname -s)" = Linux ] || die "This script is for Linux. $wrong"
            [ "$(waffle_wsl_version)" = 0 ] || die "This is WSL. Use scripts/wsl2 (WSL 2) or scripts/wsl (WSL 1) instead." ;;
        wsl|wsl2)
            [ "$(uname -s)" = Linux ] && [ "$(waffle_wsl_version)" != 0 ] || die "This script is for WSL. $wrong"
            local v; v="$(waffle_wsl_version)"
            if [ "$1" = wsl ] && [ "$v" = 2 ]; then echo "Note: this is WSL 2; scripts/wsl2 is the matching folder (both work)." >&2; fi
            if [ "$1" = wsl2 ] && [ "$v" = 1 ]; then echo "Note: this is WSL 1; scripts/wsl is the matching folder (both work)." >&2; fi
            waffle_wsl_prepare ;;
        *) die "Unknown platform $1" ;;
    esac
}

# Under WSL: drop Windows PATH entries (so a Windows dotnet is never used), add a user-local
# ~/.dotnet when there is no Linux dotnet, and warn about a checkout on a Windows drive.
waffle_wsl_prepare() {
    local kept="" entry
    local IFS=:
    for entry in $PATH; do
        case "$entry" in
            /mnt/[a-zA-Z]/*) ;;
            *) kept="${kept:+$kept:}$entry" ;;
        esac
    done
    unset IFS
    PATH="$kept"
    if ! command -v dotnet >/dev/null 2>&1 && [ -x "$HOME/.dotnet/dotnet" ]; then
        PATH="$HOME/.dotnet:$PATH"
        export DOTNET_ROOT="$HOME/.dotnet"
    fi
    export PATH
    case "$REPO_ROOT" in
        /mnt/[a-zA-Z]/*)
            echo "Note: this checkout is on a Windows drive ($REPO_ROOT). Builds there are slow; a clone in the" >&2
            echo "      Linux file system (for example ~/src/waffle) is faster." >&2 ;;
    esac
}

# Reads an optional framework argument: net8.0 or net10.0 (default net10.0, or WAFFLE_TFM).
waffle_parse_args() {
    TFM="${WAFFLE_TFM:-net10.0}"
    case "${1:-}" in
        -h|--help)
            echo "Usage: $(basename "$0") [net8.0|net10.0]   (default net10.0)"
            exit 0 ;;
        --framework|-f)
            [ -n "${2:-}" ] || die "Missing framework value after $1."
            TFM="$2"; shift 2 ;;
        net*) TFM="$1"; shift ;;
    esac
    [ "$#" -eq 0 ] || die "Unexpected argument: $1"
    case "$TFM" in
        net8|net8.0) TFM=net8.0 ;;
        net10|net10.0) TFM=net10.0 ;;
        *) die "Unsupported framework '$TFM'. Use net8.0 or net10.0." ;;
    esac
}

waffle_require_dotnet() {
    command -v dotnet >/dev/null 2>&1 || die "dotnet was not found on PATH. Install the .NET SDK (8.0 or 10.0): https://dotnet.microsoft.com/download"
}

# True when a waffle process (the installed global tool) is running.
waffle_running() { pgrep -u "$(id -u)" -x waffle >/dev/null 2>&1; }

# True when the Waffle.Eval.Cli global tool is installed.
waffle_installed() {
    dotnet tool list -g 2>/dev/null | awk -v id="$(echo "$WAFFLE_PACKAGE_ID" | tr '[:upper:]' '[:lower:]')" 'tolower($1) == id { found = 1 } END { exit !found }'
}

waffle_check_not_running() {
    if waffle_running; then
        die "waffle is running. Quit every waffle session (Ctrl+Q in the terminal UI) and try again."
    fi
}

waffle_uninstall_tool() {
    if waffle_installed; then
        dotnet tool uninstall -g "$WAFFLE_PACKAGE_ID"
    else
        echo "waffle is not installed; nothing to remove."
    fi
}

# Builds the package and installs it. The version does not change between builds, so the copy
# NuGet cached from an earlier install is removed first; otherwise the old build would be reinstalled.
waffle_build_and_install() {
    local source="$REPO_ROOT/artifacts/tool-packages/$TFM"
    local cache
    cache="${NUGET_PACKAGES:-$HOME/.nuget/packages}/$(echo "$WAFFLE_PACKAGE_ID" | tr '[:upper:]' '[:lower:]')"
    rm -rf "$source"
    mkdir -p "$source"
    dotnet pack "$REPO_ROOT/src/Waffle.Cli/Waffle.Cli.csproj" --configuration Release -p:TargetFrameworks="$TFM" --output "$source" \
        || die "Build failed."
    rm -rf "$cache"
    dotnet tool install -g --source "$source" --framework "$TFM" --disable-parallel "$WAFFLE_PACKAGE_ID" \
        || die "dotnet tool install failed."
}

# The profile file a new terminal reads for the user's login shell.
waffle_profile_file() {
    local shell_name
    shell_name="$(basename "${SHELL:-sh}")"
    case "$shell_name" in
        zsh)
            if [ "$WAFFLE_PLATFORM" = macos ]; then echo "$HOME/.zprofile"; else echo "${ZDOTDIR:-$HOME}/.zshrc"; fi ;;
        bash)
            if [ "$WAFFLE_PLATFORM" = macos ]; then echo "$HOME/.bash_profile"; else echo "$HOME/.bashrc"; fi ;;
        *) echo "$HOME/.profile" ;;
    esac
}

# Adds ~/.dotnet/tools (and DOTNET_ROOT for a user-local .NET) to the shell profile when new shells
# would not find waffle. Does nothing when it is already on PATH or the block is already there.
waffle_ensure_path() {
    local need_path=1 need_root=0 profile
    case ":$WAFFLE_ORIGINAL_PATH:" in
        *":$WAFFLE_TOOLS_DIR:"*|*":~/.dotnet/tools:"*|*":\$HOME/.dotnet/tools:"*) need_path=0 ;;
    esac
    if [ -z "$WAFFLE_ORIGINAL_DOTNET_ROOT" ] && [ "$(command -v dotnet)" = "$HOME/.dotnet/dotnet" ]; then
        need_root=1
    fi
    if [ "$need_path" = 0 ] && [ "$need_root" = 0 ]; then
        echo "$WAFFLE_TOOLS_DIR is already on PATH."
        return 0
    fi
    if [ "$(basename "${SHELL:-sh}")" = fish ]; then
        echo "Note: fish is your shell. Run this once so new shells find waffle:" >&2
        echo "  fish_add_path $WAFFLE_TOOLS_DIR" >&2
        return 0
    fi
    profile="$(waffle_profile_file)"
    if [ -f "$profile" ] && grep -qF "$WAFFLE_PROFILE_BEGIN" "$profile"; then
        echo "$profile already adds $WAFFLE_TOOLS_DIR to PATH."
    else
        # shellcheck disable=SC2016 # the lines are written to the profile unexpanded
        {
            echo ""
            echo "$WAFFLE_PROFILE_BEGIN"
            echo 'export PATH="$PATH:$HOME/.dotnet/tools"'
            if [ "$need_root" = 1 ]; then echo 'export DOTNET_ROOT="$HOME/.dotnet"'; fi
            echo "$WAFFLE_PROFILE_END"
        } >> "$profile"
        echo "Added $WAFFLE_TOOLS_DIR to PATH in $profile."
    fi
    echo "Open a new terminal (or run: . \"$profile\") to use 'waffle' here."
}

waffle_verify() {
    local exe="$WAFFLE_TOOLS_DIR/waffle"
    [ -x "$exe" ] || die "waffle was installed, but $exe was not found."
    "$exe" --version || die "waffle was installed, but 'waffle --version' failed."
}

waffle_label() {
    case "$WAFFLE_PLATFORM" in
        macos) echo macOS ;; linux) echo Linux ;; wsl) echo "WSL 1" ;; wsl2) echo "WSL 2" ;;
    esac
}

# install: fails when waffle is already installed.
waffle_install() {
    waffle_parse_args "$@"
    waffle_require_dotnet
    echo "waffle install ($(waffle_label), $TFM)"
    echo "[1/5] Checking for running waffle processes..."
    waffle_check_not_running
    echo "[2/5] Checking for an existing install..."
    if waffle_installed; then
        die "waffle is already installed. Run scripts/$WAFFLE_PLATFORM/reinstall.sh to replace it."
    fi
    echo "[3/5] Building and installing the waffle global tool..."
    waffle_build_and_install
    echo "[4/5] Verifying the waffle command..."
    waffle_verify
    echo "[5/5] Checking PATH..."
    waffle_ensure_path
    echo "Done. Run 'waffle' for the terminal UI or 'waffle --help' for the commands."
}

# reinstall: uninstalls when installed, then builds and installs.
waffle_reinstall() {
    waffle_parse_args "$@"
    waffle_require_dotnet
    echo "waffle reinstall ($(waffle_label), $TFM)"
    echo "[1/5] Checking for running waffle processes..."
    waffle_check_not_running
    echo "[2/5] Removing the existing waffle global tool..."
    waffle_uninstall_tool
    echo "[3/5] Building and installing the waffle global tool..."
    waffle_build_and_install
    echo "[4/5] Verifying the waffle command..."
    waffle_verify
    echo "[5/5] Checking PATH..."
    waffle_ensure_path
    echo "Done."
}

# uninstall: succeeds with a message when waffle is not installed. Settings, profiles and results
# are left alone, and so is the PATH line (other .NET global tools use the same folder).
waffle_uninstall() {
    case "${1:-}" in
        -h|--help) echo "Usage: $(basename "$0")"; exit 0 ;;
    esac
    [ "$#" -eq 0 ] || die "Unexpected argument: $1 (this script takes no arguments)"
    waffle_require_dotnet
    echo "waffle uninstall ($(waffle_label))"
    echo "[1/2] Checking for running waffle processes..."
    waffle_check_not_running
    echo "[2/2] Removing the waffle global tool..."
    waffle_uninstall_tool
    echo "Done. Settings, saved models and results were left in place."
}
