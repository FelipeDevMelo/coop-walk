# Game Design Document

> Working title: **TBD**
> Status: early draft. Items marked **[OPEN]** are undecided and need a design decision.
> Language rule: everything in this project (code, comments, UI, docs) is written in English. A language option is planned for later.

## 1. Vision

A cooperative puzzle game inspired by *Big Walk*. Two to four fairies work together to revive their dying enchanted forest, solving puzzles that can only be solved as a team.

**Pillars** (draft, to be confirmed):
- **Cooperation first:** no puzzle can be solved by a single player.
- **Communication is the game:** players coordinate through voice and body language.
- **Atmosphere over complexity:** simple, readable low-poly visuals that carry a mysterious, atmospheric mood.

## 2. Decisions made

| Area | Decision |
|---|---|
| Engine | Godot 4.7 (.NET build) |
| Language | C# |
| Dimension | 3D, low-poly / stylized |
| Genre | Cooperative puzzle |
| Networking | Godot high-level multiplayer (ENet for LAN, a Steam transport online), host-authoritative puzzle state |
| Portfolio target | International audience, English-first |
| Camera | Third person |
| Tone | Mysterious / atmospheric |
| Structure | Hub with areas. The central hub is part of the map, and areas interconnect (Bloodborne-style interconnected world), not separate level select |
| Player count | 2 to 4 (puzzles must scale with the number of players) |
| Cooperation mechanics | Simultaneous actions, carrying/moving objects together, per-player abilities |
| Voice | Proximity voice chat is a core pillar; our own implementation; fairy voices are pitched up |
| Online | Steam (lobbies, invites, relay) as the online transport; LAN / direct IP kept for local play and testing |
| Local co-op | Split-screen for up to 4 players on one machine, one device each |
| Danger | Light hazards only (e.g. falling, being caught sends players back to a checkpoint); no combat |
| Visual style | Stylized low-poly |

## 3. Open design decisions

### 3.1 Camera (decided: third person)
Players see each other's bodies, which supports gestures and non-verbal communication. The build uses a free third-person camera (see section 4).

### 3.2 Setting and story (decided)
- **Characters:** fairies. Each fairy represents a flower of the Brazilian flora.
- **World identity:** each area represents a part of the Brazilian flora (Brazilian biomes). The forest is Brazilian, not a generic fantasy forest. This is a distinctive hook for an international portfolio.
- **Setting:** an enchanted forest.
- **Goal:** the fairies live in this forest and must save it, working together through its interconnected areas. They do not escape; the goal is to revive their home.
- **Story premise:** the forest is dying and withering. Each area the group completes yields a **sprout**, which the fairies plant in the central hub. Each planted sprout makes that part of the forest grow and bloom again, so the hub visibly heals as the game progresses.
- **Ambience references:** *Pan's Labyrinth* (dark fairy-tale mood), *The Legend of Zelda: Ocarina of Time* (Kokiri Forest, Lost Woods: misty, magical, mysterious woods).
- **Gameplay references:** *Big Walk* (open cooperative exploration, proximity voice), *Split Fiction* and *It Takes Two* (puzzle and traversal design built around two or more players needing each other).

- **Storytelling:** environmental only. No narrator or dialogue text; ruins, symbols and scenery tell the story.

**Fairy flowers, magic and biomes (decided).** Physical identity (above) plus flower magic. The user's own examples: the cactus fairy is the strong one who moves heavy objects; another fairy controls animals; another makes flowers and trees grow so the group can climb. Six Brazilian biomes fit the 6 planned areas:

| Fairy | Flower | Flower magic | Area / biome |
|---|---|---|---|
| Heavy | Cactus (mandacaru) | Great strength: moves and holds heavy objects | Caatinga: rocky, dry, heavy blocks |
| Small | Orchid or bromeliad | Calls and controls small animals (hummingbirds, butterflies, insects), since these flowers attract pollinators | Atlantic Forest: dense canopy, tight passages |
| Swift | Golden trumpet tree (ipe-amarelo) | Makes flowers and trees grow fast, creating platforms to climb | Cerrado: open terrain, vertical climbs |
| Lantern | Victoria water lily (vitoria-regia), which blooms at night | Light that reveals hidden paths and symbols | Amazon: dark, humid, night |
| (final) | TBD | All four together | Pantanal: flooded wetlands full of life, the grand finale |
| (secret) | TBD | Exploration | Pampa: open windy grasslands, a calm hidden area |

Still open:
- The signature flower (if any) of the final area (Pantanal) and the secret area (Pampa).
- Exact rules and limits of each flower magic (range, cooldown, energy cost).
- Why the forest is dying (the hidden story the environment hints at, any antagonist force, the ending, what the final area reveals).

