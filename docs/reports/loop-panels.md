# LOOP-PANELS: the build bar, the panels, fast time, the New war page, the tutorial

**State: built, first hidden run under way.** Branch `loop/panels` from `loop/base` d1f91c3. Volumes were already hard links.

## What is there (all window code; the rules are untouched)
- **Build bar** (`WarBar.cs`, B or the Build button bottom right): every kind our side may build, on R T F G H J Z X C V N M (never W A S D, Q, E, Y). Sets `c.Planning`, `c.BarOpen`. Ghost outline green or red with `CanBuild`'s reason ("No more buildings fit" included) as a label. R turns, left drag turns, banks/trench lines are two clicks. Kinds the rules lock are grey and say what to research. A **Make** row: the ship's people and trucks, and the guns and the **armed truck** of the works (any recipe whose good is a gun or comes after `Good.Mortar`).
- **Panels** (`WarPanels.cs`): the building in hand. Ship: people line (several wait, click one to take it back), research line, meeting point. Works: its own recipes, the gun works shows howitzer, mortar and the armed truck as soon as BUILD adds its recipe. Depot: goods, kept-filled slider, minutes of fighting left, its lines. First and Take down on all. Side panels: Research, Supply (trucks, what is First, minutes at the front, stocks in/out, lines), Alerts (click or Home goes there). Grey buttons show the rules' `Why` (e.g. "Most guns: 48 of 48").
- **Top bar** in a war: soldiers, Engineers, workers, trucks, and "Bugs seen" = only `CopyKnownBugs`.
- **Fast time**: 16x and 64x through `IWar.Run`; one picture tick holds all happenings; when the rules stop it goes to 1x and says why for 8 s.
- **New war page**: DEMO.md 5 as changed numbers (same route as F1): the Hive's stock, both headquarters' health and armour, price of people, link range, how fast it spreads, how fast they change (`hive.hive.change`; shown "not in this version yet" until HIVE adds the number). Boldness was there.
- **Map**: ore in planet.json colours, worn roads (only where seen), known link circles. **F12**: tab "The Hive thinks" (`CopyThoughts`).
- **Tutorial** (`Tutorial.cs`): 25 steps in DEMO.md's order, Comic Sans (`comic.ttf` read from Windows; else Segoe Print, Trebuchet, Verdana). Lit target, arrow, the rest dimmed. Wrong clicks: the step says it again; before the move step a right click gives no order. Squads are told to hold fire at the start, released at the hold-fire step, which says so. Next, Skip this step, End the tutorial. Offered on first start, "Tutorial" in the menu, step saved with the war (`[Kept]`). One line on the armed truck (orders step).

## Contract changes (all additions)
- `IUi.Button(text, width, off)`: a grey button that says why. `PlaySetup.Tutorial`. `PlaySettings.TutorialAsked`. `Ui.Friendly`, `Ui.Above`, `UiPass.Friendly`.
- Names: `build`, `build.KIND`, `make.NAME`, `research.NAME`, `recipe.KEY` (shown name, lower case, `_` for spaces), `recipe.none`, `rally`, `queue.make.N`, `queue.research.N`, `depot.first`, `depot.want`, `building.remove`, `panel.research`, `panel.supply`, `panel.alerts`, `alert.N`, `time.1/4`..`time.64x`, `tutorial.next`, `tutorial.skip`, `tutorial.end`, `menu.tutorial`, `menu.learn`, `newwar.*`, `dev.tabs`. Deeds: `open build`, `pick KIND`, `place KIND`, `make NAME`, `research NAME`, `recipe KEY`, `rally`, `first`, `time fast`, `tutorial ID`, `tutorial done`.
- View.cs and the rules: untouched.

## For the joiner
- The armed truck needs nothing more here if BUILD gives it a recipe at `gun_works` with a `Good` after `Mortar`, and HANDS gives it a `GroupKind` that `Commands` selects like a squad.
- `GroupInfo.HoldsFire` is not filled by the stand-in rules; the tutorial gives the hold-fire order once per squad either way, the check only notes it.
- Commands.cs still takes `B` for fall back and hard letters; the bar runs first (Order 50) and takes `c.Map["build"]`. HANDS should read `c.BarOpen`.

## Open
- Results of the hidden run: below when it ends.
