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
foreach ($name in @("Install.cmd", "Uninstall.cmd", "README.md")) {
    Copy-Item (Join-Path $projectRoot $name) (Join-Path $packageDir $name) -Force
}
Copy-Item (Join-Path $projectRoot "installer\*.ps1") $packageInstallerDir -Force
Write-Host "Installer files copied to: $packageDir"

if ($Deploy) {
    $pluginsDir = Join-Path $GameDir "BepInEx\plugins"
    New-Item -ItemType Directory -Force -Path $pluginsDir | Out-Null
    Copy-Item (Join-Path $projectRoot "bin\Release\net6.0\GrimKeepComboCalculator.dll") $pluginsDir -Force
    Write-Host "Plugin deployed to: $pluginsDir"
}
