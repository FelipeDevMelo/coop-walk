# CoopWalk (working title)

A cooperative 3D puzzle game for 2 to 4 players, built with **Godot 4.7** and **C#**.

Four fairies, each one a flower of the Brazilian flora, work together to revive their dying enchanted forest. Every area of the forest is a Brazilian biome, and every puzzle needs the group to combine their bodies and flower magic.

> **Status:** early prototype. The core co-op loop, networking, fairy swapping and a first version of all four fairies' mechanics work, and the hub and first area have a first art pass; the remaining areas and final art are still to come. See the [Game Design Document](GDD.md).

## Download

**[Latest Windows build](https://github.com/FelipeDevMelo/coop-walk/releases/tag/latest)**: download `CoopWalk-windows.zip`, extract it and open `CoopWalk.exe`. No install needed. It is rebuilt automatically on every push to `main` (except pushes that only change documentation).

## Inspirations

- **Gameplay:** *Big Walk*, *It Takes Two*, *Split Fiction*
- **Ambience:** *Pan's Labyrinth*, *The Legend of Zelda: Ocarina of Time*

## The fairies

Each fairy pairs a physical identity (body type with a strength and flight trade-off) with the magic of her flower.

| Fairy | Flower | Body | Flower magic | Biome |
|---|---|---|---|---|
| **Heavy** | Cactus (mandacaru) | Big and strong; flies low and briefly | Strength: lifts heavy objects alone (the heaviest with a helper), clings to spine walls, pulls ropes and throws | Caatinga |
| **Small** | Orchid / bromeliad | Tiny; fits through gaps on foot, barely flies | Talks to animals and rides them (a frog so far) | Atlantic Forest |
| **Swift** | Golden trumpet tree (ipe-amarelo) | Fast, long jumps | Grows branches and elevators that last while held; air dash | Cerrado |
| **Lantern** | Victoria water lily | Average body, glows | Light that reveals platforms, clues and chests, and draws moths | Amazon |

## What works today

- **Online co-op over Steam:** friends-only Steam lobbies, invites from the Steam overlay (`F2`) or the friends list, or joining by lobby ID. Traffic goes peer-to-peer through Valve's relay network with a custom Godot multiplayer transport (`SteamPeer`), so nobody opens ports. Development uses Valve's test app 480 (Spacewar).
- **LAN / direct IP co-op for up to 4 players** over ENet, with the host deciding puzzle state.
- **Local split-screen for 2 to 4 players** on one machine, offline: one view, camera and HUD per player, one device each (gamepads, plus keyboard + mouse for player 1 when there are not enough gamepads).
- **Split-screen online:** each machine in an online game can hold several players, up to 4 in all in any mix (2 + 2, 3 + 1...). Choose how many on the Host and Join pages, or add friends mid-game: a gamepad plugged in is offered a place (`Start` accepts), and the pause menu's "Players on this PC" page adds or removes players at any time.
- **Split-screen devices:** the Local co-op page shows which device each player gets and lets them change it; an unplugged gamepad can be plugged back in, and a player without a device joins by pressing a button.
- **Disconnects:** a lost or failed connection returns to the menu with a message, and a Rejoin button brings you back after an unexpected drop.
- **Bots and live swapping:** fairies without a player are bots. Aim at a bot fairy and swap into her at any time; the fairy you leave keeps doing what she was doing (pressing a plate, holding a stone, keeping her light on until her energy slowly runs out). Bots can be told to follow you or wait, and a following bot keeps carrying what she holds. Bots are also companions: they know what each fairy can do but not the solution, so the longer the group is stuck the more they look around, try things and finally act, with a thought bubble over the head; aim at something and press `G` / D-pad right to ask the best-suited bot to help with it, or aim at a bot to call her over. This lets 1 or 2 players handle puzzles designed for 4.
- **Flower magic for all four fairies,** with the host deciding the effects on the world:
  - **Heavy:** carry stones and a boulder together, cling to marked walls with her spines (others can land on her and recharge), hang on a rope to pull it down and hold a gate open, and make a charged throw of stones, or of Small, that breaks jars.
  - **Small:** ride a frog (faster, with a great leap) and, on foot, squeeze through low gaps.
  - **Swift:** grow seeds into elevators and golden marks into branch platforms that last while she holds the magic, plus an air dash.
  - **Lantern:** reveal hidden platforms, wall clues and chests with her light, which also draws moths.
- **Free third-person camera** with keyboard + mouse and gamepad support.
- **Per-fairy movement:** size, speed, jump and limited flight powered by an energy bar that recharges on the ground. Jumping is forgiving: it still works just after leaving a ledge (coyote time) or when pressed just before landing (jump buffer).
- **Level 1, the Mandacaru (in the Caatinga):** from an overlook the fairies see a colossal dead mandacaru with the sprout glowing in its crown; the trail crosses a valley (a coin chest reached on Ipe's seed, a sleeping frog Irupe's light wakes, its tongue breaking a gourd (Jaru's stone does too) and hauling up a rope bridge that Jaru locks with a stone), reaches a sheer rock face (Jaru throws Sumare to one plate, then clings to the spines so Irupe can fly from his head to Ipe's branch and on to the other; giant roots rise as the way up), then a thicket of thorns whose gate needs all four at once, and goes up the cactus, where a stretch of withered thorns grows back once Sumare crosses lily pads lit by Irupe to a flower in an ovenbird's nest. Past the bridge an old, nearly dry mandacaru, cared for by all four fairies (a gourd of water, Ipe's branch, the moth that Irupe's light brings to the flower, a den of thorns for Sumare), gives the fruit that makes Jaru's spines grow: only then can she cling to spiny walls, which the cliff requires and three places seen earlier reward: a hollow high in the Mother Tree, a green grove around a spring shut in by branches (Sumare crawls in, Irupe flies over from Jaru's head, and together they open it) and an upper room of the painted cave, up a chimney. Three optional loops leave the trail: a hollow cactus fallen across the thicket, shut from the near side (a night flower that opens for Sumare only while Irupe shines, a moth that comes for the light, and a root Jaru pulls to open the lid), a cave in the canyon wall, where Irupe's light shows old paintings, a hidden chest and wakes a moth, and tall rocks on the plateau with painted jars, of which only the one shown in the cave holds a chest; each chest gives an ancient seed and a piece of the old painting (planted in its own bed at the Mother Tree, where a new plant grows and the piece appears on a standing stone). The fourth seed opens the ground between those beds: under the Mother Tree is a secret hall with the whole painting, where Irupe's light tells what three stones must show, Jaru's weight turns them, Sumare frees the source and Ipe lifts a friend to the ledge that holds it back; then the tree's water runs for good. Each puzzle solved brings its own stretch of the valley back to life. Checkpoints and respawn; the hub has a small optional warm-up.
- **Proximity voice chat:** microphone capture, mu-law compression and 3D playback from each fairy (louder when close, silent past 30 m), with a pitch shift that gives everyone a small fairy voice. Push-to-talk or open mic. A **Voice settings** page (under Settings in the main and pause menus) picks the microphone and talk mode, sets open-mic sensitivity against a live level meter, and the microphone and friends' volumes; the choices are saved.
- **Settings** in tabs, from the main or pause menu, saved on this machine: video (screen mode, window size, VSync, FPS limit, shadows, anti-aliasing, render scale), audio (game volume and voice chat) camera (sensitivity, inverted axes), controls (rebind keys, mouse buttons and gamepad buttons; hints on screen follow) and game (language: English or Brazilian Portuguese).
- **Main menu and pause menu:** a title screen drawn as a Brazilian cordel woodcut (rebuild its images with `tools/make-title.ps1`), with one page per way to play (local co-op, host online, join online) plus controls and settings pages, and an in-game pause menu (`Esc` / `Start`) with resume, controls, settings, problem report, leave and quit (both confirmed). Everything works with mouse, keyboard or gamepad. Local split-screen really pauses; online the world keeps running for the others while your controls are suspended.
- **Game icon and HUD art:** an original icon (four petal-wings, one per fairy flower, around a fairy light) used for the window and the Windows executable, a flower emblem per fairy (mandacaru, orchid, ipe, water lily), and a quiet HUD (a small fairy emblem in the corner; her name after a swap and flight energy only while it is not full, red when low), a crosshair that turns gold on a swap target, hints that fade, the coins and seeds found so far, the sprout while it is carried, and a microphone icon (also shown above a fairy who is talking). Text in the 3D world shares that look: friends' names (and a bot's, while aimed at) keep a small fixed size on screen, while the hub teaches with pictures carved in its stones, bark and cliffs (the test labs use painted wooden boards) and fairy emblems mark the objects meant for her. The level name appears as a banner on arrival. All drawn as SVG in `Assets/`.
- **Flower-fairy models:** first Blender versions of the four humanoid flower creatures, with simple walk, jump and flight animation.
- **The forest:** the Mother Tree hub with Level 1 (Mandacaru) through the gap in its cliffs, one continuous world at insect scale, with first art ([art direction](docs/ART.md)). Bring the area's sprout back and plant it at the tree to make both bloom.
- **Saved game:** the host's machine saves the group's progress by itself (`user://progress.cfg`): opened ways, chests, planted seeds, Jaru's grown spines and the checkpoint. Before hosting or playing local co-op, the menu offers to continue or start over; whoever joins gets the host's progress. Only the forest is saved, and puzzles left halfway start again.
- **Lobby:** before playing, everyone chooses a fairy on one screen, online and split-screen friends together. The first to confirm has her, a countdown starts once all are ready, and whoever joins later chooses among the fairies left. The ones nobody chose are played by bots.
- **Labs for the other fairies:** the Small, Swift and Lantern labs, one level each with numbered stations for her mechanics.
- **Heavy lab:** a level picked in the menu with twelve numbered situations for the Heavy fairy (cling west, throws in the middle, ropes east).
- **Music:** an original baião theme on the main menu and a lighter version of it in the hub, and a bright major version wherever the land has healed, all looping with cross-fades and following the game volume.
- **A test course** with stations for the magics, a tunnel only Small fits through, and ledges that show flight ceilings.

## Controls

| Action | Keyboard + mouse | Gamepad |
|---|---|---|
| Move | `W A S D` | Left stick |
| Camera (throws go where it looks: higher view, higher throw) | Mouse | Right stick |
| Jump | `Space` | `A` |
| Fly | Press jump again in the air and hold | `A` again and hold |
| Flower magic (hold) | Left mouse button | `RT` |
| Grab / help carry (hold); Heavy next to Small picks her up | `F` | `X` |
| Heavy: cling to a marked wall, hang on a rope (hold) | Left mouse button | `RT` |
| Heavy: charge a throw, release to throw (keep grab held) | Right mouse button | `RB` |
| Small: ride / leave an animal | Left mouse button | `RT` |
| Swift: dash in the air | Right mouse button | `RB` |
| Swap to the bot fairy you aim at | `E` | `Y` |
| Swap to the next free fairy | `Q` | `LB` |
| Aimed bot: follow me / wait here | `C` | `B` |
| All bots follow / all bots wait | `Z` / `V` | D-pad up / down |
| Ask for help (aim at something, or at a bot) | `G` | D-pad right |
| Push to talk (hold) | `T` | Left stick click |
| Toggle open mic | `M` | D-pad left |
| Invite Steam friends | `F2` | Back / View |
| Pause menu (frees the mouse) | `Esc` | Start / Menu |
| Send a problem report (logs) | `F9` | - |

## Running the project

**Requirements**

- [Godot 4.7, .NET edition](https://godotengine.org/download)
- [.NET SDK 8](https://dotnet.microsoft.com/download)
- For online play: the Steam client running and signed in (each player needs their own Steam account). `steam_api64.dll` (Steamworks SDK 1.60, redistributable) is included in the project root.

**Playing online over Steam**

1. Open Steam. The menu shows "Steam: signed in as ...".
2. The host opens **Host online game** and clicks **Host on Steam (friends only)**, then presses `F2` in game to invite friends. With the Steam overlay it opens the invite dialog; started from the plain `.exe` (no overlay) it invites the friends who are in the game right now. The lobby ID is also copied to the clipboard.
3. Friends accept the invite, use "Join Game" in the Steam friends list, or open **Join online game**, paste the lobby ID and click **Join Steam lobby ID**.

**Steps**

1. Open the project folder in the Godot editor.
2. Build the C# solution (`Alt+B`, or the hammer icon).
3. Press `F5`. Then choose **Local co-op**, **Host online game** (Steam, or LAN / direct IP) or **Join online game** (default IP `127.0.0.1`). The default level is the forest; next, everyone chooses a fairy in the lobby.

**Playtest tooling**

- **Self-update:** release builds check the `latest` release at startup. When a newer commit exists it downloads the zip, replaces the install folder and relaunches by itself (the menu shows the progress). If an automatic attempt already failed for that build, the menu shows an **Update and restart** button instead, so it never loops. Local and editor builds never update.
- **Problem reports:** `F9` (or the menu button) opens a form with a screenshot of the game and a text field for what happened. Sending it zips the text, the screenshot, the Godot logs and a small info file (build, OS, GPU, Steam state). With a `REPORT_WEBHOOK_URL` repository secret (a Discord webhook) the build uploads it, showing the text and the picture in the channel; without one it saves the zip under the game's user folder and opens it. The log also records window focus, minimize, restore and close events, and is written line by line so it survives a force-close.
- **Version check:** a release build refuses to let in a client on a different release build. If that client is the outdated one it updates and restarts by itself (the player joins again); if the host is the outdated one, the client is told to ask the host to update. Dev builds (editor, local) are always let through.
- **Discord (optional):** three channel webhooks stored as repository secrets feed a Discord server: `REPORT_WEBHOOK_URL` (player reports from `F9`, written into `report_endpoint.txt` of each build), `BUILDS_WEBHOOK_URL` (an announcement after every published build, from `release.yml`) and `ROADMAP_WEBHOOK_URL` (new roadmap changelog entries, or the current focus on demand, from `.github/workflows/discord-roadmap.yml`). Without a secret the matching step is skipped. The report webhook ends up in the public zip, so use a private channel and rotate the webhook if it is abused.
- Logs are always written to `%APPDATA%\Godot\app_userdata\CoopWalk\logs`.

**Builds**

- **Automatic:** the GitHub Actions workflow (`.github/workflows/release.yml`) runs the smoke test on every push to `main` (`test.yml`) and, only if it passes, exports the Windows build and publishes it as the `latest` pre-release.
- **Local:** with the Godot 4.7.2 .NET export templates installed (Editor > Manage Export Templates), run `powershell -ExecutionPolicy Bypass -File tools/build.ps1`. It writes `build/CoopWalk-windows.zip` (the `build/` folder is ignored by git).

**Testing multiplayer on one machine**

These arguments work in the editor and debug builds only; release builds leave them out.
Use *Debug > Customize Run Instances*, enable multiple instances and give each one launch arguments:

| Argument | Effect |
|---|---|
| `--host` | Host a game on start |
| `--level=forest` / `mandacaru` / `test` / `heavylab` / `smalllab` / `swiftlab` / `lanternlab` / `stylelab` | Pick the level to host |
| `--split=2` / `3` / `4` | Start local split-screen with that many players |
| `--join=127.0.0.1` | Join a game on start |
| `--fairy=heavy` / `small` / `swift` / `lantern` | Pick the starting fairy |
| `--auto-swap[=seconds]` | Swap to the next free fairy after a delay (default 1 s; for automated tests) |
| `--press=magic` / `grab` / `a,b` | Hold input actions one second after spawning (for automated tests) |
| `--cliff-gate-test` | (`mandacaru`, hosting, `--fairy=lantern`) Play the cliff and gate puzzles with three bots, and check the shortcuts that must not exist |
| `--pillar-test` | (`mandacaru` or `forest`, hosting) No fairy can fly onto the valley's chest pillar from anywhere around it |
| `--fallen-test` | (`mandacaru`, hosting, `--fairy=heavy`) The fallen cactus: shut from the south, its flower, moth, chest and lid |
| `--progress-test` | (`forest`, hosting) The saved game: what comes back after loading again, a finished area, starting over, a damaged file |
| `--progress=<file>` | Load and save the group's progress in that file. Sessions started from the command line otherwise do neither, so tests never touch your saved game |
| `--root-test` | (`forest`, hosting, `--fairy=heavy`) The hall under the Mother Tree: opens with the fourth seed, the way down and back for everyone, the bots, each fairy's part, the water |
| `--return-test` | (`mandacaru`, hosting, `--fairy=heavy`) The spring and the cave's upper room: closed to everyone before Jaru can cling, open after |
| `--fruit-test` | (`mandacaru`, hosting, `--fairy=heavy`) The old mandacaru's fruit, step by step, and Jaru clinging only after it |
| `--bridge-test` | (`mandacaru`, hosting, `--fairy=heavy`) The valley's rope bridge: hangs clear of the rock, falls loose, dips under weight, and every fairy walks it |
| `--flower-test` | (`mandacaru`, hosting, `--fairy=swift` or `heavy`) Bots understand a request at the old mandacaru's golden mark or flower |
| `--gourd-test` | (`mandacaru`, hosting, `--fairy=heavy`) The valley's gourd, aimed at through the crosshair: Jaru's stone and the frog's tongue break it |
| `--cave-test`, `--jars-test` | (`mandacaru`, hosting, `--fairy=heavy`) Play the two optional loops of Level 1 |
| `--nest-test` | (`mandacaru`, hosting, `--fairy=lantern`) Play the first puzzle of the colossus' climb with Sumare as a bot |
| `--solved` | Every door open and the bridge locked: to look at the world after its puzzles (e.g. with `--photo`) |
| `--log-positions` | The host prints every fairy's position every two seconds |
| `--fake-build=<x>` | Pretend to be release build x (tests the version check when joining) |
| `--host-steam` / `--invite-test` | Host on Steam (Steam client must be running); with `--invite-test`, press the `F2` invite once the lobby exists. Manual check, not in the smoke test |
| `--report-form` | Open the report form once a level is loaded (with `--photo`: check its look) |
| `--report` | Send a problem report two seconds after start (saved locally unless the build has an upload address) |
| `--photo=<file.png>` | Windowed only: photograph the four fairies from the front (or the split-screen, or the main menu when no session starts), save, quit |
| `--pause` | Open the pause menu once a level is loaded |
| `--ui-tour=<folder>` | Windowed only: screenshot every page of the main menu, or with `--host` the HUD and the pause menu |
| `--menu-pointer-test` | (main menu) mouse and keyboard take turns, and only one line is ever marked |
| `--nav-test` | (test course) check that the bot map routes around the wall |
| `--bots-test` | (Heavy lab as Swift, or Level 1 as Lantern, hosting) bot companions: they solve Level 1's valley and answer help requests |
| `--mechanics-test` | Check jump timings and other fairy mechanics with scripted inputs |
| `--fix-test` | (test course, hosting) replay reported bugs: a bot at a precipice, a stone dropped inside a fairy, voice after rejoining |
| `--voice-tone` | Send a 440 Hz test tone as voice instead of the microphone |
| `--heavy-test` | On the test course, hosting as Heavy: act out cling, rope and throws and log the outcomes |
| `--lab-test` | In the Small, Swift or Lantern lab, as that fairy: act out her mechanics and log the outcomes |
| `--camera-test` | Hosting `mandacaru` or `forest`: check that in closed rooms no wall comes between a fairy and the camera |
| `--settings-test` | Hosting: check camera inversion, volume, graphics options and that settings save and load (uses its own files) |
| `--couch=<1..4>` | With `--host` or `--join`: how many players share this screen |
| `--port=<n>` | Host or join on another LAN port, to test beside another running session |
| `--couch-test` | On the test course, with `--host`, or `--join` and `--couch=2`: friends joining, playing, leaving and coming back on a shared screen online, with fake gamepads |
| `--device-test` | With `--split=4`: check device assignment, joining, unplugging and plugging back with fake gamepads |
| `--quit-with-client` | Hosting: quit four seconds after a client connects |
| `--rejoin-test` | Joining: press Rejoin once disconnected |
| `--view=x,y,z,tx,ty,tz` / `--bloom` | With `--photo`, place the camera; `--bloom` shows the level restored |
| `--lobby` | Choose fairies in the lobby, as players do; without it a session started from the command line skips it |
| `--lobby-test` | With `--lobby`, on the test course: choosing fairies, the countdown and joining later, with fake gamepads (`--split=2`, `--host`, or `--join` and `--couch=2`) |
| `--checkpoint-test` | In the forest, hosting: reach a checkpoint and walk back, so a client joining later must get it from the host |
| `--hub-test` | In the forest, hosting: collect the sprout and the four ancient seeds and plant them at the Mother Tree, then reach the hollow in its trunk |

The game also runs headless, which is how the networking is smoke-tested:

```
godot --headless --path . -- --fairy=small --host
godot --headless --path . -- --fairy=heavy --join=127.0.0.1
```

## Project structure

The game is split into small systems wired together by a composition root (`Scripts/Core/Game.cs`).
The host is authoritative: clients send requests, the host validates them and replicates the result.
Where new code goes, and the rules that keep it from sprawling: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

```
Main.tscn                Entry scene (runs Core/Game.cs)
Assets/                  2D art as SVG (game icon + icon.ico for the .exe, fairy emblems, HUD icons)
                         and 3D models (Models/)
Levels/                  Level scenes, built with CSG blocks and puzzle element nodes
Scripts/
  Core/                  Game (composition root), LocalPlayers (local players, split-screen views),
                         LobbyPlayers (choosing fairies at this machine), settings
  Networking/            SessionManager (LAN, Steam, split-screen sessions), Lobby, level sync gating
    Steam/               Steamworks init, lobbies and invites; Godot transport over Steam
  Fairies/               FairyCharacter (movement, magic input, sync), flight, special moves, stats, models,
                         FairyRoster (who controls which fairy, swaps, bot orders), player names
  Bots/                  Bot companions: navigation and steering, the oracle (affordances, hints), each bot's
                         mind and ideas, one task per way of acting, help requests, thought bubbles
  Magic/                 Magic simulation, carrying heavy objects, Heavy's throws and ropes
  Levels/                Level root, level catalog and loading, the forest hub and Level 1 (Mandacaru/)
    Labs/                Code-built test course, mechanics playgrounds and style lab
    Elements/            Puzzle elements: plates, doors, checkpoints, sprout and planting spot,
                         seeds, branches, hidden platforms, clues, chests, moths, mounts, flower switch,
                         cling walls, pull ropes, jars
    Art/                 Environment kit, hub dressing, atmosphere, carvings, wooden signs
  Controls/              Input map and per-player devices
  Camera/                Camera, HUD and swap targeting
  Audio/                 Proximity voice chat and music
  UI/                    Main menu, lobby screen (Lobby/), pause menu, settings, report form, shared theme
  Diagnostics/           Build info, problem reports, window log
  Updates/               Self-update
  Debugging/             Command-line test shortcuts and scripted tests (not in release builds)
tools/
  smoke-test.ps1         Builds and runs headless sessions and scripted tests, checking the logs
  art/                   Blender scripts that generate the models
  make_music.py          Synthesizes the music in Assets/Music
  build.ps1              Local Windows build and zip
  release/               Files shipped with every build (HOW_TO_PLAY.txt)
.github/workflows/       Automatic build and release, Discord roadmap posts
docs/                    Architecture and art direction notes
GDD.md                   Game Design Document
ROADMAP.md               Workstreams, status and changelog
```

## Roadmap

Current focus: **online play over Steam and proximity voice chat.**

| Milestone | Status |
|---|---|
| Prototype: walking, LAN co-op, first puzzle | ✅ |
| Fairies and magic: camera, four fairies, bots and swapping, all flower magic | ✅ |
| Bots and design lock | ✅ |
| Vertical slice: hub + one biome area | 🟡 |
| Online play and proximity voice | 🟡 |
| Content, polish, language option | ⬜ |

The full plan, with every workstream and its status, is in [ROADMAP.md](ROADMAP.md).
