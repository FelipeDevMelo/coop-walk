# CoopWalk (working title)

A cooperative 3D puzzle game for 2 to 4 players, built with **Godot 4.7** and **C#**.

Four fairies, each one a flower of the Brazilian flora, work together to revive their dying enchanted forest. Every area of the forest is a Brazilian biome, and every puzzle needs the group to combine their bodies and flower magic.

> **Status:** early prototype. The core co-op loop, networking and fairy swapping work; art, areas and flower magic are still to come. See the [Game Design Document](GDD.md).

## Inspirations

- **Gameplay:** *Big Walk*, *It Takes Two*, *Split Fiction*
- **Ambience:** *Pan's Labyrinth*, *The Legend of Zelda: Ocarina of Time*

## The fairies

Each fairy pairs a physical identity (body type with a strength and flight trade-off) with the magic of her flower.

| Fairy | Flower | Body | Flower magic (planned) | Biome |
|---|---|---|---|---|
| **Heavy** | Cactus (mandacaru) | Big and strong; flies low and briefly | Moves and holds heavy objects | Caatinga |
| **Small** | Orchid / bromeliad | Tiny; fits through gaps, flies high and long | Calls and controls small animals | Atlantic Forest |
| **Swift** | Golden trumpet tree (ipe-amarelo) | Fast, long jumps | Makes plants grow into climbable platforms | Cerrado |
| **Lantern** | Victoria water lily | Average body, glows | Light that reveals hidden paths | Amazon |

## What works today

- **LAN co-op for up to 4 players** over ENet, with the host deciding puzzle state.
- **Bots and live swapping:** fairies without a player are bots. Aim at a bot fairy and swap into her at any time; the fairy you leave stays where she was, still pressing a plate. This lets 2 players handle puzzles designed for 4.
- **Free third-person camera** with keyboard + mouse and gamepad support.
- **Per-fairy movement:** size, speed, jump and limited flight powered by an energy bar that recharges on the ground.
- **A first co-op puzzle:** two distant plates must be pressed at the same time to open a door.
- **A fairy test course:** a tunnel only Small fits through, and ledges that show each fairy's flight ceiling.

## Controls

| Action | Keyboard + mouse | Gamepad |
|---|---|---|
| Move | `W A S D` | Left stick |
| Camera | Mouse | Right stick |
| Jump | `Space` | `A` |
| Fly | Press jump again in the air and hold | `A` again and hold |
| Swap to the bot fairy you aim at | `E` | `Y` |
| Swap to the next free fairy | `Q` | `LB` |
| Free the mouse | `Esc` | - |

## Running the project

**Requirements**

- [Godot 4.7, .NET edition](https://godotengine.org/download)
- [.NET SDK 8](https://dotnet.microsoft.com/download)

**Steps**

1. Open the project folder in the Godot editor.
2. Build the C# solution (`Alt+B`, or the hammer icon).
3. Press `F5`. Pick a starting fairy, then **Host** or **Join** (default IP `127.0.0.1`).

**Testing multiplayer on one machine**

Use *Debug > Customize Run Instances*, enable multiple instances and give each one launch arguments:

| Argument | Effect |
|---|---|
| `--host` | Host a game on start |
| `--join=127.0.0.1` | Join a game on start |
| `--fairy=heavy` / `small` / `swift` / `lantern` | Pick the starting fairy |
| `--auto-swap` | Swap to the next free fairy one second after spawning (for automated tests) |

The game also runs headless, which is how the networking is smoke-tested:

```
godot --headless --path . -- --fairy=small --host
godot --headless --path . -- --fairy=heavy --join=127.0.0.1
```

## Project structure

```
Main.tscn              Entry scene
Scripts/
  Main.cs              Network menu, world, fairy control and swapping, puzzle logic
  Player.cs            A fairy: body, movement, flight, network sync, bot role
  CameraRig.cs         Local camera, HUD and swap targeting
  Fairy.cs             Fairy types and stats
  InputSetup.cs        Keyboard, mouse and gamepad bindings
GDD.md                 Game Design Document
docs/                  Design summary (PDF)
```

## Roadmap

1. ~~Prototype: walking, LAN co-op, one two-player puzzle~~
2. ~~Third-person camera, four fairies, bots and swapping~~
3. Flower magic, starting with Heavy's strength (carrying objects together)
4. Vertical slice: the central hub and one polished biome area
5. Proximity voice chat and online play beyond LAN
6. Remaining areas, polish and a language option
