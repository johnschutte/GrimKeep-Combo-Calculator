# GrimKeep Combo Calculator

An in-game overlay for **GrimKeep** on Steam/PC. It shows the projected Attack and Defense values for the current dice selection before you commit the turn, including the item, consumable, dice, and bonus effects that will apply when the turn resolves.

Project home and releases: <https://github.com/johnschutte/GrimKeep-Combo-Calculator>

- **Attack:** final damage, Dice Points, Combo Points, and the full Mult, plus the active attack combos and each bonus that changes the result.
- **Defense:** final Defense, including item bonuses and other Defense effects, plus the active defense combos.
- **Costs and other effects:** Health costs, Gold changes, and other triggered effects are listed with their source. For example, Burning Torch shows `Mult +4` and `Health -8` for four dice in combos, plus a `Health 200 → 192` summary. A Gold die shows `Gold +10` and `Gold 200 → 210`.
- **Status effects:** the `STATUS EFFECTS` section shows the status effects that apply to this turn, on their own lines, in bold color: Deadly red, Poison green, Armored grey, and Strong white. Deadly adds Mult to Attack, Strong adds +10% damage per stack, Armored adds +10% Defense per stack, and enemy Armored reduces Attack by its Defense. A status that a die or an item grants during your turn (for example, Bag of Strength, Bag of Poison, or Bag of Deathly Things) is included in the totals as extra stacks and is shown as a line such as `Strong +1 stack · Bag of Strength` or `Poison on Enemy +1 stack · Bag of Poison`. Special dice abilities run once per activation, so `Gambler's Grogg` (Special Dice are activated an additional time) doubles dice effects such as Deadly Dice's `Mult +1` and Poison Dice's `Poison +2 stacks`. A status added earlier in the turn also counts for item conditions and per-status bonuses that run later in the slot order, such as Gemstudded Gorget. An effect that doubles an existing status (Brass Knuckles) is applied to that status's effect multiplier. Poison is shown separately because it triggers on its own: `damagePercentage` percent of max Health per stack, with Poison damage bonuses applied. `Poison on Enemy` shows the total stacks and damage after all stacks applied this turn (from dice and from items), for example `Poison on Enemy: 6 damage (was 4; 2% × 2 → 3 stacks of 100 max Health; this turn: Poison Dice +2)`. Consumables that are used manually at PlayerTurn (for example, Hemlock Dust or Poison Throwing Knives) are not counted until you use them; once used, their stacks are part of the live Poison total.
- **Effects not in the totals:** chance-based effects, unmodeled item effects, and other effects that are not part of a total are marked with `Not in total:` in orange. They are shown for information and are not added to the Attack or Defense number.
- The panel updates automatically when you pick or unselect a die.

## Install

GrimKeep uses Unity IL2CPP, so this mod needs **BepInEx 6 (IL2CPP, Windows x64, bleeding-edge build)**. The installer can install BepInEx for you if it is missing.

