# v0.3.10 the picture: aircraft, trails, strip and hangars (issue 89)

**First part: the aircraft,** their loads, smoke, dust and wrecks. **Second part: the strip, the hangars** and the trees under them. Crews, signs and map marks come in the third.
**Built and read, never run:** nobody has looked at any of this in the game. Sizes, thickness, colours and speeds are first guesses.
**Nothing shows yet on main:** the models come in with the two art branches (69, 70). Until then no aircraft is drawn and the log says so once. Never a stand-in.

## What is seen now
| What | How | Where |
|---|---|---|
| An aircraft | Its own model, piece by piece, in the army's paint, between the places the last two ticks gave it. Three levels by its size on the screen | `Flight/AirPass.cs`, `Flight/AirPart.cs`, `shaders/air*` |
| Its moving pieces | Arms lean with its speed and back when it brakes; fans, flaps, air brakes, legs, rolling wheels, bay and side doors, ramp, clinker flap, turret and gun, ropes running out | `Flight/AirPart.Pieces.cs`; every place, axis and range from `<craft>.vehicle.json` (`Flight/AirModel.cs`) |
| A dead engine | On the Lifter Mach 1 its own fan slows and turns in the wind. On the Billygoat one shaft joins both, so both turn until both engines are out (plan 20) | the same |
| What hangs under it | Bombs, baskets (empty ones stay), fire bombs, smoke, rockets, the big bomb, the Billygoat's rocket tips. One fewer for each that leaves | the same, `LetGo` |
| Its damaged look | The damaged hull below `war.json` `vehicleLooks.damagedBelow`, as our vehicles | `AirPart.Draw` |
| Its smoke | One ribbon each: brown, black when hurt, carried by the wind. It hangs on after the aircraft is down. The 16 nearest the view | `Flight/AirTrail.cs` |
| Dust | A ring blown outward under anything lower than 30 m with its fans turning; spray over water, little off mud | `Effects/EffectsPart.Craft.cs` |
| A wreck | Its own model, flat if it glided in, nose down if it spun in; two pieces fly off and lie by it; it smokes as a truck's wreck does | `AirPart.DrawWrecks` |
| Bombs, baskets, fire bombs, smoke, big bomb, clinker falling | Each its own model (`FxRounds.ModelOf`), nose along its way | `Effects/FxRounds.cs`, `FxRounds.Craft.cs` |
| The cannon's rounds | A streak, as the Sky gun's | the same |
| Shadows | In the sun's cascades and, with ray tracing, in the rays. **Falling things had no sun shadow with ray tracing at all: they have now** | `AirPass.AddRays`, `FxRounds.AddRays` |
| An aircraft's rocket | Ends at its burst (`Blast` with What 27). It would have flown on past it | `EffectsPart.cs` |

In flight an aircraft fades when it is about to pass through the commander's eye. Its shadow stays.

## The strip and the hangars
`Places/StripDraw.cs` (part of `PlacesPart`), `Ground/StripGround.cs`. Models: `docs/reports/v0310-art-field.md`.

| What | How |
|---|---|
| A piece only ordered | The finished piece's ghost, until its ground is levelled. The old line ghost (10 m steps) is gone for strips |
| Its stages | Levelled earth; stone under the roller; planks going down one by one; laid, in one of four looks that stays with the spot. Bars at both ends |
| Slope | Each piece is sheared along the strip's plane, so joints have no step: `PlaceInstance.Cut.Z` -1, in the shader, the shadows and the rays |
| Holes | Nearer than `look.strip.near`, a broken piece is 30 cells of 6 m. **Which cells are holed is read from the ground**, so the planks are torn where the crater is. Farther off, one model |
| Planks carried off by bugs | Broken with no crater: three cells with lifted planks |
| Mending | Once the crater is filled its cells are patched one by one; the patches stay |
| Lanes, links, aprons | A lane beside each piece that has one; a holed lane uses the strip's own cells (two wide, five long). The apron's lines curve toward home |
| Crossing | Boards on both sides of each laid piece. `RedPieces`: OPEN drops and the lamp burns red; by night that piece's own lamps light |
| A hangar | Two building stages that rise, whole, hurt (under `look.strip.hurt`), ruin, burnt out. Winches, a lamp for each bay (on: ready; blinking: loading), trolleys when near |
| Standing on it | The planks lie 12 cm above the rules' ground. Men, vehicles, aircraft and wrecks stand on them, and in a hole they stand in the hole |
| Trees | None on a levelled piece or within 12 m of it, on a lane or on a hangar's ground. The wood is planted again only when that changes |

**Checked without the game:** 3,200 cells at random headings and slopes: each lies on the strip's plane within 0.01 mm, and the floor under a man is the cell drawn there. All 41 models load, and every name asked for is there.

**For the hangar track:** the building's kind must be called `hangar`. `HangarNow.Number` is the building's. `Left` is drawn as the bay at the hangar's own -X (one bar on the roof), `Right` at +X.
**For the art-field branch:** `place.frag` changes two lines near its own; both stay. Ghosts had no colour for its three new layers (they would have been black): `ghost.vert` has them now.

