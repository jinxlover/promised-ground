# v0.3.10 bugs and minds (issue 85), first part: burnt woods

Plan: `docs/v0310/20-aircraft-plan.md` section 7.3. File: `War/BattleSim.War.Woods.cs`. The rest of the issue waits for asks (84).
**Built and read, never run:** no test and no game run, as the rules say.

## What happens
| When | What |
|---|---|
| A fire burns in a 64 m square of wood | Each second counts, whoever lit it: a Flame bug, the Sower, a wreck, a burning building, clinker. Two fires in a square burn it no faster. Times with no fire between don't put it back |
| 30 s in all (`woods.burns`) | The square is burnt, for good |
| A burnt square | Those who choose a way count it as open ground. It hides nobody from the air |

A lone tree on open ground is no wood: such a square never burns down.

## For the tracks that come after
- **picture:** `CopyBurntWoods` is filled now. `Ground/TrenchWorks.cs` `Wood` must stand dead trunks (`dead_tree_a` to `_d`) in those squares, and plant again when their number changes. Nothing is drawn differently yet: a burnt wood still looks whole.
- **strike, and the rest of 85:** ask `TreesHide(x, z)` whether trees hide somebody from the air. Nobody asks it yet, so woods hide nobody so far.

## Changed in shared files
`WayMaps.cs` (`Relower`, `Trees`, `Burnt`), `PlanetLand.cs` (`Grows`, `WoodSlow`).

## Every new array, and the line that clears it
| Array | Kept by what | Cleared by |
|---|---|---|
| `_smoulders` (128) | nothing: a square of the map | `StepWoods`: `m = default` as it burns down. Full: the one that burned longest ago is written over |

## Cost
Once a second, and only while something burns: each fire (256 at most) looks through 128 squares. A square new to the list also asks the land once and looks through the burnt ones (1,024 at most).