GrimKeep has no Linux version. On Linux and Steam Deck, Steam runs the Windows version of the game with Proton. There is no separate Linux build of this mod: the same Windows DLL and the same Windows BepInEx files work under Proton. `Install.cmd` runs only on Windows. On Linux and Steam Deck, follow the manual steps in [Linux and Steam Deck (Proton)](#linux-and-steam-deck-proton).

### Use the installer (recommended)

1. Close GrimKeep.
2. Extract `GrimKeepComboCalculator-v1.10.0.zip` to any folder.
3. Open the `GrimKeepComboCalculator` folder and double-click `Install.cmd`.
4. The installer finds your GrimKeep folder from Steam. If it cannot find the game, it asks for the folder that contains `GrimKeep.exe` (`Steam → GrimKeep → Manage → Browse local files`).
5. If BepInEx 6 IL2CPP is missing, the installer asks to download and install the latest official build from <https://builds.bepinex.dev/projects/bepinex_be>. Press Enter or type `Y` to continue. This step needs an internet connection.
6. The installer copies `GrimKeepComboCalculator.dll` into `<GrimKeep>\BepInEx\plugins\`.
7. Start GrimKeep. In a fight, on your turn, the **COMBO CALCULATOR** panel appears in the top-left corner.

If the game folder needs administrator rights, right-click `Install.cmd` and choose **Run as administrator**. The installer does not change your saves.

To point the installer at a specific game folder, open Command Prompt in the extracted folder and run:

```bat
Install.cmd -GameDir "D:\SteamLibrary\steamapps\common\GrimKeep"
```

To install BepInEx from a zip file that you downloaded yourself, run:

```bat
Install.cmd -BepInExZip "C:\path\to\BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.794+54792c7.zip"
```

### Manual install

1. Install BepInEx 6 IL2CPP into the GrimKeep folder (`Steam → GrimKeep → Manage → Browse local files`):
   - Download `BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.*.zip` from <https://builds.bepinex.dev/projects/bepinex_be>.
   - Extract it into the GrimKeep folder that contains `GrimKeep.exe`.
   - Start GrimKeep once, then close it. BepInEx creates its `BepInEx` folder and interop files.
2. Copy `GrimKeepComboCalculator.dll` into:

   ```text
   <GrimKeep>\BepInEx\plugins\GrimKeepComboCalculator.dll
   ```

3. Start GrimKeep. In a fight, on your turn, the **COMBO CALCULATOR** panel appears in the top-left corner.

### Linux and Steam Deck (Proton)

Steam runs GrimKeep on Linux and Steam Deck with Proton. Install the Windows x64 versions of BepInEx and this mod into the game folder:

1. Close GrimKeep.
2. Find the game folder. In Steam, right-click GrimKeep, choose **Manage**, then **Browse local files**. On Linux it is usually `~/.steam/steam/steamapps/common/GrimKeep`. On a Steam Deck microSD card it is under `/run/media/mmcblk0p1/steamapps/common/GrimKeep` or `/run/media/deck/`. On a Steam Deck, switch to Desktop Mode to use the file manager or Konsole.
3. Install BepInEx 6 IL2CPP for Windows x64. Download `BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.*.zip` from <https://builds.bepinex.dev/projects/bepinex_be> and extract it into the game folder. The folder must then contain `winhttp.dll`, `doorstop_config.ini`, and the `BepInEx` folder next to `GrimKeep.exe`.
4. In a terminal, go to the extracted release zip folder (the folder with `install.sh` and `Update.cmd`) and run:

   ```bash
   bash install.sh
   ```

   The script finds the GrimKeep folder in the usual Steam folders. If it cannot find the game, pass the folder:

   ```bash
   bash install.sh --game-dir "$HOME/.steam/steam/steamapps/common/GrimKeep"
   ```

   The script copies `BepInEx/plugins/GrimKeepComboCalculator.dll` into the game folder and does not change anything else. BepInEx must be installed first (step 3). The scripts work in Steam's Proton (Steam Play) folder layout: `~/.steam/steam`, `~/.local/share/Steam`, Flatpak Steam, and the usual Steam Deck SD card folders.

5. In Steam, open GrimKeep **Properties**, **General**, **Launch options**, and enter:

   ```text
   WINEDLLOVERRIDES="winhttp=n,b" %command%
   ```

   This tells Proton to load the BepInEx `winhttp.dll` from the game folder instead of its own. Keep this launch option.
6. Start GrimKeep. The first start makes the BepInEx interop files and can take a minute. If the panel does not show in the first fight, close GrimKeep, start it again, and check a fight.

If you do not want to use the launch option, you can instead add the DLL override in `winecfg`: run `protontricks 3509380 --gui`, choose **Select default wineprefix**, run `winecfg`, open the **Libraries** tab, add `winhttp`, and click **Apply**. On a Steam Deck, install protontricks from Discover and start it from the application menu.

On Linux, the config file is in `<GrimKeep>/BepInEx/config/grimkeep.combocalculator.cfg`, and the BepInEx log is in `<GrimKeep>/BepInEx/LogOutput.log`. Your saves are inside the Proton prefix in `steamapps/compatdata/3509380/pfx/drive_c/users/steamuser/AppData/LocalLow/Resolution Games/GrimKeep/GrimKeepSaves`.

To uninstall on Linux, delete `<GrimKeep>/BepInEx/plugins/GrimKeepComboCalculator.dll` and, if you want, `<GrimKeep>/BepInEx/config/grimkeep.combocalculator.cfg`. To remove BepInEx too, delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, and the `BepInEx` folder from the game folder, but only if no other mod uses BepInEx. Do not delete any other game files.

Drag the panel by its header to move it. Drag the bottom-right corner (marked `//`) to resize it. The position and size are saved when you release the mouse and are restored the next time the panel appears. Long lines wrap to the panel width, and the panel height grows to fit the wrapped text. You can also edit `PanelX` and `PanelY` in `BepInEx\config\grimkeep.combocalculator.cfg` (screen pixels; `-1` uses the default position), and `PanelWidth` and `PanelHeight` (size before screen scaling; `-1` uses the default width and an automatic height). To turn the overlay off, set `Enabled = false` in the same file, or remove the plugin DLL.

## Update

Existing installs can update from GitHub. The updater downloads the latest release from <https://github.com/johnschutte/GrimKeep-Combo-Calculator/releases/latest>, checks its SHA-256 checksum, and replaces only `GrimKeepComboCalculator.dll`. It does not change BepInEx, your config, or your saves. It needs an internet connection.

When a newer GitHub release exists, the overlay panel also shows `Update available: v<version>` with a link to the releases page. The mod checks GitHub once at start and then every 6 hours. The notice needs an internet connection and goes away when you install the new version.

### Update from the main menu (in the game)

When a newer GitHub release exists, the mod shows a small `Update to v<version>` button in the top-right corner of the game's main menu (and other screens outside your combat turn). To update:

1. Start GrimKeep. Wait for the main menu. The button shows when the update check has found a newer release.
2. Click the button. The button shows `Downloading update...` while the mod downloads the release zip and its `.sha256` file from GitHub and checks the SHA-256 checksum.
3. When the check passes, the mod writes the new `GrimKeepComboCalculator.dll`, renames the old DLL to `GrimKeepComboCalculator.dll.old`, and puts the new DLL in its place. The button then shows `Restart GrimKeep to finish`.
4. Close GrimKeep and start it again. The new version loads, and the mod deletes the `.old` file.

Notes:
- A running game cannot unload a DLL, so the update always needs a game restart.
- It replaces only the mod DLL. BepInEx, your config, and your saves are not changed.
- If the game folder cannot be written to, or the download or checksum check fails, the button shows `Update failed. Click to retry` and the reason below it. Nothing is changed. The BepInEx log also has the reason. In that case, use `Update.cmd` (Windows) or `update.sh` (Linux) from the release zip with GrimKeep closed.
- The button needs an internet connection. The update check runs once at start and again every 6 hours.

### Use the updater (recommended)

1. Close GrimKeep.
2. In the `GrimKeepComboCalculator` folder from the release zip, double-click `Update.cmd`.
3. The updater finds your GrimKeep folder the same way as the installer and reads the installed mod version.
4. It checks the latest release on GitHub.
   - If the mod is already up to date, it says so and changes nothing.
   - If a newer version exists, it downloads the release zip, checks the checksum, and copies the new `GrimKeepComboCalculator.dll` into `<GrimKeep>\BepInEx\plugins\`.
5. Start GrimKeep.

To point the updater at a specific game folder, open Command Prompt in the extracted folder and run:

```bat
Update.cmd -GameDir "D:\SteamLibrary\steamapps\common\GrimKeep"
```

Other options:

- `Update.cmd -Check` shows whether a newer version exists and changes nothing.
- `Update.cmd -Force` installs the latest version again, even if it is already installed.

If your existing install came from a v1.7.0 or older zip, that folder has no `Update.cmd`, and its DLL has no in-game update notice or update button. Download the latest release zip once, then run its `Update.cmd`. You can also run `Install.cmd` from the new zip: it replaces the DLL and keeps your config and saves. The new zip includes `Update.cmd` for later updates, and the new DLL shows the in-game notice and the main-menu update button.

### Update on Linux and Steam Deck

On Linux and Steam Deck, use `update.sh` in the extracted release zip folder. It needs `curl`, `unzip`, `sha256sum`, and `cmp` (they are installed by default on SteamOS).

1. Close GrimKeep.
2. In a terminal, go to the extracted release zip folder and run:

   ```bash
   bash update.sh
   ```

3. The script finds the GrimKeep folder the same way as `install.sh`. It downloads the latest release zip and its checksum from GitHub, checks the SHA-256 checksum, and compares the new `GrimKeepComboCalculator.dll` with the installed one. It replaces the DLL only when the files differ, and it does not change BepInEx, your config, or your saves. It needs an internet connection.

Options:

- `bash update.sh --check` shows whether a newer version exists and changes nothing.
- `bash update.sh --force` installs the latest DLL again, even if it is already installed.
- `bash update.sh --game-dir "<path>"` uses a specific GrimKeep folder.

The script does not show the installed version number. It compares the installed DLL with the latest release file instead.

To update without the updater, download the latest `GrimKeepComboCalculator-v*.zip` from <https://github.com/johnschutte/GrimKeep-Combo-Calculator/releases> and run `Install.cmd`, or replace `BepInEx\plugins\GrimKeepComboCalculator.dll` with the DLL from the zip.

## Uninstall

### Use the uninstaller (recommended)

1. Close GrimKeep.
2. Open the `GrimKeepComboCalculator` folder and double-click `Uninstall.cmd`.
3. The uninstaller removes these files from the game folder:
   - `BepInEx\plugins\GrimKeepComboCalculator.dll`
   - `BepInEx\config\grimkeep.combocalculator.cfg` (saved panel position and the `Enabled` setting)
4. Start GrimKeep. The overlay is gone.

The uninstaller does not remove BepInEx and does not change your saves. If you have other mods that use BepInEx, it leaves them alone.

To point the uninstaller at a specific game folder, open Command Prompt in the extracted folder and run:

```bat
Uninstall.cmd -GameDir "D:\SteamLibrary\steamapps\common\GrimKeep"
```

### Manual uninstall

1. Close GrimKeep.
2. Delete `<GrimKeep>\BepInEx\plugins\GrimKeepComboCalculator.dll`.
3. Optional: delete `<GrimKeep>\BepInEx\config\grimkeep.combocalculator.cfg` to remove the saved panel position and `Enabled` setting.
4. Optional: if no other mod uses BepInEx, delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, the `dotnet` folder, and the `BepInEx` folder from the GrimKeep folder. Do not delete any other game files.

Your saves are not touched. They are in `%USERPROFILE%\AppData\LocalLow\Resolution Games\GrimKeep\GrimKeepSaves`.

## Read the panel

Example with Wolf Tooth Necklace, Burning Torch, a Gold die, and four selected dice (3, 6, 1, 2):

```text
ATTACK
224
Dice 12  +  Combo 20   ×   Mult 7
Three in a Row + High Value
Gold +10 · Gold Dice
Mult +2 · Wolf Tooth Necklace (+1 × 2 unused rerolls)
Mult +4 · Burning Torch (+1 × 4 dice in combos)
Health -8 · Burning Torch (-2 × 4 dice in combos)
Health 200 → 192 · Gold 200 → 210

DEFENSE
3
Unselected dice + combo points, with all bonuses
Defense combos: High Value
Defense -2 · Wolf Tooth Necklace (-1 × 2 unused rerolls)

STATUS EFFECTS
Deadly: +1 Mult (1 stack)
Strong: +10% damage (1 stack)
Armored: +9 Defense (+10%, 1 stack)
Armored (Enemy): -600 Attack (+10%, 1 stack)
Poison on Enemy: 240 damage (2% × 1 stack of 12000 max Health)
Poison on Player: 4 damage (2% × 1 stack of 220 max Health)
```

- **Attack** uses the game's live Combo Points and Base Multiplier. The game adds the pips of the dice used by the active attack combos only during the attack (PipCount), so the overlay adds them from the game's selected-dice data. It then applies the dice and item effects that pass the game's own conditions for the current selection. In the example, the dice used by `High Value` and `Three in a Row` add 3 + 6 + 1 + 2 = 12 Dice Points. The formula line shows the projected values, so `(Dice Points + Combo Points) × Mult` matches the large Attack number.
- **Defense** starts from the game's live `PlayerHandler.CurrentDefenseValue` and applies the Defense effects that will trigger in item slot order. Defense, Health, and Gold stop at 0 after each item step, as in the game. For example, if Wolf Tooth Necklace is in the first slot and the base Defense is 0, its `Defense -3` does nothing; later items then add Defense (`Spiked Shield +60`, `Rose Pendant +30` gives 90, not 87). On a Defend turn (no dice selected), Burning Torch does not trigger and no Health is lost.
- **Item order** is the game slot order: slot 1 first, then slot 2, and so on. Each item change is applied before the next item.
- **Dice effects** such as a Gold die's `Gold +10` when activated are evaluated with the same ability conditions and effects as items.
- **Bonus lines** use the item, consumable, or dice name as the source. Per-value effects also show the amount per unit and the counted stat, for example `(+1 × 4 dice in combos)` or `(-2 × 4 dice in combos)`.
- **Health and Gold** changes are shown both as source lines and as a before → after summary. Health and Gold totals are clamped at 0 for the summary.
- **Status effects** are applied to the Attack and Defense totals before the final numbers are shown. Deadly adds `addedMultPerInstance` Mult per stack to Attack. Strong adds `addedPercentage` percent damage per stack after the Mult multiplication. Armored adds `addedPercentage` percent of the final Defense per stack. Enemy Armored is subtracted from Attack as enemy Defense. A Deadly, Strong, Armored, or Poison status that a die or item grants during the turn also triggers on that turn, so its stacks are included in the totals and listed as a bonus line, for example `Strong +1 stack · Bag of Strength` or `Poison on Enemy +1 stack · Bag of Poison`. Special dice abilities (for Deadly Dice, Poison Dice, Strong Dice, Gold Dice, Healing Dice, and Armored Dice) are applied once per special-die activation, using the game's `diceSpecialAbilityActivationCount` (for example, `Gambler's Grogg` raises it from 1 to 2). Status counts used by conditions and per-status effects (`PlayerActiveStatusEffects`, `EnemyActiveStatusEffects`, `PlayerStatusEffectInstances`, `EnemyStatusEffectInstances`) include the statuses projected earlier in the turn, in dice-then-item slot order. `StatusMultiplyerEffect` (Brass Knuckles) raises the effect multiplier of a matching status that is already active. Dice effects that change Combo Points (`ModifyCurrentCombosEffect`) are added for each selected die, for example `Combo Points +10 · Strong Dice`. Status lines share the effective stacks and show the actual amounts used. Poison damage is shown separately from Attack and Defense because it triggers on its own: it uses the live stacks plus the stacks applied this turn, and shows the before → after stacks and damage; if there is no Poison, its lines show `none`. Manually used consumables at PlayerTurn are marked `Not in total:` until you use them, because the game applies them only when consumed.
- **Not in total** lines are orange and always come last in the ATTACK list and in the DEFENSE list. They list a triggered effect that cannot be added to the Attack or Defense total: chance-based effects, unmodeled effect types, stats that are not part of the totals, non-Defense effects during the enemy turn, or effects in an unmodeled phase. The totals do not include them.
- **No item bonuses** shows a muted italic line under the section when nothing triggers for the current selection.
- The game's built-in preview shows values before passive item activation and does not show the combo dice Dice Points. This overlay projects the values that the game applies when you press Attack or Defend, using the game's own ability conditions, effect data, and modification values.
- The panel only shows during your normal player turn. It hides during menus, enemy turns, and combat animations.
- If the game window is resized, the panel stays inside the visible screen area. The panel width and height can be changed by dragging its bottom-right corner. Text wraps to the panel width, and the panel height grows to fit all lines. The panel cannot be narrower than 260 (before screen scaling).

## Build from source

The project builds against the BepInEx-generated interop files in the installed game folder.

```powershell
# Build with any .NET SDK (6 or newer):
dotnet build .\GrimKeepComboCalculator.csproj -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\GrimKeep"

# Build, copy the result to dist\, and deploy it to the game's plugins folder:
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Deploy
```

If `dotnet` is not on your PATH, pass its full path with `-Dotnet "<path>\dotnet.exe"` to `build.ps1`.

The built plugin is in `bin\Release\net6.0\GrimKeepComboCalculator.dll` and is copied to `dist\GrimKeepComboCalculator\BepInEx\plugins\`. The same build also makes the release package `dist\GrimKeepComboCalculator-v<version>.zip` and its checksum file `dist\GrimKeepComboCalculator-v<version>.zip.sha256`. The package includes the Windows and Linux install, update, and uninstall files (`Install.cmd`, `Update.cmd`, `Uninstall.cmd`, `install.sh`, `update.sh`, `installer\*`). Zip entry names use `/` so that `unzip` on Linux extracts the same folders as Windows. The version comes from `<Version>` in `GrimKeepComboCalculator.csproj`; keep it the same as `PluginVersion` in `src\ComboCalculatorPlugin.cs`.

If GrimKeep installs somewhere else, pass `-GameDir "<path>"` (PowerShell script) or `-p:GameDir="<path>"` (`dotnet build`).

## Notes and limits

- Single-player, offline use only. The mod does not edit saves and does not change combat results; it only reads values and draws the overlay.
- The preview supports the common effect types that change Mult, Dice Points, Combo Points, Defense, Health, Gold, Max Health, direct player health, and direct enemy damage. Other triggered effects, chance-based effects, and effects outside the modeled phases are shown with the `Not in total:` warning and are not added to the numeric totals. Enemy Health percentage effects are shown as text and are not part of your Attack total.
- Verified against live Attack and Defend turns: Attack damage (including combo dice Dice Points, Mult bonuses, and Burning Torch Health cost), Defense (including slot order and the Wolf Tooth Necklace penalty), Gold from a Gold die, Poison damage on the enemy and on the player, the Deadly, Strong, and Armored status effects (1 and 2 stacks; Armored on the player and on the enemy), an item that grants Strong during the turn (Bag of Strength), and Strong Dice's Combo Points +10 all matched the game's results. Also verified in a live turn: Poison Dice with Gambler's Grogg applied 2 stacks (1 activation becomes 2), Bag of Poison applied 1 stack with 4 or more dice in combos, Gemstudded Gorget counted the projected status (Mult 1 → 2), and the projected poison stacks matched the enemy's Poison stacks in the game.
- The GitHub updater (`Update.cmd`) was tested with a test game folder that had the v1.7.0 DLL: the version check, the download with checksum check, the DLL replacement from v1.7.0 to v1.9.0, `-Check`, `-Force`, and the up-to-date case all worked. An update run with the real game folder was not tested.
- The in-game update check was checked inside the game: the log shows `Update check OK. Installed v<version>; latest GitHub release is v<latest>.` or `Update v<latest> is available: <link>`. If GitHub does not answer, the log shows `Update check failed (<reason>).` and the mod tries again later.
- The in-game update button was tested in the real game on Windows. With v1.10.0 installed and v1.10.1 on GitHub, the log showed `In-game update: update button shown for v1.10.1.` and the button showed in the top-right of the main menu. The button was clicked, the game downloaded and swapped in the v1.10.1 DLL, and the main menu then showed `Restart GrimKeep to finish`. After a game restart, the log showed `Loading [GrimKeep Combo Calculator 1.10.1]` and `Update check OK. Installed v1.10.1; latest GitHub release is v1.10.1.`, the game folder had the same v1.10.1 DLL as the release zip, and the `.old` file was gone. The download, checksum check, version check, file swap with the old DLL loaded, and failure cases were also tested in a .NET test program on Windows. Linux and Steam Deck were not tested.
- The Linux scripts (`install.sh`, `update.sh`) were tested in Git Bash on Windows with a test game folder: `--game-dir`, install, `--check`, update, `--force`, and the up-to-date case. They were not tested on Linux, Steam Deck, or Proton.
- It is built for the current Steam PC build (game version 1.5.5295, Unity 6000.3.18f1). A game update can rename a game class. If that happens, rebuild so BepInEx regenerates interop files, then update the member names in `src/` if needed.
- BepInEx shows its own console window by default. Set `[Logging.Console] Enabled = false` in `BepInEx\config\BepInEx.cfg` to hide it.
- The panel labels are English. Combo names come from the game and may follow the game's language setting.
