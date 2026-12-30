# GrimKeep Combo Calculator

An in-game overlay for **GrimKeep** on Steam/PC. It shows the Attack and Defense you will get for your current dice selection before you commit the turn, including item, consumable, dice, and status effect bonuses.

Project home and releases: <https://github.com/johnschutte/GrimKeep-Combo-Calculator>

| With status effects | Without status effects | Different character |
| --- | --- | --- |
| ![With status effects](docs/screenshots/with-status-effects.png) | ![Without status effects](docs/screenshots/without-status-effects.png) | ![Different character](docs/screenshots/other-character.png) |

*Example panels from simulated runs. The text and layout match the in-game overlay; the dark backdrop is a placeholder.*

## What it does

- **Attack:** the projected damage, with Dice Points, Combo Points, Mult, the active attack combos, and each bonus that changes the result. The Poison on Enemy damage shows in green in parentheses next to the Attack total. Character powers that activate during your turn are included like item bonuses, for example The Feral's `Mult +1` for each 6 in attacks. Powers that apply at the start of your turn, such as The Tailor's Giant's Bane, are already in the live Defense and status values.
- **Defense:** the projected Defense, with its combos and bonuses.
- **Healing:** the total Health returned this turn, with each healing bonus from items, dice, and effects such as Overheal. It is listed below Defense. Regeneration and Recovery only heal after a fight, so they are not part of the turn total.
- **Costs and other effects:** Health costs and Gold changes, with their source and a before → after summary, for example `Health 200 → 192` or `Gold 50 → 60`.
- **Status effects:** Deadly (red), Strong (white), Armored (grey), and Poison (green) show on their own lines and are already applied to the Attack and Defense totals. Poison is shown separately because it triggers on its own. Statuses that an item or die grants during your turn are included.
- **Not in total:** effects that cannot be added to the totals are shown in orange. They are for information only.
- The panel updates as you pick or unselect dice. Drag the header to move it and the `//` corner to resize it. The position and size are saved.

## Install

GrimKeep uses Unity IL2CPP, so this mod needs **BepInEx 6 (IL2CPP, Windows x64, bleeding-edge build)**. The Windows installer can install BepInEx for you if it is missing.

### Windows

1. Close GrimKeep.
2. Extract `GrimKeepComboCalculator-v1.10.4.zip` to any folder.
3. Open the `GrimKeepComboCalculator` folder and double-click `Install.cmd`.
4. The installer finds your GrimKeep folder from Steam. If it cannot, it asks for the folder that contains `GrimKeep.exe`.
5. If BepInEx is missing, the installer asks to download and install the latest build from <https://builds.bepinex.dev/projects/bepinex_be>. Press Enter or type `Y`. This needs an internet connection.
6. Start GrimKeep. In a fight, on your turn, the **COMBO CALCULATOR** panel appears in the top-left corner.

If the game folder needs administrator rights, right-click `Install.cmd` and choose **Run as administrator**. The installer does not change your saves.

Options (Command Prompt in the extracted folder):

```bat
Install.cmd -GameDir "D:\SteamLibrary\steamapps\common\GrimKeep"
Install.cmd -BepInExZip "C:\path\to\BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.794+54792c7.zip"
```

### Linux and Steam Deck (Proton)

GrimKeep runs on Linux and Steam Deck with Proton. Install the Windows x64 versions of BepInEx and this mod into the game folder.

1. Close GrimKeep.
2. Find the game folder. In Steam, right-click GrimKeep, choose **Manage**, then **Browse local files**. On Linux it is usually `~/.steam/steam/steamapps/common/GrimKeep`. On a Steam Deck microSD card, look under `/run/media/mmcblk0p1/steamapps/common/GrimKeep` or `/run/media/deck/`. On a Steam Deck, switch to Desktop Mode.
3. Install BepInEx 6 IL2CPP for Windows x64. Download `BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.*.zip` from <https://builds.bepinex.dev/projects/bepinex_be> and extract it into the game folder. The folder must then contain `winhttp.dll`, `doorstop_config.ini`, and the `BepInEx` folder next to `GrimKeep.exe`.
4. In a terminal, go to the extracted release zip folder (the folder with `install.sh`) and run:

   ```bash
   bash install.sh
   ```

   The script finds the GrimKeep folder in the usual Steam and Proton folders. If it cannot find the game, pass the folder:

   ```bash
   bash install.sh --game-dir "$HOME/.steam/steam/steamapps/common/GrimKeep"
   ```

   It copies `BepInEx/plugins/GrimKeepComboCalculator.dll` into the game folder and changes nothing else.
