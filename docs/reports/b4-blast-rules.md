# b4-blast-rules: report (items 5 and 6, the rules)

Branch `track/b4-blast-rules`, worktree `E:/Dirtside-data/wt/b4-blast-rules`, cut from `build4` 0ad0ae5 (after the wave 1 join).
Plans: N-rockets steps 1-3, O-gore steps 1-4, critic 2.3, 2.4, 3.1. The game was never run.

## Done
- **RocketPath** (`Sim/Battle/RocketPath.cs`): the PG-7 motor maths moved down from the look test into the rules (`RocketMotor`); the look test's `Rocket` now calls it.
  Path: `From + Dir * DistanceAt(t) - (0, g t^2/2, 0)`, g = 8.83. The gunner raises the tube by `Raise` so it comes back onto the line at the target.
- **Rockets really fly** (`BattleSim.Rockets.cs`): a fixed list of 256, stepped once a tick after the shells land. Each tick's piece of path is checked against the
  ground and walls (every 0.5 m) and against bodies of any side: a friend who steps into the path is struck (only the first tick lets off a man shoulder to shoulder,
  as for every round). It bursts through `Blast` (the happening's Other = the body struck). After 4.5 s it bursts in the air. No allocation.
- **AI launcher** (`Men.cs`): same targets as before, now led by the rocket's real flight time and the tube raised for the drop. Still holds fire if the first 9 m are
  blocked or a friend stands on the line. A man of ours within 3 m in the cone behind: he waits 0.5 s; in the open he also steps 1.5 m aside (`StepAside`). Reload shown as
  `Act.Reload` for its first `reloadShown` seconds (plus his own 0-2.5 s fumbling).
- **Back-blast**: everybody of ours in the 60 degree cone behind the tube: within 3 m hurt (45, less further) and pushed; 3-10 m flinch (press, nerve). The player's own
  launcher too. In a trench it still counts. Bugs see the gun that fired through the existing `_firedNow` (seenFor dropped, critic 2.3).
- **Firing by hand** (`RocketAlong` in `Steer.cs`): one rocket a pull, `launcher.reload` between, the AI's spread, the same back-blast. His sight works as a range-finder:
  the tube is raised for whatever the sight line meets, so the rocket comes down where he looks. The HUD's reload bar shows the tube's reload while the tube is up.
- **Bunkers and trenches**: launchers fire from trenches; never from bunkers (`Garrisoned()` has no rocket: a check, no new rule). The shared crate's 4 rockets are unchanged.
- **Bodies thrown by blasts** (`BattleSim.Thrown.cs`): a body killed by a burst is launched in `Kill` from the push (speed = push x 0.25 over its weight, at most 9 m/s for a
  man, about 9 m; 11 for bugs; 20-65 degrees). Flight on one thread: walls stop it, it reads the ground after this tick's craters, bounces, slides, lies (in the trench on a
  trench line). At most 512 at once; past that it falls in place. Landing sends `HappeningKind.Thrown` (To: where; From: its way and speed; Size: how hard 0..1).
  Bullets never throw (only bursts). The wounded are not thrown. Riders, men inside and bodies wider than 2 m are not thrown. Baked falls only, no live ragdolls, no switch.
