# b5-vehicles-wire (Build 5, wave 4): truck, Sower and Plough models wired; seats; wrecks

Branch `track/b5-vehicles-wire`, worktree `E:/Dirtside-data/wt/b5-vehicles-wire`, cut from `build5` after the wave 3 join (9bbb6a0).
Brief: EXEC5.md section 7, wave 4 "vehicles-wire". Plans: W 7 (+ check5-W), AD 10.1-10.2 (+ 10.6 fallback), Z5-critic C4, C11.
The art (`art/b5-vehicles`) is NOT merged. Everything works with today's stand-ins and switches to the models by itself once their files are in `assets/models`.

## Done
1. **Models load from the sidecars** (`Crowd/CrowdVehicle.cs`, new; `CrowdKind.cs`). A model with a `<family>.vehicle.json` that lists `variants` gives: the damaged and wreck models, the truck's 11 bench seats (each with the way the man faces) and its load box, the Sower's rocket model at 16 slots and its legs piece, and the Plough's chain (cab, boom, stick, scoop, blade: parent, pin, axis, limits), stowed pose, scoop tip and dig-cycle keys (for the plough track to pose and draw). The Plough is drawn from `plough_hull` (`DrawnAs`); the Sower from `sower_hull` when it is there.
   - Fall-backs, each said once in the log: no truck files = the box truck; a missing or broken damaged model = the repaired one stays; a missing wreck = stand-in wreck boxes; a missing or broken piece of the Plough's arm = the whole Plough as boxes; a broken sidecar = the model without what it lists. A broken piece is never baked as a stand-in.
   - The Plough's stand-in boxes are reshaped to the remade design (tracks, deck, cab with the orange plate, counterweight, rear blade, pale boom, dark stick folded back, iron scoop), arm stowed (AD 10.6).
2. **Picked by health** (`Crowd/CrowdVehicles.cs`, new; `CrowdPart.cs`): below war.json `vehicleLooks.damagedBelow` (0.5) the damaged model; dead, the wreck model, upright (never rolled). The damaged Sower keeps its rack, rockets and legs. The Plough has no damaged model: its damage stays the darkening (scorch) the crowd already draws.
3. **Seats** (W 7.5-7.6): 11 bench seats, right bench 5 (seat 0, the sergeant, last by the tailgate), left 6; bodies.json `benches` (new block, settings lines). The rules put each rider on his seat (`Bench`, `RidesAlong`); the picture sits him on the sidecar's seat of his place in the squad, facing across the bed. Men walk to the tailgate (`benches.door`, 3.9 m behind the middle) and climb in there, one a seat; a truck takes no more than the benches seat.
   - **Ride clip** (`make_clips.py` `ride`): seated, thighs level, feet on the bed's floor (hips 0.57 m over it, on a 0.45 m bench; head 1.24 m, under the 1.45 m hoops), rifle upright between the knees, muzzle to the floor, slow sway. Every soldier kind and the worker (hands on knees). Only the 5 new clips and the 5 `Ride` act lines changed; every other clip came out byte for byte the same.
4. **Wrecks** (C11): a truck, Sower or Plough that dies becomes a wreck object (`Wrecked` from `Thrown`, `War/BattleSim.War.Wrecks.cs`) where it stood, with war.json `wrecks.ironBack` of its iron price; the body goes at once, so its truck place is free (it never rots, never holds a place). `FreeTruck` now reuses any dead place, as `NextTruck`. war.json `vehicleLooks.wreckAt` above 0 wrecks it at that share of health. The picture draws every wreck from `IWar.CopyWrecks`: the wreck model, or stand-in boxes (charred chassis on its rims and bent hoops; the Sower's slumped rack; the Plough's slumped pale arm). Wrecks are not cover and block nobody (no new rules for them), are never mended, and stay until Deconstruct or workers clear them (builders W2 and place-rules W3 already do the clearing).
5. **Paint**: the art's masks put the tarp on coat, the Sower's band on band, the boom on panel; nothing in code needed. With all three vehicles about 19 kinds wear paint (table holds 32).
6. **T views; the Plough driven by hand** (C4): the Plough can now be taken with T (`BattleSim.Steer.cs` `SteerMode.Plough`, tracks at its bodies.json run/turn, arm held stowed, "Arm stowed: it digs only when let go"); `DirectPart.cs` gives it its own ride: the cab's view, the chase camera, back. Sower and Ox views unchanged; cargo trucks still drive themselves (as in Build 4).
7. Sizes: bodies.json truck radius 2.0, height 3.05 (W 7.9).

