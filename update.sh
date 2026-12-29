#!/usr/bin/env bash
# Updates GrimKeep Combo Calculator from GitHub on Linux and Steam Deck (Proton).
set -u

SCRIPT_DIR=$(cd "$(dirname "$0")" && pwd)
. "$SCRIPT_DIR/installer/linux-common.sh"

FORCE=0
CHECK=0

usage() {
    printf 'Usage: bash update.sh [--game-dir <folder>] [--check] [--force]\n'
    printf '  --game-dir <folder>  GrimKeep folder that contains GrimKeep.exe\n'
    printf '  --check              Show whether an update exists. Change nothing.\n'
    printf '  --force              Install the latest version again.\n'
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
        --check)
            CHECK=1
            shift
            ;;
        --force)
            FORCE=1
            shift
            ;;
        -h|--help)
            usage
            exit 0
            ;;
        *)
            fail "Unknown option: $1. Run: bash update.sh --help"
            ;;
    esac
done

require_commands curl unzip sha256sum cmp

step "Checking GrimKeep"
find_game_dir
printf '    Game folder: %s\n' "$GAME_DIR"
check_not_running
check_bepinex

TARGET="$GAME_DIR/BepInEx/plugins/GrimKeepComboCalculator.dll"
if [ ! -f "$TARGET" ]; then
    fail "GrimKeep Combo Calculator is not installed in this game folder. Run install.sh first."
fi

step "Checking GitHub for the latest release"
API_URL="https://api.github.com/repos/$REPO/releases/latest"
RELEASE_JSON=$(curl -fsSL --max-time 30 -H "User-Agent: GrimKeepComboCalculator-Update" -H "Accept: application/vnd.github+json" "$API_URL" 2>/dev/null) ||
    fail "Could not check GitHub for updates. Check your internet connection and try again, or download the latest release from $RELEASES_URL."

TAG=$(printf '%s' "$RELEASE_JSON" | sed -n 's/.*"tag_name"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' | head -n 1)
[ -n "$TAG" ] || fail "The latest GitHub release has an unexpected version tag. Download the latest release from $RELEASES_URL."
VERSION=${TAG#v}
[ -n "$VERSION" ] || fail "The latest GitHub release has an unexpected version tag. Download the latest release from $RELEASES_URL."
printf '    Latest version: v%s\n' "$VERSION"

ZIP_NAME="GrimKeepComboCalculator-$TAG.zip"
DOWNLOAD_BASE="https://github.com/$REPO/releases/download/$TAG"
make_temp_dir
ZIP_PATH="$TMP_DIR/$ZIP_NAME"
CHECKSUM_PATH="$TMP_DIR/$ZIP_NAME.sha256"
NEW_DLL="$TMP_DIR/GrimKeepComboCalculator.dll"

printf '    Downloading %s...\n' "$ZIP_NAME"
curl -fsSL --max-time 300 -o "$ZIP_PATH" "$DOWNLOAD_BASE/$ZIP_NAME" ||
    fail "Could not download the update from GitHub. Check your internet connection and try again, or download the latest release from $RELEASES_URL."

printf '    Checking the download checksum...\n'
curl -fsSL --max-time 60 -o "$CHECKSUM_PATH" "$DOWNLOAD_BASE/$ZIP_NAME.sha256" ||
    fail "Could not download the update checksum from GitHub. Nothing was changed. Try again, or download the latest release from $RELEASES_URL."

EXPECTED=$(awk 'NR == 1 { print tolower($1) }' "$CHECKSUM_PATH")
ACTUAL=$(sha256sum "$ZIP_PATH" | awk '{ print tolower($1) }')
if [ "$EXPECTED" != "$ACTUAL" ]; then
    fail "The downloaded update file failed the checksum check. Nothing was changed. Try again, or download the latest release from $RELEASES_URL."
fi
printf '    Checksum OK.\n'

printf '    Extracting the mod file...\n'
unzip -p "$ZIP_PATH" "BepInEx/plugins/GrimKeepComboCalculator.dll" > "$NEW_DLL" 2>/dev/null
if [ ! -s "$NEW_DLL" ]; then
    # Older release zips stored Windows-style separators in the file names.
    unzip -q -o "$ZIP_PATH" -d "$TMP_DIR/zip" >/dev/null 2>&1
    CANDIDATE=$(find "$TMP_DIR/zip" -type f -name 'GrimKeepComboCalculator.dll' 2>/dev/null | head -n 1)
    if [ -n "$CANDIDATE" ]; then
        cp "$CANDIDATE" "$NEW_DLL"
    fi
fi
[ -s "$NEW_DLL" ] || fail "The downloaded update does not contain BepInEx/plugins/GrimKeepComboCalculator.dll. Nothing was changed."

SAME=0
if cmp -s "$NEW_DLL" "$TARGET"; then
    SAME=1
fi

if [ "$CHECK" -eq 1 ]; then
    printf '\n'
    if [ "$SAME" -eq 1 ]; then
        printf 'You already have the latest version (v%s).\n' "$VERSION"
    else
        printf 'Update available: v%s.\n' "$VERSION"
        printf 'Close GrimKeep, then run update.sh to install it.\n'
    fi
    exit 0
fi

if [ "$SAME" -eq 1 ] && [ "$FORCE" -ne 1 ]; then
    printf '\nDone. GrimKeep Combo Calculator is up to date (v%s).\n' "$VERSION"
    printf 'Nothing was changed.\n'
    exit 0
fi

step "Installing GrimKeep Combo Calculator v$VERSION"
cp "$NEW_DLL" "$TARGET" || fail "Could not copy the mod file to '$TARGET'. Close GrimKeep, or check the folder permissions, and try again."
[ -f "$TARGET" ] || fail "The mod file was not found at '$TARGET' after the copy."

printf '    Installed: %s\n' "$TARGET"
printf '\n'
if [ "$SAME" -eq 1 ]; then
    printf 'Done. GrimKeep Combo Calculator v%s was reinstalled.\n' "$VERSION"
else
    printf 'Done. GrimKeep Combo Calculator was updated to v%s.\n' "$VERSION"
fi
printf 'Start GrimKeep. Your config, your saves, and BepInEx were not changed.\n'
exit 0