- **Lying corpses thrown again** (`ThrowNear`, C0's hook): 0.6 of the push, weaker further out; close to a burst of 1 kg or more they lose limbs (`PartOff`).
- **Men lose limbs only from heavy blasts** (torn over 0.8): arm_l, arm_r, leg_l, leg_r, head = PartsLost bits 1..5 (soldier body.json order), with PartOff happenings.
- **Carriers carry what is drawn**: `Fetchable` and the pick-up wait until the body has landed and stopped; a mark is kept while it flies; the corpse travels with its carrier.
- **Save / fast-forward**: `_rockets` and the bodies in the air are saved; `Quiet` (fast-forward and saving) also waits for `_rocketN == 0` and nobody in the air.
- `BodyView.Lift` includes the height in the air, so the crowd draws the arc with no new View field.

## Not done / for other tracks
- **The invisible carry, drawing half**: the rules now carry a landed, real corpse with its carrier (BodyView.Carrier set). The crowd still hides a torn bug when gore is on,
  also while carried. Drawing the remains on the carrier is gore-look's step 8 (CrowdPart.cs, GorePieces.cs, wave 4). The line needed: CrowdPart.cs:381, don't skip a torn
  dead body while `v.Carrier >= 0`, or draw the "carcass" piece on the carrier's load socket.
- **rocket-look** (wave 3): the missile's start in the rules is the Shot's To with height `sim.Ground(X, Z) + Lift` (minus the trench depth when the shooter was in a trench, as
  for every Shot), From = the tube's direction; then `RocketPath.At(RocketMotor.Of(...), start, From, t)`. The burst is the Blast with What 3 and Body = shooter Id.
- The back-blast wedge on the HUD (N 4.1) is the picture's (steer-look / rocket-look).

## Files outside my list (smallest changes)
- `data/battle/settings.json`: three rocket labels were wrong (boost is the speed leaving the tube, coast the metres before the motor lights, sustain the top speed). Fixed.
- `src/Dirtside.Sim/War/Build4Data.cs`: the same three words in the RocketData comment.
- No joint file changed (View.cs, Orders.cs, WarView.cs, PlayPart.cs untouched). `Steer.cs`: also the tube's reload in `Steering()`.

## Checks (`tests/Dirtside.Sim.Tests/B4BlastTests.cs`), each seen failing once
- A rocket flies and bursts on the bug it was fired at. Broken: rockets ignore bodies; failed (burst on the ground behind it).
- The back-blast hurts the man behind and not the one beside. Broken: no back-blast; failed.
- A body in mid-air saves and loads, then lands. Broken: the list of bodies in the air not saved; failed.
- Corpses thrown by a burst come down on the ground, not in a wall, not too far. Broken: the flight step skipped; failed.
- A launcher in a bunker never fires (with Shield bugs in sight). A break that let him fire from inside without a clear sight line did NOT fail (the walls hid the bugs);
  a break with a clear sight line failed, so the check can fail.
- Also run once: SaveTests.EverythingIsSavedOrMarked, ChangeTests (every number described), TrailTests (the look test's rockets on the moved maths). All pass.
- Whole solution builds; no new warnings.

## Please try this in the game
1. Start a war and let Shield or Truck bugs come. Watch a squad's launcher man: the rocket should take a moment to arrive (not instant) and burst on the bug.
2. Put one of our men right behind a launcher man (or stand behind one when you drive him): he should be hurt; the AI launcher should wait or step aside first.
3. In direct control (T), take the launcher man, raise the tube (next weapon) and fire at a bug: it should land where you look.
4. Shell a bug attack with the howitzer: do the dead fly, bounce and come to rest believably, and not too far (about 9 m for a man at most)?
5. Shell a field of the dead: do they move again, and lose limbs close to the shell?
6. After a fight, watch the bug carriers: do they wait until bodies have landed and walk to where they lie? (Drawing the torn ones on the carrier comes with gore-look.)
7. Tell me if rockets now feel too slow, too weak or miss fast Blade bugs too often (they used to land instantly).

## Questions for the owner
- The back-blast hurts only our men (the owner's words); a bug standing right behind a launcher is not hurt by it. Taken as fine.
- Your launcher's sight raises the tube for the range by itself (like a range-finding sight), so it lands where you look. Real tubes need the gunner to hold high; say if
  you want that instead.
- A body killed in a trench by a shell is thrown out of it like anyone else. Say if trenches should hold their dead.

## Review (wave 2 reviewer)
Read the whole diff against the owner's list (items 5, 6), plans N 1-3, O 1-4, critic 2.3, 2.4, 3.1. Rockets fly on the shared maths, back-blast, AI wait or side-step, friend struck,
trench yes / bunker no, crate 4, seenFor dropped, throw in Kill, ThrowNear, limbs only from heavy blasts, wounded not thrown, no switch, landings read the ground after craters,
carriers wait for landing, save and fast-forward hold: all there. No per-tick allocation found; every new number is in data/ with a settings line.
- **Fixed: thrown bugs were never carried home in a war.** Fallen puts a dead bug on the Hive's list, but Prune drops any body still flying (Fetchable waits for landing) and
  FindDead only looks for ours, so a bug thrown by a blast fell off the list for good. Now a bug corpse that comes to rest goes back on the list (`Landed`, BattleSim.Thrown.cs).
  Check added to the mid-air save test; seen failing once with the fix taken out.
- Left as it is: the drawing half of the invisible carry is gore-look's (wave 4), as noted above.
