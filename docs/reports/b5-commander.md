# b5-commander (Build 5, wave 4): the commander entrenches the base

Items 15, 30, the garrison on Advance (owner answer 8), the commander's Sowers. Plans Y (with the 18 points of check5-Y), AE item 30 and garrison, critic 2 (Y).
Worktree E:/Dirtside-data/wt/b5-commander, branch track/b5-commander, cut from build5 after the wave 3 join (9bbb6a0). Finished.

## Done
- **Item 15, the base line.** In Defend, with its troops within `hqNear` of the ship, the commander digs a base line all round the HQ (new `War/Commander.Base.cs`):
  - It follows the influence edge: the convex hull of `InfluenceEdge` on 32 bearings, `innerClear` outside it (kept inside the map and within `hqNear`), cut into 6-16 sides of about `sideLong`.
  - Fields of fire: a building of ours in front of a side (within `fieldClear`) or close behind it pushes that side out; one it can't clear is named once.
  - Roads cross through a gap (`gateWide` each way). A side that won't take a trench tries a bank, then slides up to 40 m; a wreck in the way makes it slide. Ruins are ignored.
  - Depth: a support line behind the `supportSides` most threatened sides, a communication trench from each to its side, a reserve trench beside the ship, a communication trench from it to the most threatened support line, a screen squad ahead from 6 squads (while quiet).
  - It digs the whole base line even with few squads (owner), most threatened side first, then support, communication, reserve; `outlinesAhead` outlines at a time. Engineers fill a work to its stretch count before the next; Ploughs take the quiet sides. Free works only; parked Engineers never repair.
  - Threat: bugs our side sees now (CopyKnownBugs) in 16 bins halving over `threatHalfLife`, plus the Hive's side. Never our own shots, never unseen heave.
  - Who holds what: lone squads into bunkers near the base line, a reserve, support squads on dug support lines, the rest on the sides by threat / (1 + squads there). Thin and one-man squads last; a one-man squad never holds a side alone.
  - Breaks: bugs on a side, its squads below `breakShare` of the men they had when they manned it (no refills now), or one of its squads falling back. Its men go to the support line (or the reserve trench). After `counterWait` s the reserve hits back; after `retake` s of quiet the side is manned again and counted afresh.
  - A flooded work is left; a flooded side is lost and a new one is dug a little further out. A Deconstructed work is never laid again (`AideState.Leave`, both tables).
  - The influence grows: when it passes the base line by more than `innerClear` (checked when `InfluenceVersion` moves, at most every `replanEvery`), a new base line is planned further out; the old side behind the most threatened part becomes its support line, the rest is left standing.
  - Status lines say "Base: ..." with compass sides, never "ring". Ctrl+U Advance from the base adopts the base line's side facing the goal as L0 (trench lines only, never a bank: no spoil heap adopted).
