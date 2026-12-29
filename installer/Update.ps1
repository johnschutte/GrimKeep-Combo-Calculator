param(
    [string]$GameDir = "",
    [switch]$Check,
    [switch]$Force
)

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
. (Join-Path $scriptDir "InstallerCommon.ps1")

$repo = "johnschutte/GrimKeep-Combo-Calculator"
$releaseApi = "https://api.github.com/repos/$repo/releases/latest"
$releasesPage = "https://github.com/$repo/releases/latest"

function ConvertTo-ModVersion {
    param([string]$Text)

    if ([string]::IsNullOrWhiteSpace($Text)) {
        return $null
    }

    $clean = $Text.Trim()
    if ($clean.StartsWith("v") -or $clean.StartsWith("V")) {
        $clean = $clean.Substring(1)
    }

    $numbers = New-Object System.Collections.Generic.List[int]
    foreach ($part in ($clean -split '[.\-+]')) {
        if ($part -notmatch '^\d+$') {
            break
        }

        $value = 0
        if ([int]::TryParse($part, [ref]$value)) {
            [void]$numbers.Add($value)
        }
        else {
            break
        }

        if ($numbers.Count -eq 3) {
            break
        }
    }

    if ($numbers.Count -eq 0) {
        return $null
    }

    while ($numbers.Count -lt 3) {
        [void]$numbers.Add(0)
    }

    return (New-Object -TypeName System.Version -ArgumentList $numbers[0], $numbers[1], $numbers[2])
}

function Get-ModVersion {
    param([string]$PluginPath)

    try {
        $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($PluginPath)
        return (ConvertTo-ModVersion ([string]$info.FileVersion))
    }
    catch {
        return $null
    }
}

function Get-LatestRelease {
    $headers = @{
        "User-Agent" = "GrimKeepComboCalculator-Update"
        "Accept" = "application/vnd.github+json"
    }
    return (Invoke-RestMethod -Uri $releaseApi -Headers $headers -ErrorAction Stop)
}

Write-Step "Checking GrimKeep"
$gameDir = Resolve-GrimKeepDir $GameDir
Write-Host "    Game folder: $gameDir"
Test-GrimKeepRunning $gameDir

$pluginsDir = Join-Path $gameDir "BepInEx\plugins"
$target = Join-Path $pluginsDir "GrimKeepComboCalculator.dll"

$bepInExReady = (Test-Path -LiteralPath (Join-Path $gameDir "winhttp.dll") -PathType Leaf) -and
    (Test-Path -LiteralPath (Join-Path $gameDir "BepInEx\core\BepInEx.Unity.IL2CPP.dll") -PathType Leaf)
if (-not $bepInExReady) {
    Stop-WithError "BepInEx 6 IL2CPP was not found in the game folder. Run Install.cmd once, then use Update.cmd after that."
}

if (-not (Test-Path -LiteralPath $target -PathType Leaf)) {
    Stop-WithError "GrimKeep Combo Calculator is not installed in this game folder. Run Install.cmd first."
}

$installed = Get-ModVersion $target
$installedText = "unknown"
if ($null -ne $installed) {
    $installedText = "v$installed"
}
Write-Host "    Installed version: $installedText"

Write-Step "Checking GitHub for the latest release"
$release = $null
try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $release = Get-LatestRelease
}
catch {
    Stop-WithError "Could not check GitHub for updates. Check your internet connection and try again, or download the latest release from $releasesPage. Details: $($_.Exception.Message)"
}

$latest = ConvertTo-ModVersion ([string]$release.tag_name)
if ($null -eq $latest) {
    Stop-WithError "The latest GitHub release has an unexpected version tag ('$($release.tag_name)'). Download the latest release from $releasesPage."
}
Write-Host "    Latest version: v$latest"

if ($null -ne $installed -and $installed -ge $latest -and -not $Force) {
    Write-Host ""
    Write-Host "Done. GrimKeep Combo Calculator is up to date (v$installed)."
    Write-Host "Nothing was changed."
    exit 0
}

if ($Check) {
    Write-Host ""
    if ($null -ne $installed -and $installed -ge $latest) {
        Write-Host "You already have the latest version (v$latest)."
        Write-Host "Run Update.cmd without -Check to install v$latest again."
    }
    else {
        Write-Host "Update available: v$latest (installed: $installedText)."
        Write-Host "Close GrimKeep, then run Update.cmd to install it."
    }
    exit 0
}

