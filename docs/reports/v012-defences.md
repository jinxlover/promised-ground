# v0.1.2 defences (wave 3): night in the rules, spotlights, wire, traps, breakable defences

Branch `track/v012-defences`, worktree `E:/Dirtside-data/wt/v012-defences`, cut from `v012` after the wave 2 join (a6a82cd).
Plans: B10 with its critic, board q33-q37, notes "Night and defences", 3-hour run issues 3 and 4, the EXEC012 brief (owner's decisions in addition).

## Status
Done in code. Release build: no new warnings. Seven crash checks (`V012DefenceTests`), each seen failing once.

## Done
- **Night in the rules** (`War/BattleSim.War.Night.cs`), from C0's clock. Our men see bugs at `night.sight` of their day sight, the land at `night.land`; dusk and dawn blend.
  - Light gives the day reach back only where an eye has line of sight: spotlight pools, fires (`night.fireLights`), blast flashes (`night.flash`). Max `night.mostLit` circles, made twice a second.
  - The cut is in the squad's See and Tell, in `Watched` (the guns' spotting) and in the fog.
  - A shining pool is an eye of its own: watched with nobody near, so spotlights spot for the guns.
  - Bugs see the same at night, except a nest with Glue or Flame bugs: its eyes reach `night.rangedSight` times further. No light-seen rule, no glow-ground bonus.
  - The Hive is bolder at night (`night.bold`) where it knows no spotlight.
- **Spotlights, no power** (`War/BattleSim.War.Light.cs`). They shine by themselves while the night is past `light.on`.
  - They sweep the arc set when placed and hold on bugs in the pool, following the biggest crowd for `light.hold` s.
  - Point and Sweep orders. The pool stops where the ground cuts the beam.
  - Shutters close for a near burst (the blast hurts it less). Glue resin blinds the glass until Engineers wipe it, or our fire burns the resin off.
  - Bugs: worth `light.worth` at night; a led striking party sends `light.rushers` Blade bugs at it; Glue bugs throw resin at it; any bug bites it.
- **Barbed wire and tank traps** (`War/BattleSim.War.Wire.cs`, `War/DefenceState.cs`). Lines of pieces, laid stretch by stretch. Engineers and the CV build both; a rifle squad's engineer builds wire.
  - Wire: small bugs slowed and hurt, our men slowed. Big bodies crush it. Biters cut it. The dead press it flat. Blasts barely hurt it.
  - Traps slow big bodies (ours too). Shield bugs lever them aside, the Tunnel bug rams them, shells barely move them.
  - Found through a fixed 8 m hash (no body loops pieces). What bodies do to a piece is a deed, carried out on one thread.
  - Wire is a cost in the way maps (`wire.cost`), changes merged per 256 m square. Near the goal a small bug turns along the wire to the nearer gap or end, or mills past `wire.detourMost`.
- **Every defence breaks.** Wire and trap lines are ruins when no piece stands. Engineers mend them piece by piece. A Shield bug of a led nest with nobody near fills a trench stretch or flattens a bank stretch (`defences.fill` s): its done bit clears, and it is dug again. No ramps.
- **The Psybug's choice at the wire:** round, cut (Biters, Shield bugs), through (the strike, losses waiting, no way round and no cutters). Leaderless or wild nests go round and mill.
- **The Biter joins:** `household.biters` (0.04), `Role.Biter`, plain shell, Work act plays its cut clip. Cheat line "Biters", settings name "Biters".
- **3-hour run:** fast time stops only for a bug really seen (a squad's own eyes, a shining pool, a man's sight from a building; never the 256 m squares). Nest signs count only bugs standing in ground we watch now, with their middle. A nest with no fighters stands where its carriers are and walks home. "Bugs seen" counts only bugs seen now.
- **Picture:** `Places/DefenceDraw.cs` draws wire in its four states with end pickets, traps standing or thrown, and the spotlight's yoke, lamp and shutters turning to the beam. Pools take `light.slots` point lights. `Effects/FxBeams.cs` with `shaders/beam.vert` and `beam.frag` is a new additive beam pass. Line ghosts for wire and traps. Spotlight panel: Point, Sweep (`Play/WarPanels.cs`). Icons `order.point` and `order.sweep` (`tools/icons/v012/defences.py`).
- **Data:** war.json `night`, `light` (+ `sweepAt`, `beam`), `wire`, `traps`, `defences` with B10's meanings; barbed wire and tank traps buildable; tactics.json `household.biters`. Every number has its settings line.

