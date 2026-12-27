# Roadmap

Living plan for the project: where we are, what we attack next, and the state of every workstream.
Design decisions and open questions live in the [Game Design Document](GDD.md).

**Legend:** ✅ Done · 🟡 In progress · ⬜ Not started · 🧊 Later

---

## Current focus

**Milestone 4: Vertical slice — level design and feel.** The look is in place (all four fairies and every
asset cel-shaded, the hub green and joined to Level 1); next session starts on how it plays:

1. **Level design of Level 1 (Mandacaru):** playtest the valley, the cliff and the thorn gate, then design together
   the plateau and the climb up the colossus (existing mechanics only), and a way home from the colossus to
   the hub now that the old gully shortcut is gone.
2. **Physics and feel:** tune jump heights and arcs, flight energy and limits per fairy, throw strength and
   charge, the air dash, landing and coyote time, so each fairy feels distinct and every gap reads as fair.
3. **Mechanics refinement:** Ipe's growing magic (energy to hold a plant while the group crosses), Sumare's
   riding and the frog's tongue, Irupe's light and the moth, Jaru's lift, cling and rope; what bots do in each.
4. Then: playtest Level 1 online (Steam) with friends.

Done in Milestone 5: proximity voice chat, Steam online play (lobbies, invites, transport), retested 2026-12-03.

---

## Milestones

| # | Milestone | Status | Goal |
|---|---|---|---|
| 1 | Prototype | ✅ | Walk, LAN co-op, one two-player puzzle |
| 2 | Fairies and magic | ✅ | Third-person camera, four fairies, bots and swapping, first version of all flower magic |
| 3 | Bots and design lock | ✅ | Bots follow the group; main design questions closed (story parked for later) |
| 4 | Vertical slice | 🟡 | ~~hub greybox~~ ✅, ~~Level 1 joined to the hub~~ ✅, ~~cel-shaded fairies and assets~~ ✅; level design, physics and mechanics tuning, playtests |
| 5 | Online and voice | 🟡 | ~~Proximity voice chat~~ ✅; play over the internet with Steam |
| 6 | Content | ⬜ | Remaining biome areas, final area, secret area |
| 7 | Polish and release | 🧊 | Menus, settings, language option, performance, builds, trailer |

---

## Workstreams

### 1. Game design 🟡
- ✅ Vision, pillars, tone, camera, structure, player count ([GDD](GDD.md))
- ✅ Fairies: body + Brazilian flower magic + biome
- ✅ Story premise: the forest is dying; sprouts planted in the hub make it bloom again
- ✅ Controls and swapping rules
- ✅ Final area: Pantanal; secret area: Pampa
- ✅ Checkpoints only in the hub and at opened shortcuts; only the fairy who fell respawns
- ✅ Parked magic drains slowly (0.15/s)
- ⬜ **Next:** why the forest is dying, and the ending
- ⬜ Signature flowers of the Pantanal and Pampa areas
- ⬜ Exact numbers: carry weight, flight, energy, magic ranges

### 2. Core gameplay (movement and camera) ✅
- ✅ Free third-person camera that stays inside closed rooms
- ✅ Keyboard + mouse and gamepad
- ✅ Jump and limited flight with an energy bar
- ✅ Forgiving jump: coyote time (0.12 s) and jump buffering (0.15 s); playtest the values
- 🧊 Later: animations

### 3. Fairies and magic 🟡
- ✅ Four fairies with size, speed, jump, flight and strength
- ✅ Heavy: strength, carrying objects together
- ✅ Small: firefly swarm through walls
- ✅ Swift: seeds that grow into climbable plants
- ✅ Lantern: light that reveals hidden platforms; they linger 1.5 s and blink before vanishing
- 🟡 **Next:** implement the fairy mechanics redesign ([GDD](GDD.md) 3.10), one test station per mechanic first
- ✅ Jaru (Heavy), first version: cling to marked surfaces, pull ropes (open gates), charged throw (objects and Sumare), breakable jars, test stations and automatic test; playtest the feel
- 🟡 Sumare (Small): swarm replaced by the frog mount, flight shortened; other animals later
- ✅ Ipe (Swift), first version: wall branches and ground elevators held while she stands still; air dash
- ✅ Irupe (Lantern), first version: wall clues, chests that stay revealed, a moth drawn to the light
- 🟡 Caatinga no longer relies on the swarm or Small's long flight; test course stations still to rework
- ⬜ Playtest and tune values
- ⬜ Ability unlocks (Metroidvania style): shared group progress, starting kit and unlock list per fairy
- ✅ Parked magic on bots drains slowly and runs out

