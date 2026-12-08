# v0.1.2 textdocs (wave 6, last): the text sweep and the docs

Worktree `E:/Dirtside-data/wt/v012-textdocs`, branch `track/v012-textdocs`, cut from `v012` after the Wave 5 join (abaf57e).

## Status
Done. Release solution builds, 0 errors, no warning in any file this track touched. My four checks pass.

## Done
1. **Text sweep** (about 6,000 player strings dumped and read: the screens' code, the rules' words, war.json, settings.json, interface.json jobs and field book, items.json).
   - The transport's old truck words: "They get on the transport", "Following: transport (Esc)", the map sign "A transport" / "N transports" (no "empty/loaded": it carries no goods), the map legend "Road", "Waiting for a transport", "Aboard: get off first", "The transport is busy", "Most vehicles: N of N".
   - A stopped works' label: "Stopped" (was "Stands still").
   - The gun pit's out-of-date line "To move the gun: build a new pit, then Deconstruct this one" is gone (guns pack up, drag and tow now).
   - Settings words: "Needs a restart" (was "a new battle"), "The New Game page", "Felt in a new game"; the settings page key "* needs a restart".
   - The field book's page name: "Field book" (was a visible `[LINE SLOT]`; the owner may rename it in `interface.json app.fieldBookName`).
   - Developer lines: "shots" for "rounds" (BattleSim.Debug.cs, BattleSim.cs) so the check has no exceptions.
   - Kept on purpose: the influence refusal (the owner's own sentence), the AI commander's words (on hold), "Turn the truck" (the Sower is a rocket truck), the Hive's thoughts (developer panel only).
2. **Docs:** `docs/PATCH_NOTES_v0.1.2.md`; `docs/V012_TRY.md` (24 lines); `docs/BUILD012_TRY.md` (120 try lines, 82 questions: EXEC012 section 5 and every track's); `docs/CONTROLS.md` 1f; `HOW TO PLAY.md` rewritten (New Game, no tutorial); `tools/itch_readme.txt` (no tutorial, labourers, no "plain shapes"); `docs/CONTRACTS.md` v0.1.2 section; `docs/PLAN.md` section 1 v0.1.2 entry; `docs/design/SUPPLY.md` and `VEHICLES.md` lead with what v0.1.2 built.
3. **GAME_BIBLE:** belts, inserters, poles, the power mast, pump, pipe, boiler, steam engine, electric mine and furnace, the sonic fence, belt wrecks marked removed; the mess hall scrapped; the Mule not built; the truck row is the CX-12; the howitzer tank modelled; the hand furnace no longer a stand-in; Worker called Labourer; line 116 notes the owner widened kill moves (8.22). New models' rows are 8.16-8.25 (the tracks wrote them first; checked).
4. **ART.md and DOCTRINE.md:** bugs' faint pale yellow-green night dots, plants' soft blue-lilac glow, still never neon; our lasers' green is ours; no alarms.
5. **CLAUDE.md:** "No placeholders going forward" under Gameplay before looks.
6. **Files the game opens:** `tools/release_needs.d/*.txt` folded into `tools/release_needs.txt` (482 lines added, 6 duplicates dropped, a block a track); the folder is gone. `release_needs.py` still reads a `release_needs.d` list if a late branch brings one back. All listed files are in the worktree except the git-ignored volumes, which the main copy has.

## Files outside my list (one line each, for the join)
- `tools/publish_play.py`, `tools/publish_itch.py`: comment lines only (the one list).
- `tests/Dirtside.Tests/DayClockTests.cs`: the plants' file check reads `release_needs.txt` (night.txt is folded in).
- `src/Dirtside/Ground/GlowPlants.cs`: a comment. `src/Dirtside/Play/AppLook.cs`, `FieldBook.cs`: the field book's default name.
- The string edits listed in Done 1 (Play, War, Battle files; `data/battle/settings.json`; `data/interface.json`). `View.cs` untouched.

## Checks (`tests/Dirtside.Tests/V012TextTests.cs`, each `run.py --max 3`, all 4 pass in about 2 s)
- **Player words:** none says "Rounds", names another game (incl. Age of Empires, War Thunder, Mixamo), or uses a removed name (New war, New battle, Play this battle, cargo truck, Stand(s) still, mess hall, rations, belts, inserters, steam engine, sonic fence, tutorial...). Seen failing on the old HOW TO PLAY and read-me (17 lines).
- **Labels stay short:** keys, jobs, items, building/make/recipe/kit names (4 words), buttons (6), no full stop. Broken once (a 7-word job label): failed.
- **The publish check refuses a copy missing a file:** a fake copy with every listed file passes `publish_play.py --check`; without the fire (`blaze.wlvol`) or a folded file (a glowing plant) it is refused. Broken once (the check's own test of missing files disabled): failed.
- The night track's plants check, after its edit: passes.

## Could not do
- Nothing left undone. The sound branch is not mine to join.

## Please try (the owner)
- `docs/V012_TRY.md`, then `docs/BUILD012_TRY.md` line 120: say where any line in the game still explains too much.

## Questions for the owner
1. **The field book's name:** the menu says "Field book"; rename it if you like.
2. **The sound branch:** your 22:35 note says it merges straight in with no board; the brief says it waits for your yes. Reading: it merges at the final join (PLAN.md says so).
3. **"Biter":** your word for the wire-cutter, now used everywhere (the field book said "Chewer bug" until the review).
4. All 82 questions: `docs/BUILD012_TRY.md`.

## Review (wave 6 review, 7 Dec)
Read the whole diff against `v012`. The fold of `release_needs.d` into `release_needs.txt` is complete (every old line present, none lost); the text test and the publish check are sound. Fixed:
- **Field book:** the wire-cutter's card said "Chewer bug"; the owner's word (board answers) is **Biter**, as the numbers page and patch notes say. Now "Biter"; try sheet question 67 reworded.
- **Patch notes:** "Mixamo" named twice in public text (the track's own text test bans it in player words): now "new moves".
- **GAME_BIBLE register:** five rows still tagged stand-in though their models ship: Bunker, Hospital, Bug hole, entrenching tool, Engineers' kit. Tags now name the models.
- **PLAN.md:** rations, the mess hall, the ship's interior and picking up weapons were listed as "put off"; the owner scrapped them. Split into "Put off" and "Scrapped".
- **V012_TRY line 21:** said "squads of 60 or more" while squads are capped at 60; reworded.
- Data and docs only, no code changed, so no checks rerun; `interface.json` still parses.
