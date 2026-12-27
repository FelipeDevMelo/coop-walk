# Headless smoke test: builds the C# project, then runs real game instances and checks their logs.
#   1. LAN session on the test course: host (Heavy) + client (Swift) that orders bots to follow,
#      walks, swaps fairy and sends a voice test tone.
#   3. Version mismatch: two fake release builds, the host refuses the client.
#   2. Local split-screen with 4 players on Level 1 (Mandacaru), which also builds a problem report (zip of the logs).
#   4. The Heavy fairy acting out her mechanics (cling, rope, throws) on the test course.
#   Also: bot companions solving Level 1 alone, and answering help requests in the Heavy lab.
#   Also: the feel of every fairy's jump, landing and flight (dust, squash, sounds, camera).
#   Also: Level 1 inside the forest, where the fall limit and the stones must hold along the whole trail.
#   Also: every fairy climbing Level 1's cliff stair and the colossus with plain jumps.
#   Also: Level 1's cliff, thorn gate and nest puzzles, played with bots, and the shortcuts that must not exist.
#   Also: in every closed room the camera stays on the fairy's side of the walls.
#   Also: the host quits first; the client returns to the menu and a rejoin to nobody fails cleanly.
# Fails (exit 1) on build errors, on any ERROR / exception in the logs, or when an expected line is missing.
#
# Usage (from the project root):  powershell -ExecutionPolicy Bypass -File tools/smoke-test.ps1
# -Port runs it beside another session or smoke test on this machine (each checkout builds its own copy).
param([int]$Port = 7777)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if (-not ($IsLinux -or $IsMacOS)) {
    $env:Path = $env:Path + ";" + [Environment]::GetEnvironmentVariable("Path", "Machine") + ";" + [Environment]::GetEnvironmentVariable("Path", "User")
}

$godot = $env:GODOT
if (-not $godot -and $env:LOCALAPPDATA) {
    $godot = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Recurse -Filter "Godot_v*_mono_win64_console.exe" -ErrorAction SilentlyContinue |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $godot) { throw "Godot .NET not found. Set `$env:GODOT to the Godot .NET binary (Godot_v4.x_mono_win64_console.exe on Windows)." }

$logs = Join-Path ([IO.Path]::GetTempPath()) $(if ($Port -eq 7777) { "coopwalk-smoke" } else { "coopwalk-smoke-$Port" })
New-Item -ItemType Directory -Force $logs | Out-Null
$failures = @()

function Run-Game([string]$name, [string[]]$gameArgs, [int]$frames, [string[]]$engineArgs = @()) {
    $all = @("--headless", "--path", $root, "--quit-after", "$frames") + $engineArgs + @("--", "--port=$Port") + $gameArgs
    # -WindowStyle exists only on Windows; elsewhere the headless instances have no window anyway
    $window = if ($IsLinux -or $IsMacOS) { @{} } else { @{ WindowStyle = "Hidden" } }
    Start-Process $godot -ArgumentList $all -PassThru @window `
        -RedirectStandardOutput (Join-Path $logs "$name.log") -RedirectStandardError (Join-Path $logs "$name.err")
}

function Read-Log([string]$name) {
    (Get-Content (Join-Path $logs "$name.log"), (Join-Path $logs "$name.err") -ErrorAction SilentlyContinue) -join "`n"
}

function Expect([string]$name, [string[]]$patterns) {
    $text = Read-Log $name
    foreach ($p in $patterns) {
        if ($text -notmatch $p) { $script:failures += "${name}: missing '$p'" }
    }
    foreach ($line in ($text -split "`n")) {
        if ($line -notmatch "ERROR|Exception" -or $line -match "Steam") { continue }
        $script:failures += "${name}: $line"
    }
}

# Growth guard: a file that gets this long is doing more than one job (see docs/ARCHITECTURE.md)
$maxLines = 400
foreach ($file in Get-ChildItem (Join-Path $root "Scripts") -Recurse -Filter *.cs) {
    $lines = @(Get-Content $file.FullName).Count
    if ($lines -gt $maxLines) { $failures += "$($file.Name): $lines lines, the limit is $maxLines. Split it." }
}

