# b4-gore-look: report (item 6, the look)

Branch `track/b4-gore-look`, worktree `E:/Dirtside-data/wt/b4-gore-look`, cut from `build4` 66ae099 (after the wave 3 join).
Plans: O-gore steps 5-8 and 10, check-O, critic 2.4. The game was never run.

## Done
- **Thrown bodies tumble** (`CrowdPart.Flies`, `Tumble`): a body the rules throw (Lift = its height, Velocity = its way) turns head over heels across its flight
  (now and then backwards, a little twist): men 3-9 turns/s by hash, bugs 2-12 (smaller faster), slower for weak throws; trucks turn slowly by size.
  On the ground the tumble eases back to a whole turn in about a tenth of a second, so it **comes to rest in its death pose**. Bounces tumble again.
- **Baked thrown falls** (step 10): `ThrownClips` in `Anim/RagdollBake.cs` runs `RagdollBake.Run` once per way, offline, one thread, on the CPU (0.5 s for all six),
  through `tools/thrownbake`. Six clips in `assets/anim`: `thrown_back/forward/left/right/spin/skid`, taken in place (the hips never move sideways or rise; the rules
  carry the arc). Every man shares one skeleton, so the six serve soldiers, the worker, the colonist and the launcher man. A man thrown as he dies plays the one for the way
  he flew against the way he faced (slow: skid; fast: sometimes the spin). No live ragdolls, no switch.
- **Landing splat, drag smear, rest pool** (`GorePart.Landing`, on `HappeningKind.Thrown`): a splat where it struck (bigger the harder), drops up, a smear along its
  slide, a small pool where it stops. Red for men, ichor for bugs. Wrecks don't bleed (trucks, ploughs and tanks also no longer bleed when hit).
- **Extra limb on Thrown**: a bug landing hard sheds one more leg or arm (`CrowdPart.Landed`/`ThrownLimb`); the crowd leaves it off and the gore throws it.
- **More dismemberment**: a dead bug now sheds nearly a third of its legs (was a fifth), and the harder it was torn, the more legs and arms (up to two thirds).
  The limbs that fly are exactly the ones the crowd leaves off, so none is drawn twice (that was not so before for opened bodies).
- **Men's parts**: men's limbs (arm, leg, head) fly as coat-coloured STAND-IN pieces (`PieceShapes` man_arm, man_leg, man_head: sleeve and glove, trouser and boot,
  helmeted head, raw end), from the joint the crowd last drew. The worker's are his pale smock. Torn by a heavy blast: a burst of red, a wider stain, a little meat.
  Limbs only from heavy blasts (the rules decide), never bullets. A torn man is no longer taken out of the picture (he was, and vanished).
- **Remains ride the carrier**: a torn bug is hidden only at Full gore, where its flying carcass stands for it, and **never while carried**: on a carrier its trunk is
  drawn. When a carrier lifts any corpse, its carcass piece and the pieces lying within 1.5 m are taken up (`GorePieces.Hide/Take`). Nothing invisible is carried.
- **Gore level** (read only `GorePart.Level`, C0's Off / Less / Full): Off: no gore, bodies whole, a torn body drawn whole. Less: lost limbs fly, a torn bug keeps its
  trunk. Full: everything.
- Heaps, sinking and the roll of the dead start where a thrown body comes to rest, not where it died.

## Files outside my list (smallest changes)
- `src/Dirtside/Crowd/CrowdKind.cs`, one line: the thrown clips load with the idle extra clips.
- New: `tools/thrownbake/` (the bake tool, not in the solution), `tests/Dirtside.Tests/B4GoreLookTests.cs`. No joint file changed. No saved state added.

## Checks (`B4GoreLookTests`), each seen failing once
- A torn body is hidden only above Off (Full only) and never while carried. Broken: hidden at any level; failed.
- Every man (rifle, gunner, flame, sergeant, worker, colonist) has the one parts list, the three limb stand-ins and all six thrown falls fitting his skeleton.
  Broken: thrown clips not loaded; failed for all six.
- The thrown-body arithmetic allocates nothing over 20,000 calls. Broken: one array a call; failed.
- Solution builds, no new warnings. The bake tool checks each clip loads back and fits.

## Please try this in the game
1. Shell a bug attack: bodies should tumble in the air and land lying in a death pose, with a splat and a smear where they slide. Too much spin, or too little?
2. Hit a squad of ours with a heavy shell: men should flail as they fly; any lost arm, leg or head should be coat-coloured with a red end.
3. Set Gore to Off, Less and Full and shell bugs: Off whole bodies; Less trunks with limbs flying; Full bodies torn apart with a carcass.
4. After a fight, watch carriers take the torn: the remains should be visible on the carrier, and the carcass and nearby pieces gone from the ground.
5. Watch a frame-rate counter during a big barrage.

## Questions for the owner
- At Less a torn bug keeps its trunk on the ground (only Full takes the whole body away), so nothing is ever invisible. Taken as what "less" means.
- Landing sheds a limb only for bugs; men lose limbs only from heavy blasts (your default). Say if men should too.
- The rules can throw a dead truck (its radius 1.7 m is under `thrown.heaviest` 2 m). The picture tumbles it slowly. Say if vehicles should never fly.
- Carriers take up the gore lying within 1.5 m of each corpse they lift, so fields clear as the bugs recycle their dead.
- Tumble speeds and the smear length are look numbers in code (marked STAND-IN), not in the settings, like the rest of the gore's look.

## Review (adversarial read, 5 December)
Read the whole diff against the owner's notes, plan O, check-O and critic 2.4. No old/new switch, no per-body allocation, no saved state, gore level read only from `GorePart.Level`. Fixed:
- **Drag smear guessed the slide from a copy of `thrown.slide` in code** (0.6, also a cap of 4 m). Tuning "slide" in the settings would leave smears the wrong length. Now the smear follows the body as the rules really slide it (`GorePart.Slide`, fixed ring of 256), a stamp every 0.4 m, and the pool goes where it really stops. The copied number is gone.
- **Limbs vanished far from the camera**: the crowd left a shed leg off every dead bug, but the gore threw it only when near the camera (Worth), and at Less (Worth x0.35) that was most bodies. Also a cap of 6/8 per body. Now every part the crowd leaves off flies.
- **Holes in the trunk at Less**: a torn bug at Less lost its shell plates in the picture, but the gore throws no plates at Less. At Less it now keeps its plates (`Broken(..., plates)`); new check line, seen failing once.
- **Off drew men without limbs**: the rules' lost limbs were hidden even at Off, with no piece flying. At Off the dead are now drawn whole, as the report promised.
Checks run once after the fixes: B4GoreLookTests 8 of 8.
