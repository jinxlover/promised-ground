# b5-plough (Build 5, wave 4): the Plough remade, carved scoop by scoop

Branch `track/b5-plough`, cut from build5 at 9bbb6a0 (after the wave 3 join). Item 35. AD sections 5-6 and 10.3-10.5, check5-AD faults a-h, Z5-critic (AD).

## Done
- **The dig cycle (rules, `War/BattleSim.War.Plough.cs` StepPloughs, every tick).** A scoop every `plough.scoop` s (3): reach, bite, lift, slew, dump, back.
  At the bite the Plough's own stretch is dug by scoop x lineTeams team-seconds (2 m today) and **laid at once** (`PloughDig` in Build.cs: raises the stretch's dug
  metres, works out the line's share, calls Lay; fault a). Work lands only at a bite, so an interrupted cycle loses or doubles nothing.
- **Spoil at the back, toward base,** at each dump: a heap (Earth.Mound, `plough.spoil` = out, radius, height) that piles up to `plough.spoilBank`, and a piece of the
  line's **spoil bank**: a finished Earth bank beside the trench (`War/BattleSim.War.Cover.cs` SpoilBank), laid only where heaps were dumped. Cover, idle cover and
  formSnap (CoverNear) find it like any bank. No "built" news, no ghost.
- **Where it stands:** ahead of its stretch's dug end, within the arm's reach; it moves on every two or three scoops. The hull turns to face on along the line; the
  deck slews back over the cut (`plough.slew`). Buildings and mending: the same cycle, dust only, work at the bite.
- **Faults:** b (AimPitch NaN at the raise; a save keeps NaN), d (driven by hand: arm stowed, no work, no orders), e (under Hold or Stop it never backs off: arm
  stowed, "Bugs near: holding, arm stowed"), f (own jobs only within builders.reach of its anchor), h (one stretch as one team from its near end; builders' claim kept).
  c is C0's paint table; g (wrecks) is vehicles-wire's.
- **Happenings** for sound-final: `HappeningKind.Plough`, What 0 a scoop begins (work), 1 bite, 2 dump.
- **Picture:** pieces ride one chain (`Crowd/CrowdPieces.cs`): the Ox's turret and gun are its first two links (Lay is that chain; OxDrawTests pass), the Plough's
  deck, boom, stick, scoop and blade are posed from the scoop's phase and reach by a two-link solve, so the teeth go into the cut's end wherever the hull stopped; stowed
  it folds over 1.5 s. `Crowd/CrowdPlough.cs`: the **stand-in boxes reshaped to the new design** (tracks, deck, cab with orange roof, white boom, black stick, scoop
  with pale teeth, blade), and a reader for the art track's `plough.vehicle.json` as it is on art/b5-vehicles (checked by hand: it parses and the solve lands the
  teeth on every key, matching its own boom and stick angles). Until the owner approves the art, the boxes draw.
- **Effects** (`Effects/EffectsPart.cs`): dust and clods at the bite, a falling column of clods and drifting dust at the dump, crumbs from the scoop's lip while it
  lifts; all in the ground's dust colour (planet.json look.dust, ash), within 250 m of the camera.
- **Panel:** the Plough's panel is Move, Stop, Hold, Build (its Build menu was already trench line and earth bank only).
- **Docs:** GAME_BIBLE register row and overview, VEHICLES Plough column, ENGINEERS.

## Checks (each seen failing once, then passing)
- `B5PloughTests.LaysAtEachBiteAndFinishes` (broken: work back on the half second).
- `B5PloughTests.SpoilBankIsCover` (broken: no spoil bank at the dump).
- `B5PloughTests.ArmReadingThroughRaiseSaveAndLoad` (broken: raise leaves AimPitch 0).
- `B5PloughTests.HoldBeatsBackingOff` (broken: back-off before Hold).
- `PloughDrawTests.The_scoop_bites_where_the_cut_is` (broken: stick pivot flipped).
- `B5PanelTests.Every_grid_button_gives_what_its_key_gives`: now Plough buttons Move, Stop, Hold, and no Attack move (broken: Attack put back).
- Run once: SaveTests (all), ChangeTests.EveryNumberIsDescribed, OxDrawTests, B5PanelTests, B3BuildersTests.PloughLockedThenDigsAndBacksOff. Whole solution builds; no new warnings in the files touched.

