# v0.3.10 the picture: aircraft, trails, strip and hangars (issue 89)

**First part: the aircraft,** their loads, smoke, dust and wrecks. The strip, the hangars and the trees under them come in the second pull request; crews, signs and map marks in the third.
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

## Worth knowing
- **The near level has no glass.** Its crew come in the third part; until then a close look shows an empty cockpit.
- **How many bombs still hang is counted by the picture,** from what leaves near the aircraft: `CraftView` doesn't say. A war loaded in the middle of a strike shows full hooks until it is loaded again.
- **A wreck's thrown pieces** fall the same way each time the war is loaded, but they aren't in the rules: nothing bumps into them.
- **A bug guest** is shown only the aircraft his bugs see, and neither its load nor its boxes: to him the hooks are empty.

## Changed in shared files
`FxRounds.cs` (partial, six models, rays), `FxRounds.Darts.cs` (clinker's own model), `EffectsPart.cs` (three small hooks), `PlanetLook.cs` (one record), `planet.json` and `settings.json` (`look.craft`).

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