## Joint and other tracks' files (smallest changes)
- `Battle/BattleData.cs`: one line loading bodies.json `benches`. `Battle/BattleSim.Steer.cs` (commander W4's): the Plough mode (4 lines). `Play/DirectPart.cs`: `Ride.Plough`. `War/BattleSim.War.Armed.cs` (sower's): `FreeTruck` = `NextTruck`. No joint file (View.cs, Orders.cs, WarView.cs, PlayPart.cs) touched.
- Data added: bodies.json `benches` (seats 11, right 5, front -0.05, pitch 0.6, side 0.95, door 3.9), each with a settings.json line ("Truck benches").
- For the plough track: `CrowdKind.Chain`, `ChainStowed`, `Tip`, `DigCycle` are loaded; `Pieces` stays [cab, boom] so today's `CrowdPieces` draws those two. Drawing the rest of the chain is CrowdPieces' (theirs).

## Not done (and why)
- **Smoke** over a damaged truck and a wreck's first minute (W 7.8): `Effects/EffectsPart.cs` belongs to the plough track this wave. The sidecars' `smoke.at` is there for whoever wires it.
- **Belt and inserter wrecks** keep Build 4's way (a ghost waits; Engineers mend it, or Deconstruct takes it up, or bug carriers fetch it). "Can't be repaired" read as for vehicle wrecks only (question 2).
- Docs lines in VEHICLES.md / GAME_BIBLE (check5-W 2.6) are the docs track's.

## Checks (each run once at the end with `tools/run.py --max 3`; each broken once on purpose and seen failing)
- `Dirtside.Tests/TruckModelTests`: three variants load and pick for every health 0..1 and dead (broken: ByHealth always the repaired model, failed); missing or broken files fall back without throwing, said once, Plough with a missing arm piece as boxes, chain of five whole (broken: the piece loader's catch removed, failed); the art branch's own files load whole when `DIRTSIDE_ART_ASSETS` names a folder of them (run once against the art branch's assets: truck variants, 11 seats, Sower with 16 rocket slots, legs, variants; Plough chain 5, wreck; passed).
- `Dirtside.Sim.Tests/TruckModelTests`: 80 deaths in a row (trucks, Ploughs, Sowers) each leave a wreck, free their place, never run out; wrecks don't rot; clearing works once (broken: no `Wrecked`, failed "death 0: the dead truck still holds its place"); 11 men board over the tailgate onto 11 different bench seats (broken: every seat the same, failed).
- Also run once: SaveTests (pass), ChangeTests (every number described, pass), B3BunkerTests truck boarding (pass), OxModelTests and OxDrawTests (pass). Solution builds; no new warnings.

## Please try this in the game
1. Order a squad into a truck: they walk round to the back, climb in one by one and sit on the benches facing each other.
2. Hurt a truck below half: once the truck model is in, it shows bent, holed and torn; with the stand-in it just darkens.
3. Let a truck die: a burnt wreck stays where it stood (boxes until the model is in), its riders are thrown out, and a new truck can be made at once. Clear it with Deconstruct or the clear cursor: some iron comes back.
4. Select a Plough's crew, press T: drive it with W/A/S/D, arm stowed; T again for the chase camera, again to go back.

## Questions for the owner
1. The Sower's rockets leave the rules from 2.9 m up, 0.8 m behind the middle (the stand-in's rack); the model's rack pivots 2.55 m up, 2.4 m behind. Move the rules' point to the model's when the art is approved? Default: yes, at the art's join.
2. Belt and inserter wrecks: today Engineers can mend a broken belt in place (Build 4). Should they instead stay as wrecks only cleared, like vehicles? Default: kept as Build 4.
3. Riders hold the rifle muzzle-down between the knees (how men ride in trucks for safety). Fine, or butt on the floor?

## Review (adversarial pass, wave 4)
- **Fixed: a driven Plough kept digging.** With T held, `Plough()` (BattleSim.War.Plough.cs) still found a site and added its work whenever the Plough stood within reach of one, though the arm is stowed and the player is told "it digs only when let go". Now, while driven, it stands its task and digs nothing; its crew still climb on. New check `Dirtside.Sim.Tests/TruckModelTests.A_driven_Plough_moves_and_digs_nothing` (a line laid under it, 20 s driven: nothing dug; W moves it). Broken once (fix removed: "it dug while driven: 5%"), then passed with the other TruckModelTests and SaveTests (10 of 10).
- Read and found sound: wreck on death (`Thrown` -> `Wrecked`, body taken off at once, place free, 256 wrecks most, none rot), bench order matches the art's `truck.vehicle.json` (seat 0 the sergeant, rear right; Z right), seat facing and the truck's right `(-cos, sin)` agree in rules and picture, boarding over the tailgate within `board.reach` 8 m, variants fall back per file, wreck stand-ins upright, no per-tick allocation added.
- Left as the track's question 2 (not changed): C11's "belt and inserter wrecks the same". The owner's own words ("wrecks stay until cleared", "wrecks are only cleared, never rebuilt") come with the vehicles and the repair depot; belts are the critic's extension and would undo Build 4's Engineers-mend-broken-belts. The lead should put it to the owner.
- Still open from "Not done": smoke over damaged trucks and new wrecks (W 7.8) waits on whoever holds `Effects/EffectsPart.cs`.
