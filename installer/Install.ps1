param(
    [string]$GameDir = "",
    [switch]$Yes,
    [string]$BepInExZip = ""
)

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
. (Join-Path $scriptDir "InstallerCommon.ps1")

$packageDir = Split-Path -Parent $scriptDir
$pluginSource = Join-Path $packageDir "BepInEx\plugins\GrimKeepComboCalculator.dll"
if (-not (Test-Path -LiteralPath $pluginSource -PathType Leaf)) {
    $pluginSource = Join-Path $packageDir "dist\GrimKeepComboCalculator\BepInEx\plugins\GrimKeepComboCalculator.dll"
}

if (-not (Test-Path -LiteralPath $pluginSource -PathType Leaf)) {
    Stop-WithError "The mod file was not found next to this installer. Extract the full release zip, then run Install.cmd again."
}

function Install-BepInExFromZip {
    param(
        [string]$ZipPath,
        [string]$TargetDir
    )

    if (-not (Test-Path -LiteralPath $ZipPath -PathType Leaf)) {
        Stop-WithError "The BepInEx zip file was not found: $ZipPath"
    }

    $tempFolder = Join-Path $env:TEMP ("GrimKeepComboCalculator-BepInEx-" + [guid]::NewGuid().ToString("N"))
    try {
        Write-Host "    Extracting BepInEx..."
        Expand-Archive -LiteralPath $ZipPath -DestinationPath $tempFolder -Force
        if (-not (Test-Path -LiteralPath (Join-Path $tempFolder "winhttp.dll") -PathType Leaf)) {
            Stop-WithError "The BepInEx zip does not contain winhttp.dll. Download BepInEx 6 IL2CPP for Windows x64 from https://builds.bepinex.dev/projects/bepinex_be."
        }

        Write-Host "    Copying BepInEx files into the game folder..."
        Get-ChildItem -LiteralPath $tempFolder -Force | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination $TargetDir -Recurse -Force
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempFolder) {
            Remove-Item -LiteralPath $tempFolder -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

Write-Step "Checking GrimKeep"
$gameDir = Resolve-GrimKeepDir $GameDir
Write-Host "    Game folder: $gameDir"
Test-GrimKeepRunning $gameDir

$bepInExReady = (Test-Path -LiteralPath (Join-Path $gameDir "winhttp.dll") -PathType Leaf) -and
    (Test-Path -LiteralPath (Join-Path $gameDir "BepInEx\core\BepInEx.Unity.IL2CPP.dll") -PathType Leaf)
$newBepInEx = $false

if (-not $bepInExReady) {
    Write-Step "Checking BepInEx 6 IL2CPP"
    Write-Host "    BepInEx 6 IL2CPP was not found in the game folder."

    if (-not [string]::IsNullOrWhiteSpace($BepInExZip)) {
        Install-BepInExFromZip $BepInExZip $gameDir
        $newBepInEx = $true
    }
    else {
        $answer = "Y"
        if (-not $Yes) {
            $answer = Read-Host "Download and install the latest BepInEx 6 IL2CPP for Windows x64 now? [Y/n]"
        }

        if ($answer -match '^(n|no)$') {
            Write-Host ""
            Write-Host "BepInEx 6 IL2CPP is required."
            Write-Host "Download BepInEx-Unity.IL2CPP-win-x64 from https://builds.bepinex.dev/projects/bepinex_be"
            Write-Host "Extract it into: $gameDir"
            Write-Host "Then run Install.cmd again."
            exit 1
        }

        $zipPath = Join-Path $env:TEMP ("GrimKeepComboCalculator-BepInEx-" + [guid]::NewGuid().ToString("N") + ".zip")
        try {
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            Write-Host "    Finding the latest BepInEx 6 IL2CPP build..."
            $page = Invoke-WebRequest -UseBasicParsing -Uri "https://builds.bepinex.dev/projects/bepinex_be" -ErrorAction Stop
            $match = [regex]::Match([string]$page.Content, 'href="(/projects/bepinex_be/\d+/BepInEx-Unity\.IL2CPP-win-x64-[^"]+\.zip)"')
            if (-not $match.Success) {
                throw "No BepInEx 6 IL2CPP Windows x64 download was found on the BepInEx build page."
            }

            $url = "https://builds.bepinex.dev" + $match.Groups[1].Value
            Write-Host "    Downloading $url"
            Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $zipPath -ErrorAction Stop
            Install-BepInExFromZip $zipPath $gameDir
        }
        catch {
            Stop-WithError "Could not download or install BepInEx automatically. Download BepInEx 6 IL2CPP for Windows x64 from https://builds.bepinex.dev/projects/bepinex_be, extract it into '$gameDir', then run Install.cmd again. Details: $($_.Exception.Message)"
        }
        finally {
            if (Test-Path -LiteralPath $zipPath) {
                Remove-Item -LiteralPath $zipPath -Force -ErrorAction SilentlyContinue
            }
        }

        $newBepInEx = $true
    }

    $bepInExReady = (Test-Path -LiteralPath (Join-Path $gameDir "winhttp.dll") -PathType Leaf) -and
        (Test-Path -LiteralPath (Join-Path $gameDir "BepInEx\core\BepInEx.Unity.IL2CPP.dll") -PathType Leaf)
    if (-not $bepInExReady) {
        Stop-WithError "BepInEx files were copied, but the check did not find them. Check the game folder and try again."
    }
}

Write-Step "Installing GrimKeep Combo Calculator"
$pluginsDir = Join-Path $gameDir "BepInEx\plugins"
$target = Join-Path $pluginsDir "GrimKeepComboCalculator.dll"

try {
    New-Item -ItemType Directory -Force -Path $pluginsDir | Out-Null
    Copy-Item -LiteralPath $pluginSource -Destination $target -Force
}
catch {
    Stop-WithError "Could not copy the mod file to '$target'. Close GrimKeep, or run Install.cmd as Administrator if the game folder needs it. Details: $($_.Exception.Message)"
}

if (-not (Test-Path -LiteralPath $target -PathType Leaf)) {
    Stop-WithError "The mod file was not found at '$target' after the copy."
}

Write-Host "    Installed: $target"
Write-Host ""
Write-Host "Done. GrimKeep Combo Calculator is installed."
Write-Host "Start GrimKeep. In a fight, on your turn, the COMBO CALCULATOR panel shows."
if ($newBepInEx) {
    Write-Host "BepInEx was installed for the first time. If the panel does not show in the first fight, close GrimKeep, start it again, and check a fight."
}
exit 0