- **Garrison on Advance (owner answer 8):** a quarter of its squads (`garrisonShare`, at least `garrisonMin`, never all; one squad alone advances), men in bunkers near the ship first, then the nearest, hold the base line, threatened side first (`AideRole.Garrison`). Sticky: a garrison squad stays one up to the quarter rounded up.
- **Item 30, the jitter:** the alarm now comes only from bugs our side sees (the old "any squad firing" test is gone), on at once and off after `calmFor` quiet; the Advance stage changes at most every `replanEvery`; posts are sticky (a squad isn't moved along its line when the squads there change by one); sides change at most one squad every `reassignEvery`, only past `sideMargin`. Driving a man takes his squad back (checked: it does), and now also the band-mate's squad the hand passes to (`NextMan`).
- **Its Sowers:** never posted on a side; parked behind the reserve; fire only at seen bugs (crowd of `rocketTruck.aiCrowd`) `sowerBeyond` past the base line (away from the base: past its front line), within the Sower's reach, with none of ours within `dangerClose` + the oval; never before the war begins. A player's fire mission or repair order takes the squad back.
- Picture: base works on the map and the ground, no L number, support and communication trenches thinner; the arrow comes from the last Advance line. Ctrl+U words say what Defend and Advance now do. The panel's Commander button is there (CommandPanel.cs).

## Not done
- Docs (CONTROLS.md row, HOW TO PLAY, TACTICS section 6 B1, a GAME_BIBLE reason row) are left to the docs track. Suggested lines: CONTROLS "Defend at the base: digs a base line all round it, in depth. Advance leaves a quarter at home." GAME_BIBLE: problem, bugs come from any side, tunnels too; shape, an all-round base line with depth on the threatened side; price, thin everywhere else.

## Joint lines and files outside this track
- No joint changed (View.cs, WarView.cs, Orders.cs, PlayPart.cs untouched; `AideLinePart` was C0's).
- `War/BattleSim.War.Deconstruct.cs` (place-rules): `LeaveAideLine` now calls `AideState.Leave`, which leaves base works too.
- `War/BattleSim.War.Armed.cs` (sower): a commander's Sower doesn't choose its own targets (`q.Aide == 0`); the commander does.
- `tests/B3AideTests.cs`: `DefendDigsAndMansALine` runs with `hqNear` 0 (at the HQ it now digs the base line instead).
- Data: no new keys; C0 had written them all (`war.json` commander block, settings lines). New saved state is plain fields on `AideState` (SaveTests pass).

## Checks (B5BaseTests) and how each was broken
All run through `python tools/run.py --max 3`; 4 pass in seconds. Each was seen failing once:
- BaseLineOnTheInfluenceHull (base line of 6-16 sides, every side outside influence, depth, outlines ordered, "Base:" words, 200 thinks allocate nothing): broken by ignoring the influence edge.
- DrivenShotsChangeNoPost (50 shots from a driven man: his squad is the player's, no other post or role changes): broken by removing the take-back in Steer.cs.
- AdvanceLeavesAGarrison (8 squads leave 2; 1 squad advances): broken by a garrison of 0.
- DeconstructedBaseWorkIsNotRedone: broken by skipping base works in `Leave`.
- Also run once: B3AideTests (caught a swallowed take-back call, fixed), SaveTests, SteerTests' driven-man check, B5PlaceRulesTests' Deconstructed commander trench. All pass.

## Please try this in the game
1. Start a war. Select all squads and Engineers at the ship, Ctrl+U, Defend. Outlines should appear all round the base, the Hive's side first; the status line says "Base: digging the base line, the ... side first".
2. Watch the digging: teams spread along a side, the next starts as one finishes; then support lines, communication trenches and a reserve trench.
3. After an attack from one side: more squads there? If it breaks, do its men drop back, and does the reserve go in after a few seconds?
4. Build near the edge so the influence grows. Within a few seconds, is a new base line planned further out, with the old one kept behind?
5. Drive a man with T and fire a lot: the other squads should stay put.
6. Ctrl+U Advance with 8 squads: 2 should stay home on the base line. Do Sowers fire only far out, and never near your men?
7. Check iron: nothing is spent.

## Questions for the owner
1. (Review) The threat now uses the Hive's side only once the Hive is Known, as the brief says; orbit's guess no longer counts. Should the guess count before it is found?
2. The base line stays within 400 m of the ship (`hqNear`). A base bigger than that is ringed at 400 m. Right?
3. A garrison squad stays one up to a quarter rounded up (6 squads: 2), so the count doesn't flip when one squad is taken back. OK?

## Review (wave 4 review)
Read the whole diff against build5. Fixed, built, B5BaseTests run once (4 pass):
- **The commander's Sowers were called back to park mid-job.** A Sower that drove off to fetch rockets, scooted after a salvo or turned to fire, more than 60 m from its park, was re-told to park (its park order was 45 s old), which ended the fetch or mission; fetching could flip-flop for ever. Now it is parked only while Holding, Driving or out of rockets.
- **A base work the ground stopped taking stalled the base line.** Planned works are ordered `outlinesAhead` at a time; one the ground no longer takes (built on since it was planned) was re-ordered for ever and kept its slot, so the rest of the base line never got dug. Now it is left and a slid copy planned beside it (or "won't fit" is said).
- **Hive only once Known** (brief, check-Y 14): the threat no longer uses orbit's guess before the Hive is found. The status line no longer says "the Hive lies that way" when it isn't known ("Base: digging the base line, the ... side first").
- `ClearBase` was empty while its comment said places are forgotten: it now clears the base places when nobody is at the base in Defend.
Checked and fine: TakeBack on driving and on the hand passing; alarm from seen bugs only; sticky sides and posts; garrison a quarter, at least one, one squad alone advances (AE says so); Deconstructed works left; spoil banks never adopted; foxholes skip outlines (DigIn.cs); fire missions route through the gate; no "ring" in player words; renderer buffers fit 48 + 64.