Write-Host "Building..."
Push-Location $root
$build = dotnet build 2>&1
Pop-Location
if ($LASTEXITCODE -ne 0) { $build | Select-String "error" | ForEach-Object { Write-Host $_ }; throw "Build failed" }
# Release builds drop Scripts/Debugging: nothing else may depend on it
Push-Location $root
$build = dotnet build CoopWalk.csproj -c ExportRelease 2>&1
Pop-Location
if ($LASTEXITCODE -ne 0) { $build | Select-String "error" | ForEach-Object { Write-Host $_ }; throw "Release build failed" }

# Import new or changed assets (SVG art) so the headless runs can load them
# Warnings on stderr (e.g. a stray project.godot under references/) must not stop the run
$ErrorActionPreference = "Continue"
& $godot --headless --path $root --import 2>&1 | Out-Null
$ErrorActionPreference = "Stop"

Write-Host "1/5 LAN session (host + client)..."
$hostProc = Run-Game "host" @("--level=test", "--fairy=heavy", "--log-positions", "--nav-test", "--mechanics-test", "--host") 2500
Start-Sleep 5
$client = Run-Game "client" @("--fairy=swift", "--press=bots_follow_all,move_forward", "--auto-swap=3", "--voice-tone", "--join=127.0.0.1") 1500
$hostProc, $client | Wait-Process -Timeout 240
Expect "host" @("Loaded level Test course", "Heavy -> peer 1", "Swift -> peer \d+", "Small follows peer", "Voice: 1 packets", "Lantern -> peer \d+", "Nav test: closed door blocks the route", "Nav test: .* detours around the wall", "Mechanics test: coyote jump ok", "Mechanics test: buffered jump ok", "Mechanics test: lingering platform ok", "Movement table: Heavy stays within 5 % of the level figures ok", "Movement table: Small stays within 5 % of the level figures ok", "Movement table: Swift stays within 5 % of the level figures ok", "Movement table: Lantern stays within 5 % of the level figures ok", "Movement table: (Heavy|Small|Swift|Lantern) tap hops lower than a full jump, never to nothing ok")
Expect "client" @("Loaded level Test course", "Swift -> peer \d+", "Tag: Heavy shows Player 1", "Tag: Swift shows Player 2", "Test: holding 'bots_follow_all'")

Write-Host "2/5 Local split-screen (4 players)..."
$split = Run-Game "split" @("--level=mandacaru", "--split=4", "--report", "--pause", "--report-form") 1200
$split | Wait-Process -Timeout 120
Expect "split" @("Window opened \| .* mode=","Loaded level Mandacaru", "Split-screen started: P1", "Tag: Lantern shows Player 4", "Lantern -> peer 1 \(seat 4\)", "Test: pause menu opened", "Report form opened", "Report saved: .*report-.*\.zip")

Write-Host "Main menu (mouse and keyboard taking turns)..."
$menu = Run-Game "menu" @("--menu-pointer-test") 1500 @("--max-fps", "60")
$menu | Wait-Process -Timeout 120
Expect "menu" @(@("the mouse takes the focus", "a key moves on and leaves the mouse's line unmarked", "the mouse takes the focus back", "a click opens the page", "going back by key marks one line", "a page opening under the mouse marks one line", "the mouse leaves a text field its focus") | ForEach-Object { "Menu pointer test: $_ ok" })

Write-Host "Split-screen devices (join, unplug and plug back, with fake gamepads)..."
$devices = Run-Game "devices" @("--level=test", "--split=4", "--device-test") 600 @("--fixed-fps", "60")
$devices | Wait-Process -Timeout 120
Expect "devices" @(@("default devices", "choosing devices", "unplug and replug rules", "gamepad presses menu buttons", "every player's fairy is moved by this machine", "waiting player is told", "button press claims a gamepad", "unplugged player is told", "plugging back in returns the gamepad") | ForEach-Object { "Device test: $_ ok" })