### 3.3 Core cooperation mechanics (decided)
- **Simultaneous actions** (first built as two pressure plates on the test course; the Caatinga gates now chain several).
- **Carrying or moving objects together.**
- **Per-player abilities:** each player has a distinct ability or role.

Not chosen for now: asymmetric information (one player sees what the other cannot). It may return later.

- **Movement:** fairies have limited flight (e.g. glide, long hops or a short flight with a limit). The ground still matters. The limit is an energy bar (below); its final values and feel are open.
- **Abilities:** fixed per fairy for the whole game (the It Takes Two approach), which gives each player an identity and makes them depend on each other.

**Fairy roster.** Each fairy combines a **physical identity** (body type with a built-in trade-off between strength and flight) and a **magical identity** (the power of her flower). The four fairies keep their names and roles; the flowers evolve them rather than replace them. Physical part:

| Fairy | Body | Strengths | Weaknesses | Status |
|---|---|---|---|---|
| Heavy | Chubby, big | Lifts and moves heavy objects | Flies low and for a short time | Decided |
| Small | Tiny, light | Fits through small gaps on foot, rides animals (3.10) | Barely flies; cannot lift or move heavy things | Decided |
| Swift | Medium | Fast, with long hops or dashes; reaches plates and gaps quickly | Carries little; medium flight | Decided |
| Lantern | Medium | Her glow reveals hidden paths and symbols in dark areas | The light attracts hazards; normal speed | Decided |

- **Flight limit:** an energy bar that recharges on the ground. Each fairy has her own bar size (Small smallest, Lantern largest in the prototype).
- **Fewer than 4 players (decided):** fairies without a player are controlled by bots, like in Left 4 Dead. Players can **swap into a bot fairy on the fly**, so with 2 or 3 players each person switches between fairies as the puzzle needs. Playing with 4 is the intended experience.
- **Puzzles may require all 4 fairies.** Puzzles are NOT limited to what 2 players can solve alone, because that would erase each fairy's identity and the area themes. Players are never stuck because bots and swapping cover the missing fairies.
- **Abilities come from the flower.** Each fairy's powers are defined by her plant, not only by her body (e.g. one fairy is strong and moves heavy objects, another controls animals, another makes flowers and trees grow so the group can climb). The body trade-offs in the table below are provisional and will be re-checked against the flower powers.

Still open:
- Exact numbers for carry weight, flight height and energy bar size.
- Bot behavior: how a bot holds an action while the player is swapped out (e.g. stays on a plate, keeps the light on, keeps holding an object), how she follows the group and how the swap is triggered (button, radial menu).
- How puzzles that need several fairies at the same time work with 2 players (a swapped-out bot holding its action is the proposed answer).

The prototype has a first version of the bot hold, follow and swap behavior (section 5), still to be validated in playtests.

### 3.4 Structure (decided: interconnected hub-and-areas map; 2 to 4 players)
- **Unlocking:** the map opens through shortcuts and doors that only open from the inside, looping back to the hub (Bloodborne/Dark Souls style).

- **Area count:** 5 to 6 areas, not counting the hub.
- **Areas and fairies:** each area highlights one fairy (e.g. darkness for Lantern, tight passages for Small, heavy objects for Heavy, speed/gaps for Swift), but still requires the whole group.
- **Order:** free exploration with gated doors. The group chooses the order, but some areas open only after shortcuts or puzzles (Bloodborne style).
- **Area size:** compact and dense. A few minutes to cross, many secrets and shortcuts.

- **Progression loop:** completing an area gives a sprout. The sprout is planted in the central hub, and the hub (plus the connected areas) grows and blooms. Progress is therefore shown visually in the world, with no HUD or text. Wilted areas look dead and dark; restored ones are lush and glowing.
- **Area roster:** 4 fairy-themed areas (one per fairy), plus 1 **final area** that requires all 4 abilities together, plus 1 optional **secret area** focused on exploration. That makes 5 to 6 areas.

Still open:
- Theme and look of each area (swamp, ruins, canopy, caves, ...) and the hub.
- Which gates lock which areas, and the order of shortcuts.
- Exactly where hub checkpoints and shortcut checkpoints sit in each area.

