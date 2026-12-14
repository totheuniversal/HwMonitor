# Builds Hardware Monitor, installs it to %LOCALAPPDATA%\HwMonitor,
# adds a Start menu shortcut and launches it so you can pin it to the taskbar.
$ErrorActionPreference = 'Stop'

$proj = Join-Path $PSScriptRoot 'HwMonitor\HwMonitor.csproj'
$dest = Join-Path $env:LOCALAPPDATA 'HwMonitor'

# Close a running copy so files can be replaced
Get-Process HwMonitor -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

Write-Host "Publishing to $dest ..." -ForegroundColor Cyan
dotnet publish $proj -c Release -r win-x64 --self-contained false -o $dest
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

$exe = Join-Path $dest 'HwMonitor.exe'
$lnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'Hardware Monitor.lnk'
$shell = New-Object -ComObject WScript.Shell
$s = $shell.CreateShortcut($lnk)
$s.TargetPath = $exe
$s.WorkingDirectory = $dest
$s.IconLocation = "$exe,0"
$s.Description = 'CPU / GPU / network monitor'
$s.Save()

Write-Host ""
Write-Host "Installed. Start menu shortcut: $lnk" -ForegroundColor Green
Write-Host "Launching... then right-click its taskbar icon -> 'Pin to taskbar'." -ForegroundColor Green
Start-Process $exe