Write-Host "Shared screens online (2 + 2 players, a third machine refused)..."
$couchHost = Run-Game "couchhost" @("--level=test", "--couch-test", "--host") 4200 @("--max-fps", "60")
Start-Sleep 10
$couchClient = Run-Game "couchclient" @("--couch=2", "--couch-test", "--join=127.0.0.1") 2000 @("--max-fps", "60")
Start-Sleep 9
$couchThird = Run-Game "couchthird" @("--join=127.0.0.1") 400 @("--max-fps", "60")
$couchHost, $couchClient, $couchThird | Wait-Process -Timeout 180
Expect "couchhost" (@("Refused player \d+: every fairy has a player") + @(@("a gamepad plugged in is offered a place, and nothing splits yet", "Start on it joins, without pausing", "each keeps a device", "the friend has a fairy of this machine", "the friend walks alone", "the pause menu does not stop an online game", "the friend leaves, her fairy is a bot and the screen is whole", "a friend joins from the pause menu", "two from another machine: four players, no bots", "everyone has a name of their own", "a full game offers no place", "the other machine's second player is seen walking", "she leaves, and only her fairy becomes a bot", "their machine leaves, and this one's players stay") | ForEach-Object { "Couch test: $_ ok" }))
Expect "couchclient" @(@("two players arrive together", "the second player walks alone", "the second player leaves", "and comes back with another gamepad") | ForEach-Object { "Couch test: $_ ok" })
Expect "couchthird" @("Left the session: The game is full")
$swapHost = Run-Game "swaphost" @("--level=test", "--host") 1500 @("--max-fps", "60")
Start-Sleep 6
$swapClient = Run-Game "swapclient" @("--couch=2", "--couch-test", "--join=127.0.0.1") 900 @("--max-fps", "60")
$swapHost, $swapClient | Wait-Process -Timeout 120
Expect "swaphost" @("Swift -> peer \d+ \(seat 2\)")
Expect "swapclient" @("Couch test: the second player swaps fairies, the first keeps theirs ok")

Write-Host "3/5 Version mismatch (host and client on different release builds)..."
$vhost = Run-Game "vhost" @("--level=test", "--fake-build=aaaaaaa1111", "--host") 900
Start-Sleep 5
$vclient = Run-Game "vclient" @("--fake-build=bbbbbbb2222", "--join=127.0.0.1") 500
$vhost, $vclient | Wait-Process -Timeout 120
Expect "vhost" @("Refused peer \d+: build bbbbbbb2222 does not match host build aaaaaaa1111")
Expect "vclient" @("Left the session: The host is on build aaaaaaa")

Write-Host "Host quits first (client returns to the menu, rejoin fails cleanly)..."
$qhost = Run-Game "qhost" @("--level=test", "--quit-with-client", "--host") 3000 @("--max-fps", "60")
Start-Sleep 5
$qclient = Run-Game "qclient" @("--rejoin-test", "--join=127.0.0.1") 2400 @("--max-fps", "60")
$qhost, $qclient | Wait-Process -Timeout 120
Expect "qhost" @("Test: host quitting")
Expect "qclient" @("Loaded level Test course", "Lost the connection to 127\.0\.0\.1", "Menu message: Disconnected: the host left", "Rejoin test: offered after the disconnect ok", "Left the session: Could not join 127\.0\.0\.1", "Rejoin test: failed rejoin returns to the menu ok")

Write-Host "4/5 Heavy fairy mechanics..."
$heavy = Run-Game "heavy" @("--level=test", "--fairy=heavy", "--heavy-test", "--host") 6000
$heavy | Wait-Process -Timeout 180
Expect "heavy" @("cling and climb ok", "landing on a clinging Heavy ok", "cling release ok", "rope opens the gate ok", "rope rises slowly ok", "thrown stone breaks a jar ok", "thrown Small breaks a jar ok", "holding Small keeps Heavy on the ground ok")

