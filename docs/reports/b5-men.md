# b5-men (Wave 2): poses, wounds and manpower, self-care, formations into cover, forced orders

Branch `track/b5-men`, worktree `E:/Dirtside-data/wt/b5-men`, cut from `build5` d17f693 (after the Wave 1 join).
Brief: EXEC5.md "men"; plans AB (+ check5-AB), AE item 2, Z5-critic C2, C8, and the owner's answers.

## Done
- [x] **Item 2, one kept pose.** Out of cover (Where 0) each man picks stand / crouch / prone when he reaches his place after an order (tactics.json `poses`: calm or pressed mix; gunner prone, launcher crouch, sergeant stand) and keeps it until the next order (`Body.PoseAt` = the squad's order tick). Self-care may only lower it (selfCare.crouch / prone). In cover the cover decides, as before. The sim's stand/duck flicker is gone for open men. Renderer (`CrowdPart.cs`): an open man shows his pose (standing idle or aiming, kneeling, prone aim); no random duck and no idle pose mix for him; the mix stays in trenches, on banks, at buildings.
- [x] **Answer 11.** `PoseAim` / `PoseHide` (BattleSim.Pose.cs) read `poses.aim` / `poses.hide` for open, still men; 1 in cover or on the move.
- [x] **Item 25 + C2.** The wound roll is C0's (`medics.light` 0.4 light). Light: bandaged, up in the field. Heavy, bandaged: never gets up, bleeds out over `medics.heavyBleed` unless carried (war only; in the first battle heavy acts as light). Medics carry bandaged heavy wounded to the hospital like gassed sleepers (never one still bleeding, never one inside a danger). The ward heals in `medics.heal`: full health, wound count cleared, back to his squad. Squad gone (nobody of it alive): he becomes a **worker** (a new worker body: no kit, no rank); all worker places taken: he waits at the meeting point and is tried each second. Ship line: "No hospital: 3 wounded bleeding, 2 asleep at the front". A fallen hospital puts the wounded out at the door, still down; they are fetched again. A dead man's kit no longer counts for his squad (the hall can fit it again).
- [x] **Item 26, self-care** (new `Battle/BattleSim.SelfCare.cs`). Danger list every 0.25 s: shells and bug grenades about to land, fires, gas, the back-blast behind a rippling Sower. Lanes of our fire every 0.5 s: gunners, flamers, marksmen with a target. A man steps out of a danger (in a trench he ducks for a blast, leaves only for gas or fire), sidesteps out of a fire lane, takes the best cover within `selfCare.reach` (a dug trench within `squadReach`) when pressed or bugs are in range, and leaves a flooded spot (`IsFlooded`). It moves only his own spot, never the squad's order, at most every `selfCare.every` s (escapes from a landing shell, gas or fire don't wait). Hopeless spot (overrun 2.5 to 1, under 40% left, or out of rounds, with bugs within 25 m): the player's squad falls back once in `selfCare.rest` s, an alert says "Squad 3 fell back: overrun", and it holds where it fell back to. Rescues only with no bug within `rescueSafe` and no danger on the wounded.
- [x] **C8 order.** Broken runs > driven > forced > Hold (no self-care moves at all, even in blasts) > order > self-care. The AI commander's squads get self-care but keep their own fall-back rules.
- [x] **Items 27-29.** Every formation but Column: each man takes the nearest real cover (trench, bank or spoil bank, a wall) within `commands.formSnap` of his place, never a flooded trench. Ring by drag: start = middle, drag = radius (`ringLeast` and 1.2 m a man, up to `ringMost`), its outline and "Ring 24 m" while dragging. A drag is the shape: men spread over the full dragged length (no 8 m cap; Loose's 7 m is for clicks only), rows only when closer than `tight`; several squads or bands on one drag share ONE shape, ring too. Only a drag under 40 px just turns them, for any group size. Clicks with many groups: side by side by their real widths plus 6 m.
- [x] **Forced order.** `Order.Force` sets `Squad.Forced` (move, attack, patrol, into a bunker). While forced: all run at once (no bounding), no crawling, no stopping to shoot, nobody goes to ground, no rescues or medic errands, no self-care. Cleared on arrival. Broken men still run. Orange ghosts and ring, a solid orange line to the goal, card "Running (forced)", a one-time line "Double right-click: they go regardless of danger".
- [x] **Broken men lose the circle**: already in from select W1 (Halo skips `b.Broken`); the sim copies `BodyView.Broken`.

## Lines outside my files (smallest change, named here)
- `Battle/BattleSim.Orders.cs` (Doing): "Running (forced)"; a comment on KitsOf.
- `War/BattleSim.War.HiveLearn.cs`: bug carriers may take a bandaged heavy wound too (the owner's "race between our medics and the bugs' carriers").
- No joint-file changes (View.cs, Orders.cs, WarView.cs, PlayPart.cs untouched). No data keys added (all were C0's).

## Checks (B5MenTests; each seen failing once with its part broken, all at the same time; then all pass)
1. Kept pose 60 s with bugs coming and going; a new stamp after each new order; a pose differs within four orders. Broken: re-pick on every think.
2. Pose hits and aim (prone: hide under 0.75, aim under 0.9; 1 in a trench or running; 4000 rolls). Broken: PoseHide returns 1.
3. A heavy wound bleeds out (heavyBleed 5) with no hospital; a light one gets up. Broken: heavy branch off.
4. A healed man whose squad died meanwhile becomes a worker (level 0, no kit). Broken: his squad never "gone".
5. A man steps out of a mortar bomb's circle before it lands; under Hold he stays. Broken: Hold ignored by self-care.
6. A forced squad, pinned, neither crawls nor ducks nor gets a care spot until it arrives; then it is not forced. Broken: Force ignored.
7. Three squads on one 80 m drag: one line of 74+ m, under 8 m deep, nobody within 0.9 m of another; a band of 44 in Loose likewise; a 30 m ring drag. Broken: the old Loose spacing on drags (22 m deep).
- `SaveTests` pass. Solution builds, no new warnings in changed files. Also run once (my parts touch them): WarOrdersTests, B3BandTests, B3MedicsTests, B3KitTests, B3CoverTests.
- **Already failing on build5 before this track** (checked on d17f693, not mine): WarOrdersTests TheGunTruckTakesEveryOrder, FaceTurnsThemOnTheSpot, StopDropsEverythingAndHalts; B3KitTests AKitWaitsForItsSquad...; B3MedicsTests AWreckedHospital... (ambiguous `Wreck`). For gaps or the final step.

## Not done / for later tracks
- Per-man entry into a bunker from a formation (27): men snap to cover beside a bunker's wall; going inside stays the squad's right-click on the door.
- Tutorial and docs (W5): the hospital step (squads grow back only through medics and hospitals; a healed man with no squad becomes a worker), the forced order, the ring drag, the "fell back" alert; CONTROLS and HOW TO PLAY lines. `war.json builders.refillReach` and its settings line are now read by nothing (C0/builders data).
- Dig-in (builders W2) must skip forced squads (`Squad.Forced`) and flooded spots.

## Please try this in the game
1. Order a squad into open ground and watch for a minute: each man stands, kneels or lies, and stays so. Give a new order: some change.
2. Fight until men fall: some get up where they lie; others stay down bandaged. With no hospital the ship says "No hospital: N wounded bleeding"; about 10 minutes later they die. Build a hospital: medics carry them in when it is quiet, and two minutes later they walk back.
3. Let a whole squad die while one of its men is in the hospital: he comes out as a worker.
4. Drop our own mortar near your men: they step away. Press H first: they stay.
5. Put a squad in front of a firing machine gun: they step aside.
6. Let a squad be overrun: it falls back with an alert and holds there. With H it stays.
7. Double right-click a squad across a burning patch: orange ghosts, they run straight through, then take cover.
8. Drag a Ring from a trench outwards: "Ring N m" follows the mouse and men near the trench get into it. Join three squads (J) and drag 80 m in Line and in Loose: one line, the whole length.

## Questions for the owner
1. A man who reaches his spot before the rest of a forced squad also stays up (no ducking) until the whole squad is there. Fine?
2. Escapes from a landing shell, gas or fire don't wait the 3 s between self-care moves (a man who just moved for cover can still dodge a shell). Fine?
3. A heavy wound dragged into a bunker by his mates still bleeds out there (medics fetch only from the open). Fine?

## Review (wave 2 review pass)
Found by reading `git diff build5...HEAD`; fixed here, built (solution: 0 errors), checks run once.
1. **Fixed: men out of action never turned to their post or a Face order.** In `BattleSim.Men.cs` the turn line (`b.Yaw = Turn(...)`) had ended up inside a `//` comment after the kept-pose change, so a man with nothing to shoot never turned (open or in cover). Put back. New check `An_open_man_turns_to_a_Face_order`.
2. **Fixed: "a squad that fell back on its own holds where it fell back to" (the owner) was not built.** The squad only reached an ordinary hold: self-care, the idle cover search and the hopeless check (every `selfCare.rest` s) went on moving it, so it could fall back again and again. Now a fall back it made by itself puts it under Hold (H) when it arrives, until the next order (`_fellBack` in `BattleSim.SelfCare.cs`, cleared in `Obey` and on entering a bunker, applied in `Bounds`). Saved. New check `A_squad_that_fell_back_by_itself_holds_there`.
3. **Fixed: gun trucks and tanks firing made no lane of fire** (the comment said they did). Their gun's line to its target is now a lane men step out of.
- Both new checks seen failing once with their part broken. B5MenTests (9) and SaveTests pass.
- **Still open, for the lead (item 27, bunkers):** a formation's men snap to cover beside a bunker's walls but do not go *into* a bunker with room (AB 27: "else a bunker of ours with room within the same reach"). Garrisons are per squad (`Squad.Enter`), and the ghost preview (`CopyPosts`) must not take bunker places, so doing it per man needs a garrison change; not done in this review. Right-click on a bunker's door still puts a squad in.
- Small, left as is: a heavy wound put out of a fallen hospital starts his bleed-out count from his time in the ward (`b.Work`), so he has a little less time.
