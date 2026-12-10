# v0.3.2 track: orbit (G01, calls from orbit)

Plan `E:/Dirtside-data/v032-prep/plan-v032-orbit.md`; the contract (`contract.md`) wins on names. Branch `track/v032-orbit` from `5acdd415`, worktree `E:/Dirtside-data/wt/v032-orbit`.
No tests written or run; the game never run. Release build: 0 errors, no new warnings.

## What the player gets
Four call tiles against the small map's right edge: **Orbital shelling**, **Bombing run**, **Ammunition drop**, **Weapon drop**. Y (Classic) / Caps Lock (W A S D) lights the bar, 1-4 or a click
picks, a click (a drag for the run) calls. The nearest of our men who sees the spot stands and points (Act.Spot); the ship drops an orange smoke canister; a ring fills; it lands on everyone
inside, ours too. Shells and bombs leave craters, fires and burnt ground, and ash the bugs' dead in the ring. The drops crush what is under them and stand as an ammo crate (carried, refilled,
drawn bay by bay) and a weapon rack that fits squads beside it with kit by the hall's rules, then stands empty. Paid from the colony's stock; cooldowns on the tiles. Nobody left who sees the
spot before the canister falls: called off, paid back. Both sides see the smoke and ring (the bug player in its words); the Hive's bugs avoid the ring. The ship's computer player calls too.

