param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\GrimKeep",
    [string]$Dotnet = "dotnet",
    [switch]$Deploy
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $projectRoot "GrimKeepComboCalculator.csproj"
$distDir = Join-Path $projectRoot "dist\GrimKeepComboCalculator\BepInEx\plugins"

if (-not (Test-Path (Join-Path $GameDir "BepInEx\interop\Assembly-CSharp.dll"))) {
    throw "Game interop files were not found. Install BepInEx 6 IL2CPP in '$GameDir' and start the game once before building."
}

& $Dotnet build $project -c Release "-p:GameDir=$GameDir"
if ($LASTEXITCODE -ne 0) {
    throw "Build failed."
}

New-Item -ItemType Directory -Force -Path $distDir | Out-Null
Copy-Item (Join-Path $projectRoot "bin\Release\net6.0\GrimKeepComboCalculator.dll") $distDir -Force
Write-Host "Plugin copied to: $distDir"

$packageDir = Join-Path $projectRoot "dist\GrimKeepComboCalculator"
$packageInstallerDir = Join-Path $packageDir "installer"
New-Item -ItemType Directory -Force -Path $packageInstallerDir | Out-Null
foreach ($name in @("Install.cmd", "Uninstall.cmd", "Update.cmd", "install.sh", "update.sh", "README.md")) {
    Copy-Item (Join-Path $projectRoot $name) (Join-Path $packageDir $name) -Force
}
Copy-Item (Join-Path $projectRoot "installer\*.ps1") $packageInstallerDir -Force
Copy-Item (Join-Path $projectRoot "installer\*.sh") $packageInstallerDir -Force
$screenshotsDir = Join-Path $projectRoot "docs\screenshots"
if (Test-Path -LiteralPath $screenshotsDir -PathType Container) {
    Copy-Item -LiteralPath $screenshotsDir -Destination (Join-Path $packageDir "docs") -Recurse -Force
}
Write-Host "Installer files copied to: $packageDir"

$versionMatch = [regex]::Match((Get-Content -LiteralPath $project -Raw), '<Version>([^<]+)</Version>')
if (-not $versionMatch.Success) {
    throw "Version was not found in the project file."
}
$version = $versionMatch.Groups[1].Value.Trim()
$zipName = "GrimKeepComboCalculator-v$version.zip"
$zipPath = Join-Path $projectRoot "dist\$zipName"
if (Test-Path -LiteralPath $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    # Use forward slashes in entry names so that unzip on Linux extracts the same folders as Windows.
    foreach ($file in (Get-ChildItem -LiteralPath $packageDir -Recurse -File | Sort-Object FullName)) {
        $entryName = $file.FullName.Substring($packageDir.Length + 1).Replace('\', '/')
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entryName, [System.IO.Compression.CompressionLevel]::Optimal)
    }
}
finally {
    $archive.Dispose()
}
$hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath ($zipPath + ".sha256") -Value "$hash  $zipName" -Encoding ASCII
Write-Host "Release package: $zipPath"

if ($Deploy) {
    $pluginsDir = Join-Path $GameDir "BepInEx\plugins"
    New-Item -ItemType Directory -Force -Path $pluginsDir | Out-Null
    Copy-Item (Join-Path $projectRoot "bin\Release\net6.0\GrimKeepComboCalculator.dll") $pluginsDir -Force
    Write-Host "Plugin deployed to: $pluginsDir"
}
