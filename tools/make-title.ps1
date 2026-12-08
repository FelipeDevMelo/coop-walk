# Rebuilds Assets/Title/title.png and selector.png from tools/art/title-screen.html with headless Edge.
# Run on Windows: the lettering uses system fonts.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$page = ([Uri](Join-Path $root "tools\art\title-screen.html")).AbsoluteUri + "#bg"
$out = Join-Path $root "Assets\Title\title.png"
$edge = Join-Path ${env:ProgramFiles(x86)} "Microsoft\Edge\Application\msedge.exe"
if (-not (Test-Path $edge)) { throw "Microsoft Edge not found at $edge" }

$arguments = @("--headless=new", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
    "--window-size=1920,1080", "--virtual-time-budget=8000", "--screenshot=`"$out`"", "`"$page`"")
Start-Process -FilePath $edge -ArgumentList $arguments -Wait -WindowStyle Hidden
if (-not (Test-Path $out)) { throw "No image was written" }
Write-Host "Wrote $out"

# The selector needs transparency and is smaller than a window, so the page hands it over as text
$dom = Join-Path ([IO.Path]::GetTempPath()) "coopwalk-selector.html"
$source = $page -replace "#bg$", "#selector"
Start-Process -FilePath $edge -ArgumentList @("--headless=new", "--disable-gpu", "--virtual-time-budget=3000", "--dump-dom", "`"$source`"") `
    -Wait -WindowStyle Hidden -RedirectStandardOutput $dom
$match = [regex]::Match((Get-Content $dom -Raw), "data:image/png;base64,([A-Za-z0-9+/=]+)")
Remove-Item $dom
if (-not $match.Success) { throw "The page did not return the selector" }
$selector = Join-Path $root "Assets\Title\selector.png"
[IO.File]::WriteAllBytes($selector, [Convert]::FromBase64String($match.Groups[1].Value))
Write-Host "Wrote $selector"
