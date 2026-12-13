# ai-usage-overlay installer (Windows PowerShell 5.1 compatible)
#
# Fixed-path rule:
#   - Install dir : %LOCALAPPDATA%\UsageFloat\app\
#   - Exe         : %LOCALAPPDATA%\UsageFloat\app\ai-usage-overlay.exe
#   - Autostart   : HKCU\Software\Microsoft\Windows\CurrentVersion\Run, value "UsageFloat",
#                   data = quoted fixed exe path (never bin\Debug or repo paths).
# Re-running this script republishes to the same path, so autostart always launches the newest build.
#
# Usage:
#   powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1 -Uninstall

param(
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'

$ProcessName = 'ai-usage-overlay'
$RunKey      = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$RunValue    = 'UsageFloat'
$AppDir      = Join-Path $env:LOCALAPPDATA 'UsageFloat\app'
$ExePath     = Join-Path $AppDir 'ai-usage-overlay.exe'
$Csproj      = Join-Path $PSScriptRoot 'ai-usage-overlay.csproj'

function Stop-App {
    $procs = Get-Process -Name $ProcessName -ErrorAction SilentlyContinue
    if ($procs) {
        $procs | Stop-Process -Force
        # Wait until the exe lock is released.
        $procs | ForEach-Object { $_.WaitForExit(5000) | Out-Null }
        Write-Host "Stopped running $ProcessName."
    }
}

if ($Uninstall) {
    Stop-App
    if (Get-ItemProperty -Path $RunKey -Name $RunValue -ErrorAction SilentlyContinue) {
        Remove-ItemProperty -Path $RunKey -Name $RunValue
        Write-Host "Removed startup entry '$RunValue'."
    }
    if (Test-Path $AppDir) {
        # Only the app folder is removed; the rest of %LOCALAPPDATA%\UsageFloat is left alone (user data).
        Remove-Item -Path $AppDir -Recurse -Force
        Write-Host "Deleted $AppDir."
    }
    Write-Host 'Uninstall complete.'
    exit 0
}

# 1. Stop the running app so its exe is not locked.
Stop-App

# 2. Publish the latest build to the fixed install dir (framework-dependent).
Write-Host "Publishing to $AppDir ..."
& dotnet publish $Csproj -c Release -o $AppDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}
if (-not (Test-Path $ExePath)) {
    throw "Expected exe not found after publish: $ExePath"
}

# 3. Register autostart at Windows login (quoted fixed path).
if (-not (Test-Path $RunKey)) {
    New-Item -Path $RunKey -Force | Out-Null
}
Set-ItemProperty -Path $RunKey -Name $RunValue -Value ('"' + $ExePath + '"')
Write-Host "Startup entry '$RunValue' set."

# 4. Start the installed build.
Start-Process -FilePath $ExePath -WorkingDirectory $AppDir
Write-Host "Started $ExePath"
