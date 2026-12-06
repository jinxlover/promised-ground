# b4-research: report

Track b4-research (wave 3), branch `track/b4-research`, worktree `E:/Dirtside-data/wt/b4-research`, cut from build4 after the wave 2 join (9d75c80).
Job: the research tree redone to look and work like Factorio's (tech cards with icons, lines to prerequisites, a queue). All done in code; the game was never run.

## Done
- **Queue (sim, `War/BattleSim.War.Research.cs`)**, through `OrderKind.Research`: add (X 0) puts the research at the end and its missing prerequisites in front of it, deepest first;
  front (X 1) moves it and its missing prerequisites to the head; remove (X -1) takes it out and everything in the queue that waits on it. The queue is the ship's own
  (already saved): **no new saved state**. When the head changes, the research that was going on is paid back and starts from nought when its turn comes again.
  A research whose prerequisites aren't all known never starts (the existing check), and the queue never leaves one at the head. `CopyResearch` and `Unlocks` filled.
- **Icons**: `tools/icons/make_tech_icons.py` draws all 26 (and a "?" spare) from shapes with Pillow, our own look: chunky shaded objects, dark outline, soft shadow.
  Writes `assets/ui/tech/<name>.png` and the sheet `atlas.png` + `atlas.json`. It fails if a research row names an icon it can't draw.
- **Tree (`Play/ResearchTree.cs`)**: cards with icon, name and price (a dot per good and the seconds); green known, amber can be researched now, red needs something first
  (icon greyed); the chosen card ringed; queue number badge and a progress bar on the one going on. Lines from each prerequisite (several allowed) with an elbow, orange for
  the chosen card. Columns by prerequisite depth, rows packed near the middle of what they need (and parents near their children). Drag to move, wheel zooms at the mouse.
  The queue runs along the top (icons, numbers, progress bar, "Waiting: not enough iron"). The details panel beside it: icon, state, what it does, cost and time, needs,
  opens (buildings, recipes, makes, kits that name it), leads to, and buttons Research / Research this first / Take it out; the queue with a remove x per row.
- **Opening**: I (the deed "research", not while the build bar or direct control holds the keys), the corner Research button, the ship's "Research tree" button; I or Esc closes.
  While it is open the other side panels are not drawn (it covers them). The old Research list panel is gone (replaced, not kept beside it). The ship's own research
  queue rows now take research out through the new queue (so what waits on it goes too).
- **Data**: every research row already had an icon name and a needs list (C0). Changed: electric smelting needs electric mining **and** power lines (its words say why).

## Files outside my list (smallest changes)
- `src/Dirtside.Sim/WarView.cs` (joint): one line, `string IWar.Unlocks(int make) => ""` (default), for the card's "Opens:".
- `src/Dirtside/shaders/ui.frag`: binding 5 (the icon sheet) and piece kind 5. Unavoidable for pictures; `UiPass.cs` loads the sheet (a missing sheet only means no icons).
- `src/Dirtside/Play/PlaySmoke.Panels.cs`: it pressed the old research list buttons; now it opens the tree, clicks the artillery card, Research, first, and a picture `research_tree.png`.
- `src/Dirtside/Play/Ui.cs` (mine this wave): `Icon`, `Area`, `Mouse`, `Moved`, `Wheel`, `Over` for the tree.

## Checks (each seen failing once, then passing)
- `B4ResearchTests.TheQueueKeepsTheRightHead` (sim): add, front, remove, head paid back. Broken by making "front" act like "add": failed.
- `B4ResearchTests.AResearchWithAnUnmetPrerequisiteCannotStart`: broken by removing the prerequisite check in WhyNot (Build.cs, local only, reverted): failed at "never starts".
- `B4ResearchTreeTests.TheLayoutNeverOverlapsCards` (the real tree and a crowded made-up one with loops): broken by letting rows repeat in a column: "cards 3 and 5 overlap".
- `B4ResearchTreeTests.EveryResearchHasItsIconAndRealNeeds`: broken by renaming an icon in atlas.json: "no icon thumpers".
- `B4ResearchTreeTests.TheInterfaceShaderCompiles`: broken by a missing semicolon in ui.frag: failed to compile.
- Builds with no new warnings. No SaveTests needed: no new saved state.

## Not done / notes
- Switching the head loses the progress of the one that was going on (its price comes back). Keeping progress per research would need new saved state and a line in
  Build.cs (the power track's file this wave); left as is.
- The single icon PNGs in assets/ui/tech ship too (small); the game reads only the sheet.
- For b4-docs: CONTROLS "I: the research tree (drag to move, wheel to zoom, click a card)"; GAME_BIBLE has no row for the tree (it isn't modelled).

## Please try this in the game
1. Press I. The tree opens: green cards are known, amber can start now, red need something first.
2. Click "Battle tank" (red), then "Research (and what it needs)": artillery, howitzer tank and battle tank appear in the queue along the top, artillery first with a bar.
3. Click "Steam power", then "Research this first": it jumps to the front; the artillery price comes back.
4. Take "Howitzer tank" out with its x: the battle tank leaves the queue with it.
5. Drag the tree around and zoom with the wheel; at small zoom only the icons show.
6. Press I or Esc to close; the corner Research button opens it again.

## Questions for the owner
- When you put another research first, should the one going on keep its progress (as in Factorio) instead of starting over with its price back?
- Electric smelting now needs power lines as well as electric mining. Keep?

## Review (wave 3 reviewer)
- Read the whole track against the owner's ask (cards with icons, several prerequisites, done/can/locked colours, details, queue add/front/remove with progress bar, depth layout, drag and wheel zoom, I and the buttons, our own icons for every row). All there; icons checked by eye (26 + spare, our own look).
- Fixed: a card scrolled up under the queue strip took the press first, so clicking a queue icon over it did nothing (and dragged the tree). Cards now take the mouse only for their part inside the tree area (`Play/ResearchTree.cs`). Built; the tree checks pass (3/3).
- Looked at and fine: no new saved state (the queue is the ship's saved queue); no per-tick allocation (orders and the panel only); no old/new switch; I key in KeyMap, no clash; Esc closes the tree before the menu sees it; old Make path for research still works and is refused for unmet needs.
- Left as noted: putting another research first loses the progress of the one going on (price paid back). Keeping it like Factorio needs per-research saved progress and a line in Build.cs (power track's file); question for the owner stands.