## Joint files changed (one line each)
- `WarView.cs`: `Purposes.IsLine` includes Wire and Traps. View.cs: no change.
- `Battle/State.cs`: Role gains `Biter` (appended). `Battle/BattleData.cs`: `HouseholdData.Biters = 0`.
- `War/V012Data.cs` (my block): LightData `SweepAt`, `Beam`; WireData/TrapsData `Need` is a float; summaries say what the numbers mean.
- `Battle/BattleSim.Fight.cs` Kill: `DiedOnWire(i)`. `War/BattleSim.War.BugRules.cs` WallStruck: a Wall deed with W > 0 goes to the piece.
- `Battle/BattleSim.Houses.cs` Muster: no fighters, the carriers' middle. `Battle/BattleSim.Debug.cs`: "Biter".
- `War/BattleSim.War.cs`: StepWar calls StepDefences; Solid leaves out Wire and Traps; WayOut wraps WayDown with the wire turn; nests raise Biters.
- `Play/PlayApp.cs`: Bugs seen counts signs seen now. `Places/PlacesPart.cs`: spotlight light kind and slots, the beams' pass, Defences() each frame. `Play/LineDraw.cs`: wire and trap ghosts.

## Checks (`run.py --max 3`; each broken once and seen failing)
1. Night: an unlit bug 100 m off not seen at full night, seen by day and in a pool; the pool watched with no squad near; blinded or by day not. Broken: no distance cut.
2. A nest with a Glue bug sees further at night; Blade bugs the same. Broken: no night factor.
3. Wire slows and hurts a small bug; a big one isn't slowed and crushes it; traps slow big only; a bug turns along wire unless told through; Biters cut a gap. Broken: small bugs not slowed.
4. Spotlight, bunker, gun pit, wire, traps reach ruin; a Shield bug fills a trench and a bank stretch, which want digging again. Broken: lines never wrecked.
5. Fast time: an unseen bug 300 m off doesn't stop it, one beside a squad does; carriers' sign only while seen, never frozen. Broken: building sight 450 m.
6. No allocation in 200 ticks of the night, lights, wire, slowing, sight and the copies. Broken: a byte array a tick.
7. Save and load mid night fight with cut wire and a blinded light: same pieces and light, and it goes on. Broken: the book not saved.
- Also run once: V012ContractsTests (settings lines) and `Every_shader_compiles_with_the_night` (the beam shaders compile). Pass.

## Not done / limits
- A blinded lamp goes dark (no glow, no beam); the glass is not smeared amber (the place shader has no slot for it).
- The lamp's tilt is not drawn (a few degrees at these distances).
- Fires light the night; a building falling does not flash.

## Clips for the humans track
None: this track adds no human moves.

## Please try (owner)
1. New Game, play to dusk (or set the war to begin at night in F1, Planet, Day and night). Squads stop seeing bugs past about 60 m.
2. Build a spotlight facing the front: at dusk it sweeps; bugs in the pool are held and shot at from far.
3. Select the spotlight: Point, click the ground; then Sweep.
4. Draw barbed wire 30 m before a trench, tank traps before it. Watch small bugs turn along the wire and Shield bugs crush it.
5. Kill the Psybugs of an attacking nest: it mills at the wire under fire.
6. Let Shield bugs reach a trench with nobody in it: a stretch fills in; Engineers dig it again.
7. 16x through a night: fast time only stops when a bug is really seen. No frozen "6" signs.

## Questions for the owner
1. `light.arc` is read as degrees either side of the front (B10: 100, so it sweeps 200 degrees). Narrower?
2. For fast time, a building of ours "sees" a bug within a man's sight of it (150 m by day, 60 m at night). Right?
3. Signs of bugs last seen (not seen now) still show as old marks until we look there and find nobody. Keep them, or show only bugs seen now?
4. Our own vehicles crush our wire and crawl through our traps (B10). Keep?

## Review (wave 3 review)
- **Fixed, a real break:** in `Battle/BattleSim.Houses.cs` Muster, the new carriers'-middle line ended in a `//` comment that swallowed the rest of the line: a nest's `Front` was never reset or worked out, so every nest's "nearest of them to the goal" stayed at its old value (it drives moving up, striking when shelled, breaching and pulling back). The comment is now closed with `*/`; the line runs again.
- **Fixed, player text:** fast time's reason now says "Bugs in sight" (it was "The enemy is near our people", from the old distance rule).
- Checked and right: night cut in See, Tell, Watched and the fog; pools as eyes; ranged bugs (Glue, Flame) see further at night; no light-seen or glow bonus; spotlights without power, Point and Sweep, shutters, resin and wiping; wire and traps by piece through the hash; Biter (kind 15, Work plays its cut clip); every defence breaks; Shield bugs fill or flatten stretches; no ramps; Psybug wire choices; fast time on real sight; signs only from bugs seen now; real models for all pieces.
- Not changed, left for the owner (already under Questions): old "last seen" marks still show until we look there (question 3).
- Icons `order.point`, `order.sweep` and the three building cards go on the sheet when `make_icons.py` is run at the join.
- Checks run once after the fix: V012DefenceTests 7 of 7 pass.
