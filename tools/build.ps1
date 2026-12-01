# Builds the Windows version of the game locally into build/CoopWalk-windows.zip.
# Same steps as the GitHub Actions release workflow, for testing a build before pushing.
#
# Usage (from the project root):  powershell -ExecutionPolicy Bypass -File tools/build.ps1
# Set $env:GODOT to the Godot .NET console executable if it is not installed through winget.

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

$godot = $env:GODOT
if (-not $godot) {
    $godot = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Recurse -Filter "Godot_v*_mono_win64_console.exe" -ErrorAction SilentlyContinue |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $godot -or -not (Test-Path $godot)) { throw "Godot .NET not found. Set `$env:GODOT to Godot_v4.x_mono_win64_console.exe." }

$out = Join-Path $root "build\CoopWalk"
New-Item -ItemType Directory -Force $out | Out-Null

Write-Host "Exporting with $godot ..."
& $godot --headless --path $root --export-release "Windows Desktop" (Join-Path $out "CoopWalk.exe") 2>&1 |
    Select-String -Pattern "ERROR" | ForEach-Object { Write-Warning $_.Line }

if (-not (Test-Path (Join-Path $out "data_CoopWalk_windows_x86_64"))) { throw "Export failed: the .NET data folder is missing." }

Copy-Item (Join-Path $root "steam_api64.dll") $out -Force
Copy-Item (Join-Path $root "tools\release\HOW_TO_PLAY.txt") $out -Force

$zip = Join-Path $root "build\CoopWalk-windows.zip"
Compress-Archive -Path $out -DestinationPath $zip -CompressionLevel Optimal -Force
Write-Host ("Done: {0} ({1:N1} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))