Write-Host "5/5 Heavy lab and the forest load..."
$lab = Run-Game "lab" @("--level=heavylab", "--fairy=heavy", "--settings-test", "--host") 600
$lab | Wait-Process -Timeout 120
Expect "lab" @("Loaded level Heavy lab", "Settings test: inverted camera ok", "Settings test: camera effects can be turned off ok", "Settings test: camera effects choice is saved ok", "Settings test: volume ok", "Settings test: save and load ok", "Settings test: graphics apply ok", "Settings test: graphics save and load ok", "Settings test: rebinding ok", "Settings test: bindings save and load ok", "Settings test: language ok")
$forest = Run-Game "forest" @("--level=forest", "--hub-test", "--host") 9000 @("--fixed-fps", "60")
$forest | Wait-Process -Timeout 120
Expect "forest" @("Loaded level Mother Tree: 9 objects, 9 doors, 5 checkpoints", "Bot navigation: [1-9]", "Hub test: the way north leads onto the Level 1 overlook ok", "Hub test: planting the sprout ok", "Hub test: CaveSeedBed takes the seed of its chest only ok", "Hub test: LajedoSeedBed takes the seed of its chest only ok", "Hub test: SpringSeedBed takes the seed of its chest only ok", "Hub test: FallenSeedBed takes the seed of its chest only ok", "Hub test: Irupe's light finds the chest in the nook, and it opens at a touch ok", "Hub test: the nook's gate waits for Jaru to come out, then closes ok", "Hub test: the hollow in the trunk is out of reach at first ok", "Hub test: with grown spines Jaru clings, and from her head a friend gets there ok", "Music: hub", "Music: off", "Sfx: sprout", "Sfx: bloom", "Ambience: caatinga")

Write-Host "Lobby (two at one screen; online, with two more and one who joins later)..."
$lobby = Run-Game "lobby" @("--level=test", "--lobby", "--split=2", "--lobby-test") 1500 @("--max-fps", "60")
$lobby | Wait-Process -Timeout 120
Expect "lobby" @(@("two at one screen look at different fairies, and nobody has one", "the first to confirm has her", "who has chosen stays with her", "everyone ready starts the countdown", "giving her back stops it", "a third friend joins with the keyboard", "and leaves again, without pausing", "nobody plays before the countdown ends", "each gets the fairy they chose, with their own gamepad") | ForEach-Object { "Lobby test: $_ ok" })
$lhost = Run-Game "lhost" @("--level=test", "--lobby", "--lobby-test", "--host") 3000 @("--max-fps", "60")
Start-Sleep 9
$ltwo = Run-Game "ltwo" @("--lobby", "--couch=2", "--lobby-test", "--join=127.0.0.1") 2100 @("--max-fps", "60")
Start-Sleep 16
$llate = Run-Game "llate" @("--lobby", "--lobby-test", "--join=127.0.0.1") 700 @("--max-fps", "60")
$lhost, $ltwo, $llate | Wait-Process -Timeout 180
Expect "lhost" @(@("an online host alone waits for friends", "the game starts once the friends are ready", "who joins later chooses while the others play", "and gets the fairy that was left") | ForEach-Object { "Lobby test: $_ ok" })
Expect "ltwo" @(@("the host's fairy is taken", "the group waits for the second one here", "the countdown is seen here too", "both get their fairies") | ForEach-Object { "Lobby test: $_ ok" })
Expect "llate" @(@("a late friend sees who is taken", "a fairy in play cannot be chosen", "and goes straight in with the one left") | ForEach-Object { "Lobby test: $_ ok" })

Write-Host "Late joiner gets the checkpoint..."
$chost = Run-Game "chost" @("--level=forest", "--checkpoint-test", "--host") 3000
Start-Sleep 15
$cclient = Run-Game "cclient" @("--join=127.0.0.1") 600
$chost, $cclient | Wait-Process -Timeout 180
Expect "chost" @("Checkpoint test: reached and left ok")
Expect "cclient" @("Checkpoint from the host: ")

Write-Host "Style lab (art kit loads)..."
$style = Run-Game "style" @("--level=stylelab", "--bloom", "--host") 600
$style | Wait-Process -Timeout 120
Expect "style" @("Loaded level Style lab", "Bot navigation: [1-9]")

Write-Host "Bot companions (one player, three bots)..."
$botlab = Run-Game "botlab" @("--level=heavylab", "--fairy=swift", "--bots-test", "--host") 12000 @("--fixed-fps", "60")
$botlab | Wait-Process -Timeout 200
Expect "botlab" @(@("asked Heavy holds the far rope", "asked Heavy breaks GateJarA", "asked Heavy breaks GateJarB", "the jar gate opens", "an asked bot comes over", "a bot helps carry the boulder") | ForEach-Object { "Bots test: $_ ok" })