## Joint and outside lines (smallest changes)
- `View.cs`: `HappeningKind.Plough` appended; one line on BodyView.AimPitch (a Plough's arm: NaN stowed, else BattleSim.PloughArm).
- `Crowd/CrowdKind.cs`: made `partial`; LoadOne sends "plough" to CrowdPlough.cs; Load doesn't run the Ox's Ride for it; the old blade-and-wheel stand-in removed.
  vehicles-wire (same wave) also loads plough pieces/variants: **keep one loader at the join** (mine reads the art sidecar as it is).
- `Play/CommandPanel.cs` (the Plough row) and `tests/Dirtside.Tests/B5PanelTests.cs` (its Plough buttons), select's files.
- `War/Build5Data.cs`: `PlanetLook.Dust` (+ DustOr). `War/WarData.cs`: the spoil comment corrected.
- Data: planet.json `look.dust` [0.20, 0.19, 0.18]; settings.json lines for standOff, reachMost, slew, scoop, spoilBank given words (spoilBank: "Spoil heaps pile up to (m)").
- Ride fields a Plough borrows (no new fields): AimX/AimZ bearings to bite and dump, TurnTo reach, Ranged surface, Shells bucket, LastX/LastZ heap, Left line, Cool metre.

## Not done (other tracks' parts)
- Sound takes for ploughWork/Bite/Dump: sound-final W5 wires them to the happenings.
- Wreck object and model, driving the Plough by T: vehicles-wire. The model itself: art/b5-vehicles awaits the owner.

## Please try this in the game
1. Make a Plough and draw a trench line behind the base. Watch: the deck swings round, the arm reaches, the scoop bites and **a piece of trench appears**; it swings and dumps, **clods fall and a heap rises on the base side**. Every few scoops it moves on.
2. Zoom in and out: is a scoop about every 3 s too frantic or fine (Settings, Ploughs, "Seconds a scoop")?
3. Put a squad near the finished trench on the base side: it should take the spoil bank as cover.
4. Give the Plough Hold, then let bugs come near: it stays and folds its arm. Without Hold it backs off.
5. Select the Plough: Move, Stop, Hold, Build; Build offers trench line and earth bank.

## Questions for the owner
1. The check said "AimPitch stays finite through raise, save and load"; the plan and fault b say NaN means stowed. I read it as: stowed is NaN (never 0, which would be a scoop's start), and while it digs the reading is a finite phase that a save keeps. Both are checked.
2. `spoilBank` (0.9) was "counts as a bank, m high". The spoil bank is a bank for cover whatever its height; I used the number as how high heaps on one place may pile. Say if you meant something else.
3. The panel now shows only Move, Stop, Hold, Build for the Plough (your list), so it lost Fall back, Hold fire, Patrol, Join, Split, the commander's button and Deconstruct. Say if any should come back.

## Review (adversarial pass, by reading)
Read the whole diff against build5 (rules, picture, effects, panel, data, checks) against AD 5-6, check5-AD a-h and the owner's decisions. Fixed:
1. **Crew from idle workers lost when a Plough couldn't be raised.** The ship takes `crews.plough` idle workers when it pays; RaisePlough's two refusals gave the price back but not the workers (owner: given back on cancel). Now `GiveBackWorkers`.
2. **The crew raised was `plough.crew`, not the workers taken (`crews.plough`).** Change one in settings and men appeared or vanished. Now the crew is `crews.plough`, as Engineers do; `plough.crew`'s settings line says it is no longer read (Questions 4).
3. **The spoil heap's Ground happening carried its height in Lift; Earth.Apply reads From.Y** (else half the radius). Any Earth that replays happenings would pile every dump 0.6 m, past `plough.spoilBank`. Now From.Y = the height.
Checked and sound: bite-only labour (no loss or doubling on interruption), Hold before back-off, driven Plough stows and takes no work, own jobs within builders.reach of its anchor, one stretch from its near end, spoil side toward the ship, spoil bank found by CoverNear, NaN stowed through raise/save/load, no per-tick allocation in StepPloughs, renderer chain posed on the stack, sidecar parents must come first.
Run once after the fixes: B5PloughTests (4 passed), ChangeTests.EveryNumberIsDescribed (passed). Sim builds.

4. (Question) `plough.crew` ("People on a Plough") is no longer read: the crew is Crews, "Workers who crew a Plough". Say if the line should go.