### 4. Bots and swapping ✅ (first version)
- ✅ Bot fairies, live swapping (aim or cycle), host-validated
- ✅ Parked bots keep pressing plates, holding objects and keeping magic on
- ✅ Bots follow the group (straight-line steering, hop over walls, catch-up teleport)
- ✅ Bots help carry: a following bot keeps carrying what she holds
- ✅ Commands: aimed bot follow/wait, all bots follow/wait
- ✅ Pathfinding: a navigation map baked at runtime from the level's `nav_geometry` group; bots walk around walls; closed doors are cut out of it and it is re-baked when one opens or closes
- ✅ Bot companions (first version): two brains. An oracle knows every affordance in the level (plates, ropes, jars, stones, seeds, golden marks, hidden platforms, spiny walls, the frog, the caged flower) and which door each opens; each bot's own mind only gets hints as the group stays stuck: 0-15 s she looks around, 15-45 s she tries things near her (often the wrong jar), 45-90 s she goes for what matters, then acts directly. Bots stand on plates, hang on ropes, throw stones or Small at jars and onto plates, grow seeds and branches, light hidden platforms, cling, ride the frog, fly up to ledges by a perch, help carry a boulder, take a friend's place on a plate and show what they think in a bubble over the head
- ✅ "Help here" (`G` / D-pad right): aim at an element and the best free bot works it out with her own abilities; aim at a bot and she comes over and looks for something to do
- ✅ Affordances are one line per element type in `AffordanceCatalog`, so new elements (the frog tongue, the broken bridge) plug in
- ✅ Level 1 pieces taught to the bots: the sleeping frog, the frog tongue on the bridge and the gourd, the stone on the bridge end, and riding a seed up to the coin chest
- ⬜ **Next:** playtest the pacing and the help button solo, in the Caatinga and in Level 1
- 🧊 Bots creeping along spiny walls across pits on their own (they still catch up by teleport)

