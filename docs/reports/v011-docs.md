# v0.1.1 track: docs (wave 4)

Worktree `E:/Dirtside-data/wt/v011-docs`, branch `track/v011-docs`, cut from `v011` at f149c68 (after the wave 3 join).

## Status: done
Read: EXEC011 sections 0, 1, 2, 7 and the docs brief; every `docs/reports/v011-*.md`; the bugart report on `art/v011-bugs` and `OWNER_LOOP.md`; the owner's notes (items 1-21).

## Done
- **`docs/PATCH_NOTES_v0.1.1.md`** (new): full length, item by item, like v0.1's. At a glance, how a war begins, bug buildings, supply, steel and the Construction Vehicle, commanding, building, icons and cards, keys, direct control, trenches, vehicles, tutorial, words, removed, known gaps, saves. No jokes, no slogans.
- **`docs/BUILD011_TRY.md`** (new): 74 lines to try, by the owner's item numbers; every "Please try" line from the reports; every question from the reports and EXEC011 section 7, with the reading chosen. The bug building art is noted as merged on the owner's word of 6 December (no more render rounds), with the render folder named.
- **`HOW TO PLAY.md`:** the opening (starter kit, colonies that fight alone, watchers, the Hive after going for it, half its colonies or 2 hours, Listening Post red dots, Builder bugs); supply (runners, ammo crates, gun crews stacking 10, belts or workers to the supply depot, no trucks for ammunition); steel, the advanced furnace, the Construction Vehicle; selection (one man / the squad's card); Home = the ship; Shift+click and right-drag aim; no hold; bug holes; every weapon hurts buildings; key tables redone. "Call to Arms style" and "like Factorio" taken out.
- **`docs/CONTROLS.md`:** new section 1e (selection rule in the owner's words, panels per kind, Home, building, Keys page, panning speed, direct control keys); stale lines marked or fixed (Home / Backspace, the hold, the first-start question, the Keys page note, rows, tabs, the hints option, the drag option, "Plough" in player terms).
- **`docs/CONTRACTS.md`:** members and data keys the waves added (supply, opening, cards, select, keys, trenches, bugrules, bugwire), tutorial names (`build.crate`, `make.worker`, no `build` box, no `alert.N`), the icon rule.
- **`docs/design/SUPPLY.md`:** v0.1.1 note: runners carry, crates hold every kind, gun crews stack 10, belts or hand carry to the depot, no trucks for ammunition, no dial.
- **`docs/LOOP.md`, `docs/DEMO_TABLE.md`, `docs/DEMO.md`:** v0.1.1 notes where the loop, the Hive's waking, supply, the tutorial and the hold changed.
- **`docs/design/GAME_BIBLE.md` 8.15:** C0's rows checked against the data (crate 2 iron, 5 s, 24/40/12; furnace 5 iron + 1 coal, 360 kW; hearing 6000 m; hole 30 s) and the built stand-ins named; furnace price added. New rows: Steel, Construction Vehicle, shells stacked by the gun, bug colony, watchers, starter kit. Inserted above the art branch's rows, so `art/v011-bugs` still merges cleanly (checked with `git merge-tree`).
- **`docs/PLAN.md` section 1:** v0.1.1 built paragraph, the art, not built, parked by the owner (AI commander item 15; Trencher bugs and learning to dig from a captured Engineer; bug trenches; old saves).
- **`CLAUDE.md`:** the icon rule line in Code.
- **Outside my list (smallest change):** `tools/itch_readme.txt`: "Keys, how to play" is now "Keys" (the keys report left it for docs), and the goal lines say workers carry too and the bugs guard and watch.

## Checks
No code changed. The solution builds (`tools/run.py --max 3 -- dotnet build`: 0 errors). No game run.

## Not done
- `README.md` left as it is (nothing in it is about v0.1.1).
- The text sweep (wave 4, same time) was still running when these docs were written. The docs quote the words from the track reports ("Fetching ammo", "A bug colony is awake", "There is no ore here", "One man.  Ctrl+1 to 9: a new squad" ...). **For the lead at the join:** check those quotes against `docs/reports/v011-text-before-after.md` and fix any that changed.

## Please try this in the game
Everything is in `docs/BUILD011_TRY.md`.

## Questions for the owner
1. **Saves in the patch notes:** written as "v0.1 saves may not open. Start a new war." (no save work was done, per A5.4).
2. **The bug building art** is described in the patch notes as part of v0.1.1, since you said to go on without more renders. If the lead doesn't merge it, that section's first part needs taking out.
3. Every other question is in `docs/BUILD011_TRY.md`, under the item it belongs to.

## Review
Read every changed doc against the owner's notes (items 1-21), EXEC011 section 7 and every v011 report. Fixed:
- **Patch notes spoke to the owner** in a player document: "...you will be alerted" step "is in your words". Now "A step says ...".
- **Patch notes "Removed" listed "free markers at the landing"**: v0.1 never had them (no colonies then). Line taken out.
- **Patch notes "Until the art arrives, the old boxes are drawn in bug colours"**: contradicts the owner's yes (art merged at the end). Taken out; the art section now describes the release. If the lead does not merge `art/v011-bugs`, that section needs the stand-in line back.
- **HOW TO PLAY had no line on the hold being gone** (asked by the brief): added "Every order is instant from the start: there is no hold before the war."
- **BUILD011_TRY missed two questions:** EXEC011 section 7 Q11 (Builder bugs in the growing renders) and buildbar Q2 (one Engineer given a building stays in his squad). Added.
- **CONTROLS trench row** still said men who don't fit "stand 3 m behind": v0.1.1 note added (joined trenches, any trench within 10 m, other cover, never the edge).
Build: 0 errors. No code changed, no checks run, no game run.
Still for the lead: the text-sweep quotes (see "Not done"); the tank research not needing Steel is a real gap, asked in BUILD011_TRY.