5. In Steam, open GrimKeep **Properties**, **General**, **Launch options**, and enter:

   ```text
   WINEDLLOVERRIDES="winhttp=n,b" %command%
   ```

   Keep this launch option. It tells Proton to load the BepInEx `winhttp.dll` from the game folder.
6. Start GrimKeep. The first start makes the BepInEx interop files and can take a minute. If the panel does not show in the first fight, close GrimKeep, start it again, and check a fight.

On Linux, the config file is in `<GrimKeep>/BepInEx/config/grimkeep.combocalculator.cfg` and the BepInEx log is in `<GrimKeep>/BepInEx/LogOutput.log`. Your saves are in the Proton prefix: `steamapps/compatdata/3509380/pfx/drive_c/users/steamuser/AppData/LocalLow/Resolution Games/GrimKeep/GrimKeepSaves`.

### Manual install

Copy `BepInEx/plugins/GrimKeepComboCalculator.dll` from the zip into `<GrimKeep>/BepInEx/plugins/` (create the folder if needed), then start GrimKeep.

## Update

The mod checks GitHub for a newer release when it starts, and again every 6 hours. When a newer release exists, the bottom of the panel shows `Update available: v<version>` with a link to the releases page.

### From the main menu (in the game)

1. Start GrimKeep and wait for the main menu. A small `Update to v<version>` button shows in the top-right corner.
2. Click the button. The mod downloads the release zip and its checksum from GitHub, checks the SHA-256 checksum, and checks the DLL version inside the zip.
3. It renames the old DLL to `GrimKeepComboCalculator.dll.old` and puts the new DLL in its place. The button then shows `Restart GrimKeep to finish`.
4. Close and start GrimKeep again. The new version loads, and the mod deletes the `.old` file.

A running game cannot unload a DLL, so the update always needs a game restart. It replaces only the DLL and does not change BepInEx, your config, or your saves. If the download, checksum check, or file swap fails, the button shows `Update failed. Click to retry` with the reason, and nothing is changed. The BepInEx log also has the reason.

### With the updater (Windows)

1. Close GrimKeep.
2. In the `GrimKeepComboCalculator` folder from the release zip, double-click `Update.cmd`.
3. It reads the installed version, checks the latest GitHub release, downloads the zip, checks the checksum, and replaces only `GrimKeepComboCalculator.dll`.

Options:

- `Update.cmd -Check` shows whether a newer version exists and changes nothing.
- `Update.cmd -Force` installs the latest version again.
- `Update.cmd -GameDir "<path>"` uses a specific game folder.

### With the updater (Linux and Steam Deck)

In the extracted release zip folder, run `bash update.sh`. It needs `curl`, `unzip`, `sha256sum`, and `cmp`. Options: `--check`, `--force`, and `--game-dir "<path>"`. It compares the installed DLL with the latest release DLL and replaces it only when they differ.

### Older installs and manual updates

If your install came from a v1.7.0 or older zip, it has no `Update.cmd` and no in-game update button. Download the latest release zip once, then run its `Update.cmd`, `install.sh`, or `Install.cmd`. You can also download `GrimKeepComboCalculator-v*.zip` from <https://github.com/johnschutte/GrimKeep-Combo-Calculator/releases> and copy the DLL by hand.

## Uninstall

