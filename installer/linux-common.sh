# Shared functions for install.sh and update.sh (Linux and Steam Deck, Proton).
# Sourced by those scripts. Do not run this file directly.

REPO="johnschutte/GrimKeep-Combo-Calculator"
RELEASES_URL="https://github.com/$REPO/releases/latest"
BEPINEX_URL="https://builds.bepinex.dev/projects/bepinex_be"
GAME_DIR=""
TMP_DIR=""

step() {
    printf '\n==> %s\n' "$1"
}

fail() {
    printf '\nERROR: %s\n' "$1" >&2
    exit 1
}

is_game_dir() {
    [ -n "$1" ] && [ -f "$1/GrimKeep.exe" ]
}

require_commands() {
    for cmd in "$@"; do
        if ! command -v "$cmd" >/dev/null 2>&1; then
            fail "This script needs '$cmd'. Install it and try again."
        fi
    done
}

find_game_dir() {
    if [ -n "$GAME_DIR" ]; then
        GAME_DIR=$(printf '%s' "$GAME_DIR" | sed 's:/*$::')
        is_game_dir "$GAME_DIR" || fail "GrimKeep.exe was not found in '$GAME_DIR'. Use the folder that contains GrimKeep.exe."
        return 0
    fi

    candidates=$(
        {
            for root in "$HOME/.steam/steam" "$HOME/.local/share/Steam" "$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam"; do
                printf '%s\n' "$root/steamapps/common/GrimKeep"
                vdf="$root/steamapps/libraryfolders.vdf"
                if [ -f "$vdf" ]; then
                    sed -n 's/.*"path"[[:space:]]*"\([^"]*\)".*/\1/p' "$vdf" | while IFS= read -r lib; do
                        printf '%s\n' "$lib/steamapps/common/GrimKeep"
                    done
                fi
            done
            printf '%s\n' "/run/media/mmcblk0p1/steamapps/common/GrimKeep" "/run/media/deck/steamapps/common/GrimKeep" "$HOME/SteamLibrary/steamapps/common/GrimKeep"
        }
    )

    found=$(printf '%s\n' "$candidates" | while IFS= read -r candidate; do
        if is_game_dir "$candidate"; then
            printf '%s' "$candidate"
            break
        fi
    done)

    if [ -n "$found" ]; then
        GAME_DIR=$found
        return 0
    fi

    printf '\nGrimKeep was not found in the usual Steam folders.\n'
    printf 'In Steam, right-click GrimKeep, choose Manage, then Browse local files.\n'
    if [ -t 0 ]; then
        printf 'Enter the GrimKeep folder path (the folder that contains GrimKeep.exe): '
        IFS= read -r entered
        entered=$(printf '%s' "$entered" | sed 's/^"//; s/"$//; s:/*$::')
        if is_game_dir "$entered"; then
            GAME_DIR=$entered
            return 0
        fi
        fail "GrimKeep.exe was not found in '$entered'."
    fi

    fail "GrimKeep was not found. Run this again with --game-dir <folder that contains GrimKeep.exe>."
}

check_not_running() {
    if command -v pgrep >/dev/null 2>&1 && pgrep -fi 'GrimKeep\.exe' >/dev/null 2>&1; then
        fail "Close GrimKeep before you continue. Then run this again."
    fi
}

check_bepinex() {
    if [ ! -f "$GAME_DIR/winhttp.dll" ] || [ ! -f "$GAME_DIR/BepInEx/core/BepInEx.Unity.IL2CPP.dll" ]; then
        printf '\nBepInEx 6 IL2CPP was not found in the game folder.\n'
        printf '1. Download BepInEx-Unity.IL2CPP-win-x64 from %s\n' "$BEPINEX_URL"
        printf '2. Extract it into: %s\n' "$GAME_DIR"
        printf '3. Run this script again.\n'
        exit 1
    fi
}

make_temp_dir() {
    TMP_DIR=$(mktemp -d 2>/dev/null) || fail "Could not make a temporary folder."
    trap 'rm -rf "$TMP_DIR"' EXIT
}