Write-Host "Bot companions in Level 1..."
$botmanda = Run-Game "botmanda" @("--level=mandacaru", "--fairy=lantern", "--bots-test", "--host") 24000 @("--fixed-fps", "60")
$botmanda | Wait-Process -Timeout 400
Expect "botmanda" @("Bots test: a friend rides the seed to the chest .* ok", "Bots test: the player's light wakes the frog ok", "Bots test: Sumare hauls the bridge up with the tongue .* ok", "Bots test: Jaru locks the bridge with a stone .* ok")

Write-Host "Bot companions in Level 1 inside the forest..."
$botforest = Run-Game "botforest" @("--level=forest", "--fairy=lantern", "--bots-test", "--host") 24000 @("--fixed-fps", "60")
$botforest | Wait-Process -Timeout 400
Expect "botforest" @("Bots test: a friend rides the seed to the chest .* ok", "Bots test: the player's light wakes the frog ok", "Bots test: Sumare hauls the bridge up with the tongue .* ok", "Bots test: Jaru locks the bridge with a stone .* ok")

Write-Host "Level 1 (Mandacaru)..."
$manda = Run-Game "mandacaru" @("--level=mandacaru", "--fairy=heavy", "--mandacaru-test", "--host") 3000 @("--max-fps", "60")
$manda | Wait-Process -Timeout 180
Expect "mandacaru" @(@("ground along the trail", "chest opens on the pillar", "light wakes the frog", "tongue breaks the gourd", "tongue catches the knots and nothing else", "canyon checkpoint waits for the bridge", "stuck tongue holds the bridge up", "bridge falls back when let go", "stone locks the bridge", "canyon checkpoint counts once the bridge is locked", "bridge deck is walkable", "standing on the crown", "sprout collected on the crown") | ForEach-Object { "Mandacaru test: $_ ok" })
Expect "mandacaru" @("Tally: 1/2")

Write-Host "The valley's gourd, through the crosshair..."
$gourd = Run-Game "gourd" @("--level=mandacaru", "--fairy=heavy", "--gourd-test", "--host") 4000 @("--fixed-fps", "60")
$gourd | Wait-Process -Timeout 200
Expect "gourd" @(@("Jaru's stone breaks it", "Sumare rides the frog", "the crosshair lands on it from 7 m", "the crosshair lands on it from 14 m", "the tongue sticks", "pulling breaks it, and the tongue lets go", "caught, the gourd leans toward her", "she walks with the tongue stuck", "walking back pulls it until it breaks", "the frog stays where she gets off", "left on a ledge, it hops down to her", "fallen in the canyon, it is back at the edge") | ForEach-Object { "Gourd test: $_ ok" })

Write-Host "The valley's rope bridge..."
$bridge = Run-Game "bridge" @("--level=mandacaru", "--fairy=heavy", "--bridge-test", "--host") 9000 @("--fixed-fps", "60")
$bridge | Wait-Process -Timeout 200
Expect "bridge" (@(@("Heavy", "Small", "Swift", "Lantern") | ForEach-Object { "Bridge test: $_ walks up it ok"; "Bridge test: $_ walks down it ok" }) + @(@("hanging, its knot is in sight and in the tongue's reach", "hanging, no part of it is in the rock", "let go, it falls loose", "across, no part of it is under the ground", "it dips under Jaru, more as she lands", "and comes back up without her", "it carries all four") | ForEach-Object { "Bridge test: $_ ok" }))

Write-Host "Level 1 inside the forest (the world players actually play)..."
$walk = Run-Game "forestwalk" @("--level=forest", "--fairy=heavy", "--forest-walk-test", "--host") 1800 @("--fixed-fps", "60")
$walk | Wait-Process -Timeout 200
Expect "forestwalk" (@(-10, -30, -60, -90, -140, -180, -225 | ForEach-Object { "Forest walk test: a fairy stands on the trail at z $_ ok" }) + @("Forest walk test: a fall into the canyon sends her back to the hub ok", "Forest walk test: the stone StonePond rests on the ground ok", "Forest walk test: the stone StoneBridge rests on the ground ok"))

