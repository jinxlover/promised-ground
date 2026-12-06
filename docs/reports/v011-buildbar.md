# v0.1.1 buildbar (wave 2): report

Track `track/v011-buildbar`, worktree `E:/Dirtside-data/wt/v011-buildbar`, cut from v011 7fcb91e (after the wave 1 join).

## Done
- **Item 19, added point 18:** the Engineers' build menu is one list, no tabs. Only kinds whose research is done; locked ones are hidden; ones you can't pay for yet show.
  Most used first (how many of that kind we have, ordered, standing or laid on a yard), then war.json's order. The list is asked again when the menu opens and every
  half second while open, so a kind researched a moment ago shows at once. An open menu keeps its order unless research adds a kind (nothing jumps under the mouse).
- **A5 2.2:** the Construction Vehicle's menu is the same list (C0's `By("plough")`), titled "Build: Construction Vehicle".
- **Note 12:** the separate "Build (B)" box is gone. B with nothing in hand opens the menu; the panel's Build button stays.
- **Note 13:** no Make list in the menu (`Making`, `Works` and the make/recipe lists deleted).
- **A3.5, item 12, added point 12:** no rows of copies. A click places one and lets go; **Shift+click places one and keeps it in hand**. **Hold right and drag** turns
  the ghost's front (the door arrow, drawn longer while turning) towards the drag: any angle, quarter turns for kinds on a yard's grid. Let go: it stays turned and follows
  the mouse. A quick right click (no drag past `DragPixels`) puts it back. R / Shift+R stay. Belts, poles, trench lines, banks, pipes and fences keep their drawn lines.
- **Item 12 (the owner's screenshot):** the rules now refuse our mine unless its middle stands inside the ore field's ring (`BattleSim.War.Build.cs` CanBuild; before, 30 m
  beside the field was allowed). So the ghost is red with "There is no ore here" and a click orders nothing. The Hive's digs keep their old reach (not touched).
- **Note 15:** while a building is in hand the ore field's own label is not shown (`WarLabels.cs`). The ghost's label is short lines: "Mine: 20 iron, 45 s",
  "On iron ore: 91,941 left", and "Waiting for iron" (amber) when it would wait.
- **Note 16:** one label per outline. The bar's hover words are dropped for buildings (their WarLabels label says it, with the rules' "Waiting for iron" / "Waiting for
  Engineers"); kept only for lines, which have no label. Belts and inserters: the flashing icon stays, the words are their own label's ("Waiting for iron").
  Placed with Engineers in hand, the site goes to that team: checked with B pressed and one Engineer clicked.
- **Note 29 (bar side):** every waiting line in `WarBar.cs` is "Waiting for X" ("Waiting for iron and copper" for two). `WarLabels.cs`: "Waiting for something to carry" is
  "Waiting for goods". The help line is short: "Click: place. Shift+click: place more. Right drag: turn. Right click: put back" (belts, poles and lines their own).
  Also shortened: "Deconstruct", "Click where the trench begins, then each piece", "Workers dig it" / "Engineers dig it"; the menu's Works-tab explanation is gone.
- The advanced furnace (steel track) counts as a yard-grid, powered kind in the bar (`IsGrid`, `IsPowered`), to match its place on the yard grid.

## Not done
- Nothing of the track left. `GhostPass.cs` and `BattleSim.War.Influence.cs` needed no change. `docs/CONTROLS.md` still describes rows and tabs (docs track, wave 4).

## Lines outside my files
- `src/Dirtside/Play/PlaySmoke.Panels.cs`: `ClickName("build")` became `Press("B")` (6 places; the box is gone), and its list of build names keeps only available
  Engineer kinds. The owner's smoke script; not run by me.
- `tests/Dirtside.Tests/B5PanelTests.cs` (build parts): menu opened with B; no tabs; the Construction Vehicle's menu now has the mine; the tutorial-names check skips
  `make.*` (the ship's own panel, read by B5TutorialTests) and the bare key name "build".
- No joint file (View.cs, Orders.cs, WarView.cs, PlayPart.cs) changed. No data keys added.

## Checks (V011BuildBarTests.cs, window project), each seen failing once
1. The list: no locked kind, no tabs, no `make.*` or `recipe.*`; the listening post appears once researched. Broken: the locked filter removed; and a `make.squad` call added.
2. Right drag turns (front faces +X), orders nothing, still in hand; Shift+click orders one and keeps it; a plain click orders and lets go; a quick right click puts it back;
   the site is the team in hand's. Broken: aiming switched off; Shift ignored; the order's group set to -1.
3. A mine beside its field is refused by the rules, red in the bar, and a click orders nothing. Broken: the rule's old 30 m reach.
B5PanelTests broken once: B not opening the menu. Final run: V011BuildBarTests and B5PanelTests, 8 of 8 pass. No new build warnings.

## Please try this in the game
1. Select Engineers, press B: one list, no tabs, nothing greyed. Research something that unlocks a building: it is in the list next time you look.
2. Pick a supply depot. Hold right and drag: it turns to face the drag. Quick right click: it goes back.
3. Shift+click three times: three depots, still in hand. A plain click: one, and it leaves your hand.
4. Pick a mine and move it just off the ore's ring: red, "There is no ore here". On the ore: two short lines, and no second ore label on top.

## Questions for the owner
1. "Most used first" is read as: the kinds you have the most of (built or ordered) come first. The order only changes when the menu is closed and opened again.
2. One Engineer clicked and given a building: today the hands still split him off as a one-man team first (`Commands.cs`), and the site goes to that team. The select
   track (A3.1) keeps him in his squad; then the site goes to his squad.
3. "On its ore" is read as the mine's middle inside the field's ring. Say if a mine half over the edge should also be allowed.
4. After a right drag to turn, the ghost follows the mouse again and a left click places it. Say if you'd rather it be placed where the drag began when you let go of the right button.

## Review (wave 2 review, adversarial read)
Read the whole diff against the owner's items 19, 12, A3.5, A3 notes 12, 13, 15, 16, 29, added points 12 and 18, A5 2.2. All are in, in full: one list with no tabs, locked kinds hidden,
unpaid kinds shown, most used first; no Make list; one Build button (B opens the menu); right drag turns the front, quick right click puts back, Shift+click keeps it in hand, no rows;
our mine refused off its ore in the rules and red in the bar; two short placing lines and no ore label while placing; "Waiting for X" in WarBar; the CV's menu is the same list, titled
"Build: Construction Vehicle". The starter kit (item 14) puts its mines inside 0.7 of the field's radius, so the stricter mine rule does not stop it. The AI commander places no mines.
Fixed:
1. `WarBar.Turn`: a right press just after the mouse left a panel had no spot to hold (`_at` was null from the frame before), so a right drag never turned and, let go, put the
   building back. It now holds the spot under the mouse.
2. Stale comments in `WarBar.cs` still spoke of Power and Works tabs and of a dragged row of ghosts.
Checked once after the fix: V011BuildBarTests, 3 of 3 pass.
Left as is (design, not a fault): after a right drag the ghost stays turned and follows the mouse again, so the player moves back to the spot to click. Noted for the owner below.

