param(
    [string]$GameDir = ""
)

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
. (Join-Path $scriptDir "InstallerCommon.ps1")

Write-Step "Checking GrimKeep"
$gameDir = Resolve-GrimKeepDir $GameDir
Write-Host "    Game folder: $gameDir"
Test-GrimKeepRunning $gameDir

$pluginPath = Join-Path $gameDir "BepInEx\plugins\GrimKeepComboCalculator.dll"
$configPath = Join-Path $gameDir "BepInEx\config\grimkeep.combocalculator.cfg"
$removed = $false

foreach ($target in @($pluginPath, $configPath)) {
    if (Test-Path -LiteralPath $target -PathType Leaf) {
        try {
            Remove-Item -LiteralPath $target -Force
            Write-Host "    Removed: $target"
            $removed = $true
        }
        catch {
            Stop-WithError "Could not remove '$target'. Close GrimKeep, or run Uninstall.cmd as Administrator if the game folder needs it. Details: $($_.Exception.Message)"
        }
    }
}

Write-Host ""
if ($removed) {
    Write-Host "Done. GrimKeep Combo Calculator is uninstalled."
    Write-Host "BepInEx and your saves were not changed."
}
else {
    Write-Host "GrimKeep Combo Calculator was not found in this game folder. Nothing was changed."
}
exit 0