Write-Host "Level 1's chest pillar (no flight lands on it)..."
$pillar = Run-Game "pillar" @("--level=forest", "--fairy=swift", "--pillar-test", "--host") 6000 @("--fixed-fps", "60")
$pillar | Wait-Process -Timeout 200
Expect "pillar" (@(@("Heavy", "Small", "Swift", "Lantern") | ForEach-Object { "Pillar test: $_ cannot fly onto the pillar ok" }) + @("Pillar test: the ground around the pillar is found ok", "Pillar test: Swift's real flight does not end on the pillar ok"))

Write-Host "Level 1 climbs (every fairy, real input)..."
$climb = Run-Game "climb" @("--level=mandacaru", "--fairy=heavy", "--climb-test", "--host") 30000 @("--fixed-fps", "60")
$climb | Wait-Process -Timeout 300
Expect "climb" @(@("Heavy", "Small", "Swift", "Lantern") | ForEach-Object { "Climb test: $_ climbs the cliff stair ok"; "Climb test: $_ climbs the colossus' thorn steps ok" })

Write-Host "Level 1 puzzles (one player, three bots)..."
$fairies = @("Heavy", "Small", "Swift", "Lantern")
$cliff = Run-Game "cliffgate" @("--level=mandacaru", "--fairy=lantern", "--cliff-gate-test", "--host") 40000 @("--fixed-fps", "60")
$cliff | Wait-Process -Timeout 300
Expect "cliffgate" (@($fairies | ForEach-Object { "Cliff gate test: $_ alone stays under the cliff's edge .* ok" }) + @(@("Jaru throws Sumare up to her plate .*", "one plate does not raise the stair", "a stone thrown onto the other does not either", "Jaru clings to the spiny wall", "the plateau is out of reach from Jaru alone", "the branch is out of reach from the ground", "Irupe lands on Jaru's head .*", "then on Ipe's branch", "then on the plateau, and the stair rises", "the stretch around the cliff heals", "the valley waits for its own puzzle", "the cliff checkpoint counts", "the bots' map leads up the stair", "a friend walks up the stair by herself .*", "the gate's checkpoint waits for the gate", "the tower is out of reach from the ground", "the tower's plate is too stiff for Sumare", "Sumare pollinates the caged flower .*", "Jaru hangs on the rope .*", "the gate waits for the plate", "Irupe lands on Ipe's branch", "then on the plate, and the gate opens", "the stretch behind the gate heals", "the way through is open for good", "the gate's checkpoint counts") | ForEach-Object { "Cliff gate test: $_ ok" }))
$nest = Run-Game "nest" @("--level=mandacaru", "--fairy=lantern", "--nest-test", "--host") 40000 @("--fixed-fps", "60")
$nest | Wait-Process -Timeout 300
Expect "nest" (@($fairies | ForEach-Object { "Nest test: $_ alone stays below the withered steps ok" }) + @(@("Small does not reach the nest in the dark", "the checkpoint waits for the steps", "Sumare crosses the lily pads to the flower .*", "the withered steps grow back", "the colossus' foot heals", "the landing's checkpoint counts", "the bots' map leads past them", "a friend climbs them by herself .*") | ForEach-Object { "Nest test: $_ ok" }))

Write-Host "Level 1 detours..."
$cave = Run-Game "cave" @("--level=mandacaru", "--fairy=heavy", "--cave-test", "--host") 20000 @("--fixed-fps", "60")
$cave | Wait-Process -Timeout 300
$jars = Run-Game "jars" @("--level=mandacaru", "--fairy=heavy", "--jars-test", "--host") 20000 @("--fixed-fps", "60")
$jars | Wait-Process -Timeout 300
Expect "cave" (@($fairies | ForEach-Object { "Cave test: $_ does not cross the canyon from the ledge ok" }) + @(@("Small", "Swift", "Lantern") | ForEach-Object { "Cave test: $_ does not slip past the stone ok" }) + @(@("the ledge leads down to the cave", "the cave's checkpoint counts", "Jaru lifts the stone out of the mouth", "and walks in", "in the dark there is nothing to see", "her light shows the painting and the chest", "the moth sends her out if she lingers .*", "the chest in the cave opens", "the ledge leads up again and back toward the trail") | ForEach-Object { "Cave test: $_ ok" }))
Expect "jars" @(@("a path leads from the trail to the rocks", "a thrown stone breaks the moon's jar, and it is empty", "the sun's jar held the chest", "the chest is out of reach from the ground", "Irupe lands on Ipe's branch", "then on the rock, and the chest opens", "the path comes back to the trail") | ForEach-Object { "Jars test: $_ ok" })

