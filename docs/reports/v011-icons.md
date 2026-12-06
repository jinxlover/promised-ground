# v0.1.1 track icons (wave 1): the icon sheet, card pictures, loader, primitives, top bar, research prices

Branch `track/v011-icons`, worktree `E:/Dirtside-data/wt/v011-icons`, cut from `v011` 10879f3.

## Status
Done. Builds with no new warnings; my checks pass, each seen failing once.

## Done
- **The tool:** `tools/icons/make_tech_icons.py` renamed `tools/icons/make_icons.py`. It keeps the old research drawings and adds `steelmaking`. New drawings: every good (rounds, shells, iron, copper, coal, food, howitzer, mortar, iron ore, rockets, steel as a blue-grey bar with a bright edge), each also drawn straight at 32 px for the top bar (`small.good.*`); marks (`mark.clock/crew/power/free`); the 10 kits (`kit.*`); every command panel button (`order.*`, including `order.fire` and `order.unload`) and `formation.line/loose/column/ring`. Pillow at 4x, shrunk. No downloads, no generation.
- **THE RULE:** the tool stops and lists what is missing if any humans building, make, kit, recipe, good (read from the `Good` enum) or command panel button (the `docs/CONTRACTS.md` table and any `"order.x"` in the code) has no icon or picture. `--check` checks without writing anything. There is one line in `docs/ART.md` (docs W4 adds it to CLAUDE.md).
- **Card pictures (39, 768 px, see-through background, plain even light, front three-quarter, a little from above), in `assets/ui/cards/`:**
  - `build_war.py card` renders the 24 modelled buildings.
  - The new `tools/blender/render_cards.py` renders the rest through `preview.render`, which gained an optional `clear` setting (default off). That covers the Rifle squad (one rifleman), Engineers (two workers, a shovel and a pick), Workers, the truck, the officer, the Construction Vehicle (driving pose), the Sower, the Ox, and the stand-ins.
  - Men and vehicles are painted as the game paints them (albedo, plus the army's colours through the paint mask).
  - Stand-ins, each named in the script: trench line (trench kit pieces), earth bank, belt, inserter, ammo crate (`debris_crate.glb`), advanced furnace (grey box, yellow band, two stacks), and the howitzer tank (no model, so the boxes the game draws).
- **One sheet:** `assets/ui/icons/atlas.png` + `atlas.json`, 4096 x 2048, 125 places, a 16 px gap, at most 4 levels (both written in the json). Pictures are stored at 256 px. `assets/ui/tech` is gone.
- **Code:**
  - `TextureLoad.Upload` gains `clamp` and `mostLevels`; other callers are unchanged.
  - `UiPass` loads `assets/ui/icons` with clamp and the json's levels, and reads the gap and levels. `ReadIconFiles` gives nothing, never a crash, when the sheet is missing or broken.
  - `Ui.cs` fills `IUi.Icon/Price/Tile/Card`. The card is drawn on top and unclipped: beside the open panel at the tile, or by the mouse outside a panel (what is in hand while placing).
  - `Ui` also has extras for the cards track: `Tile(..., cost, have)`, `Card(..., crew, reason)`, `Price(..., seconds, crew)`, `LastHover`, `LastTile` and `HasIcon`.
  - New `CostCard.cs` holds the price row, tile and card. The price walks every `Good`, so ore, rockets and steel show. A number is red when you're short. "Free" shows for nothing. Number words are kept once made. Words stand in when the sheet or a name is missing. `CostCard.Stock` answers "what is in store" every 10 ticks.
  - `UiStyle` exposes the `cards` sizes.
  - `HudStrip` shows icons and numbers only; the name is in the tip. The narrow steps are fixed: level 3 now drops "/room". Without the sheet a colour square shows.
  - `ResearchTree` shows prices as icon rows (red when short), on the tree cards and in the details panel.
- **Review page (not a gate):** `E:/Dirtside-data/v011-prep/A4-review/A4-review.png` shows every icon and picture on one page.

## Not done (the cards track, W3, as EXEC011 splits it)
Wiring tiles and cards into the ship's list, build bar, fitting hall and works; icons beside the words on the order buttons (`CommandPanel.cs`); prices on the ground labels and the build bar's note (`Labels.cs`, `WarBar.Say`).

## Joint lines
None. `PlayPart.cs` (IUi) was not changed: the extras are public on `Ui`, reached with `ui as Ui` as ResearchTree already does. No files outside the track's list were touched.

## Checks and how each was broken (all with `tools/run.py --max 3`)
- `tools/test_icons.py`: the tool refuses a made-up building and kit and names them, and the real war passes. Broken by removing the stop: it failed.
- `V011IconTests` (5 checks, broken at once and all 5 failed, then put back and all passed):
  - everything has its icon or picture (broken: `good.coal` deleted from the json);
  - the sheet is sound (broken: the gap set to 4);
  - Price/Tile/Card never throw (broken: the missing-picture fallback removed);
  - every good in a price is shown (broken: rockets dropped from the walk);
  - no sheet, no crash (broken: the json error let through).
- `B4ResearchTreeTests` now points at `assets/ui/icons`, and `B3HudUiTests` (the top bar fits) passes.

## Please try this in the game
1. The top bar: each good is an icon and a number; resting the mouse on one names it.
2. Narrow the window: the bar still fits, and the icons and numbers stay.
3. Research (I): the tree cards and the details show prices as icons, and a number turns red when you're short.
4. Look over the review page beside the game and mark any icon or picture to redraw.

## Questions for the owner
1. The formation buttons (Line, Loose, Column, Ring) got icons too, as buttons of the same panel. Keep them?
2. The howitzer tank's picture is the plain boxes the game draws today, because it has no model yet. Is that fine until it gets one?
3. The top bar's tip now says "Iron: 120 / 200", how much more is held at mines and works, and what comes in and goes out a minute. Is that the minimum you want?

## Review (wave 1 review, 6 Dec 2026)
Read the whole track against A4 sections 1, 2.1, 2.3-2.8, 4, 5, the critic and the owner's answers A4.1-A4.7. Everything asked for is there in full: icons-only top bar at 17 points with the name in the tip, an icon for every command panel button, one rifleman for the Rifle squad, plain light on a clear background, the review page, tiles using the card picture, the sheet with its 16 px gap and 4 levels, the rule in the tool and in the checks. Two real defects, both fixed:
1. **Every price would have been red.** `CostCard.Stock.Refresh` began with `_at = long.MinValue`, and `war.Tick - long.MinValue` wraps to a large negative number, so "fewer than 10 ticks since" was always true and the stores were never read: `Have` gave 0 for every good. It now reads the war the first time. New check `V011IconTests.TheStockAsksTheWarTheFirstTime` (put the old line back: it failed; fixed: it passes).
2. **Research prices ran off their cards.** On the tree a research costs up to three goods plus the clock; at 13 points that row is wider than the 128-point card and ran into the next one. The row now shrinks to fit its card.
Checks after the fixes: `V011IconTests` and `B4ResearchTreeTests`, 9 of 9 pass (`tools/run.py --max 3`).
