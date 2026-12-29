#!/usr/bin/env bash
# Installs GrimKeep Combo Calculator into GrimKeep on Linux and Steam Deck (Proton).
set -u

SCRIPT_DIR=$(cd "$(dirname "$0")" && pwd)
. "$SCRIPT_DIR/installer/linux-common.sh"

usage() {
    printf 'Usage: bash install.sh [--game-dir <folder>]\n'
    printf '  --game-dir <folder>  GrimKeep folder that contains GrimKeep.exe\n'
}

while [ $# -gt 0 ]; do
    case "$1" in
        --game-dir)
            [ $# -ge 2 ] || fail "--game-dir needs a folder path."
            GAME_DIR=$2
            shift 2
            ;;
        --game-dir=*)
            GAME_DIR=${1#--game-dir=}
            shift
            ;;
        -h|--help)
            usage
            exit 0
            ;;
        *)
            fail "Unknown option: $1. Run: bash install.sh --help"
            ;;
    esac
done

PLUGIN_SRC="$SCRIPT_DIR/BepInEx/plugins/GrimKeepComboCalculator.dll"
if [ ! -f "$PLUGIN_SRC" ]; then
    fail "The mod file was not found next to this script. Extract the full release zip, then run install.sh again."
fi

step "Checking GrimKeep"
find_game_dir
printf '    Game folder: %s\n' "$GAME_DIR"
check_not_running

step "Checking BepInEx 6 IL2CPP"
check_bepinex
printf '    BepInEx found.\n'

step "Installing GrimKeep Combo Calculator"
PLUGINS_DIR="$GAME_DIR/BepInEx/plugins"
TARGET="$PLUGINS_DIR/GrimKeepComboCalculator.dll"
mkdir -p "$PLUGINS_DIR" || fail "Could not create '$PLUGINS_DIR'. Check the folder permissions and try again."
cp "$PLUGIN_SRC" "$TARGET" || fail "Could not copy the mod file to '$TARGET'. Close GrimKeep, or check the folder permissions, and try again."
[ -f "$TARGET" ] || fail "The mod file was not found at '$TARGET' after the copy."

printf '    Installed: %s\n' "$TARGET"
printf '\nDone. GrimKeep Combo Calculator is installed.\n'
printf 'Start GrimKeep. In a fight, on your turn, the COMBO CALCULATOR panel shows.\n'
printf 'If the panel does not show, set this Steam launch option for GrimKeep:\n'
printf '    WINEDLLOVERRIDES="winhttp=n,b" %%command%%\n'
exit 0