$asset = $null
$checksumAsset = $null
foreach ($item in @($release.assets)) {
    if ($null -eq $item) {
        continue
    }

    if ($null -eq $asset -and $item.name -match '^GrimKeepComboCalculator-v.+\.zip$') {
        $asset = $item
    }
    elseif ($item.name -match '^GrimKeepComboCalculator-v.+\.zip\.sha256$') {
        $checksumAsset = $item
    }
}
if ($null -eq $asset) {
    Stop-WithError "The latest release (v$latest) has no mod zip file. Download it from $releasesPage."
}

$reinstalling = $false
if ($null -ne $installed -and $installed -ge $latest) {
    $reinstalling = $true
    Write-Host "    Reinstalling v$latest because -Force was given."
}

$workDir = Join-Path $env:TEMP ("GrimKeepComboCalculator-Update-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $workDir | Out-Null
$zipPath = Join-Path $workDir $asset.name
$extractDir = Join-Path $workDir "extracted"
$newPlugin = Join-Path $extractDir "BepInEx\plugins\GrimKeepComboCalculator.dll"

try {
    Write-Host "    Downloading $($asset.name)..."
    try {
        Invoke-WebRequest -UseBasicParsing -Uri $asset.browser_download_url -OutFile $zipPath -ErrorAction Stop
    }
    catch {
        Stop-WithError "Could not download the update from GitHub. Check your internet connection and try again, or download the latest release from $releasesPage. Details: $($_.Exception.Message)"
    }

    if ($null -ne $checksumAsset) {
        $checksumPath = Join-Path $workDir $checksumAsset.name
        Write-Host "    Checking the download checksum..."
        try {
            Invoke-WebRequest -UseBasicParsing -Uri $checksumAsset.browser_download_url -OutFile $checksumPath -ErrorAction Stop
        }
        catch {
            Stop-WithError "Could not download the update checksum from GitHub. Nothing was changed. Try again, or download the latest release from $releasesPage. Details: $($_.Exception.Message)"
        }

        $expected = $null
        $checksumText = (Get-Content -LiteralPath $checksumPath -Raw)
        if (-not [string]::IsNullOrWhiteSpace($checksumText)) {
            $expected = ($checksumText.Trim() -split '\s+')[0].ToLowerInvariant()
        }
        $actual = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($expected -notmatch '^[0-9a-f]{64}$' -or $actual -ne $expected) {
            Stop-WithError "The downloaded update file failed the checksum check. Nothing was changed. Try again, or download the latest release from $releasesPage."
        }
        Write-Host "    Checksum OK."
    }
    else {
        Write-Host "    The release has no checksum file. Skipping the checksum check."
    }

    Write-Host "    Extracting the update..."
    try {
        Expand-Archive -LiteralPath $zipPath -DestinationPath $extractDir -Force
    }
    catch {
        Stop-WithError "Could not extract the downloaded update. Nothing was changed. Details: $($_.Exception.Message)"
    }

    if (-not (Test-Path -LiteralPath $newPlugin -PathType Leaf)) {
        Stop-WithError "The downloaded update does not contain BepInEx\plugins\GrimKeepComboCalculator.dll. Nothing was changed."
    }

    $newVersion = Get-ModVersion $newPlugin
    if ($null -eq $newVersion -or $newVersion -ne $latest) {
        Stop-WithError "The downloaded update file is not version v$latest. Nothing was changed."
    }

    Write-Step "Installing GrimKeep Combo Calculator v$latest"
    try {
        New-Item -ItemType Directory -Force -Path $pluginsDir | Out-Null
        Copy-Item -LiteralPath $newPlugin -Destination $target -Force
    }
    catch {
        Stop-WithError "Could not copy the mod file to '$target'. Close GrimKeep, or run Update.cmd as Administrator if the game folder needs it. Details: $($_.Exception.Message)"
    }

    if (-not (Test-Path -LiteralPath $target -PathType Leaf)) {
        Stop-WithError "The mod file was not found at '$target' after the copy."
    }
}
finally {
    if (Test-Path -LiteralPath $workDir) {
        Remove-Item -LiteralPath $workDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Host "    Installed: $target"
Write-Host ""
if ($reinstalling) {
    Write-Host "Done. GrimKeep Combo Calculator v$latest was reinstalled."
}
elseif ($null -ne $installed) {
    Write-Host "Done. GrimKeep Combo Calculator was updated from v$installed to v$latest."
}
else {
    Write-Host "Done. GrimKeep Combo Calculator v$latest is installed."
}
Write-Host "Start GrimKeep. Your config, your saves, and BepInEx were not changed."
exit 0
