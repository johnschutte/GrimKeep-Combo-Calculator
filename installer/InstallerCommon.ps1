$ErrorActionPreference = "Stop"

function Write-Step {
    param([string]$Message)
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Stop-WithError {
    param([string]$Message)
    Write-Host ""
    Write-Host "ERROR: $Message" -ForegroundColor Red
    exit 1
}

function Test-GrimKeepRunning {
    param([string]$TargetGameDir)

    $processes = Get-Process -Name "GrimKeep" -ErrorAction SilentlyContinue
    if ($null -eq $processes) {
        return
    }

    $targetExe = Join-Path $TargetGameDir "GrimKeep.exe"
    foreach ($process in $processes) {
        $runningPath = $null
        try {
            $runningPath = $process.Path
        }
        catch {
            $runningPath = $null
        }

        if ([string]::IsNullOrWhiteSpace($runningPath) -or
            [string]::Equals($runningPath, $targetExe, [System.StringComparison]::OrdinalIgnoreCase)) {
            Stop-WithError "Close GrimKeep before you continue. Then run this again."
        }
    }
}

function Get-SteamRoots {
    $roots = New-Object System.Collections.Generic.List[string]
    foreach ($key in @("HKCU:\Software\Valve\Steam", "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam", "HKLM:\SOFTWARE\Valve\Steam")) {
        try {
            $item = Get-ItemProperty -Path $key -ErrorAction Stop
            if ($item.SteamPath) {
                [void]$roots.Add($item.SteamPath)
            }
        }
        catch {
        }
    }

    foreach ($defaultRoot in @("C:\Program Files (x86)\Steam", "C:\Program Files\Steam")) {
        [void]$roots.Add($defaultRoot)
    }

    $all = New-Object System.Collections.Generic.List[string]
    foreach ($root in $roots) {
        if ([string]::IsNullOrWhiteSpace($root)) {
            continue
        }

        $clean = $root.TrimEnd([char]'\')
        if (-not $all.Contains($clean)) {
            [void]$all.Add($clean)
        }

        $vdf = Join-Path $clean "steamapps\libraryfolders.vdf"
        if (Test-Path -LiteralPath $vdf) {
            try {
                $text = Get-Content -LiteralPath $vdf -Raw -ErrorAction Stop
                foreach ($match in [regex]::Matches($text, '"path"\s*"([^"]+)"')) {
                    $library = $match.Groups[1].Value.Replace("\\", "\")
                    if (-not [string]::IsNullOrWhiteSpace($library) -and -not $all.Contains($library)) {
                        [void]$all.Add($library)
                    }
                }
            }
            catch {
            }
        }
    }

    return $all
}

function Test-GameFolder {
    param([string]$Path)
    if ([string]::IsNullOrWhiteSpace($Path)) {
        return $false
    }

    return (Test-Path -LiteralPath (Join-Path $Path "GrimKeep.exe") -PathType Leaf)
}

function Resolve-GrimKeepDir {
    param([string]$RequestedDir)

    if (-not [string]::IsNullOrWhiteSpace($RequestedDir)) {
        $candidate = $RequestedDir.Trim().Trim([char]'"').TrimEnd([char]'\')
        if (Test-GameFolder $candidate) {
            return (Resolve-Path -LiteralPath $candidate).Path
        }

        Stop-WithError "GrimKeep.exe was not found in '$candidate'. Use the folder that contains GrimKeep.exe."
    }

    foreach ($root in (Get-SteamRoots)) {
        foreach ($relative in @("steamapps\common\GrimKeep", "SteamLibrary\steamapps\common\GrimKeep")) {
            $candidate = Join-Path $root $relative
            if (Test-GameFolder $candidate) {
                return (Resolve-Path -LiteralPath $candidate).Path
            }
        }
    }

    Write-Host ""
    Write-Host "GrimKeep was not found in the usual Steam folders."
    Write-Host "In Steam, right-click GrimKeep, choose Manage, then Browse local files."
    $entered = Read-Host "Enter the GrimKeep folder path (the folder that contains GrimKeep.exe)"
    if ([string]::IsNullOrWhiteSpace($entered)) {
        Stop-WithError "No game folder was entered."
    }

    $candidate = $entered.Trim().Trim([char]'"').TrimEnd([char]'\')
    if (Test-GameFolder $candidate) {
        return (Resolve-Path -LiteralPath $candidate).Path
    }

    Stop-WithError "GrimKeep.exe was not found in '$candidate'."
}