## Done (all of the plan)
- Rules: `War/BattleSim.War.Overhead.cs` (new), `War/BattleSim.War.HumanCalls.cs` (new); hooks filled: CallOrder, StepCalls, StepKitCrates, CallDangers, Signalling, CallBlast, CallVs, CallLands, KitFull, HumanCalls.
- Window: `Play/CommandsCalls.cs`, `Play/CallMarks.cs` (also `CallAim`, the shared hand state), `Play/WarMap.Calls.cs` (rings, the big map's key line), `Play/WarPanels.Kits.cs`.
- Picture: `Effects/FxRounds.cs` (5 round models + the craft drawn from CallNow), `Effects/LiveVolumes.cs` (Marker), `Effects/EffectsPart.cs` (Marker, Dropped), `Crowd/CrateDraw.cs` (every crate kind), `Places/WarLook.cs`.
- Models (Blender, CPU): `tools/blender/war/build_orbit.py` (6 GLBs + own sets), `build_drops.py` (8 places, 2 cards), `drop_shapes.py`. check_assets passes for all. Icons `tools/icons/v012/orbit.py`, sheet remade.
- Data: war.json building rows `drop_crate`, `kit_crate` (after the contract's rows; field's `land_mines` joins before them) and settings "who" lines. Docs: CONTROLS 1h.5, GAME_BIBLE 8.35, DESIGN 14, ARTILLERY.

## Report lines (shared files touched, one hunk each)
- `War/BattleSim.War.Kit.cs`: `KitMay` beside KitWhyNot (contract). `War/BattleSim.War.Crates.cs`: `IsCrate` in Lifted, TakesOrder, CrateFits (contract).
- `Battle/BattleSim.Fires.cs`: SalvoFire -> LeaveFire, same behaviour (contract). `Play/CostCard.cs`: OneOf and Plus take Cartridges and Shells (contract).
- `Play/PlayApp.cs`: CallMarks in `Watching` (contract). `tools/icons/make_icons.py`: wanted() asks `call.<name>`. `tools/blender/check_assets.py`: PLACE_CLASS rows.
- View.cs / WarView.cs / SideView.cs: not touched.

## Choices (instead of asking)
- Ship's computer player key `KeyCall = 10600` (+ call number), clear of the other ranges, not 10009 (another track may take the next small number).
- Weapon drop price: iron 10 + each researched kit's price x sets. A run's call stays on its way until its craft have climbed out (so they don't vanish mid-air).
- The map legend lives in WarMap.cs (playtest's): the "Calls from orbit" key line is drawn under it from WarMap.Calls.cs instead.
- No new Spot clip: every man who may point (riflemen, gunners, flamers, sergeants, officers on the sergeant's clips, marksmen, short guns, launchers, medics and Engineers on the rifleman's files) is drawn by a kind that has its own `crew_spot` clip.
- The aim's seconds count to the first landing, as the guns' aim and the ring on the ground do (the review asked for a shelling's `over` added; not done, it would show a number the ring then contradicts).

## Review fixes (after the reviewer's pass)
- Online guest crash: `RemoteWar.GuessCall` (and the guns' `Guess`, same cause, v0.1.2 code) give "can't, no words" before the host answers, never null words. The call hand gives the call to the host while unanswered (the host weighs it); the aim waits a frame or two.
- The big map's "Calls from orbit" key is its own box in the map's bottom left corner, so it never sits on the key, whatever its height after the join.
- Weapon drop: fits squads within the call's own `reach` (war.json calls; the F1 number now works); the building row's reach is 0. A drop's ring is its crush (`overhead.crushR`, or its box if wider): ring, crush and red halos agree; the drops' unused `radius` is gone.
- The rack: `KitAll` is the sets packed (the contract's meaning), what is left is counted from `KitCount`, so a rack with one kit known lands full.
- Weapon drop panel: each kit's picture, then "Machine gun 2".
- Numbers to data: `overhead.markHeld` 18, `markMost` 60 (a call never pointed out in that time is called off and paid back: it no longer holds a place forever under steady fire), `offShown` 3; `humanAi.callBehind` 10, `callClear` 60, `callBeside` 8. Each has an F1 line.
- Contract deviations: three numbers added to `OverheadData` (V032Data.cs) and three to `HumanAiData` (V021HumanData.cs, on their own new line); `RemoteWar.War.cs` two defaults. View.cs / WarView.cs / SideView.cs still not touched.

## For the joiner and the lead
- war.json: the three new `overhead` keys are on a new line at the block's end; the three `humanAi` keys on a new line before `"research"` (clear of field's `flagEvery` line). The overhead's `_` text was left as it was to keep clear of field's lines.
- Not this track's, seen in passing: `RemoteWar.Deconstruct` also returns `default` (null `What`) before an answer; worth the same guard if the deconstruct hand writes `What`.
- war.json buildings: keep field's `land_mines` row, then `drop_crate`, `kit_crate`. The icon sheet is made, not merged: run `make_icons.py` after the join.
- FxRounds loads its 11 models at start: the six new GLBs must be in the copy (listed in `tools/release_needs.d/v032-orbit.txt`).
- Crash check: each call once (shelling on a crowd, a run, both drops, a squad fitted at the rack, a drop crate carried), a save and load with a call on its way, the same in Play as Bugs (the computer player's calls), and one call from an online guest.

## Commits (on 5acdd415)
- 308de44c v032-orbit: calls from orbit in the rules (signaller, marker, shelling, bombing run, drops, kit rack, ship's computer player)
- 46d72fb2 v032-orbit: call bar, call in hand, calls on the ground and the map, weapon drop panel
- da501941 v032-orbit: the calls' rounds and bombing craft drawn, orange marker smoke, drop dust, every crate kind drawn bay by bay
- 5e905ccb v032-orbit: a run's craft fly out before its call ends; no ring once all has landed
- a20c1a7f v032-orbit: the two drops' models (places, bays, ruins), their cards, the calls' icons
- 2c5cf550 v032-orbit: the falling rounds, drops and the bombing craft (Blender, own sets), the release list
- 92decf77 v032-orbit: the icon sheet remade with the calls and the drops' cards
- 76aeec3b v032-orbit: docs (CONTROLS 1h.5, GAME_BIBLE 8.35, DESIGN 14, ARTILLERY), the map key line, the computer player asks only the larg
- b06b4d29 v032-orbit: a call is weighed as the ship's side whoever views (the computer player in Play as Bugs, an online guest); a man held
- f4232d36 v032-orbit: review fixes: no null words on an online guest's unanswered call or aim, the map's calls key in its own corner, the w
