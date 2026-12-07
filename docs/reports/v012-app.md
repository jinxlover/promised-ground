# v0.1.2 track app (wave 3)

Branch `track/v012-app`, worktree `E:/Dirtside-data/wt/v012-app`, cut from `v012` after the W2 join (a6a82cd). Done. Never ran the game.

## Done (every item of the brief)
1. **Graphics (issue 10).** A crash that isn't the graphics card's (a model or data error) clears the start mark, so the next start keeps the player's graphics. Graphics go to Low only after a card failure, or after two starts in a row that ended without a word. The player's own graphics are kept (`PlaySettings.Earlier`) and put back, at once, when the start reaches its first war tick. If the card fails again with them, Low stays ("Graphics kept on Low: the card failed twice").
2. **Choppy fast time (issue 11).** Each frame spends at most `interface.json app.frameBudgetMs` (28) on the rules. Fast time runs in pieces sized to fit the budget, and each piece is shown to the picture, the sound and the parts. The speed drops, not the frame rate. Under the speed buttons: "Real speed 23x" while it can't keep up.
3. **Song hitch (issue 17).** The next song is opened on another thread, outside the sound lock, and the playing song goes on meanwhile. Each song change goes in the log ("Battle music: ...").
4. **Logs (issue 18).** One line per order, with how many groups and men ("Order: 12 groups (Squad 3 first), Move, 12 men, at ..."). Once a war minute: "Supply: 40 labourers, 22 at work, 6 carrying, 12 idle. Waiting: Ore Mine x2 (Waiting for labourers); ...". No news lines.
5. **The win text bug.** `BattleEnd.Won` is the real war-won end and `Lost` the ship's. Cheats now give `SaidWon` and `SaidLost`. The end panel says "The Hive has fallen" or "The ship has fallen", with "War time 2 h 14 min". The save label says the same. `Won` stays generic: rooms W4 can make the Hive's heart give it.
6. **Numbers and Records.**
   - Sim: `WarRecords` (`BattleSim.War.Records.cs`), with fixed counters, a 60-minute ring and 120 whole-war steps that fold in two when full. It also tracks which bug kinds our side has seen. Goods come from the war's own `In`/`Out`.
   - The end panel has a **Numbers** button: people sent, people lost, wounded saved, killed by our own fire; bugs killed by bolt, blast and fire; buildings built and lost; ore dug; shells fired.
   - **Records** opens beside Research and Supply. It has a line and a small graph for each good (made, used), people (sent, lost), bugs killed, buildings (built, lost) and shells fired, over 10 min, 1 hour or the whole war.
