# v0.1.1 track cards (wave 3): picture tiles, cost cards, icon prices, order buttons with icons

Branch `track/v011-cards`, worktree `E:/Dirtside-data/wt/v011-cards`, cut from `v011` 6f4e192 (after the wave 2 join).

## Status
Done. Builds with no new warnings (the one in `Ui.cs`, `_world`, was there before). My three checks pass, each seen failing once.

## Done
- **Picture tiles** (A4 2.2, A4.7: the tile shows a small copy of the card picture). Each tile has the picture, the name, and the price as icons. A number is red while there's less in store (A4.4). Tiles are used on:
  - the ship's make list (`make.<name>`);
  - the build bar's one list (`build.<name>`, with its letter in the corner);
  - the fitting hall's kits (`kit.<name>.<squad>`, drawn kit icons);
  - a works' recipes (`recipe.<name>`; the one making now is underlined; ammunition recipes use the good's icon).
  The tutorial's names are unchanged.
- **Greyed tiles** show a short red reason on the tile: "Needs 11 idle workers", "Needs research", "Has it". The card gives the whole reason ("Needs 11 idle workers (6 idle)", "Needs research: steel").
- **The card** shows on hover, beside the panel. It holds:
  - the big picture and the name;
  - the price in icons;
  - [clock] time and [worker] x11 "from idle workers";
  - the `means` line;
  - the red reason.
  The card for what is in hand stays beside the build bar while placing.
- **Old price lines removed:** the ship's price list, the kit lines, the recipe lines, and the "name: means" line under the build bar. `WarPanels.Price` and `WarBar.Price` are deleted; `CostCard` does it all.
- **Placing label:** its first line is the words, then the price as icons ("Mine [iron] x30 [clock] 20 s"; lines, poles and belts add "each"). `LabelLine` gained an optional price row (`Labels.cs`), measured and drawn after the words. Without the sheet, words stand in.
- **Supply depot and ammo crate panels:** goods show as [icon] 120 / 200 (`Ui.Holding`, no new strings each frame).
- **Order buttons (A4.2):** an icon beside the word, and the word stays, on every panel kind's buttons and the formation row (`Ui.IconButton`). A long word shrinks a little to fit.
- **The rule:** "Auto" in the formation row had no icon. The icons tool caught it, so `formation_auto` was drawn and the sheet rebuilt (126 places).
- **Fix to wave 1 code:** `CostCard.Stock.Refresh` had `_at = war.Tick; Array.Clear(_ready);` inside a comment. So it asked the war every frame and never cleared old counts. Fixed.

## Not done
- `WarBar.Say` got no price form. Since A3, the note above the bar holds only words ("Waiting for X", reasons). The price shows on the placing label and the card instead, so the note has no price to show.
- `Tutorial.cs` belongs to the tutorial track. Its hints at lines 53 and 63 still say "the button that says Mine / Rifle squad". The tiles still carry those words, so the hints still read right; the tutorial track may change them to "tile".

## Joint lines
- `src/Dirtside.Sim/WarView.cs`: `MakeInfo.Crew` and `RecipeInfo.Name` / `RecipeInfo.Crew`, as init members, so no constructor changed. They let the card show the crew and find a vehicle recipe's picture.
- `src/Dirtside.Sim/War/BattleSim.War.View.cs`: sets them (`CrewOf(m.Made)`; only the Sower's recipe takes a crew).
- `tools/icons/make_icons.py`: `formation_auto`. `assets/ui/icons/atlas.png/json` were rebuilt, and `formation.auto.png` added.

## Checks and how each was broken (`tools/run.py --max 3`, `V011CardTests`)
1. **The tutorial's targets are still called:** every `build.`, `make.`, `recipe.` and `order.` name in `Tutorial.cs` is called by the build bar, a rifle squad's and an Engineer team's panels, the ship and the starter ammunition works. Broken by renaming the make tile's call: it failed.
2. **A label with a price never throws:** with a price, without one, all zero, every good, a tiny size, and the sheet there, missing, or empty. The bar's placing label without icons says "Mine 30 iron, 20 s". Broken by measuring the row without the missing-sheet check: it failed with a null reference.
3. **Every panel button has its icon:** every kind's buttons and the formation row are on the sheet. Broken by deleting `formation.auto` from the json: it failed.

After the code changes, `V011IconTests` and `B5PanelTests` still pass (11 of 11).

## Please try this in the game
1. Open the ship's panel. The makes are picture tiles with prices. Rest the mouse on Rifle squad: the card shows the price, the time, "[worker] x11 from idle workers", and in red why not, if you can't.
2. Press B with Engineers selected. The build bar is picture tiles with letters. Rest on one to see its card. Pick one: its card stays beside the bar while you place it, and the label on the ground shows the price as icons.
3. Run a store short of iron. The iron number turns red on tiles and cards.
4. Click a supply depot and an ammo crate. Each good shows as its icon and "120 / 200".
5. Select a rifle squad, Engineers, a tank and guns. Every order button has its icon beside the word.
6. Open a works and a fitting hall. Recipes and kits are tiles; the recipe being made is underlined.

## Questions for the owner
1. Should the card for what's in hand sit beside the build bar while you place it, as built, or follow the mouse? It sits beside the bar so it never covers the ground you're building on.
2. Should greyed tiles show a short reason ("Needs 11 idle workers") with the full one on the card, as built?
3. The formation row's "Auto" got a new icon: three men with a turning arrow round them. Keep it, or redraw it?
4. Is it fine that the build bar's tiles (four to a row) make the bar taller, so it scrolls on short windows?

## Review (wave 3 review, 6 Dec 2026)
Read the whole diff against the plan (A4 2.1, 2.2, 3, 4, 5), the critic and the owner's answers A4.2, A4.4, A4.7.
- **Fixed: the placing label's price had no red numbers** (A4.4: a number red when you have less). The tiles and cards had them; the ground label did not, and the store was only asked while the bar was open. `LabelLine` gained `Have` (`Labels.cs`), the placing label passes the bar's store, and the bar asks the store whenever the bar is open or something is in hand (`WarBar.cs`). Check 2 now also draws a label with an empty store.
- Checked and fine: every tile picture name is on the sheet (buildings, makes, kits, vehicle recipes, goods); the tutorial's names are unchanged; the card is drawn unclipped on top; the recipe crew matches the rules (only the Sower takes one); `WarBar.Say` needs no price form (it carries no prices since A3); no new strings per frame beyond what the old buttons already made.
- Left for others: `Tutorial.cs:53,63` "the button that says ..." is the tutorial track's file (it still reads right, the tiles carry the words). The fitting hall's long help line ("A squad takes only so many kits ...") and "Waiting now (click one to take it back ...)" were there before and are not this track's strings; the docs or tutorial pass may shorten them.
- Check run once after the fix: `V011CardTests` 3 of 3 pass.