Write-Host "The old mandacaru's fruit..."
$fruit = Run-Game "fruit" @("--level=mandacaru", "--fairy=heavy", "--fruit-test", "--host") 14000 @("--fixed-fps", "60")
$fruit | Wait-Process -Timeout 300
Expect "fruit" @(@("her spines are too short for the cliff", "a path leads from the bridge to the old mandacaru", "Jaru's stone breaks the gourd, and it blooms", "from the ground her light does not reach the flower", "nor in one flight", "Irupe lands on Ipe's branch", "her light brings the moth to the flower .*", "the fruit falls among the thorns", "the top of the trunk is out of reach", "only Sumare fits among the thorns", "she takes the fruit", "and gives it to Jaru", "now she clings to the cliff", "and the land around the old mandacaru heals") | ForEach-Object { "Fruit test: $_ ok" })

Expect "fruit" @("Music: healed")
$flowerSwift = Run-Game "flowerswift" @("--level=mandacaru", "--fairy=swift", "--flower-test", "--host") 6000 @("--fixed-fps", "60")
$flowerHeavy = Run-Game "flowerheavy" @("--port=$($Port + 1)", "--level=mandacaru", "--fairy=heavy", "--flower-test", "--host") 6000 @("--fixed-fps", "60")
$flowerSwift, $flowerHeavy | Wait-Process -Timeout 200
Expect "flowerswift" @(@("asked at the mark too early, Jaru breaks the gourd first", "while Ipe holds the branch, Irupe flies up and lights the flower") | ForEach-Object { "Flower test: $_ ok" })
Expect "flowerheavy" @(@("asked at the flower, Irupe and Ipe do it together", "and Ipe lets the branch go") | ForEach-Object { "Flower test: $_ ok" })

Write-Host "The places to come back to..."
$return = Run-Game "return" @("--level=mandacaru", "--fairy=heavy", "--return-test", "--host") 14000 @("--fixed-fps", "60")
$return | Wait-Process -Timeout 300
Expect "return" @(@("a path leads from the trail to the spring", "before the fruit no flyer gets into the grove", "and no light from outside shows its chest", "Sumare gets in under the arch", "but alone she neither opens the gate nor sees the chest", "nor does anyone reach the cave's upper room", "a friend in the air is no step to fly from", "with grown spines, from her head Irupe gets over the ring", "and over the rocks out again", "her light shows the chest", "on the plate, after Sumare's flower, she opens the gate", "Jaru walks in and the chest opens", "the path comes back to the trail", "in the cave she gets up the chimney the same way", "the chest up there opens", "her light shows the paintings, and no moth comes up", "and she drops back into the cave") | ForEach-Object { "Return test: $_ ok" })

Write-Host "The fallen cactus..."
$fallen = Run-Game "fallen" @("--level=mandacaru", "--fairy=heavy", "--fallen-test", "--host") 14000 @("--fixed-fps", "60")
$fallen | Wait-Process -Timeout 300
Expect "fallen" (@($fairies | ForEach-Object { "Fallen test: from the south $_ gets neither in nor past ok" }) + @(@("a path leads from the trail to its open end", "Irupe does not fit in the arm", "Sumare does, but in the dark the flower stays shut", "in Irupe's light it opens for her", "the moth sends her out if she lingers .*", "the flower alone does not open the lid", "her light shows the chest", "the chest opens", "Jaru's weight on the root opens the lid, for good", "the way goes through to the trail", "and back") | ForEach-Object { "Fallen test: $_ ok" }))

Write-Host "Saved game..."
$progress = Run-Game "progress" @("--level=forest", "--fairy=heavy", "--progress-test", "--host") 6000 @("--fixed-fps", "60")
$progress | Wait-Process -Timeout 300
Expect "progress" (@(@("without a save the group begins in the hub, with nothing done", "everything that is saved has a name of its own", "all \d+ come back", "the group is at its last checkpoint, on the ground", "the seed not yet planted still waits for its bed", "the bridge is across and holds", "Jaru's grown spines last", "starting over begins from nothing, and keeps the save until there is progress", "the sprout still waits to be planted", "a finished area begins in the hub, planted", "the game before starting over is set aside", "a save this build cannot read is no save") | ForEach-Object { "Progress test: $_ ok" }))

