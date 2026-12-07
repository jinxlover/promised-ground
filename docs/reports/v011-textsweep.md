# v0.1.1 track: textsweep (wave 4)

Worktree `E:/Dirtside-data/wt/v011-textsweep`, branch `track/v011-textsweep`, cut from `v011` at f149c68 (after the wave 3 join).
Items: 13 (less wordy everywhere), 16 (AI-isms), 8 (labels), 5 note 29 (the remaining waiting messages).

## Status: done

## Done
- **Every change, before and after, grouped by file:** `docs/reports/v011-text-before-after.md` (about 270 strings in 40 files).
- **Item 13, fewer words.** Cut to the minimum: tutorial steps and buttons ("Skip step", "End tutorial"), the rules' refusals and news ("Too near", "Stop to fire",
  "No room for more squads", "Landed. Destroy the Hive."), building panels ("Queue (click to cancel):", "Nothing queued"), the map legend and tips, the
  research tree, the hints by the pointer ("never mind" is now "cancel"), the commander's lines, New war tips, menus, settings, saves, start-up and crash boxes,
  and the shown descriptions in `war.json` (buildings, makes, kits).
- **Item 16, AI-isms cut.** Strings that restated a rule or a design line are gone or cut to what the player acts on. Examples: the fitting hall's "A squad
  takes only so many kits... Veterans can't be made here: they are made in battle" (removed), the commander's "It never builds anything with a price and never
  makes troops", the Hive's quickness "It plays by our rules: what it sees, what it pays", "It burns bug dead so they never go home" (flamer kit), the tutorial
  menu's "It needs no experience with games like this", "The game sends nothing by itself" in the crash box, F1 notes like "so the ghosts stay true".
- **Item 8, labels.** Key labels kept as C0 set them. Squad label: ", hold fire (off while attacking)" is ", hold fire paused".
- **Note 29, waiting.** Every waiting message is "Waiting for X". "waits for" is gone from player words: the research tree's "Waiting: Waiting for iron" is
  just the reason; the supply line says "held up"; F1 "1 change waits for this" is "1 change needs a restart"; two F1 names reworded; tutorial "Yellow
  outline: short of goods"; map legend "Supply held up".
- Kept as the owner wrote them: tutorial note 21's sentence, "Click Next", the influence refusal (`OutsideWords`, the owner's words for item 19), key labels,
  "Bug hole", "Supply depot", "Construction Vehicle".
- Strings only. Where code compared a string I changed (the commander reads the Sower's "Out of rockets..." status in `Commander.Base.cs`), the compare was
  changed to the same new words, so nothing behaves differently. The AI commander's words were only shortened.
- Tests that checked exact words updated: `WarBuildTests`, `B5DetachTests`, `V011BuildBarTests`, `SettingsTests`.

## Checks (`tests/Dirtside.Tests/V011TextTests.cs`; each seen failing once, then passing; run with `--max 3`)
- `Player_words_name_no_game_and_wait_plainly`: over every player word (war.json, settings.json, `src/Dirtside/Play`, `src/Dirtside.Sim/War` and `Battle`;
  not the developer pages or smoke scripts): no other game named; no "waits for"; every text with "Waiting for" matches `^(Holding \S+\. )?Waiting for \S`.
  Broken on purpose: war.json "Sees far, as in Helldivers.", tutorial "It waits for the hospital", "Short: Waiting for carriers": all three caught.
- `News_lines_and_key_labels_stay_short`: every news line (`Tell`) and pointer line (`Say`) at most **60 characters** (`LongestLine`, a `{hole}` counts as one);
  every key label at most **4 words** (`LabelWords`, "/" not counted). Broken: a 73-letter Say line and the label "Hide the whole interface now": both caught.
- Also run once: `SettingsTests`, `B5DetachTests.Bunkered_broken_and_driven_men_are_refused`, `V011BuildBarTests.A_mine_off_its_ore_is_refused` (pass).
- Build: no new warnings (the CS8602 in PlayApp.cs:390 was already there).
- **Not mine, for the lead:** `WarBuildTests.WithNoEngineersNothingRises` fails on `v011` itself before my changes (a new Engineers team builds nothing in
  6000 ticks; checked in a temporary base worktree, since removed). My change there is only the expected words.

## Please try this in the game
1. Play the tutorial start to end: every step's words are short and still tell you what to do.
2. Hover a building waiting for goods, a mine off its ore, a belt with no power: "Waiting for iron", "No ore here", "No power: no pole near".
3. Open the ship's panel, the fitting hall and the research tree: short headings, "Queue (click to cancel):", "Nothing queued".
4. Hold right-drag, press artillery, and attack-move: the line by the pointer is short and says "cancel".

## Questions for the owner
1. "Battle tank crew got out" is still a news line when the Ox's crew bail out alive (the "lost: crew gone" line was removed in C0). Remove it too, by the
   same reason ("players can see this for themselves")? Left in, shortened.
2. The influence refusal stays in your words: "This area is outside your influence, build more buildings nearby to expand influence". Cut it to "Outside your
   border"? Left as you wrote it.
3. F1 (the numbers panel) was swept only where a line was long, restated a rule or said "waits for"; most of its 1100 lines are already a few words and are
   your tuning notes. Say if you want it cut harder.

## Review (wave 4 review)
Read the whole diff and swept the remaining long strings. Fixed (strings only, listed at the end of the before/after file):
- **Wrong:** the New battle page said "the same number gives the same land and the same battle". The owner's rule is that the seed makes only the map; the war need not repeat. Now "The same number gives the same land."
- Missed wordy lines: the Sound page's explaining line (removed), the memory refusals (Headroom.cs), the stretched-picture box and its button, the graphics-card fallback notice, "may run slower than real time".
- The sweep's "Most foxholes: 8" read unclearly: now "No more foxholes: 8 at most".
- Garrison.cs: `r.Armed ? "No seats" : "No seats"` folded to one string (same words, same behaviour).
- Checked: no compare anywhere still uses an old string (the commander's Sower compare matches the new words); no test checks a changed word.
- Left alone on purpose: the developer page (F12) and the report box words, the Hive's own status lines (developer view), the replay banner.
- Built; `V011TextTests` run once after the fixes (`--max 3`): 2 passed.