- **Windows:** close GrimKeep and double-click `Uninstall.cmd`. It removes `GrimKeepComboCalculator.dll` and the config file. It does not remove BepInEx or your saves.
- **Linux:** delete `<GrimKeep>/BepInEx/plugins/GrimKeepComboCalculator.dll` and, if you want, `<GrimKeep>/BepInEx/config/grimkeep.combocalculator.cfg`. To remove BepInEx too, delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, the `dotnet` folder, and the `BepInEx` folder, but only if no other mod uses BepInEx.
- **Manual:** delete the DLL and config file. Delete other BepInEx files only if no other mod uses BepInEx. Do not delete any other game files.

Your saves are not touched. On Windows they are in `%USERPROFILE%\AppData\LocalLow\Resolution Games\GrimKeep\GrimKeepSaves`.

## Config and limits

- To turn the overlay off, set `Enabled = false` in `BepInEx/config/grimkeep.combocalculator.cfg`, or remove the DLL. The same file holds `PanelX`, `PanelY`, `PanelWidth`, and `PanelHeight`; `-1` uses the defaults.
- The panel only shows during your normal player turn. It hides in menus, on enemy turns, and during combat animations.
- The mod only reads values and draws the overlay. It does not change combat results, your saves, or the game files (except its own DLL, its config, and an in-game update).
- It models common effects that change Mult, Dice Points, Combo Points, Defense, Health, Gold, Max Health, direct player health, direct enemy damage, and the four status effects. Chance-based effects, other triggered effects, and enemy Health percentage effects are shown as `Not in total:` or as text.
- Labels are in English. Combo names come from the game and may follow the game's language setting.
- BepInEx shows its own console window by default. Set `[Logging.Console] Enabled = false` in `BepInEx/config/BepInEx.cfg` to hide it.

## Verified and not verified

- **Verified in live fights:** Attack damage (combo dice Dice Points, Mult bonuses, Burning Torch Health cost), Defense (slot order, Wolf Tooth Necklace penalty), Gold from a Gold die, Poison on the enemy and the player, the Deadly, Strong, and Armored statuses, status-granting items and dice (Bag of Strength, Bag of Poison, Poison Dice, Deadly Dice, Gambler's Grogg, Gemstudded Gorget), Strong Dice's Combo Points, the Cutlass and Whetstone Dice Points bonuses, the healing total (Healing Dice +3% of max Health, Shackles +5 per die in combos, and the stop at max Health), the Poison on Enemy total next to Attack, Regeneration's after-fight heal (9% of max Health), and The Feral's power (`Mult +1` for each 6 in attacks, for example 3 sixes and Golden Ring gave Mult 6 and 99 × 6 = 594 damage).
- **Verified for the updater:** the GitHub check, the SHA-256 checksum, the release version check, the DLL swap with the old DLL loaded, and the failure cases, all on Windows. The in-game update button was tested in the real game menu: v1.10.0 installed, v1.10.1 on GitHub, the button swapped the DLL, and the next game start loaded v1.10.1 and removed the `.old` file. The Linux scripts were tested in Git Bash on Windows, not on Linux, Steam Deck, or Proton.
- **Built for:** the current Steam PC build (game version 1.5.5295, Unity 6000.3.18f1). A game update can rename a game class. If that happens, rebuild so BepInEx regenerates the interop files, then fix the names in `src/`.

## Build from source

The project builds against the BepInEx-generated interop files in the installed game folder.

```powershell
# Build with any .NET SDK (6 or newer):
dotnet build .\GrimKeepComboCalculator.csproj -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\GrimKeep"

# Build, copy the result to dist\, and deploy it to the game's plugins folder:
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Deploy
```

If `dotnet` is not on your PATH, pass its full path with `-Dotnet "<path>\dotnet.exe"` to `build.ps1`. Pass `-GameDir "<path>"` if GrimKeep is installed somewhere else.

`build.ps1` copies the plugin to `dist\GrimKeepComboCalculator\BepInEx\plugins\`, adds the installer files (Windows and Linux) and the README screenshots (`docs/screenshots`), and writes `dist\GrimKeepComboCalculator-v<version>.zip` plus its `.sha256` checksum file. Zip entries use `/` so `unzip` on Linux extracts the same folders as Windows. Keep `<Version>` in `GrimKeepComboCalculator.csproj` the same as `PluginVersion` in `src\ComboCalculatorPlugin.cs`.
