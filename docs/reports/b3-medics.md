# Track b3-medics (Build 3, wave 2)

Branch `track/b3-medics`, worktree `E:/Dirtside-data/wt/b3-medics`, cut from build3 at de40852. **Done.**

## What it does now
- A squad's medic, once no bugs have been within `medics.danger` (80 m) for `medics.calm` (10 s), goes for the nearest of ours lying asleep from gas within `medics.reach` (60 m), lifts him, and carries him at `medics.carry` (0.6) of his running pace to the nearest standing hospital with a free bed.
- At the door he is let in: he lies in one of the 20 beds inside the box (`Within` = the hospital, `Port` = bed, `Where` 3, `Structure.Held` counts him, so the hover's `Inside` shows it).
- After `medics.wake` (60 s) he wakes, comes out at the door and walks back to his squad. If nobody else of his squad stands, the squad is sent (as a Move) to the ship's meeting point.
- No hospital (or all full): sleepers lie where they are, and the ship's Why line says "No hospital: 3 asleep at the front" (or "Hospitals full: ..."). It never writes over another reason.
- Bugs come within danger before he reaches a sleeper: he goes back to his squad. Downed, killed, gassed or broken while carrying: he drops him (the old `Put`). A body a medic carries can't be lifted by a bug carrier (`Carrier` is set).
- A medic busy helping a bleeding man, fetching or building finishes that first; bleeding men come before sleepers.
- A hospital that falls puts its sleepers out at the door, still asleep. My own once-a-second pass does it, so it works now; the bunkers' `Evict` may do it first once joined, and mine then finds nobody.
- All in `src/Dirtside.Sim/War/BattleSim.War.Medics.cs`. Fixed arrays by body, made once; nothing allocated per tick (the Why string only when its count changes).

## Tests (`tests/Dirtside.Sim.Tests/B3MedicsTests.cs`, 3 checks, 3 s)
A medic carries a sleeper in, he wakes and walks back; no medic goes out while bugs are within danger (and does once they are dead); a wrecked hospital puts its sleeper out at the door, asleep. Each was broken on purpose and seen failing (danger check off, ruin branch off, admission off). Run once at the end with `SaveTests.EverythingIsSavedOrMarked`: 4 passed. Dirtside.Sim builds with no new warnings. Whole solution and whole suite not run (integration's job).

## Joint additions (for the join; I did not touch these files)
- **`GroupInfo.Asleep` is not filled.** In `BattleSim.Orders.cs` CopyGroups (squad line ~100) add `Asleep = AsleepIn(q)` (helper is in my file).
- **Hover "Hospital: 3 asleep"**: the sim fills `BuildingNow.Inside`/`PlaceView.Inside` from `Held` already; the renderer has no such line yet (hud/hands-ui track).
- **hive-learns**: bug carriers must skip sleepers with `Carrier >= 0` (a medic has him) or `Within >= 0` (in hospital).
- **bunkers**: `Evict` on a hospital should clear `Within`, `Port`, `Where`, `Men[]` and `Held`; if it leaves `Men[]` my pass tidies it.
- Sleepers in hospital still lie inside the hospital's box on the field (no `Snap.Inside` yet): shells on the hospital can hurt them. That is the "it can be shelled" price; the bunkers track's `Inside` may hide them later.

## Doc lines (for the integrator)
- GAME_BIBLE register, Hospital: *Problem:* men lie asleep from gas at the front and only the bugs would move them. *Shape:* a long low ward with a white square on the roof. *Price:* iron 30, food 10, and it can be shelled (its sleepers come out at the door, still asleep).

## Please try (the owner, in the game)
1. Gas a squad (F12, Glue bugs that throw gas), and see the men lie asleep. The ship's line says "No hospital: N asleep at the front".
2. Build a hospital behind the line. Once the bugs are gone for 10 s, the medic carries the sleepers in one at a time.
3. A minute later each man comes out of the back door and walks back to his squad.
4. Shell or let bugs break the hospital with men inside: they come out at the door, still asleep.

## Questions for the owner
- Medics go out only when no bugs are within 80 m for 10 s ("medics going out under fire" read as: they don't). Say if they should go under fire.
- One medic carries one sleeper at a time. With many asleep it is slow; the Stretcher pair kit (wave 3) adds a second medic.
- A man who wakes when his whole squad is gone: his squad (just him) is sent to the ship's meeting point.

## Review (wave 2 reviewer)
Read the diff against build3, the owner's gas answer, EXEC 6.5. Settings lines, data, save (plain int arrays are saved by themselves) and the no-allocation rule are fine. Three defects fixed in `BattleSim.War.Medics.cs`:
- **A sleeper could stick to his medic for ever.** At the door, if `Admit` found no bed (Held said one was free; a bunkers `Evict` that clears `Held` but not `Men[]` can do that), the medic let go of him without clearing `Carrier`: the sleeper kept following the medic and could never be fetched again. `Admit` now says if it worked; if not, the medic lays him down at the door and he is fetched again.
- **"Bleeding men come before sleepers" held only when choosing.** A medic already walking to a sleeper ignored a mate who started bleeding. Now his errand is dropped once his squad gives him `Help` (until he has lifted the sleeper).
- **A medic inside a bunker would walk out** for a sleeper once the bunkers track is joined, leaving `Within`/`Held` wrong. Medics with `Within >= 0` no longer go, and drop an errand they hadn't lifted yet.
Medics tests run once after the fix: 3 passed. Not fixed, for the join: if the building list is full and a wrecked hospital's slot is reused before the once-a-second pass, its sleepers keep `Within` and are lost (rare; the bunkers' `Evict` in `Wreck` covers it once joined). `GroupInfo.Asleep` is now filled by build3's `MenOf` (it also counts men asleep in hospital); `AsleepIn` is unused.