### 5. Puzzles and level design 🟡
- ✅ Two-plate door puzzle
- ✅ One test station per magic
- ✅ Chained puzzles in the Caatinga: stone on a plate, boulder step, light bridge, all-together gate, seed elevator to the sprout
- ✅ Editor-ready puzzle nodes: plates (fairy or stone-only), doors with trigger lists, checkpoints, sprout
- ✅ Caatinga second version: five beats around Jaru, with an automatic test of her throws, creeping and rope
- 🟡 Level 1 (Mandacaru), first pass: layout and art walkable from the overlook to the sprout in the colossal cactus; its puzzles are not built yet
- 🟡 Level 1 valley, a tutorial in disguise: a coin chest reached on Ipe's lift, a pond with a sleeping saddled frog woken by Irupe's light, a gourd that the frog's tongue or Jaru's stone breaks, and the canyon bridge (tongue hauls it up, Jaru's stone locks it)
- 🟡 Level 1 cliff and thorn gate: built and solved by bots (`--cliff-gate-test`); to playtest with people. Each solved puzzle heals its stretch
- 🟡 The climb up the colossus in three sections: the first built (`--nest-test`), two to design
- ✅ Every fairy climbs the cliff's root stair and the colossus with plain jumps (`--climb-test`); Level 1's checkpoints wait for the bridge to be locked
- ✅ Decided: Jaru cannot jump or fly while holding Sumare (like a carried stone), which closes the throw over the canyon. Optional shortcuts are welcome, but the valley's chest is for Ipe's lift: no fairy flies onto its pillar (`--pillar-test`)
- ✅ The trail, the canyon fall and the stones hold inside the forest (`--forest-walk-test`); Level 1 tests that run it alone do not cover the world as played
- ⬜ **Next (next session):** playtest the valley, the cliff and the thorn gate, then design the plateau and the climb; tune physics and mechanics
- ⬜ Puzzles that scale from 2 to 4 players
- ⬜ Puzzle design document per area

### 6. World, hub and biomes 🟡
- ✅ First biome area greybox: Caatinga (`Levels/Caatinga.tscn`), blooms green when its sprout is collected (retired 2026-12-17)
- ✅ Level loading over the network, checkpoints and per-fairy respawn
- ✅ Greybox of the central hub (Mother Tree clearing), connected to the Caatinga
- ✅ Hub as the lobby, first part: flower circle and root gate (retired 2026-12-26 for the lobby screen)
- ✅ Hub lobby, second part: player names over the fairies, fairy pickers removed from the menus
- ✅ Caatinga reworked around the new mechanics, with Jaru as its lead; hub warm-up
- ✅ Level 1 (Mandacaru) is the official first level, joined to the hub in one continuous world
- ✅ The hub is green (the blight has not reached it): its own palette, a lawn with a worn trail
- ⬜ **Next:** a way home from the colossus to the hub (the old gully shortcut went with the Caatinga)
- 🟡 Sprout planting and the hub blooming as progress (first version, one sprout)
- ⬜ Shortcuts and doors that open from the inside
- 🧊 Remaining biomes, final and secret areas

### 7. Networking ✅ (LAN) / ⬜ (online)
- ✅ ENet LAN co-op, up to 4 players, host-authoritative world
- ✅ Replicated fairy input, magic and world effects
- ✅ Steam transport: `SteamPeer` (Godot MultiplayerPeerExtension over ISteamNetworkingMessages, relay, no port forwarding)
- ✅ Steam lobbies (friends-only), overlay invites, friends-list "Join Game", join by lobby ID
- 🟡 Tested between three Steam accounts: online play and voice work; fixed a handshake bug that hid earlier clients from later ones; retest with 3+ players needed
- ✅ `F2` invite works without the Steam overlay (invites friends who are in the game); retest with friends
- ⬜ **Next:** retest the level-load fix and `F2` with friends
- 🟡 Disconnect handling with a message and a Rejoin button; verified on LAN, to be tried on Steam
- ⬜ Lobby browser, own Steam app ID (instead of test app 480)
- ✅ Authority handoff on swap/disconnect: fairy state packets carry an ownership epoch, so late ones from the old owner are dropped
- ✅ Local split-screen co-op for 2 to 4 players (per-player viewports, cameras, HUD and device input)
- 🟡 Split-screen: device picker and gamepad hot-plug done, to be tried with real gamepads
- 🟡 Split-screen combined with online: up to 4 players in any mix of machines, friends joining and leaving mid-game; verified on LAN with fake gamepads, to be tried on Steam with real ones
- ⬜ Host migration or graceful host-leave

### 8. Proximity voice chat 🟡
- ✅ Own implementation over the game network (works with ENet and Steam)
- ✅ Distance-based volume and 3D positioning from each fairy; listener on the player's fairy
- ✅ Push-to-talk and open mic with voice activation; talking marker
- ✅ Fairy voices: pitched-up incoming voices
- ⬜ **Next:** test with real microphones online
- 🧊 Opus compression, per-player volume and mute, noise gate tuning

### 9. Art and visuals 🟡
- ✅ Fairy character style chosen: humanoid flower creatures (bloom head, petal dress, leaf arms, wings)
- ✅ Placeholder fairy models built from primitives
- ✅ Art direction ([docs/ART.md](docs/ART.md)), approved on a style test level (`--level=stylelab`)
- ✅ Cel-shaded characters: all four fairies (rigged models, toon shader with outlines, animations for each one's states)
- ✅ Cel-shaded world: every kit asset rebuilt (`tools/art/make_kit.py`), game objects outlined, code-built scenery converted at load (`ToonWorld`)
- ✅ Jump juice: dust, squash and stretch, per-fairy movement sounds, camera shake and dash FOV
- ⬜ Polish: the test labs with their wooden signs are still simple shapes
- ⬜ Lighting and post-processing for the mysterious mood
- ⬜ VFX: swarm, growth, light reveal, blooming (jump dust done)

### 10. Audio 🟡
- 🟡 Ambience per biome: first Caatinga loop (wind, cicadas, birds), louder since the last playtest; other areas to come
- 🟡 Magic and interaction sounds: first synthesized set (`tools/make_sfx.py`); to be heard and tuned in game
- 🟡 Music direction: Northeastern Brazilian sound (viola, pife, rabeca, zabumba); menu, hub and healed-land themes in; to be heard and tuned in game

### 11. UI and UX 🟡
- ✅ Placeholder menu (fairy pick, host, join) and HUD (energy, hints, swap target)
- ✅ Main menu (local co-op, host, join, controls) and pause menu, with gamepad navigation
- ✅ Game icon, fairy emblems and a styled HUD (fairy card, energy, crosshair, hint chips, mic)
- ✅ Styled 3D labels: fixed-size tags, hint signs that fade with distance, level name banner
- ✅ Lobby screen to choose fairies before playing: split-screen, online and joining later
- ⬜ Playtest the lobby with real gamepads and on Steam, with voice
- 🧊 Swapping fairies between players during the game
- 🟡 Settings in tabs: video (screen, window size, VSync, FPS limit, shadows, anti-aliasing, render scale), audio, camera, key rebinding and language done
- ✅ One look for every menu and the HUD: the title screen's cordel woodcut (ink on paper), with new fairy emblems
- ✅ Language option: English (base) and Brazilian Portuguese; test labs stay in English

### 12. Story and narrative ⬜
- ✅ Premise and environmental storytelling approach
- ⬜ Lore bible: the forest, the fairies, why it is dying
- ⬜ Environmental story beats per area
- ⬜ Ending

### 13. Tech and infrastructure 🟡
- ✅ Git repository, English-only codebase
- ✅ Headless multi-instance smoke tests with launch arguments
- ✅ Windows export preset and a first shareable build (zip with instructions)
- ✅ Automatic builds: GitHub Actions publishes the Windows build as the `latest` release on every push; `tools/build.ps1` for local builds
- ✅ Levels as editor scenes; the old playground kept as a code-built test course
- ✅ Code restructured into modules (Core, Networking, Fairies, Bots, Magic, Levels, Controls, Camera, Audio, UI, Debugging); `Main.cs` split into small systems
- ✅ `tools/smoke-test.ps1`: automatic headless check of LAN and split-screen sessions
- ✅ `--photo` shortcut to screenshot the fairy models
- ✅ Discord integration (workflows): build announcements and roadmap posts; reports channel for `F9`. Uses the three webhook secrets (`REPORT_`, `BUILDS_`, `ROADMAP_WEBHOOK_URL`)
- ✅ Playtest tooling: log files, `F9` problem report (upload to a webhook or save a zip), self-update from the `latest` release, build stamp (`version.txt`)
- ✅ The host refuses clients on a different release build (the client is told to update)
- ✅ Report destination: a Discord channel (`REPORT_WEBHOOK_URL` secret)
- ⬜ Check a report with description and screenshot arriving in Discord from a release build
- ✅ CI: GitHub Actions runs the smoke test on Windows and releases only if it passes
- ✅ The smoke test also runs on Linux and macOS (PowerShell 7 and the Godot .NET binary in `$env:GODOT`)

### 14. Portfolio 🟡
- ✅ README
- ⬜ Screenshots and a GIF once there is real art
- ⬜ Devlog or short gameplay video
- 🧊 Trailer, store/itch.io page

---

## Changelog

- **2026-12-27:** Fixes from a playtest of Level 1. (1) **Collectibles** show on the HUD: coins and seeds found so far, with a pop when one is picked up, and the sprout while it is carried. (2) **The frog** stays where Sumare gets off instead of going home, and comes back by itself only when it would be lost. With its tongue stuck she can walk, and walking away pulls; the gourd leans toward her. (3) **The rope bridge** is ropes and planks now (`RopeDeck`): it hangs over the rock, dips and tilts under each fairy, bounces and falls loose; a plank landing keeps its end out of the ground (`--bridge-test`). (4) **Sound:** the Caatinga's ambience is louder, the frog leaps and lands with sounds of its own, Sumare and Irupe land without a bell, and healed land has its own music. (5) **Bots** understand a request at the old mandacaru's golden mark or flower: Jaru sees to the gourd if it was forgotten, Irupe climbs Ipe's branch and lights the flower (`--flower-test`). (6) The painted hand by the ledge became the figure of someone above a stair down to a lit cave.
- **2026-12-26:** New **lobby**: everyone chooses a fairy on one screen before the game starts, instead of swapping in the hub. The fairies wait dried out in the night and bloom when chosen. The first to confirm has her, a countdown runs once all are ready, friends sharing a screen choose together (also online), and whoever joins later picks among the fairies left. Voice chat works there too. The hub's flower circle and roots are gone, so the way north is always open.
- **2026-12-26:** In closed rooms the camera no longer ends up outside the walls (reported from a split-screen game in the painted cave). The spring arm did not look at the way up over the fairy's head, worked a frame late when the view turned, and ignored a wall it already touched. `CameraBoom` replaces it: checked up, back and in a straight line to the head, for every picture drawn. Close to a wall the camera comes down so the fairy stays in the picture, and with no room at all only that view leaves her out. The fallen cactus' ceiling now follows its round trunk, and its thorns and the nook's boulders no longer reach inside. New `--camera-test` looks all around in the eight closed rooms.
- **2026-12-26:** The moths are real moths now, instead of a purple ball with two boards. The one that hunts Irupe's light is a black witch moth, the "mariposa-bruxa" of Brazilian folklore: plum wings with pale zigzags and burning eyespots, feathered antennae and a heavy ruff; on the hunt it beats faster and its eyes light up. The one that pollinates the old mandacaru is a sand and pink hawkmoth, a real visitor of cactus flowers, which hovers over the flower and uncurls its long tongue to drink. They turn to where they fly; how they hunt has not changed.
- **2026-12-26:** Closed a shortcut in Level 1's valley: Ipe and Irupe could fly from the overlook slope straight onto the chest pillar. The pillar, its chest and its seed moved to the flat ground by the pond, and it is 17 m tall instead of 15. New `--pillar-test` works out every fairy's best flight from all the ground around it, on both sides of the canyon. The scenery along the level shifted a little with it.
- **2026-12-26:** Fixed the valley's gourd, which nothing could break. It had no body, so the crosshair saw through it and the frog's tongue never caught it, and thrown things ignored it. Now the tongue sticks to it and pulls it until it breaks, and Jaru's stone (or a thrown Sumare) breaks it too; it is whole again the next time the level loads. The crosshair also shows at full strength while riding the frog. New `--gourd-test`, which aims like a player.
- **2026-12-26:** Fixed Jaru getting locked in the hub's rope nook: she could let go of the rope, run in before the gate closed, and nobody else can pull it. The gate now stays open while she is in the nook or its doorway and closes once she is out (also in the Heavy lab). `--hub-test` covers it.
- **2026-12-26:** Fixed menus marking two choices at once, one for the mouse and one for the keyboard or gamepad. The focus now follows the mouse, and a mouse left lying over a button marks nothing while you use the keyboard or a gamepad.
- **2026-12-26:** The chest in the hub's nook is no longer empty. It only ever appeared in Irupe's light and could not be opened; now it opens at a touch and gives a coin, counted with the others and saved. Bots know to light the nook and open it.
- **2026-12-26:** Split-screen now works online: every machine in a game can hold several players, up to 4 in all (2 + 2, 3 + 1...), hosting or joining. Plugging in a gamepad mid-game offers a place, and `Start` on it splits the screen; the pause menu's new "Players on this PC" page adds or removes players at any time. A full game now says so instead of leaving a fifth player without a fairy. Also fixed: offline, Sumare did not fly when thrown if player 2, 3 or 4 was playing her.
- **2026-12-26:** Fixed the fairies and the stones glowing white in the hub. In the toon shader a lamp's half-lit band never faded with distance on characters and props, so every lamp nearby added about a third of its full energy even where it hardly reached; the root hall's strong lamps, right under the hub, made it blinding. Lamps now fade with distance on everything; sunlight looks as before.
- **2026-12-25:** Level 1's secret, the **root hall** under the Mother Tree. A vein of root runs from each ancient seed's bed and lights with it; the fourth opens the ground. Below: three painted stones (Irupe's light tells the figure, Jaru's weight on a rope turns them) open a crack where only Sumare gets to the source, and Ipe's plant lifts a friend to the plate on the ledge; then the water runs for good, in the hall and in the roots above. Saved like the rest. Bots walk down too, leave the hall alone until it is open, and a bot Jaru lets go of the rope at the right painting. New `--root-test`. Fixed: rocks of the level's scenery no longer stick out of the hub's ground.
- **2026-12-25:** The hub's wooden signs became wordless carvings in the woodcut style: flat stones on the ground for swapping, throwing, the rope and the gathering circle, the sprout on the Mother Tree's trunk and a mandacaru on the cliffs beside the way out. Their grooves light up in gold when a player comes near. `--forest-tour` photographs each one.
- **2026-12-25:** A quieter HUD: the fairy card is now a small emblem in the corner; her name shows after a swap and flight energy only while it is not full. Hints moved from the middle of the screen to one line at the bottom that fades after a few seconds; the line of bot shortcuts is gone (see Controls) and the status shows only while connecting or paused, and banners are smaller. Far less floating text: friends show only their name, bots only while aimed at, fairies played at this screen nothing (status and flower names are gone, and so is the frog's label); hints name only the device in use, and each fairy's magic tip shows once after a swap.
- **2026-12-25:** The whole interface now follows the title screen's cordel woodcut. The main menu's pages lie on a framed sheet of paper over the art, and the pause menu, settings, report form and HUD use the same ink, paper and hand-cut frames; the four fairy emblems are redrawn to match. In small windows the pause menu's controls table scrolls, long hints wrap; up and down on a gamepad scroll pages that have nothing more to select. The hub's wooden signs no longer lose the tops of their letters. New `--ui-tour=<folder>` photographs every page.
- **2026-12-24:** First puzzle of the climb up the colossus, for Irupe and Sumare: twelve steps are withered into the trunk; beside them, lily pads that only exist in Irupe's light lead to an ovenbird's nest on a broken cactus, where only Sumare fits, and its flower grows the steps back for good (checkpoint and healing there too). Jaru throwing Sumare across is a welcome second way. Bots now have a map of the whole climb and walk it (before, they only caught up by teleport), and go straight through a low gap instead of round it. The colossus' crown has a visible floor. New `--nest-test`; it and `--cliff-gate-test` run in `tools/smoke-test.ps1`. Known: rarely, the engine reports the voice chat's microphone stream as leaked on exit (it did before this too), which the smoke test counts as an error.
- **2026-12-23:** Level 1's second half begins to fill up. (1) **Cliff puzzle:** a sheer face of weathered rock crosses the valley; two plates on its edge (Jaru throws Sumare to one; Irupe reaches the other from clinging Jaru's head and Ipe's branch) raise a climb of giant roots, for good. (2) **Thorn gate:** all four at once (Sumare pollinates a flower inside a hollow stump, Jaru hangs on a rope, Ipe grows a branch, Irupe flies from it into a termite mound). (3) **Healing in stages:** each solved puzzle spreads color and flowers over its stretch and lightens the sky. (4) **Grown shapes** (`Organic`): roots, thorns, stumps, termite mounds and layered rock instead of boxes, also for the valley's pillar, log and gourd tree, and the climb up the colossus (thorns held by coiled vines, same steps as before). The colossus was drawn inside out; fixed. New checkpoints after both puzzles. Fixed: a plate can be too stiff for Small (she could be thrown past the climb); bots stuck on a perch jump down; the bot Jaru stood too far from the wall to cling; an abort when quitting split-screen (ray queries left to the garbage collector). New `--cliff-gate-test` and `--solved`.
- **2026-12-20:** Bug review. (1) **Level 1 was unplayable in the real game:** the fall that sends a fairy back to a checkpoint was a fixed height (-12), but in the forest Level 1 hangs 26 m under the hub, so a fairy was sent back to the hub as soon as she walked past 26 m of the trail, and the valley's stones fell and "returned" every frame (thousands of log lines). Each level now declares its `FallLimit` (the forest's is moved with Level 1), and the new `--forest-walk-test` checks the trail, the canyon fall and the stones inside the forest; every earlier Level 1 test ran the level alone, which hid it. (2) The jump dust, sounds and squash of remote fairies read the ground with a short ray instead of vertical motion (running up a slope looked like a jump on every client), reusing one query object: a new one every frame left thousands of leaked objects and an abort when a client quit. (3) New setting "Camera shake and speed effect" (Camera tab, on by default) for players who find them uncomfortable. (4) The host now rejects a grab request for an impossible object index.
- **2026-12-20:** Jump juice (third step of the feel work; nothing here changes what a fairy can do). `FairyJuice` runs on every peer and reads what is observable, like her animations: a puff of dust in her colour when she leaves the ground, lands (bigger the harder the fall) or starts to fly; a squash and stretch of the model on a damped spring (Sumare bounces, Irupe floats, Jaru barely gives); and a sound with each fairy's own timbre for the jump, the landing and the start of a flight (12 new sounds from `tools/make_sfx.py`). For the player's own fairy the camera shakes on Jaru's hard landings and the view widens on Ipe's dash (`CameraRig.Shake` and `Kick`). New `--juice-test` checks all of it for the four fairies, and the smoke test looks for the sounds.
- **2026-12-20:** The jump arc is reworked, with no change in reach. Near the top of a jump gravity eases (a moment of float), the way down is a little heavier, and letting go of the button early cuts the rise (players only: bots tap once and always jump in full). The launch speed is recomputed so a full jump peaks where it always did (heights within 1 %), and the jump's air time grows 5 to 7 %. The movement table now also guards the jump's air time (8 %) and that a quick tap hops lower than a full jump but never to nothing. The climb test holds the button like a player (letting go on landing, one frame before the next press). New `--jump-reel` records every fairy's tap, full jump and flight beside a ruler (Godot's `--write-movie` under Xvfb with software rendering works in the cloud container), to compare two builds by eye.
- **2026-12-20:** First step of the movement-feel work (ranges stay as they are). Jaru can no longer jump or fly while she holds Sumare, so a throw cannot start from the air and clear the canyon. The new movement table (`--mechanics-test`) measures every fairy's jump height, flight height, air time and flight reach, and fails if any moves more than 5 % from what the levels were built around: the safety net for retuning the jump arc, variable jump and juice that follow.
- **2026-12-17:** Level 1 checked by automatic tests instead of a playtest. Sumare and Jaru could not start up the colossus: its first thorn step stood 1.5 m over the rough ground under it (only Ipe and Irupe could make it); the ground round its foot is now flat, so every step is one 0.75 m jump. Jaru throwing Sumare while jumping or flying lands her across the canyon, and her reaching the canyon checkpoint made the respawn carry everyone over the bridge puzzle; checkpoints can now wait for triggers, and both of Level 1's count only once the bridge is locked. New `--climb-test`: each fairy, with real input and plain jumps, climbs the cliff ledges and the colossus. The smoke test also runs on Linux and macOS (PowerShell 7).
- **2026-12-17:** Every asset is cel-shaded now. Rebuilt in `tools/art/make_kit.py`: flower, fallen leaf, moss, dew drop, rock, dead tree, the hub's Mother Tree, the style lab's tree, the small mandacaru, the cliff, the floors and the game objects (stone, seed pod jar, rope, handle, pressure plate, now outlined by Props). The code-built scenery (terrain, ledges, palisade, doors, puzzle pieces) is converted at load by `ToonWorld`, which keeps a live link so blooming and lit plates still work. Level 1's colossus has ribs like the small mandacaru.
- **2026-12-17:** The hub is green: the blight has not reached the Mother Tree's clearing yet, so it is the last refuge (its own palette: a lawn, living grass and moss, lusher when restored). Its floor is rebuilt as a finer lawn with light and dark patches and a worn earth trail from the arrival point round the Mother Tree to the root gate. The grass is redone for the cel-shaded style: tufts of soft curling blades and giant arching clumps with a seed head, dark at the foot and light at the tip (the same models are dry and dark in Level 1, by its palette).
- **2026-12-17:** The world starts its cel-shaded remake, smallest asset first: the mushroom is rebuilt (`tools/art/make_kit.py`: a soft dome cap with raised warts and gills, a bulbous stalk with a torn ring, two babies at its foot). ForestKit now paints every kit model with the toon shader, tuned for the world (half-lit band under the low sun, soft shadow edges, palette colors converted to linear), and outlines the redone ones. A kit photo booth (`Scripts/Debugging/KitBooth.tscn`) shows an asset dying and restored next to Jaru.
- **2026-12-17:** Level 1 (Mandacaru) is now the official first level, joined to the hub: through the root gate the trail comes out on its overlook, placed level with the hub's floor, in one continuous world. Each camera takes the sky and fog of the area its fairy is in (the hub's soft dusk, the Mandacaru's deep purple one). The old Caatinga greybox, its test, its bot run and the gully shortcut home are removed; the way home from the colossus is still to be designed.
- **2026-12-17:** Irupe joins the cel-shaded style, completing the four: the Victoria water lily by moonlight, tall and serene, floating in a gown of lily petals (white, blushing pink at the hem) with wine sepals at the waist, long petal hair, a glowing crescent on her brow, a full moon in a lily pad rim as a halo that always faces the viewer, an orb of moonlight in her hands and luna moth wings. When she shines she raises the orb over her head, the moon and orb brighten and her gown opens like the lily blooming at night. The old placeholder fairy models and `make_fairies.py` are gone.
- **2026-12-17:** Ipe reshaped to read as the fastest fairy: her crown swept back like a comet with two pointed quills of flowers that whip behind her, an inverted-pear trunk on springy tiptoe legs, long pointed seed wings, a determined face and a sprinter's ready stance (tapping a foot). Her air dash starts with a quick crouch, and golden petals trail her when she runs fast and burst out when she dashes.
- **2026-12-17:** Ipe joins the cel-shaded style as a little ipe-amarelo in bloom: a chubby trunk of grey bark on root feet under a big round crown of golden trumpet flowers with her face in it, side tufts that stream back as she speeds up, and wings that are the tree's winged seeds. Animated for idle, running, flying, the air dash (seen on every peer from her speed) and growing a plant, arms raised and crown swaying. Fix: the body bone of every cel-shaded fairy was silently skipped (the importer had renamed it), so Jaru's and Sumare's lean, bounce and sway now show as designed.
- **2026-12-16:** Sumare joins Jaru in the cel-shaded style: a small moth orchid whose petal ears perk up when she talks to animals, with moth antennae and wings, and a skirt that closes into a bud when Jaru throws her; animated for walking, flying, riding the frog, pulling its tongue, sitting on Jaru's head and being thrown. The pose booth now serves both fairies (`Scripts/Debugging/FairyPoses.tscn`).
- **2026-12-16:** Jaru is the first fairy in the new cel-shaded style: a cartoon mandacaru with big hands and a leather backpack, rigged and animated for walking, flying, lifting and throwing stones, holding and throwing Sumare, hanging on ropes and clinging to walls. A photo booth scene (now `Scripts/Debugging/FairyPoses.tscn`) saves a picture of each pose, or with `-- --animation` every frame of a run through all of them, for GIFs.
- **2026-12-15:** Bots now know Level 1: Irupe wakes the sleeping frog, a friend rides Ipe's seed up to the coin chest (Ipe waits for her to step on), Sumare hauls the bridge up with the frog's tongue and holds it, and Jaru brings a stone to lock it.
- **2026-12-15:** Level 1 valley: a chest with a collectible coin, a sleeping frog Irupe's light wakes, the frog's tongue (aimed and shot with Throw, reeled in with Grab) tipping a gourd of water and hauling up a swaying rope bridge that Jaru locks with a stone; Ipe's seeds and the sleeping frog react when their fairy comes close.
- **2026-12-15:** Bot companions: one player and three bots can get through the Caatinga. Bots know what they can do but not the solution, so they look around, try things (sometimes the wrong jar) and get more direct the longer the group is stuck; a new "help here" button (`G` / D-pad right) asks a bot to deal with what you aim at, or calls the aimed bot over. A thought bubble shows what each bot is thinking.
- **2026-12-15:** First version of Level 1, Mandacaru (preview in the level list): a dead dry forest at insect scale, a trail to a colossal mandacaru with the sprout in its crown, and a blue-sky bloom when it is collected.
- **2026-12-15:** Following bots no longer plan routes through closed gates, and swapping fairies online drops the previous owner's late position updates.
- **2026-12-15:** First sound effects (doors, plates, jars, ropes, growing plants, lantern light, stones, checkpoints, sprout) and a wind and cicada ambience in the Caatinga.
- **2026-12-07:** New title screen drawn as a Brazilian cordel woodcut: the Mother Tree half dead and half in bloom, with the four fairies around it.
- **2026-12-07:** First music: a baião theme on the main menu and a lighter, calmer version of it in the Mother Tree hub.
- **2026-12-07:** Collecting the Caatinga sprout now opens a shortcut from the end of the area back to its entrance.
- **2026-12-07:** New builds are now tested automatically before they are published, and the instructions shipped with the game are up to date.
- **2026-12-07:** The game can now be played in Brazilian Portuguese (Settings, Game tab); English stays the default.
- **2026-12-07:** Keys, mouse buttons and gamepad buttons can be rebound in Settings; on-screen hints show your own bindings.
- **2026-12-07:** Local co-op lets players choose their devices and plug gamepads back in mid-game; gamepad A and B now press and go back in menus.
- **2026-12-07:** A lost or failed connection now returns to the menu with a message, with a Rejoin button after unexpected drops.
- **2026-12-07:** Settings are now split into Video, Audio and Camera tabs, with new graphics options for screen mode, window size, VSync, FPS limit, shadows, anti-aliasing and render scale.
- **2026-12-04:** Fixed players who joined mid-game respawning at the start instead of the group's checkpoint. Code reorganised with written growth rules; test tools no longer ship in release builds.
- **2026-12-04:** `F9` problem reports now open a form: a screenshot of the game and a text field for what happened, both shown in the Discord message along with the zipped logs.
- **2026-12-03:** The hub and the Caatinga are now at insect scale: a colossal Mother Tree, thickets of giant grass, mushrooms to climb, vines and seed pods.
- **2026-12-03:** Insect-scale test on the style level: grass taller than a house, giant mushrooms, leaves, dew and the foot of a colossal Mother Tree.
- **2026-12-03:** New fairy models with walk, jump and flight animation; ropes, stones, jars, plates, gates and the flower circle remodelled; floating hints replaced by wooden boards and carved emblems; the Caatinga got its first art.
- **2026-12-03:** The Mother Tree hub has its first real art: modelled tree, ground, cliffs and plants, ground mist and drifting lights, and it all blooms when the sprout is planted.
- **2026-12-03:** First art pass: a style test level with a modelled Mother Tree, plants, rocks, fog and fireflies, in its dying and restored states.

- **2026-12-03:** Fixed the mouse not turning player 1's camera in split-screen.
- **2026-12-03:** Fixed controllers that show up as several devices: split-screen no longer hands a dead entry to a player, and buttons work from any gamepad.
- **2026-12-03:** New Settings page: camera sensitivity, inverted axes and game volume. Voice settings moved inside it.
- **2026-12-03:** The log now records window focus, minimize and restore events, to track down a window that does not come back after Alt+Tab.
- **2026-12-03:** Each fairy now shows the name of who is playing her, and fairies are picked in the hub instead of the menus.
- **2026-12-03:** The hub is now the lobby: roots close the way to the Caatinga until every player gathers in the flower circle.
- **2026-12-03:** The Caatinga was rebuilt around Jaru: stones and jars, Sumare thrown to high plates and across the abyss, spine walls to creep and rest on, and a final gate for all four. The hub gained a small warm-up.
- **2026-12-03:** Voice is now shown with icons: a microphone above the fairy who is talking and an icon-only mic on the HUD.
- **2026-12-03:** Fixes from playtest: bots no longer walk off precipices, dropping a stone against a wall no longer pushes a fairy into the map, voice keeps working after leaving and rejoining, and leaving a session now properly disconnects. New voice settings page.
- **2026-12-02:** Sumare, Ipe and Irupe get their new mechanics in first version, each with her own test lab.

- **2026-12-02:** First hub: the Mother Tree clearing connects to the Caatinga, and planting the sprout there makes the forest bloom.

- **2026-12-02:** Design: fairy abilities will be unlocked during play, Metroidvania style.

- **2026-12-02:** Heavy's throw is much stronger and follows the camera up and down; the camera now frames above the fairy and the crosshair stays faint until needed.

- **2026-12-02:** Heavy lab: a test level with twelve situations for Jaru's mechanics.

- **2026-12-02:** Jaru (Heavy), first version: spines cling to marked walls, ropes she pulls down, a charged throw of stones or of Sumare, and breakable jars, all on the test course.

- **2026-12-02:** Design: new mechanics planned for the four fairies, now named Jaru, Sumare, Ipe and Irupe (GDD 3.10).

- **2026-12-02:** Lantern: revealed platforms linger and blink before vanishing, and her visible light now matches the reveal range.

- **2026-12-02:** Forgiving jump: coyote time and jump buffering for every fairy.

- **2026-12-02:** Fixed voice and movement not reaching between clients over Steam with 3+ players: the host now sends its welcome before announcing the connection, so a joining client no longer drops the list of players already there.

- **2026-12-02:** Cleaner 3D labels: smaller fixed-size name tags with outlines, hints that fade with distance, and the level title shown as a banner instead of a giant sign.

- **2026-12-02:** A client no longer throws when the host's carry state arrives before its level is loaded (seen in the first F9 report from a Steam test against an older host build); it ignores the early grab instead.

- **2026-12-02:** Game icon (window and .exe), a flower emblem per fairy, and a new HUD: fairy card with emblem and flight energy in her color, crosshair, hint chips and a mic icon.

- **2026-12-02:** Bot pathfinding: bots follow routes on a navigation map baked from the level geometry instead of walking straight into walls. Smoke test checks a detour around the test wall.

- **2026-12-02:** New main menu and pause menu: one page per way to play, a controls page, and `Esc` / `Start` to pause (resume, leave, quit) with full gamepad support.

- **2026-12-02:** Discord workflows: a build announcement after each release and a roadmap post when `ROADMAP.md` changes (or on demand). Both skip quietly without their webhook secret.

- **2026-12-02:** The game now updates itself at launch (no button click); a failed automatic attempt is remembered so it never loops.

- **2026-12-02:** A client refused for being on an old build now updates itself right away.

- **2026-12-02:** The host refuses clients on a different release build; smoke test covers it.

- **2026-12-02:** Playtest tooling: log files, `F9` problem report (webhook upload or local zip), in-game self-update from the `latest` release, build version stamp.

- **2026-12-02:** `F2` no longer depends on the Steam overlay (it never attaches when the game starts from a plain `.exe`): it invites friends who are in the game directly and always shows feedback.

- **2026-12-02:** Fixed clients stuck on "Connected! Loading level..." over Steam: the client now asks the host for the level and session state after connecting, instead of the host pushing it on `peer_connected` (those early packets were lost). Found in the first Steam test with friends; the `F2` invite shortcut also did not work there (still to investigate).

- **2026-12-01:** Code restructured into modules with a composition root; smoke test script; automatic releases.
- **2026-12-01:** First Windows build to share with friends (no Godot install needed).
- **2026-12-01:** Local split-screen for 2 to 4 players with per-player input.
- **2026-12-01:** Online play over Steam: lobbies, invites, join by lobby ID, custom Steam transport (first version).
- **2026-11-30:** Proximity voice chat with pitched-up fairy voices; repository published on GitHub. Planned: Steam online play and local split-screen.
- **2026-11-30:** First area (Caatinga greybox) with four co-op puzzles and its sprout; placeholder flower-fairy models; levels as editor scenes with network loading, checkpoints and respawn.
- **2026-11-30:** Design decisions: Pantanal final area, Pampa secret area, hub/shortcut checkpoints, per-fairy respawn. Parked magic now drains slowly.
- **2026-11-30:** Bots follow and wait on command, and keep carrying while following.
- **2026-11-30:** Prototype, third-person camera, four fairies, bots and swapping, all four flower magics (first version), README, GDD, roadmap.
