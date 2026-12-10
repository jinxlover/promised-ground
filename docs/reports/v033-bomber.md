# v0.3.3 track: bomber (H08, the Bomber bug, the bugs' Mourner)

Plan: `E:/Dirtside-data/v033-prep/plan-v033-bomber.md`. Contract: `E:/Dirtside-data/v033-prep/contract.md` (wins on names). Branch `track/v033-bomber` from `2afece53`.
Testing rule: no tests written or run, the game never run; the lead runs one crash check after the join. Release build: 0 errors, no new warnings.

## What it is
A flyer about 6 m across (one jointed spar a wing, thick dark hide to a straight back edge; legs curl into a cradle under it). It flies in file 20-30 m up, drops one stone
(the dig's spoil) on whatever of ours fired within its sight, else on what shoots at it, else on a gun the Hive has seen; never through roofs. Between fights two carry one of the
dead home from where no walking carrier reaches. Rifles and machine guns bring it down; shells, flame, gas, mines, wire, vehicles and bayonets don't reach it aloft. A wing shot
off: it spirals down (dies if it falls hard) or waddles home lame for a Medbug. The Hive learns "sky" from bugs killed by guns firing from beyond 400 m and raises a flight of five
at a place whose dig stands; the bug player gets a Mourners tile and a Flight panel (Move, Attack, Stop, Patrol, Back).

## Files (mine)
Rules `War/BattleSim.War.Mourner.cs` (the body's tick, every damage hook), `War/BattleSim.War.MournerHive.cs` (flights, raids, the trade, sky, link, orders, makes).
Picture `Crowd/CrowdMourner.cs`, `Play/BugPanels.Flight.cs`. Tools `tools/blender/bugs/mourner.py`, `stone.py`, `tools/icons/v012/v033bomber.py`.
Assets `bug_mourner` (.glb, .gore.glb, .body.json, textures, 12 clips), `held_stone`, `assets/ui/cards/bug.mourner.png`. `tools/release_needs.d/v033-bomber.txt`.

## Hunks in shared files (each marked v0.3.3 (v033-bomber))
Fight.cs Struck guard; Men.cs Look (3D distance, picks, no flamer) and Grenades; Flame.cs Torch; Fires.cs BurnBugs; Wire.cs DefenceSlow; Guns032.cs PierceLands; Listen.cs;
Chrism.cs (regrow mask, a Medbug may tend a lame Mourner of a flight); Hive.cs WildHive. Outside the contract's list, kept minimal: **Rounds.cs** (a stone is the bugs' round:
fogged like the pods), **BattleSim.cs ShowBodies** (a body carried by Mourners hangs at its own height, no 0.9 m seat lift: a view-producing line), **Muster.cs** (a kind with
`flies` gets parts wing_l, wing_r as bits 12, 13), **BugHand.cs Reaches** (a flight in range may be sent within mourner.raidReach), **CrowdLive.Bugs.cs** BugParts 7 to 9 (resting
pieces), tools `finish.py` (rule-known extra parts), `extras.py`, `paint.py` GLOW, `check_assets.py` budget, `cards/v012_app.py` BUGS. Picture: CrowdPart.cs (3 lines),
FxRounds.cs (the stone model, no glow or trail), EffectsPart.cs (StoneStrike: earth, shards, no fire, no flash), PlaySound.cs (the stone makes no bang), BugRagdoll.cs (four wing
bodies when the skeleton has wings), RagdollLive.cs (pool by BugRagdoll.Most). No View.cs, WarView.cs or SideView.cs change. bodies.json backs (bug_mourner's back point).

## Every way a bug is hurt (risk 1, checked by grep of Hp -=, Kill(, Die)
Bullets: hit at its height (FlyerFoot; Meets' height window), wings from below (FlyerPart). Bursts: FlyerReach (real distance). Bayonet: Struck guard; Closest skips Up. Our
flamer, Sower fire: Air over flameReach skipped. Flame bug fire, spit, gas: men only. Mines (Air > 0.3), charges, kill moves: already skip the air. Wire and traps: DefenceSlow.
Vehicles: Drive.cs Up skips (contract). Ox slug: PierceLands. Tunnels, rooms, summons crush: never a flyer. Bleeding, Die deed, cheats: KilledFlyer drops it from its height.

## Choices (beyond the plan's C1-C16)
- Cruise height: the kind's `flies` (bodies.json) when set, else tactics `mourner.cruise` (both lines exist; one could go).
- The stone tumbles at `look.spinPod` (no new picture number). The stone uses library paints like the other held things (no texture set).
- Folded wings stand up from the spars and meet over the spine like a hood (a 0.56 m root chord can't lie flat on a 1.2 m body without crossing the legs).
- The F12 icon sheet is not remade here: make_icons stops on pit's order.lych / order.pit until pit joins. Remake it after the join.

## For the joiner
Join after hill. Run `python tools/icons/make_icons.py` once pit's icons are in. My data rows: lesson "sky" (growth 3), make "flight" at the end of makes, their settings lines.

## Review fixes (after the reviewer's nine findings)
- **1 Link (fixed).** A flight away from its roost (raid, move, halt out there, on the way home) or carrying counts as on its errand; its clock starts when it leaves every circle and
  starts again inside one (`InNestRange`, a Verger's circle too) or on a new word given while linked. LinkHive's own turn-back word does not restart it, and a flight already cut off
  starts no new errand: after `outMost` the usual waver and wild. The Hive calls its raid home after `mourner.callHome` s out of every circle (before the link runs out). A Hive
  flight left on a Move or halt (sent back to a circle) goes home once linked, if its roost is inside a circle. Wild flights no longer count toward `flightsPerPlace`/`flightsMost`.
- **2 Gore height (fixed, GorePart.cs).** A death comes at the rules' Lift (a Mourner killed aloft; also a Medbug killed on a back, which the v0.3.1 line meant); a flyer (wings at
  parts 12, 13) hit or torn aloft bleeds and drops its wing from its height.
- **3 Roost (fixed).** Once a second the roost follows `HomeSpot` (a lost place's flight roosts at the next); Back and a Move home set it. Told home where it stands is home, not a halt.
- **4 Wild carry (fixed).** Gone wild, the pair lets the body go where it is (StepFlights); the Home deed is paid only within `glideFrom` of the pair's home.
- **5 Carry (half wrong, half fixed).** Wrong: the bugs' own dead are on `_hive.Dead` (`Fallen`, HiveGrow.cs; `Landed`, Thrown.cs) and FarDead already scores ours first, then
  theirs. Fixed: a body behind our wire or a trench we hold (one of ours within `lineHeld`) on the straight way from each nearer burrow is now the flight's to carry (`Barred`).
- **6 Foot (fixed).** `FlyerFoot` writes the Mourner's foot every tick, landed or not.
- **7 Numbers (fixed).** 23 new `tactics.mourner` numbers (runProbe ... lineHeld) with settings lines (9 shown, 14 inner); the hard-coded ones listed are gone.
- **8 Text (fixed).** The flight make reads "Flies and drops stones." (no count).
- **9 Pieces (fixed, CrowdPart.cs).** A body two Mourners lift hands its lying pieces to the gore once (`FlownSeat` marks it).
Shared files touched by these fixes: V033Data.cs (MournerData's new numbers), GorePart.cs, CrowdPart.cs (one line each, marked). No View/WarView/SideView change.