Write-Host "The hall under the Mother Tree..."
$rootHall = Run-Game "root" @("--level=forest", "--fairy=heavy", "--root-test", "--host") 16000 @("--fixed-fps", "60")
$rootHall | Wait-Process -Timeout 300
Expect "root" (@($fairies | ForEach-Object { "Root test: $_ walks down and back up ok" }) + @(@("at first the ground there is like any other", "the fourth seed opens it, not the third", "and whoever stood on it lands on the way down", "the bots follow her down", "asked for help, a bot Jaru turns a stone and lets go in time", "only Irupe's light tells what each stone must show", "only Jaru's weight turns them, and each stops where she lets go", "the three together open the crack", "only Sumare gets in to the source", "she gets out again", "nobody flies up to the ledge", "Ipe's plant takes a friend there, and the water runs", "for good") | ForEach-Object { "Root test: $_ ok" }))

Write-Host "The camera in closed rooms..."
$cameraLevel = Run-Game "cameralevel" @("--level=mandacaru", "--fairy=heavy", "--camera-test", "--host") 20000 @("--fixed-fps", "60")
$cameraHub = Run-Game "camerahub" @("--port=$($Port + 1)", "--level=forest", "--fairy=heavy", "--camera-test", "--host") 20000 @("--fixed-fps", "60")
$cameraLevel, $cameraHub | Wait-Process -Timeout 300
Expect "cameralevel" @(@("the painted cave", "the cave's upper room", "the fallen cactus", "the fallen cactus' arm") | ForEach-Object { "Camera test: in $_ the camera stays inside ok" })
Expect "camerahub" @(@("the nook", "the way down to the root hall", "the root hall", "the root hall's crack") | ForEach-Object { "Camera test: in $_ the camera stays inside ok" })

Write-Host "Jump feel (dust, squash, sounds, camera)..."
$juice = Run-Game "juice" @("--level=test", "--fairy=heavy", "--juice-test", "--host") 3600 @("--fixed-fps", "60")
$juice | Wait-Process -Timeout 300
$feel = @("Heavy", "Small", "Swift", "Lantern") | ForEach-Object { "Juice test: $_ takes off and lands with dust ok"; "Juice test: $_'s model squashes and settles ok"; "Juice test: $_'s flight starts with a puff ok"; "Sfx: jump_$($_.ToLower())"; "Sfx: land_$($_.ToLower())"; "Sfx: fly_$($_.ToLower())" }
Expect "juice" ($feel + @("Juice test: Heavy's landing shakes the camera, which settles ok", "Juice test: Swift's dash widens the view, which eases back ok"))

Write-Host "Reported bug regressions..."
$fix = Run-Game "fix" @("--level=test", "--fairy=heavy", "--fix-test", "--host") 3000
$fix | Wait-Process -Timeout 120
Expect "fix" @("Fix test: bot stops at a precipice ok", "Fix test: stone dropped inside a fairy ok", "Fix test: voice buses survive rejoining ok")

Write-Host "Fairy labs..."
$labs = @{
    small = @("mounting the frog", "frog leap", "getting off", "the frog stays there", "caged flower opens the gate")
    swift = @("branch grows while held", "branch withers on release", "air dash")
    lantern = @("clue shows only in the light", "chest stays found", "moth catches the light")
}
foreach ($fairy in $labs.Keys) {
    $run = Run-Game "${fairy}lab" @("--level=${fairy}lab", "--fairy=$fairy", "--lab-test", "--host") 1500
    $run | Wait-Process -Timeout 120
    Expect "${fairy}lab" @($labs[$fairy] | ForEach-Object { "Lab test: $_ ok" })
}

Expect "smalllab" @("Sfx: jump_frog", "Sfx: land_frog")

if ($failures.Count -gt 0) {
    Write-Host "SMOKE TEST FAILED ($($failures.Count)):" -ForegroundColor Red
    $failures | ForEach-Object { Write-Host "  $_" }
    Write-Host "Logs: $logs"
    exit 1
}
Write-Host "SMOKE TEST PASSED" -ForegroundColor Green
