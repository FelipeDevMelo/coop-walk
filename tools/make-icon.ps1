# Rebuilds Assets/Icon/icon.ico (the Windows executable icon) from Assets/Icon/icon.svg.
# Renders each size with Godot's SVG renderer (tools/render_svg.gd), then packs the PNGs into one
# .ico (PNG-compressed entries, supported since Windows Vista). Run it after editing icon.svg.
#
# Usage (from the project root):  powershell -ExecutionPolicy Bypass -File tools/make-icon.ps1

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$godot = $env:GODOT
if (-not $godot) {
    $godot = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Recurse -Filter "Godot_v*_mono_win64_console.exe" -ErrorAction SilentlyContinue |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $godot) { throw "Godot .NET not found. Set `$env:GODOT to Godot_v4.x_mono_win64_console.exe." }

$tmp = Join-Path $env:TEMP "coopwalk-icon"
New-Item -ItemType Directory -Force $tmp | Out-Null
$sizes = 16, 24, 32, 48, 64, 128, 256
foreach ($size in $sizes) {
    & $godot --headless --path $root --script tools/render_svg.gd -- $tmp $size Assets/Icon/icon.svg | Out-Null
}

# ICONDIR header, one ICONDIRENTRY per size, then the PNG data
$pngs = $sizes | ForEach-Object { ,[IO.File]::ReadAllBytes((Join-Path $tmp "icon_$_.png")) }
$stream = New-Object IO.MemoryStream
$writer = New-Object IO.BinaryWriter $stream
$writer.Write([UInt16]0); $writer.Write([UInt16]1); $writer.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $writer.Write([byte]$dim); $writer.Write([byte]$dim); $writer.Write([byte]0); $writer.Write([byte]0)
    $writer.Write([UInt16]1); $writer.Write([UInt16]32)
    $writer.Write([UInt32]$pngs[$i].Length); $writer.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($png in $pngs) { $writer.Write($png) }
[IO.File]::WriteAllBytes((Join-Path $root "Assets/Icon/icon.ico"), $stream.ToArray())
Write-Host "Wrote Assets/Icon/icon.ico ($($sizes -join ', ') px)"