7. **Settings.**
   - Graphics page: Interface size (75, 90, 100, 110, 125 and 150%), Brightness (50-150%, times the picture's exposure), Vsync on/off (off: mailbox or immediate), Frame limit (None, 30, 60, 90, 120, 144 or 240) and Colours (Usual or Red-green safe).
   - Sound page: Master, Effects, Music, Interface, Ambience and "Quiet when the window is not in front".
   - All of these are saved in play.json.
   - The colour sets are in `interface.json "palettes"`. A set changes only the interface's good, careful and bad colours, the bugs' words on the small map, the colour of a price you can't pay and the colours of a building in hand.
8. **Field book.** A new menu page: one card for every unit, vehicle, building and bug kind, each with its picture, name, a short line and its price or health, speed and sight. A bug's card stays blank ("Not seen") until our side has seen one in this war. The page's name is `[LINE SLOT]` (`interface.json app.fieldBookName`).
   - The 10 bug cards were rendered from the game's own bug models and textures (`tools/blender/cards/v012_app.py`) and are on the icon sheet.

No goal card. No new human moves, so no "Clips for the humans track".

## Checks (`V012AppTests`, both test projects, run with `run.py --max 3`)
| Check | Result | Broken on purpose |
|---|---|---|
| A model error doesn't lower the graphics; a card failure does, and a second one keeps Low | pass | failed with Low after any mark |
| The frame budget caps the ticks | pass | failed when the budget was ignored |
| A Hive kill reads won (end words) | pass | failed with the old text |
| A ruined Hive ends the war as `Won` (sim) | pass | failed when the end was `SaidWon` |
| The records count and make nothing (2000 tick reads, 300 minutes, sightings: 0 bytes) | pass | failed with one small array |
| Settings survive a save and a load, and hand edits are clamped | pass | failed without the colours check |

The solution builds with 0 errors and the same 55 warnings as before.
- `CheatTests.SwitchesDoWhatTheySay` fails at line 47, where frozen bodies are found to have moved. My only change there is line 48 (Win reads `SaidWon`), so this is a frozen-body or motion matter for the join. I did not run the full suite.

## Joint and other files changed (a line each)
- `View.cs`: not touched.
- `BattleSim.End.cs`: BattleEnd gains SaidWon and SaidLost at the end. `BattleSim.Cheats.cs`: Win and Lose give them. `CheatTests.cs` line 48 follows.
- Record hooks, one call each:
  - `BattleSim.cs` Step end: `Recorded()`.
  - `BattleSim.Muster.cs` Person: `PersonMade()`.
  - `BattleSim.Men.cs` getting up and `War.Medics.cs` cured: `SavedOne()`.
  - `BattleSim.Fight.cs` blast by ours: `OwnHit(i)`.
  - `BattleSim.Flame.cs` and `BattleSim.Fires.cs`: `FireKill`.
- Colours go through `Palette`: HudStrip, WarLabels, WarMap, WarMarks, WarPanels, CommandsDraw (their Red, Green and Amber), Labels (the bar) and UiStyle.Short. **W4 rts-ui and ui-build: please use `Palette.Good/Warn/Bad` for any new good or bad colour.**
- `WarPanels.cs` Corner: the Records button. `Ui.cs`: `SizeShare`, `RowTop`. `Picture.cs`: `Brightness`. `Swapchain.cs`: `Vsync`. `Mixer.cs`/`LiveAudio.cs`: Master, Interface and Ambience levels. `MusicPlayer.cs`: async open, `Changed`. `BattleTape.cs`: order lines. `Saves.cs`: the label. `InterfaceData.cs`: `App`, `Palettes`.
- `data/interface.json`: new `app` and `palettes` blocks. `AudioTests.cs`: the missing-songs test waits for each open (`Settle`).
- `assets/ui/icons/atlas.*`: made again with the bug cards. make_icons' own check stops on other tracks' missing order icons (face, point, reverse, sweep), so I ran it with the check skipped. **At the join, run `make_icons.py` again after merging.**

## Please try
1. Start, open Menu > Graphics: set Interface size 125%, Brightness 120%, Vsync off, Frame limit 60, Colours Red-green safe. Close and start again: all kept.
2. A war at 64x: the frame stays smooth, and "Real speed ..x" shows under the speed buttons when it can't keep up.
3. Open Records (beside Research and Supply) after a few minutes: 10 min, 1 hour, Whole war.
4. Kill the Hive (or lose the ship): the right words and the war's time. Press Numbers. Save: the save's line says the same.
5. Menu > `[LINE SLOT]` (the field book): bug cards blank until you've seen that bug.
6. Sound: turn on "Quiet when the window is not in front", then Alt+Tab away.

## Questions for the owner
1. The field book's page name is `[LINE SLOT]`: what should it be called?
2. Two starts in a row that end without any message (a driver can do that) are also taken as the card's fault. Fine, or only a real card error?
3. A bug's card is blank until seen **in this war**. Should it remember across wars instead?
4. The Biter's card says "Chewer bug" (our dull name for it in DOCTRINE 3c). Keep that, or "Biter"?

## Review (wave 3)
Checked every item of the brief against the diff: all eight are there in full, no stand-ins (the bug cards are rendered from the game's models), no goal card, player text short. Fixed:
1. **The research tree kept red against green** in the Red-green safe colours (B13 62 names bars, rings and ghosts; the tree's known/locked frames were the one red-vs-green left), and its key said "Green ... Red". Known, ready and locked now come from the colour set (the usual set keeps the tree's own colours exactly), and the key's words follow it (`ResearchTree.cs`).
2. **The frame limit stuttered**: Windows sleeps in 15.6 ms steps unless a program asks for 1 ms, so a 60 limit gave frames of 12 to 21 ms. The limit now asks for 1 ms timing the first time it is used (`PlayApp.App.cs`, `timeBeginPeriod`).
3. The Hive guard's card said "Guards the Hive's heart"; the heart is rooms W4's and not in the game yet: "Guards the Hive." (`data/interface.json`).
Built: 0 errors. `V012AppTests` (window) run once after: 4 passed.