**Lobby (decided):** before playing, everyone meets on one screen, *Choose your fairy*: the four fairies stand in the night in front of a colossus, dried out until someone looks at them and in bloom once chosen, with a cordel booklet for each hanging on a string. It replaces the hub's flower circle and roots, so the way north is always open.
- **Choosing:** each player moves a name tag over the fairies. Two may look at the same one; the first to confirm has her, and can give her back until the game starts.
- **Starting:** once everyone is ready a 3 s countdown runs, and any change stops it. An online host alone does not start by accident: they confirm once more to go without waiting. Fairies nobody chose are bots.
- **One screen, several players:** friends at one machine all choose on the same screen, each with their own device, also when playing online. `Start` on a free gamepad joins.
- **Joining later:** the same screen, where the fairies in play are taken, then straight into the game.
- **Voice:** heard in the lobby too, not from a place in the world.
- **Later:** players swapping fairies with each other during the game. Swapping with bots works as before.

**Hub (first version, with a first art pass at insect scale, see [docs/ART.md](docs/ART.md)):** the Mother Tree clearing, with the Caatinga entrance on its north side, in one continuous world. The sprout is carried back (the area's gates stay open once it is collected, and a shortcut opens from the sprout arena back to the entrance, through a gully behind the east wall) and planted at the foot of the tree, which blooms along with the area. The Caatinga has been reworked around Jaru (3.8).

**Collectibles (first version):** each optional loop off a trail ends in a chest with an ancient seed and a piece of an old painting. The seed is planted in its own bed at the Mother Tree, where a new plant grows and the piece appears on a standing stone. They are never needed to finish an area. Level 1 has four (painted cave, jars on the rocks, spring, fallen cactus). All four planted open the area's secret: for Level 1 a hall under the Mother Tree, a calm place without hazards where each fairy has a part in freeing the tree's water. Dark stones there stand for the forests to come, one to light for each. Progress is saved on the host's machine and the group continues from its last checkpoint.

**Ability unlocks (first one implemented, Jaru's clinging):** Metroidvania style. Fairies start with a basic kit and gain abilities by reaching landmarks in the world as they play.
- Jaru starts with strength (carrying) and the throw; clinging, ropes and later abilities are unlocked.
- Progress belongs to the whole group, not to a player, since anyone can swap into any fairy.
- All four fairies gain abilities, and areas show places that only a later ability can reach.
- Proposed rule to keep the free area order: an area only requires what is unlocked inside it or what everyone has from the start.
- Test levels keep everything unlocked.
- An ability is earned by the whole group with a small puzzle that explains it, never by touching something. **Clinging (Level 1):** Jaru's spines start too short, and she slips off spiny walls. The old mandacaru past the bridge is watered (Jaru's throw), blooms, is pollinated by a moth (Ipe's branch, Irupe's light) and drops a fruit among thorns (Sumare). Jaru eats it and her spines visibly grow. The cliff right after requires it.
- Places to come back to with clinging: the hollow in the Mother Tree's trunk, the spring in the valley and the upper room of the painted cave (all built). Each is seen before the ability and is within one flight of the head of a clinging Jaru (7.8 m).
- A fairy in the air is no ground: landing on her head gives no jump, flight or recharge. Otherwise two flyers could skip any climb.
- Open: the starting kit and unlock list of each fairy, and what the landmarks are.

**Checkpoints (decided):** few, Bloodborne style. Checkpoints exist only in the hub and at opened shortcuts; opening shortcuts is what shortens the way back. (The current build has one greybox shortcut, opened by the sprout, but the Caatinga still has its two checkpoints along the path.)

Scope note: 5 to 6 dense areas is a lot of content. The vertical slice should build the hub plus one area first, and the rest is added in order.

### 3.5 Communication (decided: proximity voice is a pillar)
Volume depends on distance in the world. Gestures and emotes support it.
- **Implementation (decided): our own voice chat in Godot**, sent over the game's network, so it works with ENet and with Steam. Microphone captured from a muted bus, 16 kHz mono, mu-law compression (128 kbps per speaker), 40 ms packets on an unreliable channel. Each voice plays from a 3D source on the speaker's fairy, heard from the listener's fairy (not the camera), fading out by 30 m.
- **Fairy voices (decided):** all incoming voices get a higher pitch, so players sound like small fairies.
- Push-to-talk (`T` / left stick click) by default; `M` / D-pad left toggles open mic with voice activation. A microphone icon shows over a speaking fairy, and the HUD mic is icon only (crossed out: push-to-talk idle; white: open mic; gold: sending). Voice settings (microphone, talk mode, sensitivity with a level meter, microphone and friends' volume) are under Settings in the main and pause menus and saved per player.
- Later: Opus compression for lower bandwidth, noise gate tuning, per-player volume, mute.

### 3.9 Split-screen co-op, local and online (first version done)
Up to 4 players can play on one machine with **split-screen** (2 to 4 views), each with their own device. Offline it needs no internet and has no voice chat (everyone is in the same room).
- **Online too (decided):** a session holds 4 players on any number of machines, so a split screen can host or join (2 + 2, 2 + 1 + 1, 3 + 1). A machine has one microphone, heard from its first player's fairy. A fifth player is told the game is full.
- **Joining mid-game (decided):** plugging in a gamepad only *offers* a place; `Start` on it accepts, and only then does the screen split, because many players plug one in just to change what they play with. The pause menu adds players at any time (also on the keyboard) and lets friends leave. Whoever joins takes a bot's fairy and gives her back on leaving.
- Layout: 2 players side by side; 3 or 4 players in a 2x2 grid (the fourth quarter is empty with 3).
- Devices: gamepads first; if there are fewer gamepads than players, player 1 uses keyboard + mouse. A slot with no device shows "connect a gamepad" and its fairy stands still. Extra USB entries without a button mapping (some controllers expose them) are ignored when a mapped gamepad is present.
- Each view has its own camera, HUD, swap targeting and hints. Fairies left without a player are bots, as online.
- Still open: trying it with real gamepads and over Steam.

### 3.6 Danger and failure (decided: light hazards)
No combat or enemies that defeat players. Hazards (falls, traps, creatures that catch players) send whoever is caught or falls back to a checkpoint without a heavy penalty.

**Respawn (decided):** only the fairy who fell goes back, to the group's last checkpoint; the others carry on. A bot fairy follows the same rule.

### 3.7 Visual style (changing: 3D cel shading)
Simple shapes with strong lighting and color to build the mysterious mood. Low art cost, which suits a small team.

**Cel shading (decided 2026-12-15, in progress):** the art moves to cartoon 3D with real cel shading: hard light bands, colored shadows, drawn outlines and colors painted into the models (Arcane is only a reference for the shading, not for the design). Characters are very cartoony and extravagant (big hands and feet, chunky shapes). The fairies are redone one at a time, each approved before the next, then the environment. Jaru is first: a mandacaru with big hands, a vaqueiro leather backpack with a rolled chita blanket on top (where Sumare rides), a caroa rope belt and a bandolier, small dry seed wings, and a calm, neutral idle face (expressions come later as variants). The stones she lifts carry her carved mandacaru emblem. Sumare is second: a moth orchid (Phalaenopsis) more than a girl in one, small and compact. Her small face sits where the flower's column would be, framed by broad veined petals; the magenta lip sits under her chin, her dress is a narrow inverted tulip of veined petals down to the knees, and her legs are short stalks ending in points. Her body tells her abilities: the broad petals are ears that perk up when she talks to an animal, the lip's tendrils are moth antennae, her wings carry moth eyespots, and her skirt closes into a bud when Jaru throws her (so she can also read as the one who squeezes through gaps). A magenta bow at the back keeps her readable from the game camera.

**Fairy character style (decided):** humanoid flower creatures, in the spirit of the flower species in *Pokémon* (Bellossom, Lilligant, Roserade, Florges). The bloom is the head and hair, the body is a stem, the dress is made of petals or leaves, the arms are leaves, and the face is simple with big eyes. Our fairies add translucent wings.
- Heavy: a round ribbed cactus body with spines and cactus arms, a big white mandacaru bloom on top.
- Small: slender, purple orchid dress, large orchid petals framing the face.
- Swift: slim bark-brown body, yellow petal dress, a crown of golden trumpet flowers.
- Lantern: a lily-pad hem, white petal dress, a glowing white-and-pink water lily bloom.

All four fairies are cel-shaded, each built by her own Blender script and posed in code (shaded by `Assets/Shaders/toon.gdshaderinc`, sharing `Scripts/Fairies/ToonFairyModel.cs`). Jaru (`tools/art/make_jaru.py`, `Scripts/Fairies/JaruModel.cs`): idle, walk, flight, lifting and throwing a stone, holding and throwing Sumare, hanging, clinging, a wind-up while a throw charges. Sumare (`tools/art/make_sumare.py`, `Scripts/Fairies/SumareModel.cs`): idle, walk, flight, listening, riding, the tongue pull, held by Jaru, thrown as a bud. Ipe (`tools/art/make_ipe.py`, `Scripts/Fairies/IpeModel.cs`): a little ipe-amarelo in bloom shaped to read as the fastest fairy, her crown of trumpet flowers swept back like a comet with two pointed quills, an inverted-pear bark trunk on springy tiptoe legs, long pointed seed wings; idle in a ready stance, run, flight, the air dash with a crouch before it, growing a plant, and golden petals trailing her when she runs fast. Irupe (`tools/art/make_irupe.py`, `Scripts/Fairies/IrupeModel.cs`): the Victoria water lily by moonlight, tall, serene and mystical; she floats in a long gown of lily petals (white turning pink at the hem) belted by its wine sepals, with long petal hair, a glowing crescent on her brow, a full moon set in a lily pad rim as a halo that always faces the viewer, an orb of moonlight in her hands and luna moth wings; idle, glide, flight and shining (the orb rises over her head, the moon and orb brighten and her gown opens like the lily blooming at night).

**2D art (decided):** flat vector art drawn as SVG, in the same palette as the menus (forest greens, ipe gold). Each fairy has a flower emblem (mandacaru, orchid, ipe flowers, Victoria water lily) used in the HUD card; the game icon puts four petal-wings, one per fairy, around a fairy light. HUD elements take the current fairy's color. World information is diegetic (decided): pictures carved in stone and bark in the hub (painted wooden boards only in the test labs) instead of floating hints, fairy emblems on the objects meant for her, glow for state. Only name tags, button prompts and the HUD stay on screen. See [docs/ART.md](docs/ART.md).

### 3.11 Music (first themes in)

- Northeastern Brazilian sound, matching the cordel look: viola, pife (cane flute), rabeca (folk fiddle), zabumba and triangle.
- Menu: a baião where pife and rabeca call, answer and finally play together, like the players do.
- Hub: the same theme thinned out and quieter, leaving room for voice chat and thinking. It stops outside the hub.
- Healed land: the menu theme's call in a clear major over a rocking viola. It starts where a stretch of an area has healed, and plays in the whole area once it is restored; dead land has only its ambience.
- All are original, synthesized by `tools/make_music.py`; placeholders until the timbres are judged good enough or recorded.

### 3.8 First area: Caatinga (greybox layout, second version, with first art)
A narrow canyon (walls too high to fly over). **Jaru is the lead of this area:** every beat goes through her, and the other fairies support or depend on her.
1. **Stone and jar:** a stone holds a plate, and another is thrown over a low screen to break the jar that Irupe's light marks. (Breaking the wrong jars costs only time.)
2. **Climb:** Jaru and a helper carry a boulder to the cliff as a step. A gate on the plateau opens from a high plate: Jaru throws Sumare onto it, or clings to the spine wall, creeps up and lends her head so a flyer can recharge. Checkpoint.
3. **Abyss:** Jaru throws Sumare across to a plate that opens the far gate, then creeps over the 14 m pit on a spine wall. Irupe reveals a hidden bridge for the others. Checkpoint after the gate.
4. **All together:** Jaru breaks a jar over a screen, then hangs on a rope. Sumare walks into the caged flower, and Ipe holds a branch so Irupe reaches a high plate.
5. **Sprout:** on an 11 m pillar. Ipe lifts a friend on a seed, and Jaru clings to the pillar as a place to recharge on the way up.

Gates opened from far away or by several fairies stay open, so nobody who held one is left behind; the gate of a rope nook closes again, but never while Jaru is inside, since only she can pull its rope. The hub has an optional warm-up for Jaru: a rope that holds a nook open for a friend (with a coin chest that Irupe's light reveals), and a jar to throw at.

This first Caatinga greybox (an editor scene) is retired: Level 1 is now the Mandacaru (`Scripts/Levels/Mandacaru/`), joined to the hub through the gap in its cliffs. To playtest: heights and distances, and the moth (left out of this version).

### 3.10 Fairy mechanics redesign (decided; first version of all four)
Where this section differs from the fairy descriptions elsewhere in this document, this section is the target design; the technical notes still describe the current prototype.

**Jaru** (Heavy, cactus; provisional name)
- Spines: clings only to marked surfaces; while clinging she stays put or moves slowly, with no time limit. Other fairies can land on her and recharge their flight.
- Weight: hangs on ropes and gates to pull them down; they rise back slowly when she lets go. Only Jaru can pull them.
- Throwing: charged throw with no trajectory preview. She throws objects and, among the fairies, only Sumare, who has no control in the air.
- Thrown objects and the thrown Sumare break targets such as jars and hanging gourds.
- First version (values to playtest): hold magic to cling or to hang (a parked bot stays attached); creep at 1.2 m/s without leaving the marks; a flat ledge on her head while clinging. A rope counts as pulled while at least half way down, and takes about 4 s to rise fully. Throw: keep grab held, hold right mouse / `RB` up to 1.2 s, release; strong on purpose (10 to 24 m/s), following the camera in direction and height (lofted 35° above the view).
- Camera (decided to try): mouse or stick orbit stays, but the camera frames from above so the screen centre is clear of the fairy, and the crosshair stays faint until something can be aimed. Only objects she holds alone can be thrown. A held Sumare can jump to wriggle free.
- Open: whether gates she hangs on directly need their own element (for now a rope drives any door).

**Sumare** (Small, orchid; Sumare is the Tupi-derived name for an orchid)
- The firefly swarm is removed.
- Magic: talks to animals and rides them; only she can ride. Hummingbird, frog, armadillo and beetle, found at fixed spots in the levels.
- Body: very short flight. On foot, the only fairy who fits through small gaps.
- Open: scientific reference (*Phalaenopsis* was suggested but is Asian; the native *Cyrtopodium* is the proposed alternative).

**Ipe** (Swift, golden trumpet tree)
- Grows branch platforms on walls and elevators on the ground, only at marked spots, each with a fixed shape. The marks must look different from Jaru's cling surfaces.
- A plant lasts only while she holds the magic; she stands still and spends energy.
- Body: still fast, plus an air dash.

**Irupe** (Lantern, Victoria water lily; Irupe is the Guarani name of the plant)
- Lights dark places and walks normally while doing it. The light spends energy and attracts hazards in some areas.
- Puzzle platforms and wall clues (paintings, numbers, symbols) show only under her light.
- Chests and collectibles stay visible forever once lit.
- Open: whether the current 1.5 s grace on revealed platforms stays.

First version of the other three (values to playtest):
- Sumare: frog only; the magic button mounts and dismounts; mounted she is faster, leaps about 5.5 m, cannot fly or use small gaps, and cannot be picked up. The frog stays where she gets off; it hops down to her if she waits under it, and comes back to its last firm ground if it falls into a pit. With the tongue stuck she can still walk, slowly, and walking away pulls like holding the button. A bot left mounted stays mounted. Flight is now 1 m for 0.5 s. The caged flower is pollinated by walking in through a low gap and stays pollinated.
- Ipe: seeds and branches wither when released; her magic drains 0.2/s; the air dash (right mouse / `RB`) works once per time in the air.
- Irupe: clues show within her 10 m light; chests stay once found; one moth hazard (a black witch moth, the "mariposa-bruxa" of folklore) flies at her light and sends her to the checkpoint.

Follow-ups (the Caatinga no longer relies on the swarm or Small's long flight): rework the test course stations that still do; give Ipe enough energy to hold a plant while the group crosses; define what a bot Sumare does when left mounted.

## 4. Controls

**Decided:**
- **Input:** keyboard and mouse plus gamepad, both supported from the start.
- **Camera:** free third-person camera controlled by the player (mouse or right stick orbits around the fairy).
- **Swapping fairies:** look at the bot fairy and confirm. The target is chosen by aiming the camera at her.
- **Flower magic:** hold the button to use it. The magic stays active while the button is held and drains the fairy's energy. (In the build this applies to Swift and Lantern; Heavy's strength costs no energy and Small presses the button to mount or dismount.)

- **Swap assists (decided):** the bot fairy under the crosshair is highlighted, and a fallback button cycles through bot fairies when aiming is impractical.

Current prototype: `W A S D` / left stick to move, mouse / right stick to orbit the free third-person camera (it comes closer rather than pass through a wall or ceiling, and leaves its own fairy out of the picture when there is no room at all), `Space` / gamepad A to jump. Pressing jump again in the air and holding it flies while energy lasts; energy recharges on the ground and is shown as a bar at the bottom of the screen. `Esc` / `Start` opens the pause menu (which frees the mouse); resuming or clicking the game captures it again. Flight values are placeholders: energy, rise speed and height differ per fairy (table in section 5), while drain (1/s) and recharge (2/s) are shared. Jumps are forgiving: a press up to 0.12 s after walking off a ledge still jumps (without spending energy), and a press up to 0.15 s before landing jumps on touchdown.

Still open:
- Exact button layout for keyboard and gamepad (jump, fly, magic, swap, grab, emote, push to talk).
- Final feel of flight (the prototype uses "press again in the air and hold"; to be validated in playtests).
- Whether grown plants should shrink back over time. (3.10 decides that a plant lasts only while Ipe holds it, and the build withers it on release.)

**Settings (first version):** mouse and stick sensitivity, inverted camera X and Y, and game volume, saved per machine (split-screen players share them).

**Title screen (first version):** a cordel woodcut, the Brazilian pamphlet print: ink on cool paper, colour only on flowers and fairies, the Mother Tree dry on one side and blooming on the other. The home buttons sit on the blank paper; other menu pages keep the plain layout for now.

**Menus (decided):** the title screen shows one page per way to play (local co-op, host online, join online), each with only the choices it needs; the level choice is shared between pages. The pause menu really pauses local split-screen, but online the world keeps running for the other players and only this machine's controls are suspended. Leaving and quitting ask for confirmation, with the safe choice focused. Every menu works with a gamepad (focus outline, `B` / `Esc` goes back). Only one choice is ever marked: the focus follows the mouse, and a mouse at rest marks nothing while the keyboard or a gamepad is in use.

## 5. Technical notes

- Project root: `D:\coop-walk`.
- Network: the host runs the puzzle logic; clients receive results through RPCs and synchronizers. Each fairy's position, rotation, energy and action state are replicated by the peer that controls her.
- Testing: Debug > Customize Run Instances. Instance 1 argument `--host`, instance 2 argument `--join=127.0.0.1`. Add `--fairy=heavy|small|swift|lantern` to pick a fairy. Launch arguments work in editor and debug builds only (full list in [README.md](README.md)).
- Fairies: types and stats live in `Scripts/Fairies/FairyStats.cs` (code layout: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)). All four fairies always exist in the world. Each one is controlled by a player or is a bot; the controlling peer has network authority, and bots are simulated by the host.
- Fairies are chosen in the lobby (`Scripts/Networking/Lobby.cs` keeps the seats on the host, `Scripts/Core/LobbyPlayers.cs` is the local side), over a level that is already loaded; only then does the host give each player their fairy. A player who leaves turns their fairy back into a bot.
- Swapping (prototype): aim at a bot fairy (she is highlighted) and press `E` / gamepad `Y`, or press `Q` / gamepad `LB` to jump to the next free fairy. The host validates every swap, so two players cannot take the same fairy. The fairy left behind becomes a bot and stays where she was (the "park" behavior).
- Bots have two orders: **wait** (the default) and **follow**. A fairy that a player swaps away from waits in place and keeps whatever she was doing: standing on a plate, holding an object, keeping her magic on, clinging, hanging on a rope or sitting on the frog. Parked magic drains energy at 0.15/s (a player's drains 0.2/s for Swift and 0.5/s for Lantern), so it eventually runs out: few-player groups can still solve big puzzles, but under time pressure.
- Bot orders (prototype): aim at a bot and press `C` / gamepad `B` to toggle "follow me" / "wait here"; `Z` / D-pad up orders all bots to follow, `V` / D-pad down orders all to wait. Any player can order any bot; the host validates. A bot follows the *player*, so she keeps following after the player swaps fairies.
- Bot companions (first version, so one player can play with three bots): bots know what they *can* do but not what they *have* to do. An oracle on the host knows every affordance in the level and which door it opens; each bot's mind only gets hints as the group stays stuck at its goal (the nearest closed door or sprout): 0-15 s she looks around, 15-45 s she tries things near her (sometimes the wrong one, e.g. a decoy jar, and notices when something reacts), 45-90 s she goes for what matters, then acts directly. Only new progress resets the clock. Bots plan as a team in small ways (one per element; a free bot takes a friend's place on a plate so she can do what only she can; Small offers herself to a Heavy player for a plate nobody reaches; a friend pulling at a boulder alone gets the strongest free bot's help). A thought bubble over the head shows what she thinks (thinking, curious, idea, happy, puzzled). **Help here** (`G` / D-pad right): aimed at an element, the best-suited free bot comes and works it out with her own abilities (a flyer hops via a grown branch, a seed or a clinging Heavy to reach a ledge; Irupe calls Ipe for the branch that leads to a flower, and a request at a golden mark or a seed also sends a free friend to what it leads to); aimed at a bot, she comes over and looks for something to do. A player's request may interrupt a bot's own ideas, never another request.
- Following (prototype): the bot walks a route on a navigation map baked from the level's static geometry (so she goes around walls; doors, stones and hidden platforms are not part of the map, and with no route she steers in a straight line). She walks until about 2.2 m from her leader (more when carrying), hops when blocked by a wall, and, unless she is carrying something, teleports behind the leader after 2.5 s stuck or when more than 30 m behind. She never walks off a drop deeper than 4 m: at a precipice she stops and waits for a way across, and a catch-up teleport only lands on solid ground. A following bot that holds an object carries it along, so two fairies can move the boulder with only one player. Magic stays on while following (e.g. a following Lantern lights the way), but a Swift holding her magic stands still, and a Heavy told to follow lets go of a wall or rope.
- Flower magic (prototype): on LMB / RT. Swift and Lantern hold it and it drains energy (Swift 0.2/s, Lantern 0.5/s; energy does not recharge while it is on, and if it runs out the magic stays off until the button is released). Each fairy's input and action state are replicated; the host applies the effects on the world and replicates the results.
  - **Heavy (strength):** any fairy can grab a heavy object (hold F / X; Heavy can also use LMB / RT) and adds her strength (Heavy 3, others 1). The object lifts when the total reaches its weight: stones weigh 3 (Heavy alone), the boulder weighs 4 (Heavy plus one helper). Carriers move at 60% speed and cannot jump or fly. Objects also hold pressure plates down. Heavy also clings to marked walls, hangs on ropes, picks up Small and throws (3.10). None of this drains energy.
  - **Small (animals):** next to the frog, a press mounts it and another press dismounts (3.10). On foot she fits through low gaps; test station: a caged flower behind one, which she pollinates by touching it.
  - **Swift (growth):** holding the magic on a seed or golden mark within 15 m grows it: a seed becomes an elevator that lifts whoever stands on its leaf pad (2 m/s, up to 5 m), a mark grows a branch platform. Both wither when released. She stands still while holding, and has one air dash per time in the air (right mouse / `RB`).
  - **Lantern (light):** her light grows brighter and reveals hidden platforms within 10 m, which become visible and solid; her visible light has the same 10 m range, and the distance counts to the platform's nearest edge. When the light leaves, a platform stays solid for 1.5 s and blinks during the last 0.7 s. The same light shows wall clues, finds chests for good and draws moths. Test station: a hidden staircase to the 6 m ledge.
- Levels: the host picks a level in the menu: the forest (hub + Caatinga, the default), the Caatinga alone, the test course, one lab per fairy or the style lab (art test). Joining clients load the same level before anything else, and level objects only replicate to peers that finished loading. The test course has stations for the magics (the frog is only in the Small lab).
- Respawn: a fairy who falls out of the world (or is caught by a moth) reappears at the group's last checkpoint (the highest-order checkpoint any fairy has reached), or at the level's spawn before the first one. A checkpoint can wait for triggers (like a door) and counts only once they are all active, so one fairy thrown past a puzzle does not bring the others with her at the next respawn; Level 1's two wait for the bridge to be locked. Late joiners receive the checkpoint from the host.
- Testing shortcuts: `--press=<a,b>` holds input actions (e.g. `magic`, `grab`, `bots_follow_all,move_forward`) one second after getting a fairy; `--log-positions` makes the host print every fairy's position every two seconds.
- Problem reports: `F9` opens a form (screenshot taken without the pause menu, free text up to 1500 characters, Send / Cancel). The report goes to the developer's Discord channel; local split-screen pauses while the form is open.
- The camera lives in `Scripts/Camera/CameraRig.cs` (`CameraBoom.cs` finds it room among walls and ceilings) and the HUD in `Scripts/Camera/PlayerHud.cs`: one of each per local player (one online, up to four in split-screen), following whichever fairy that player controls.
- Testing shortcut: `--auto-swap` swaps to the next free fairy one second after getting one.
- Prototype fairy stats (placeholders, to tune in playtests):

| Fairy | Size | Speed | Jump | Energy (s) | Max flight height |
|---|---|---|---|---|---|
| Heavy | 1.3x | 5 | 6 | 1.5 | 2 m |
| Small | 0.6x | 6 | 7 | 0.5 | 1 m |
| Swift | 0.9x | 9 | 8.5 | 2.5 | 4 m |
| Lantern | 1.0x | 6 | 7 | 3 | 4 m (glows, emits light) |

- Test course: a low tunnel only Small fits through, a 3 m ledge (Swift and Lantern can fly onto it) and a 6 m ledge (out of reach by flight: use Swift's seed or Lantern's hidden staircase).

## 6. Roadmap

The detailed, up-to-date plan with every workstream is in [ROADMAP.md](ROADMAP.md). Summary:

1. **Prototype (done):** walking character, LAN co-op, one two-player puzzle.
2. **Fairies and magic (done):** third-person camera, four fairies, bots and swapping, first version of all flower magic.
3. **Bots and design lock (done):** bots follow the group; main design questions closed (story parked for later).
4. **Vertical slice (in progress):** the hub plus one polished biome area with 2 to 3 chained puzzles.
5. **Online play and proximity voice chat (in progress).**
6. **Content:** remaining areas, final and secret areas.
7. **Polish and release:** menus, settings, language option, builds.
