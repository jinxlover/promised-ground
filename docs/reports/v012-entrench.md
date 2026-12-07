# v0.1.2 track: entrench (wave 2)

Branch `track/v012-entrench`, worktree `E:/Dirtside-data/wt/v012-entrench`, cut from `v012` after the wave 1 join (dc3a79a). Plans: B6/B6b with both critics,
board q22/q23/q38/q39, notes Stances, Orders, the Engineers Shift bug, B13 gap 19. Done.

## What was built
- **Nobody digs unless told.** Digging in by themselves is gone (`War/BattleSim.War.DigIn.cs` rewritten). Riflemen no longer help dig drawn lines and no longer pick outlines near them; a rifle squad keeps only the line its Trench button gave its engineer (`Build.cs` Squadwork, MateDigs).
- **Entrench (E, or the panel button).** One continuous trench where they stand, in the shape of their last formation: Line/Auto (the row), Loose (one long trench), Column (down its length), Ring (closed, straight pieces of `digIn.ringSide`), rows as one zigzag, a band each squad its part. Sized by living men. Cut where the ground won't take it and where our trench is dug already (0.3 m into it). An open end within `joinNear` of another trench bends onto it (up to `joinTurn`) or gets a joining piece, never across a line. Dug from the middle outward, `manMetre` s a metre a man; every man has his place and faces the formation's way (ring outward). Bugs near: they fight. Told anything else they leave: what is laid stays as plain trench. A formation change on the spot lays the new shape. Hold (H) keeps them digging. Card says "Digging in"; the hover job is `BodyJob.Entrenching`.
- **Who:** a squad with a living engineer, or an Engineer team (held on its trench, Hand 2, until done). A man picked alone, or a squad of one: a 2 m foxhole across his facing (`DigInLone.cs`). Refusals come from `IWar.CanEntrench`: "Needs the squad's engineer", "Can't dig here", "Already dug in", "Too many trenches", "Only in a war".
- **Shift+E** waits in the queue (squads) or the one-man queue (picked men).
- **Keys:** with soldiers or Engineers in hand, E entrenches and the view does not turn at all (`PlayCamera.Quiet`); with nothing in hand E turns as before. Stances on [ ] \ and the panel buttons (lit for the stance set).
- **Stances:** `OrderKind.Stance` sets `Squad.Stance` and the men's pose at once. A squad set crouched/prone then given a one-click move crouch-walks/crawls at `tactics.poses.pace`; otherwise men stand up and run; a forced move always runs upright. On arrival a squad with a stance keeps it; one left standing picks its pose as before (Pose.cs).
- **Hold fire lasts through moves** (an attack-move no longer suspends it); Hold stays a one-off. `GroupInfo.Stance`, `GroupInfo.HoldFire` filled.
- **The Engineers bug (cause found):** a Build or Mend for a team set its job at once, each over the last, and a Shift move cleared it. Now Shift jobs for a busy team go in its order queue with its moves and run first to last (`QueueSite`/`TakeSite`, Hands.cs `Queues` waits while it is at a job). The build bar sends Shift+click and a line's later pieces with Then; the hammer right-click sends Shift as Then. The one-man Shift queue was checked: it already runs first to last.
- **Icons:** `tools/icons/v012/entrench.py` draws order.entrench, order.stand, order.crouch, order.prone (sheet style; `make_icons.py --check` no longer lists them).
- **Data:** war.json `digIn` foxhole 2, most, joinNear, step, manMetre 38, ringSide 5, joinTurn 30 (perFoxhole, deepen, joinAfter, after removed with their settings lines); tactics.json `poses.pace` stand 1, crouch 0.45, prone 0.18 (settings lines); `builders.digAfter` words changed.
- Docs: HOW TO PLAY, CONTROLS (E, stances), GAME_BIBLE row Entrench replaces Foxholes, CONTRACTS line.