**Not there yet:** trolleys stand still and winches don't turn until the crews come (third part). A broken end piece shows no bars while it is drawn in cells. Men carried in vehicles and things lying on the ground aren't lifted the 12 cm.
Patches are the picture's own memory: after loading a save a mended piece looks new. A bug player gets no bars at the ends, as he isn't told where a strip ends.

## Worth knowing
- **The near level has no glass.** Its crew come in the third part; until then a close look shows an empty cockpit.
- **How many bombs still hang is counted by the picture,** from what leaves near the aircraft: `CraftView` doesn't say. A war loaded in the middle of a strike shows full hooks until it is loaded again.
- **A wreck's thrown pieces** fall the same way each time the war is loaded, but they aren't in the rules: nothing bumps into them.
- **A bug guest** is shown only the aircraft his bugs see, and neither its load nor its boxes: to him the hooks are empty.

## Changed in shared files
`FxRounds.cs` (partial, six models, rays), `FxRounds.Darts.cs` (clinker's own model), `EffectsPart.cs` (three small hooks), `PlanetLook.cs` (two records), `planet.json` and `settings.json` (`look.craft`, `look.strip`).
Second part: `PlacesPart.cs` (hooks), `PlacePass.cs` (slope in the rays), `place_common.glsl`, `place.frag`, `ghost.vert`, `TrenchWorks.cs` (`Cleared`), `Picture.cs` (one call), `CrowdPart.cs` (`Floor`).

## Every new array, and the line that clears it
None is kept by body, squad, building or the rules' aircraft slot. The picture looks an aircraft up by its `Number`.

| Array | Kept by what | Cleared by |
|---|---|---|
| `_flown` (64) | a slot of the picture's own, found by `Number` | `OnTick`: `_flown[k] = default` when the aircraft is no longer listed; `New` fills a taken slot whole; all of it when an older save is loaded |
| `_angle`, `_angleWas` (64 x 32), `_spin`, `_rate` (64 x 4) | the same slot | `New`: `Array.Clear` on that slot's part |
| `_wrecks` (64) | a wreck's `Number` | `Wrecks`: those no longer listed are closed up; `_wreckN = 0` when an older save is loaded |
| `AirTrail._lines` (64), `_spots` (64 x 64) | an aircraft's `Number` | `Frame`: `l = default` once its smoke is gone; `Of` starts a taken line with no places; `Clear` when an older save is loaded |
| `_lastRound` | a round's Serial | `OnTick` when an older save is loaded |
| `_view`, `_all`, `_rounds`, `_lowCraft`, `_nearCraft`, `_at`, `_turn`, `_was`, `_turnWas`, `_near`, `_off` | nothing: filled before each use | not needed |
| `AirPass._ones`, `_craft` | nothing: this frame's list | `Begin` |
| `PlacesPart._deckOf`, `_deckHome` (8), `_decks` (8 x 3 x 32), `_boards` (8 x 32) | a slot of the picture's own, found by the strip's `Number` | `FreeDeck` when the strip is no longer listed and when a slot is taken; `Shift` when it grows at its home end; `Decks` clears a piece that is no longer laid; all of it when an older save is loaded |
| `StripGround.Now` | nothing: replaced whole | `Floors` when a strip or hangar changes; null with a new battle |
| `GroundDressing._bare` | nothing: the last `StripGround` | `Cleared` |
| `_strips`, `_stripSlot`, `_hangars`, `_floorStrips`, `_floorLots`, `_floorOpen` | nothing: filled before each use | not needed |
| `AirPass` models, masks, paint | a model file | never: loaded once; freed in `Dispose` |

## Cost, on paper
Not measured. Target for the owner's run: 1.0 ms for the fight, 0.5 ms for the base.

| What | Triangles near | Middle | Far |
|---|---|---|---|
| Sparrow with six bombs | about 29,000 | about 9,000 | 1,000 |
| Billygoat | about 24,000 | about 9,000 | 1,200 |
| Lifter Mach 1 | about 38,000 | about 11,000 | 1,800 |

- One draw for each model, level and part, however many fly: at most about 10 for Sparrows, 10 for Billygoats, 14 for Lifters, in the prepass, the colour pass and each cascade.
- **Parked aircraft keep the kept shadows:** the cascades are drawn again only when a piece has moved.
- Smoke: one draw, at most 16 ribbons of 60 pieces. Dust: at most 10 puffs a tick for all of them, from the list the vehicles' dust uses.
- Rays: the far level only. Nothing is made per tick or frame.
- A battle without a base (no war) loads none of it.
- **A strip of 900 m,** whole: 30 pieces, 60 boards: about 80,000 triangles if all of it were near; from where all of it is seen, under 12,000. Each model is one draw a level.
- A broken piece near: 32 small models instead of one. A hangar near: about 40,000 triangles with its apron, winches, lamps and trolleys; far, 2,000.
- Strips and hangars keep the kept shadows; they are drawn again when a stage, a hole or a hangar's look changes. Holes are read from the ground twice a second, 150 places a broken piece.
