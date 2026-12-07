# v0.1.2 kills (wave 3): kill moves, knocks, the Tunnel bug's charge

Worktree `E:/Dirtside-data/wt/v012-kills`, branch `track/v012-kills`, cut from `v012` after the Wave 2 join (a6a82cd). Done. Plan B7 with the owner's board answers q25-q27.

## What was done
1. **Kill moves for every fighting bug (33 moves).** `data/battle/kills.json`, read as `KillsData`, with F1 lines (tab Bugs: "Kill moves", one group per move, "Knocked down", "Tunnel bug charge").
   - Blade bug: shears, lip, jaws, tug (two Blade bugs), pin. Shield bug: throw, rim, dig. Tunnel bug: furrow, tear (in two at the waist), stamp, shake. Psybug: snatch, spread, lift, hold.
     Glue bug: pull, seal, twist, drag. Flame bug: embrace, jaws, and Burning for every man fire kills. Builder bug: swat, plaster, scoop. **Biter**: snip, hock, drag. **Hive guard**: crush, toss, jaws, gore.
   - Picked by where the man is (standing, in a trench, lying), what the bug still has (arms, a partner) and weight; never the same move twice in a row unless it is the only one.
2. **Saved in the grip (q25).** Until the move's kill beat (`saveWindow`) the man is held alive and down. Kill the bug first and he drops alive, badly wounded (medics can take him). After the beat he dies.
3. **Knocks (q26).** Shield, Tunnel, Psybug, Builder bug and Hive guard throw a living man with a blow that doesn't kill (`knock.by`). He lies `knock.lie` s and gets up.
   - Never a man in a trench or dug in, nor with the NoStun cheat. Every trench move is a jaw move that lifts him out (`lifts`).
   - When the dice give no knock, today's stun stays for the Shield and Tunnel bugs.
4. **No piling onto a man (q26).** A bug in a move holds its place. At most `ring` bugs strike one man; the rest wait `ringGap` m out or take another man. Small bugs still walk over big bugs.
5. **The Tunnel bug (q27).**
   - It tears men in two: a new part, the waist (rules part 6). The picture hides his legs, and the gore throws the lower half.
   - Its **charge**: when `charge.least` men stand bunched in the open in its path, it runs straight `charge.length` m, head down. Every man it meets in the open takes today's blow: the dead are flung, the living knocked.
   - It goes over trenches: nothing is dug, and the men in them are never struck. Then `charge.cooldown`.
   - The Furrow knocks up to `furrowMost - 1` more men in its blade's arc.
6. **The bug clips:** 32 kill clips, one per move, from `tools/blender/bugs/kills.py`, called from each kind's script.
   - Keyed to kills.json's own beats (grab, kill, tears, throw), so the rules and the picture agree. Legs never overstretch.
   - `python anim.py <kind> kills` remakes them.
7. **The picture.**
   - A bug plays its kill clip. A held man is drawn at his bug's drawn place and the move's hold, facing it, and plays `killed_<move>`.
   - Let go and flying, he plays the thrown fall. A knocked man plays `knocked_<way>`; until those exist, the baked thrown fall the same way.
   - Torn in two: legs hidden, lower half thrown. Burning and Flame bug moves char him.
   - Glue moves leave **resin round his boots**, plaster leaves **paste over his chest**. Both are real models (`tools/blender/kills/build_marks.py`, GAME_BIBLE 8.22).
   - The stump caps rule is in `crowd_common.glsl` (part 16+n shows only when part n is lost), with a C# twin.
   - Direct control: a taken man is watched over the shoulder for the move, then the next man, as when he dies.
