# Architecture and growth rules

`Core/Game.cs` is the composition root: it creates the systems and orders each host frame. The host
is authoritative; clients send requests and the host replicates the result.

A player is not a peer: one machine can hold up to four. Systems identify players by `PlayerId` (peer
and seat); a request RPC carries the seat and the host adds the peer it came from (`PlayerId.OfSender`).

## Where things go

| Adding | Do this |
|---|---|
| A level | A scene in `Levels/` or a class in `Scripts/Levels/`, then one line in `LevelCatalog` |
| A test playground | A class in `Scripts/Levels/Labs/`, then one line in `LevelCatalog` |
| A level element | A class in `Scripts/Levels/Elements/`. Doors react to `ITrigger`; host-decided state uses `IHostSimulated` and `Net.LevelSync` |
| A builder two code levels need | `CodeLevel` |
| A scripted test | Derive from `TestScenario`, one line in `DebugShortcuts.Scenarios`, expected lines in `tools/smoke-test.ps1` |
| Something done once and for good, to be saved | `IKept` on the element, with a fixed node name; `Progress` finds, saves and restores it |
| Session state a late joiner cannot work out alone | A `SendStateTo(peer)` on the owning system, called from `LevelManager.RequestJoinState` |

## Rules

1. **One node class per file**, named after the class. Folder matches namespace.
2. **Aim under 300 lines; 400 is the hard limit** (the smoke test fails above it). Split by
   responsibility, not into `partial` halves.
3. **`Game` and the menus hold no game rules.** They wire, order and call.
4. **Systems talk through small public methods**, never each other's fields.
5. **Nothing outside `Scripts/Debugging/` may depend on it**: release builds leave that folder out.
6. **Abstract on the second real use**, not in advance. A copied helper moves to a shared base;
   a single use stays where it is.
7. **Delete what is no longer used** (code, labs, test flags) in the change that makes it obsolete.
