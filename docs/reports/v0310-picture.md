# v0.3.10 the picture: aircraft, trails, strip and hangars (issue 89)

**First part: the aircraft,** their loads, smoke, dust and wrecks. **Second: the strip, the hangars** and the trees under them. **Third: who and what is aboard,** the work at the bays, signs and map marks.
**Built and read, never run:** nobody has looked at any of this in the game. Sizes, thickness, colours and speeds are first guesses.
The models are in main (#118, #121, #126); main as of 13 December (strike, cover, lift, hand, minds, sound) is merged into this branch. **One thing waits: the flyers' bodies** (`upstairs/v0310-art-crew`, still being worked on). They join by themselves: see "The flyers".

## What is seen now
| What | How | Where |
|---|---|---|
| An aircraft | Its own model, piece by piece, in the army's paint, between the places the last two ticks gave it. Three levels by its size on the screen | `Flight/AirPass.cs`, `Flight/AirPart.cs`, `shaders/air*` |
| Its moving pieces | Arms lean with its speed and back when it brakes; fans, flaps, air brakes, legs, rolling wheels, bay and side doors, ramp, clinker flap, turret and gun, ropes running out | `Flight/AirPart.Pieces.cs`; every place, axis and range from `<craft>.vehicle.json` (`Flight/AirModel.cs`) |
| A dead engine | On the Lifter Mach 1 its own fan slows and turns in the wind. On the Billygoat one shaft joins both, so both turn until both engines are out (plan 20) | the same |
| What hangs under it | Bombs, baskets (empty ones stay), fire bombs, smoke, rockets, the big bomb, the Billygoat's rocket tips. **As many on each hook as there are passes,** in a bunch; one fewer for each that leaves | the same, `Hangs`, `LetGo` |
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
| Its stages | Levelled earth; stone under the roller; planks going down one by one; laid, in one of four looks that stays with the spot. Bars at both ends, also where an end is broken or mended (`strip_cell_bars`, `_2`, `strip_sill`; an end is drawn in cells from any distance). A broken piece keeps its middle line (`strip_cell_line`, `_a`, `_b`) |
| Slope | Each piece is sheared along the strip's plane, so joints have no step: `PlaceInstance.Cut.Z` -1, in the shader, the shadows and the rays |
| Holes | Nearer than `look.strip.near`, a broken piece is 30 cells of 6 m. **Which cells are holed is read from the ground**, so the planks are torn where the crater is. Farther off, one model |
| Planks carried off by bugs | Broken with no crater: three cells with lifted planks |
| Mending | Once the crater is filled its cells are patched one by one; the patches stay |
| Lanes, links, aprons | A lane beside each piece that has one; a holed or mended lane uses the strip's own cells (two wide, five long), a quarter turn round as a lane's planks lie across it, with its line and its edge (`strip_cell_lane`, `strip_lane_side`). The apron's lines curve toward home |
| Crossing | Boards on both sides of each laid piece. `RedPieces`: OPEN drops and the lamp burns red; by night that piece's own lamps light |
| A hangar | Two building stages that rise, whole, hurt (under `look.strip.hurt`), ruin, burnt out. Winches, a lamp for each bay (on: ready; blinking: loading), trolleys when near |
| Standing on it | The planks lie 12 cm above the rules' ground, the link's 16.5, a lane's from 20 to 32 m beside the strip's middle. Men, vehicles, aircraft and wrecks stand on them, and in a hole they stand in the hole. So do vehicles on their springs (wheel by wheel), wrecks, the fallen, crates and what lies about |
| Trees | None on a levelled piece or within 12 m of it, on a lane or on a hangar's ground. What was levelled once in this war stays bare, also after a hangar fell or a strip was taken down; a save loaded later has its trees back there. The wood is planted again only when that changes |

**Checked without the game:** 3,200 cells at random headings and slopes: each lies on the strip's plane within 0.01 mm, and the floor under a man is the cell drawn there. All 41 models load, and every name asked for is there.

**After the review of #117:**
- **Kept shadows go by model.** Each strip and hangar model has a fingerprint of what is drawn of it (`KindDraw.Shape`); a hangar going up counts in twentieths, as every building does, and a ruin in the same 64 steps as every ruin. Worth knowing: the
  place pass has one mark for all its kept shadows (`PlacePass.ShadowVersion`), so any change redraws all places once. What helps is that nothing marks a change that can't be seen: lamps, cranks, boards and rolling trolleys never do.
- **An ordered strip always shows.** Main has the pieces' models now, so it shows their ghosts, with the hand's outline (`StripTool.Marks`). Were a model missing, the old line ghost comes back by itself.

**For the hangar track:** the building's kind must be called `hangar`. `HangarNow.Number` is the building's. `Left` is drawn as the bay at the hangar's own -X (one bar on the roof), `Right` at +X.
**For the art-field branch:** `place.frag` changes two lines near its own; both stay. Ghosts had no colour for its three new layers (they would have been black): `ghost.vert` has them now.

**Not there:** blood on the ground lies under the planks, so a strip shows none. Patches are the picture's own memory: after loading a save a mended piece looks new. A bug player gets no bars at the ends, as he isn't told where a strip ends.

## After the review of the whole release
- **`AirPart.EngineRuns` says whether an engine runs,** for fans, dust, grass, fire and sound alike. In its bay it is out, also while it is worked on and while the winch draws it in (`Backs`); nobody sits in one that is worked on.
- **A small card takes the last sets at half size** (`MeshPass.OwnShare`, 0.4 of the card's memory at full size; men and bugs come first). From 11 GB on everything is full. Read, never seen on such a card.

## Who and what is aboard, and the work at the bays (third part)
| What | How | Where |
|---|---|---|
| Men aboard | Bodies with `Where` 7. The rules lay them out flat and give a height over the ground that runs away under them; drawn so they would bob and stand upright in a hull that leans. Each is put back into the aircraft's own frame and drawn with it: seats, racks, ramp, door, ropes. Faded with it too | `Crowd/CrowdAboard.cs`, `AirPart.HullOf` |
| Stretchers in the racks, crates on the rollers and on the hook | The same way; leaning by the strip's shear (`Cut.Z` -1) | `Places/CraftHold.cs` |
| Hook, wire, winch, ramp | Hook as far down as `CraftView.Hook`; the wire stretched to it; the drum turns; in the air the ramp hangs straight down, out of its way. A crate goes out over the ramp, the hook comes up empty | `Flight/AirPart.Crew.cs` |
| The Lifter Mach 1's door guns | Both poses from the file's `door_guns`: they swing out only when the door is all the way back, and the door shuts only when they are in. Each stays on its own last round | the same, `Guns`, `Hand` |
| The Billygoat's door guns | One man for both: the gun he is at follows `DoorYaw`, `DoorPitch`; the other points 45 down (`door_guns`). He turns about in 1.2 s | the same |
| The crew | Every seat from the file's `crew`; a door gunner goes round his gun's pin with it, and rises and stoops with its grips. Only near, with the panes out. Nobody sits in one that is parked | the same, `Crew` |
| The Billygoat's lamp | Looks where the chin gun does; by night its pool and beam lie where the rules say its crew sees. One lamp in all | `CraftHold.cs`, `CraftLamp` |
| Trolleys | Held by the man who pushes: wheels roll by the metres. He draws it back by the same bar, walking backwards with both hands on it (the pushing clip the other way round: `Crowd/CrowdTrolley.cs`). The bombs' trolley takes any load under a wing. Left standing, it stays until its man comes for it (v0310-trolley). The big bomb has its own, beside its bomb: shoved under the open bay, jacked up, down again before it leaves | `Places/HangarWork.cs` |
| Winches | The crank goes with the men's clip and ends its turn when they let go | the same |
| Loading | What is fetched lies on the trolley and grows less; the bomb two men lift is in their hands; hooks fill one by one where they stand. **Taken off:** the trolley comes empty, the hooks empty one by one, what comes off lies on it | the same, `AirPart.Bays`, `HungAt` |
| Signs | From 600 to 900 m of view, for each aircraft that flies for the player, and the one in hand wherever it stands (`CraftHand.Chosen`, with a bone rim): its picture, a point the way it goes, its health, the medics' square. It gives way to every other sign | `Play/WarMarks.Craft.cs` |
| Both maps | A point where each flies, the way it goes; on the big map its picture. The bugs' player: those his bugs see or feel, in red, with his layer of men | `Play/WarMap.Craft.cs` |
| The bugs' player | An arrow at the window's edge to each aircraft his bugs know of that is out of the view: its picture, a point, a number where several lie together. It keeps off panels and signs. An orange edge round the sign of a household with one of its own under a line | `Play/WarMarks.Aloft.cs` |
| Cannon | A flash at the muzzle, every third shell a tracer, spurts where they strike | `EffectsPart.cs`, `FxRounds.cs` |
| Crates aboard | As full as they will stand there (`CraftView.Packed`) | `CraftHold.cs` |
| The fans' air | Lays the grass flat in running rings and leans the plants, under the four nearest the view | `Render/CraftWind.cs`, `ground_common.glsl` `craftWash` |
| An engine's fire | By night it lights what is near: one in all, the nearest to the middle of the view | `Flight/AirPart.Wash.cs`, `CraftLamp` |
| Men look up | Idle men within `looksUp` turn after one that flies by, as far as their idling lets them look | `Crowd/CrowdAboard.cs` `LooksAfter` |
| Bombs' smoke | A cloud for every third bomb or rocket of a strike, four at most, none for shells, small bombs and fire bombs | `EffectsPart.Craft.cs`, `Clouded` |
| The view trembles | Under our bombs near its middle; never while he builds, has an order or a call in hand, aims a gun himself or drags a line or a box | the same, `Jolts`; `OrbitCamera.Sway` |

**Checked against the models as merged:** a sidecar's `"piece": null` (`door_turn_l`, `_r`) is a turn with no model; `lifter_gun_arm_r` is its own file; the Billygoat's block `door_guns` is read; the seats and racks are where the rules put the men;
every piece wears its hull's maps, mask and paint (all masks 1024, as they must be); no code of the aircraft reads `height` from a `.body.json`, so 0 and below do no harm; the strip's edge lamps are never made lights. All three files were read whole
by the game's own reader, every model named is there.
**A fault found on the way:** a Sparrow has two or three passes of six, but the picture hung six in all: the second pass fell from empty hooks. It is read now from `CraftView.Passes` (and `Rockets` for a Billygoat's tubes).
**Another, found going through the plan again:** each cannon shell was drawn twice, once as a rifle's streak and once as itself, and each took one of the 32 smoke clouds. And vehicles on springs sank 12 cm into the planks; the report had said they didn't.

### The flyers
`Flight/AirPart.Flyers.cs` is the one place where they plug in. `Dirtside.csproj` leaves it out until `Crowd/CrowdCrews.cs` (the crew art's) is there; with both, the crews are drawn and the near panes go, with nothing more to do. Without the flyers' model the panes
stay in, so nobody looks into an empty cockpit. No more men are seated than the aircraft's row in `craft.json` says: the Lifter Mach 1's fourth seat stays empty with its crew of three. Tried: this branch with art-crew, hand, medics and minds merged builds with 0 errors. The only conflict with art-crew is in `tools/release_needs.txt`, between it and main: keep both lists.

## Worth knowing
- **Trolleys are worked out, not told.** The rules say where the men are and how far the work is, and send a man to a trolley before he draws or pushes it: while his act is `PushTrolley` he has it in his hands (`Part` 0: he draws it, later he pushes it). If `HandPlace` (`BattleSim.War.HangarLoads.cs`) moves a place, look at the pushed-to places in `WorkTick`.
- **No trolley rolls to a man by itself any more** (v0310-trolley, `docs/reports/v0310-hangar.md`): the clock of a piece of work waits until its men are there, and the picture followed the old clock in four places, now changed (`Rolls`): it was put back to
  the store when nobody looked, it was taken along by whoever walked past it, up to 3 m off, it swung before him faster than he turned, and the big bomb's was never brought back. It turns about his hands now.
  Left: after an older save or on joining a game it stands at the store, though the rules may have it beside the aircraft; its man then walks back with empty hands, once. Is the load changed while he pushes, it can be up to 1.5 m from his hands when he takes it again.
- **Two trolleys near one another.** The big bomb's swings past the bombs' one as it leaves the store; for about a second their corners can touch.
- **The rockets' own trolley** (`hangar_trolley_rockets`) isn't drawn any more: the bombs' one carries the rockets, so that none is changed for another in sight.
- A load that is being hung when the aircraft is sent out goes back to the store in the rules; what hung already vanishes from its hooks.
- **The plan's "heads turning"** is the whole man turning a little: our men have no neck the crowd can turn by itself.
- Nothing hangs on the medics' lifter's outside but the white square painted on its doors; its sign has the square.
- **A wreck's thrown pieces** fall the same way each time the war is loaded, but they aren't in the rules: nothing bumps into them.
- **A bug guest** is shown only the aircraft his bugs see, and neither its load nor its boxes: to him the hooks are empty. He gets no signs of ours.
- **Settings:** the lowest values of the aircraft's and hangars' looks were nought; none can switch anything off now.

## The last review, finding by finding
All nine were real and are fixed.
| Finding | What was done |
|---|---|
| Online, men aboard jump over trenches | `RemoteWar.One` takes the middle of the two heights themselves for a body aboard in both frames. Nothing else changes |
| Online, a bomb too many on each hook | `AirPart.Works`: once Passes has changed, old news of that work counts no more. The other way round too (the hangar's news is read at once, the frames wait 125 ms, so it can be ahead): what was shown stands until Passes follows |
| Wheels in the link's planks, the lane a metre off | `StripGround.Lift` knows the link and the lane's true place |
| No sign for the aircraft in hand | Read from `CraftHand` |
| Trees in a fallen hangar, on a strip taken down | The picture remembers levelled ground (8 + 32 strips, 64 hangars) |
| A broken lane a metre off | Cells, the reading of the holes and the floor moved. Its planks also lay the wrong way and its line and edge were gone: two small models more |
| Four in the Lifter Mach 1 | As many as `craft.json` says |
| The view shakes under an aimed gun and a drawn line | `Steady` |
| A load goes at once | Taken off as it is hung, backwards. In the rules the first labourer now fetches the trolley for that too (`HandPlace`, one condition; no time changed) |

Found beside them: the big bomb went in through a shut bay (the bay stands open now while it is hung); its trolley stayed under the hull afterwards (it goes back out); its jacks went up while it still rolled.

## Changed in shared files
Last review: `RemoteWar.Read.cs` (one place, men aboard), `BattleSim.War.HangarLoads.cs` (`HandPlace`, two conditions), `WarMarks.cs` (`Steady`), `build_strip.py` and `check_assets.py` (two small models; `strip_lane` and `strip_cell_line` come out byte for byte the same), `release_needs.txt`.
`FxRounds.cs` (partial, six models, rays), `FxRounds.Darts.cs` (clinker's own model), `EffectsPart.cs` (three small hooks), `PlanetLook.cs` (two records), `planet.json` and `settings.json` (`look.craft`, `look.strip`).
Third part: `CrowdPart.cs` (two fields, hooks; what stands or lies on planks), `CrowdRiding.cs`, `CrowdVehicles.cs`, `CrowdLive.cs`, `GroundItemsDraw.cs` (a line each, the planks), `lighting.glsl`, `FrameLighting.cs` (four places at the block's end), `FrameRenderer.cs` (one call), `ground_common.glsl`, `ground_grass.vert`, `ground_plants.vert`,
`build_strip.py` (six small models; the old ones come out byte for byte the same), `StretcherDraw.cs` (one line), `WarMarks.cs` (partial, a thirteenth sign), `WarMap.Calls.cs` (one call), `EffectsPart.cs` (two), `OrbitCamera.cs` (`Sway`, `Steady`), `look.craft` (four numbers), `Dirtside.csproj` (one condition).
**`WarView.cs`: `CraftView.Packed`,** after Why: how full the crates aboard are; made in `War/BattleSim.War.CraftPacked.cs`, not for the bugs; `docs/ONLINE.md` 16. Protocol stays 9. `Rounds`, `Rockets`, `Passes`, `Belts` are the hand's, written here word for word as on his branch (so is his
`HiddenCraft` in `AirPart.Pieces.cs` and `AirPass.cs`), so the two merge without a conflict.
Second part: `PlacesPart.cs` (hooks), `PlacePass.cs` (slope in the rays), `place_common.glsl`, `place.frag`, `ghost.vert`, `TrenchWorks.cs` (`Cleared`), `Picture.cs` (one call), `CrowdPart.cs` (`Floor`).

## Every new array, and the line that clears it
None is kept by body, squad, building or the rules' aircraft slot. The picture looks an aircraft up by its `Number`.

| Array | Kept by what | Cleared by |
|---|---|---|
| `_flown` (64) | a slot of the picture's own, found by `Number` | `OnTick`: `_flown[k] = default` when the aircraft is no longer listed; `New` fills a taken slot whole; all of it when an older save is loaded |
| `Flown.GunOut`, `GunSide`, `FireLeft`, `FireRight`, `Hook`, `HookUp`, `DeckA`, `DeckB`, `Baskets`, `Spent`, `Hanging`, `Part`, `BaySide`, `Works`, `Had`, `Waits`, `OldWorks`, `OldLoad`, `OldPart` | in `_flown` | with it. `Baskets` also in its bay; the last eight belong to the work at its bay: ended when it leaves it (`Bays`; `Part`, `OldLoad`, `OldPart` mean nothing while `Works` and `OldWorks` are 0); `Had` is set in `New` |
| `_angle`, `_angleWas` (64 x 32), `_spin`, `_rate` (64 x 4) | the same slot | `New`: `Array.Clear` on that slot's part |
| `_wrecks` (256, as the rules) | a wreck's `Number` | `Wrecks`: those no longer listed are closed up; `_wreckN = 0` when an older save is loaded |
| `AirTrail._lines` (64), `_spots` (64 x 64) | an aircraft's `Number` | `Frame`: `l = default` once its smoke is gone; `Of` starts a taken line with no places; `Clear` when an older save is loaded |
| `AirPart._seen` (64) | nothing: this tick's list | `Seen`, each tick |
| `CraftWind.Now` (4) | nothing: this frame's list | `AirPart.Frame`, each frame, and `Dispose` |
| `_lastRound` | a round's Serial | `OnTick` when an older save is loaded |
| `_view`, `_all`, `_rounds`, `_lowCraft`, `_nearCraft`, `_at`, `_turn`, `_was`, `_turnWas`, `_near`, `_off` | nothing: filled before each use | not needed |
| `AirPass._ones`, `_craft` | nothing: this frame's list | `Begin` |
| `AirPart._hulls` (64), `_lit` | nothing: this frame's list | `Riders`, each frame |
| `AirPart._hangars` (32) | nothing: filled before each use | not needed |
| `CrowdPart` `Slot.Flies` | a crowd slot: the aircraft's Number | set by every `Stand`; 0 when he is off, or dead |
| `PlacesPart._workOf` (32), `_carts` (32 x 2 x 4; with `Holds`, `Back`), `_cranks` (32 x 2) | a slot of the picture's own, found by the hangar's Number | `FreeWork` when the hangar is no longer listed and when a slot is taken; all of it when an older save is loaded. `Cart.Man` names a body by its Id: not at the hangar any more, the trolley stays where it is |
| `CrowdPart` `Slot.Swung` | a crowd slot | back to 0 by itself when he lets go, at once when he dies; a new body's slot starts at 0 |
| `PlacesPart._drawers` (384) | nothing: this tick's list | `WorkTick` |
| `WarMarks._under`, `_overhead`, `_pointers` | nothing: filled before each use | not needed (`_under`: `UnderLines`, each frame) |
| `PlacesPart._men` (384) | nothing: gathered each tick, only those who push, hang, wind, or had a trolley last | `WorkTick` |
| `KindDraw.Shape`, `ShapeWas` | a model | `Strips`, each frame; `StripsSettle` |
| `WarMarks._craft` (64) | nothing: this frame's list | `Aircraft` |
| `EffectsPart._bombs`, `_bombAt`, `_jolt`, `_joltAt` | one of each | written over; a strike's count starts again 8 s after its last bomb |
| `PlacesPart._deckOf`, `_deckHome` (8), `_decks` (8 x 3 x 32), `_boards` (8 x 32) | a slot of the picture's own, found by the strip's `Number` | `FreeDeck` when the strip is no longer listed and when a slot is taken; `Shift` when it grows at its home end; `Decks` clears a piece that is no longer laid; all of it when an older save is loaded |
| `PlacesPart._stripWas` (8) | a strip's slot of the picture | `FreeDeck`; all of it when an older save is loaded (`StripsTick`) |
| `_stripsGone` (32), `_lotsEver` (64) | nothing: ground that was levelled once in this war | on purpose kept; full, the oldest goes (`Kept`; `ForgetLot` never one that stands); emptied when an older save is loaded |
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
- **Third part.** Hangs up to 18 bombs on a Sparrow instead of 6: 25,000 triangles more near, 5,600 middle, in the same draws. A near hangar: two trolleys a bay, up to 2 x 6,000, drawn as moving, so the base's kept shadows stay. A tick: our bodies looked
  through once while a hangar stands. A frame: a man aboard asks for his aircraft in a list of at most 64. Nothing is made.
- **After the last review.** A trolley more a bay, near only: 2,800 triangles. A broken lane piece: five edges of 100 triangles. Trees are asked against at most 40 strips and 96 grounds, on their own thread, and only when they are planted.
- **The rest of the third part.** A crew near: 2 to 4 men of about 7,400 triangles, one draw a level for all flyers. A broken or mended end: the cells of any broken piece (six small models more, 42 to 46 triangles each) and a sill of 1,640 / 579 / 10. Grass: four
  numbers looked at for each blade, and only the first where no fan blows. One more light of the 32. Idle men: a look through the aircraft in the air, only while there is one. The cannon is cheaper than it was: one streak for three shells where there were four, and no clouds.
  The bugs' player: his arrows ask at most 16 places round the window; his bodies are looked through only while a line lies on the map and the view is over 300 m wide.

## Checked
Release build, whole, with main merged in: 0 errors, the 18 old warnings. Number check: the same 266 old faults, none of them here. Save check: the one old fault (`s_postsFull`). All 243 shaders compile (none touched since). The eight new models pass `check_assets.py`. Trial merges now: asks, medics, spectate and sound
without a conflict; art-crew in `tools/release_needs.txt` (keep both lists); talk-air (not yet in main) in `planet.json` and `settings.json`, on lines that lie side by side: take its `comments` and this branch's `craft` and `strip`. **Not run:** tests, the game, anything online.

## Plan 20, section 8, line by line
| Line | State |
|---|---|
| 8.1 shadows with ray tracing; the ship's craft remade | in |
| 8.2 fading before the eye, never on the ground or by hand; no fake blob | in |
| 8.3 each zoom: shadow, men looking up, dust, crew, bank, smoke line, tracers, the strip in one view, signs, maps | in; crews wait for the flyers' bodies |
| 8.4 models, every moving piece, register lines, `release_needs.txt` | in. Field book, hover words, Thoughts, Keys page: hand's. Icons and cards: their own issue |
| 8.5 trails, bombs' clouds, fires (the rules'), cannon, wind, one lamp and one engine glow, lamps that light nothing, levels, shake, fixed lists | in |
| 8.5 targets | for the owner's run |
| 8.6 sound | its own issue |
| 6.7 the bugs' player: arrow, map mark, orange edge | in |

## For DEV_NOTES
- **A new moving piece of an aircraft:** give it a name in the sidecar that `AirModel.MoveOf` knows. Since the third part also `lamp_turn`, `lamp`, `hook`, `winch`, `door_arm_*`, `door_turn_*`, `door_gun_*`; its two poses come from `door_guns` (stow, out, or at_left, at_right). (The older line on this lists fewer names.)
- **To draw something aboard an aircraft** ask `AirPart.Current.HullOf(number)` and put it at `hull.At + Transform(place, hull.Turn)`; `AirPart.InHull` turns a place of the rules into one in the hull. Never draw it at the rules' X, Z and height: it bobs. Ask after `AirPart`'s Frame (Order 30).
- **A place that leans:** `PlaceInstance.Cut` (rise along X, rise along Z, -1): `PlacesPart.Laid` gives it for a hull.
- **Anything that moves every frame among the places is drawn by its `Twin`.** One `StillChanged` redraws the kept shadows of every place, whatever kind it is set on.
- The picture's own count of what left an aircraft holds for one pass; how many passes are left is `CraftView.Passes`.
- `OrbitCamera.Sway` shifts the picture, `Steady` forbids it. Nothing else may move `Focus` for an effect: the player's hand reads it.
- **What stands on an airstrip** is lifted by `StripGround.Over(x, z)`. Anything new that is drawn at `Sim.Ground` and can lie on a strip or a hangar's floor must add it.
- **Online, a panel and a frame that tell of the same thing don't come together, and either may be first.** Compare them before you add them up: `AirPart.Works` is the pattern.
- **A height over the ground (`Lift`) can't be halved between two frames for what flies:** halve the height itself (`RemoteWar.One`).
- **Work at a hangar goes on once a second:** `BayNow.Part` moves in steps, 0.13 at a time for a load taken off. What must move smoothly goes at its own pace.
- **A What of a Shot that isn't named** in `EffectsPart.OnTick` is drawn as a rifle's streak, and a Blast takes one of the 32 smoke clouds. Name a new one in both places (`Clouded`).
- **A man drawn in another act or turn than the rules have him:** `CrowdPart.StepDrawing` is the pattern (a copy of his `BodyView`). A walk whose man goes backwards plays backwards by itself.
- **Two branches that need the same new field:** write the other's line word for word. Git merges equal lines without a conflict.
