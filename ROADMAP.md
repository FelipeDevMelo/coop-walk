# Roadmap

Living plan for the project: where we are, what we attack next, and the state of every workstream.
Design decisions and open questions live in the [Game Design Document](GDD.md).

**Legend:** ✅ Done · 🟡 In progress · ⬜ Not started · 🧊 Later

---

## Current focus

**Milestone 3: Bots and design lock.**

1. ~~Bots follow the group, so a solo or 2-player group can carry the boulder and move as a team.~~ ✅
2. Close the main open design questions: ~~final and secret areas~~ ✅, ~~parked-magic energy~~ ✅, ~~checkpoints and respawn~~ ✅, why the forest is dying (still open).
3. Tune the four fairies and their magic in playtests.

---

## Milestones

| # | Milestone | Status | Goal |
|---|---|---|---|
| 1 | Prototype | ✅ | Walk, LAN co-op, one two-player puzzle |
| 2 | Fairies and magic | ✅ | Third-person camera, four fairies, bots and swapping, first version of all flower magic |
| 3 | Bots and design lock | 🟡 | ~~Bots follow the group~~ ✅; open design questions closed; fairies tuned |
| 4 | Vertical slice | ⬜ | The hub plus one polished biome area with 2 to 3 chained puzzles, first real art |
| 5 | Online and voice | ⬜ | Play over the internet, proximity voice chat |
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
- ✅ Free third-person camera with spring arm
- ✅ Keyboard + mouse and gamepad
- ✅ Jump and limited flight with an energy bar
- 🧊 Later: animations, game feel (coyote time, jump buffering), camera assists in tight spaces

### 3. Fairies and magic 🟡
- ✅ Four fairies with size, speed, jump, flight and strength
- ✅ Heavy: strength, carrying objects together
- ✅ Small: firefly swarm through walls
- ✅ Swift: seeds that grow into climbable plants
- ✅ Lantern: light that reveals hidden platforms
- ⬜ **Next:** playtest and tune values
- ⬜ Small: control animals beyond the swarm (e.g. birds that carry things)
- ✅ Parked magic on bots drains slowly and runs out

### 4. Bots and swapping ✅ (first version)
- ✅ Bot fairies, live swapping (aim or cycle), host-validated
- ✅ Parked bots keep pressing plates, holding objects and keeping magic on
- ✅ Bots follow the group (straight-line steering, hop over walls, catch-up teleport)
- ✅ Bots help carry: a following bot keeps carrying what she holds
- ✅ Commands: aimed bot follow/wait, all bots follow/wait
- ⬜ **Next:** pathfinding (navigation mesh) so bots walk around obstacles instead of teleporting
- 🧊 Bots that fly or use their magic on their own

### 5. Puzzles and level design 🟡
- ✅ Two-plate door puzzle
- ✅ One test station per magic
- ⬜ **Next:** chained puzzles that combine fairies (e.g. Swift grows a plant, Heavy carries a stone up, Lantern lights the way)
- ⬜ Puzzles that scale from 2 to 4 players
- ⬜ Puzzle design document per area

### 6. World, hub and biomes ⬜
- ⬜ **Next:** greybox of the central hub (Mother Tree clearing)
- ⬜ Sprout planting and the hub blooming as progress
- ⬜ First biome area greybox (pick one for the vertical slice)
- ⬜ Shortcuts and doors that open from the inside
- 🧊 Remaining biomes, final and secret areas

### 7. Networking ✅ (LAN) / ⬜ (online)
- ✅ ENet LAN co-op, up to 4 players, host-authoritative world
- ✅ Replicated fairy input, magic and world effects
- ⬜ **Next (Milestone 5):** online play (Steam networking or a relay)
- ⬜ Lobby, invites, reconnect handling
- ⬜ Host migration or graceful host-leave

### 8. Proximity voice chat ⬜
- ⬜ Choose transport: Steam Voice, Epic Online Services or WebRTC
- ⬜ Distance-based volume and 3D positioning
- ⬜ Push-to-talk and voice-activity options

### 9. Art and visuals ⬜
- ⬜ Art direction board (low-poly, Brazilian flora, Pan's Labyrinth / Ocarina mood)
- ⬜ Fairy character models (four flowers)
- ⬜ Environment kit per biome
- ⬜ Lighting and post-processing for the mysterious mood
- ⬜ VFX: swarm, growth, light reveal, blooming

### 10. Audio ⬜
- ⬜ Ambience per biome
- ⬜ Magic and interaction sounds
- ⬜ Music direction

### 11. UI and UX 🟡
- ✅ Placeholder menu (fairy pick, host, join) and HUD (energy, hints, swap target)
- ⬜ Real main menu and lobby
- ⬜ Settings (sensitivity, invert, audio, key rebinding)
- 🧊 Language option (English first)

### 12. Story and narrative ⬜
- ✅ Premise and environmental storytelling approach
- ⬜ Lore bible: the forest, the fairies, why it is dying
- ⬜ Environmental story beats per area
- ⬜ Ending

### 13. Tech and infrastructure 🟡
- ✅ Git repository, English-only codebase
- ✅ Headless multi-instance smoke tests with launch arguments
- ⬜ Export presets and a Windows build
- ⬜ Move world building from code to editor scenes for level design
- 🧊 Automated test script, CI

### 14. Portfolio 🟡
- ✅ README
- ⬜ Screenshots and a GIF once there is real art
- ⬜ Devlog or short gameplay video
- 🧊 Trailer, store/itch.io page

---

## Changelog

- **2026-11-30:** Design decisions: Pantanal final area, Pampa secret area, hub/shortcut checkpoints, per-fairy respawn. Parked magic now drains slowly.
- **2026-11-30:** Bots follow and wait on command, and keep carrying while following.
- **2026-11-30:** Prototype, third-person camera, four fairies, bots and swapping, all four flower magics (first version), README, GDD, roadmap.