## Joint and other files touched (one line each)
- `View.cs`, `WarView.cs`, `Orders.cs`: not changed (`IWar.CanEntrench` is filled by BattleSim's public method).
- `Battle/BattleSim.Men.cs`: one call, `MoveStyle` (stance or upright run), and the act it picks.
- `War/Build5Data.cs`: `PosesData.Pace`; `DigInData` keys.
- `War/BattleSim.War.Cover.cs`: `HasFox(q.I)` only.
- Window: `CommandPanel.cs` (Entrench refusal, stance cells lit, buttons go through the keys' path), `Commands.cs` (DigDeeds call, camera Quiet), `CommandsIntent.cs` (Entrench a one-man order; Mend carries Shift), `WarBar.cs` (Then on Shift builds and line pieces).
- Tests: V012TrenchTests (new); auto-dig checks removed from V011bFoxholeTests, V011TrenchTests, B5BuildersTests; B5CrashTests now tells its squad to Entrench; WarBuildTests gives the bank line to the squad.

## Crash checks (`python tools/run.py --max 3 -- dotnet test ... --filter V012TrenchTests`): 5 pass, each seen failing once
1. Nobody digs unasked; Line, Loose, Column, Ring each one trench (ring closed), posts on it, an Engineer team sized for 4; save and load. (Broken: ring left open.)
2. Linking 4 m to a trench end; a lone man's foxhole, mates nothing; dead engineer: refused with the words. (Broken: linking off.)
3. Shift+E queued and dug on arrival; crouched squad crouch-walks, forced and standing squads run; Hold fire survives a move and an attack-move. (Broken: Entrench not queued.)
4. Three Shift-queued Engineer build orders: first now, then second, then third. (Broken: QueueSite off.)
5. digIn and poses.pace load and have settings lines; old keys gone. (Broken: a settings line removed.)

## Clips for the humans track
None new: digging uses the existing Dig clip, crouch-walk the existing crouch walk (Act.Walk + Pose Crouch), prone moves the existing crawl (Act.Crawl).

## Notes for other tracks and the join
- make_icons.py still stops on other tracks' missing icons; the sheet (atlas) is rebuilt at the join.
- defences W3: a trench or bank stretch bugs fill in must drop its `Got`/`Put` (and `Built` below 1) so Engineers dig it again like any line; an Entrench over filled ground lays it again already (it samples dug ground).
- crates W2: `GiveMan`'s one-man kinds and `Rejoin` now also handle Entrench/Stance; rebase onto them.
- rts-ui W4: hover words for `BodyJob.Entrenching` ("Digging in") in interface.json jobs.
- ui-build W4 (Keys page): E is shared by design; no "Hold E" note is needed (E never turns with soldiers in hand).
- Smoke scripts that hold E with a squad selected will no longer turn the view (owner's rule).

## Please try (the owner)
1. Select a rifle squad in the open, press E: one trench round them, each man in it. Try Line, Loose, Column and Ring (Z X C V) first.
2. Entrench a squad with its trench end a few metres from another trench: they join.
3. Pick one man out of a squad (click him) and press E: he digs a foxhole alone.
4. Kill or lose a squad's engineer and press E: "Needs the squad's engineer".
5. Shift+right-click somewhere, then Shift+E: they dig in when they get there.
6. Press ] (crouch), then click a move: they walk crouched. Double right-click: they run upright.
7. Hold fire (F), then move and attack-move: it stays on.
8. With an Engineer team selected, Shift+click three buildings or outlines (or Shift+right-click three outlines): they build them in that order.
9. With nothing selected, E and Q still turn the view.

## Questions for the owner
1. Attack-move used to switch Hold fire off while it lasted. Reading of "Hold fire lasts through moves": it now stays on through attack-moves too. Say if an attack-move should still open fire.
2. A squad set to Stand picks its kept pose on arrival as before (some crouch or lie down); a squad set Crouch or Lie down keeps that. Should Stand also mean everyone stands?
3. "Stand up and run there": every ordered move without a stance is now a run, short ones too (they used to walk under 25 m).

## Review (wave 2 review, adversarial)
Read the whole diff against v012, the owner's newest answers and the brief's checks. Found and fixed:
1. **A plain order didn't replace Engineers' queued jobs.** After a Shift chain, a build or mend given without Shift set the new job but left the old queued jobs and moves waiting, so they ran after it (and a queued move would pull the team off the new job). Now a plain Build or Mend clears the team's queue first (`War/BattleSim.War.Build.cs` GiveWar Build, MendOrder). Check 4 now also tests this: two Shift jobs queued, then a plain one: it is taken now and the queue is empty (seen failing once with the fix removed).
2. **Hold fire was still switched off going into a bunker with an attack click.** `EnterBunker` set `Suspended` on an attack order; the owner: Hold fire lasts through moves until switched off. Now it stays on (`War/BattleSim.War.Garrison.cs`, one line).
Checked and left as built: E never turns the view with soldiers or Engineers in hand and still turns with nothing in hand; riflemen never take a drawn line (only the Trench button's line, for the squad's engineer); no digging unasked anywhere (the commander included); stance walking rule (crouched or prone only on a one-click move after the stance was set; forced and fall-back moves run upright); the trench shapes, linking and lone foxholes; player text short. Note: a line drawn on the build bar sends its first piece without Shift (Shift there turns the line in steps), so a newly drawn line takes over from the team's current job, and its later pieces wait in order.
Checks run once at the end: V012TrenchTests 5 pass. Game builds.