8. **Men's clips by name** (loaded when present, shared like the thrown falls): `killed_<move>` (33), `knocked_back/forward/left/right`, `killed_burning`, `torn_lower`.
9. **tools/killbake** (C#) and the **RagdollBake** additions:
   - pins: a kinematic point following a bug socket, joined where he is
   - tears: the joint goes; the limb is written rigid to its parent
   - his last effort: joint motors until the beat, then slack
   - `dotnet run --project tools/killbake -- [out] [--only ...] [--holds]`. `--holds` writes each move's hold into kills.json from the bug's grip; it was run once, so the holds in kills.json now come from the grips.
   - Checked: all 33 bake on today's skeleton in 2 s, into a scratch folder only (no human clip was written).
10. Rules: gates in `Bug()` and for held or knocked men (`BodyPiece`); corpse pickers (Basket bugs, carriers, medics) skip a held man; living men fly (`Aloft`, `Landed`); kill moves save and load.

## Joint files touched (for the join)
- `View.cs`: not changed (C0's `Move`, `Killer` are used as laid out). `State.cs`: C0's `Move`, `Killer`, `MoveAt`, `KnockUntil` used, no change.
- `War/V012Data.cs`: the kills records in C0's block (new fields, `ChargeData`). `data/battle/settings.json`: the kills groups, and "who" names for the new moves.
- `BattleSim.cs`: `Kills()` in Step; held or knocked men skip `Man()`. `BattleSim.Fires.cs`: the burn-kill hook only.
- `Gore/PieceShapes.cs` (the humans track's in W5): a code-built `man_lower` in the same make as `man_arm`/`man_leg`/`man_head`, until the humans track replaces them all. `docs/design/GAME_BIBLE.md` 8.22.
- `tools/release_needs.d/kills.txt`: 32 clips and the two marks.

## Clips for the humans track (W5)
- **Bake** with `tools/killbake` on the new skeleton: every `killed_<move>` and `torn_lower`. Run once with `--holds`, so the rules' holds match the clips.
  - The bones it pins (Hips, Spine, Spine2, Neck, Left/RightArm, ForeArm, UpLeg, Leg) are `Ragdoll.Bodies` names.
- **From Mixamo** (E:/Mixamo/incoming):
  - `knocked_back`: 0911 (Knocked Out Falling To Back); else 0903
  - `knocked_forward`: 0913 (Knocked Down To Stomach); else 0473
  - `knocked_left` / `knocked_right`: 0415 (Shoulder Hit And Fall), mirrored for the other side; else 0904
  - Getting up after a knock: 0762, 0323 (from back) or 0324 (from stomach)
  - `killed_burning`: 0368 (Being Electrocuted, the nearest flailing collapse); else 0870 then 0300; Kimodo only if none passes
- **If wanted for the held struggle** (the bake's start pose): 0773 (Being Strangled), 0798 (Getting Bit On Arm), 0636 (Being Picked Up).
- The **gore pieces** (arms, legs, head, the lower half) and the **stump caps** (part 16 + the limb's bit, waist included) are the humans track's.

## Crash checks (each seen failing once on purpose)
- `tests/Dirtside.Sim.Tests/V012KillTests.cs` (6, about 5 s):
  1. kills.json whole
  2. a Blade move kills on its beat and tears once; a man saved in the window lives; one after it dies
  3. nobody taken from a vehicle, bunker or the air; a full table gives a plain death
  4. no knock in a trench (or with NoStun); a knock in the open lands and he gets up; a jaw move lifts a man out
  5. the charge hits a bunched line and crosses a real trench without harming it or its man
  6. 600 ticks of melee allocate nothing; a war saved mid-move loads and finishes it
- `tests/Dirtside.Tests/V012KillPictureTests.cs` (10, under 1 s): every fighting bug loads a kill clip for each move, as long as the move, under 256 clips; the marks load; the hold faces the bug; the caps rule.
- Run once more after the last change: all pass. The settings-line check (V012Contracts) passes with the new numbers. The solution builds with no new warnings.
- `SaveTests.EverythingIsSavedOrMarked` fails on `RoomFile.Read` (warrenart W2's, not this track's); every field of this track is saved or marked.

## Could not do / notes
- Men's kill clips aren't shipped: they are Jolt bakes on the Mixamo skeleton (W5). Until then a held man plays his own Wounded and death clips at the bug's hold.
- No previews were rendered (board q16: straight in).
- Tears use today's hit sound and throws today's thud. No new sounds (the sound track's board).

## Please try (the owner, in game)
1. Let Blade bugs reach men in the open: a man is held, an arm comes off, he is flung aside. Shoot the bug fast: the man drops alive, a medic can fetch him.
2. Watch Shield and Tunnel bugs hit men in the open: men are thrown a few metres, lie a moment and get up. Men in a trench are never thrown, but bugs drag them out with their jaws.
3. Bunch a squad in the open in front of a Tunnel bug: it lowers its head and charges through. Put a trench in its way: it runs over it and the men in it are untouched.
4. Watch a swarm reach one man: a few bugs at him, the rest waiting round, not a heap.
5. A Builder bug's plaster, a Glue bug's resin, a Flame bug's victim charred; a Biter and a Hive guard each with their own moves.
6. Drive a man (T) into a bug's grip: the view stays on him, then moves to the next man.

## Questions for the owner
1. Charge speed is 4 m/s (the clip was made for 3.2). It takes 3 men in its path, runs 32 m, then waits 25 s. Change in F1 if wanted.
2. Three bugs at one man at most; the rest wait 1.2 m out (F1: "Bugs at one man at once").
3. When a heavy blow doesn't knock a man (the dice), the old short stun still happens. Is that right?
4. Torn in two is one of the Tunnel bug's two moves for a man standing (the other is the Furrow), at equal weight.

## Review (wave 3 review, 7 Dec)
- **Fixed: a bug let go of its move after the war's first 30 s.** `Busy` never set the bug's `MoveAt`, and `HeldBug` frees a bug 30 s after it. In any war past 30 s, every bug (and a tug's partner) dropped its move on its next tick: it walked off dragging the held man, its kill clip stopped, and it could grab a second man while the first was still held. The checks froze the bugs, so it never showed. `Busy` now stamps the move's start.
- New check `A_bug_late_in_a_war_holds_its_move` (bugs not frozen, tick 5000): seen failing without the fix, passing with it. All 7 kill checks pass.
- Read and found sound: kills.json (every fighting bug including the Biter and Hive guard has a standing move and a jaw move for a trench; the Tunnel bug tears in two; five heavy bugs knock), the save window and release, no knocks in trenches or dug in, spacing round a man, the charge over trenches, the picture wiring and the men's clip names.
