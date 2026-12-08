# v0.1.2 track uibuild (wave 4)

Branch `track/v012-uibuild`, worktree `E:/Dirtside-data/wt/v012-uibuild`, cut from `v012` at 07617cb (after the W3 join).
Plans: B5 (items 1-5, 7) with the owner's newest building aim, board q20/q21/q50, B13 gaps 25 (panel part), 44 (as answered), 45-49, 52, 53.

## Status
Done. Builds (Debug and Release) with no new warnings. Crash checks `V012BuildUiTests`: 6, all pass, each seen failing once with its part broken.

## Done
- **Building aim (owner's newest):** hold the left button where it goes, drag to turn its front, let go to place. A quick click places it as last turned. Shift keeps one in hand. Right click puts it back. Lines still drag as lines. (`WarBar.AimBuilding`)
- **Card follows the pointer** (`Ui.CardAtMouse`, `Ui.CardSpot`): it flips sides at the window's edge and has a smaller picture (`interface.json cards.follow`, `followPicture`). It stays at the press point while you aim. The ground label keeps only what changes: why not, the ore under a mine, what it waits for.
- **Ore Mine:** its middle must be on the ore (C0's rule). With one in hand, every found field's edge is bright, and the field under the ghost is brightest (`OreYard.Bright`, `planet.json oreLook.ringPlacing`).
- **Copy and paste** (`Play/CopyTool.cs`): Ctrl+C or the Copy button, then drag over our buildings. The copy goes in hand as ghosts. R and Shift+R turn it. A click orders only the green pieces. Shift keeps it in hand. Ctrl+V takes the last copy again. The rules are asked 24 pieces a frame, only when the spot or turn changes.
- **Ctrl+Z undo** (`UndoRing`): undoes the last click, line piece, whole paste or Deconstruct box, back to `builders.undoMost`. Pieces are found by kind and spot (never by Number), only if not yet begun. A box sends the new `OrderKind.Unmark`.
- **R on an unstarted outline:** `OrderKind.Turn` turns it a quarter, only if it still fits. An outline already begun says "Already begun". It works only with nothing in hand, the bar shut and nothing chosen.
- **Same building:** deed `pipette`, Backspace. Over one of ours, that kind goes in hand, facing the same way.
- **Building keys:** letters by position. Past twelve, Tab (or the "Page 1 of 2 (Tab)" button) flips to the next twelve, so every building has a key.
- **Keys page:** taking a key another deed uses opens a box under the row: "G is used by Artillery", then "New key for Artillery". **Keep** appears only once that deed has a valid new key. **Back** undoes both. So no deed is ever left without a key (`KeyClash`). Headings: Commander, Camera (C0's camera deeds), Direct control. E shows "Also Turn right" / "Also Entrench".
- **Repeat production:** right-click a make tile at the ship with none waiting. It keeps making that item and shows a loop mark. It waits at the head of the line while goods are short and never stops by itself (make with `Force` toggles it; `Structure.Repeats`).
- **Shift+click on a make tile** queues `builders.queueMany` (5). The tile shows how many wait. Right click takes the last one back. Right click on a repeating tile stops the repeat.
- **Improve in place:** `war.json "improves"`: Bunkhouse improves Home, Block improves Bunkhouse. The building panel shows an "Improve: X" button. Putting the better kind over one of ours snaps onto it and does the same. Build with `Force`: the old building works until the new one is finished, then comes down with its half share (`BattleSim.War.BuildUi.cs`).
- **Saved layouts** (`Play/LayoutStore.cs`): name the copy in hand and save it to `<settings folder>/layouts/<name>.json`. The build menu lists each saved layout with a small top-down plan. Click to take one, x to remove it.
- **Next idle building:** deed `idle.building` (Classic `'`, W A S D Enter). An "Idle" count on the top bar, which you can also click. Idle means a works with nothing chosen or held up, a mine or farm held up, or the ship with nothing to make. A works stood down because it holds enough is not idle.
- **Low stock:** a good on the top bar pulses amber while it falls and less than `interface.json lowStock.minutes` (5) are left. No sound.
- **Supply flow view:** while Supply is open, faint lines on the ground from each building to where its goods go. Thicker with more carriers, amber where goods wait, red where a line is cut.
- **Several buildings of one kind:** Ctrl+click one of ours to choose every one of that kind on screen. The panel says "4 chosen". Recipe, Stop production, meeting point, Deconstruct and Improve go to all of them. A plain click lets the group go.
- **Icons** (`tools/icons/v012/uibuild.py`): order.copy, order.undo, order.layout, order.pipette, order.repeat, order.improve, order.idle_building. Rendered once to a scratch folder to check them. The atlas is made again at the join.

## Not done / limits
- Improve skips the ground check under the old building, which stands there. It checks the map edge and other buildings, but not slope or water under a bigger footprint.
- The Construction Vehicle and Engineers get Copy and Undo buttons. Ctrl+C, Ctrl+V and Ctrl+Z work with anyone in hand.
- No sounds (none wanted here). No human clips needed. No new files the game must ship: the icons go in the atlas, and layouts are the player's own.

## Joint files changed (one line each)
- `src/Dirtside.Sim/WarView.cs`: `BuildingInfo` gains `Improves` (string, "" none). `QueueNow` gains `Repeat`.
- `src/Dirtside.Sim/War/WarData.cs`: `BuildingData.Improves`; `BuilderData.CopyMost`, `UndoMost`, `QueueMany`.
- `src/Dirtside.Sim/War/BattleSim.War.cs`: `Structure.Repeats` and `Improves`. `Finish` calls `Improved(s)` first.
- `src/Dirtside.Sim/War/BattleSim.War.Build.cs`: Build with Force = Improve. Make with Force = repeat on/off. `Turn` and `Unmark` handled. `CanBuild` with Force answers for an Improve. Unmake of the last one ends its repeat.
- `src/Dirtside/Play/KeyMap.cs`: new deed `idle.building`, plus `HeldBesides`, `Shared`, `SharedWith`.
- `src/Dirtside/Play/HudStrip.cs`: the low-stock pulse; `Count.Call` (a count that can be clicked, `Ask.Count`).
- `src/Dirtside/Play/CostCard.cs`: an optional picture size for the card.
- `src/Dirtside/Play/DeconstructTool.cs`: `Given` (the last box of marks, for undo).
- Data: `war.json` (builders copyMost/undoMost/queueMany; `improves` on bunkhouse and block), `settings.json` (group "Copy, undo and queues"), `interface.json` (cards.follow/followPicture, lowStock, flow).
- Tests changed: `V011BuildBarTests` (the left button aims now), `V011KeysTests` (F5 is a camera spot; the sprint check uses F1).
- `View.cs`: not changed.

## For the join
- **rtsui** also does "Ctrl+click every one of a kind". Here `WarPanels.Update` (order 55) takes a Ctrl+click on one of our buildings when no man is under the mouse, before Commands sees it. Units are left to Commands. If rtsui adds Ctrl+click on buildings in Commands, keep this one, or move the group to `PlayContext`.
- rtsui owns the camera deeds' code. uibuild draws their heading and rows on the Keys page.
- `V011CardTests.Every_panel_button_has_its_icon` already fails here before my work: reverse, face, point and sweep are missing from the atlas. The atlas is made again at the join.

## Please try this in the game
1. Pick a supply depot. Hold the left button on the ground and drag around: the front follows. Let go: it is placed there. Try a quick click, and Shift as you let go.
2. Hold an Ore Mine: the found fields' edges light up. The card stays beside the pointer and flips near the window's edge.
3. Ctrl+C, drag over a few buildings, R to turn, click to place, Ctrl+Z to take it back.
4. R over an outline nobody has started. Backspace over a building.
5. Research enough to have more than 12 buildings, open B, press Tab, and press a letter on page two.
6. Keys page: give Move the key A. The box asks for Attack-move's new key and shows no Keep until you give one.
7. At the ship, right-click Labourers (loop mark), Shift+click Rifle squad, and right-click it to take one back.
8. Build a Home. Once Bunkhouse is researched, use Improve in its panel.
9. Ctrl+click a works: all on screen are chosen. Then pick a recipe.
10. Open Supply and look at the lines. Watch the top bar when a good runs low, and the Idle count (click it).
11. Copy a group, name it, Save layout. Start a New Game and place it from "Saved layouts".

## Questions for the owner
1. **Right click on a make tile does two things in the plans.** It starts a repeat (B13 gap 45) and takes the last one back (gap 46). My reading: with none waiting, it starts the repeat. With some waiting, it takes the last one back. On a repeating tile, it stops the repeat. Is that right?
2. **Next idle building's key:** every letter is taken in W A S D, so it is Enter there and `'` in Classic. Change it on the Keys page if you like.
3. **What counts as idle:** a works with nothing chosen or held up, a mine or farm held up, or the ship with nothing to make. A works stood down because it holds enough is not counted. Right?

## Review (wave 4)
Read the whole diff against v012: the building aim, card, ore edges, copy and paste, undo, R on outlines, Same building, letter pages, keys page, repeat, Shift+click five, Improve, saved layouts, idle buildings, low stock, flow lines, several of a kind. All there and built in full. Two things fixed:
- **Keys page: a key two deeds share on purpose (E: Entrench and Turn right).** Giving E to a third deed asked a new key for Entrench only, so Turn right was left on E beside it, two deeds on one key by accident. Taking back an old key had the same hole. Now the clash box asks for a new key for both, one after the other. Keep shows only when both have one. The pair may take the same new key, since they share on purpose. (`KeyClash.Second`, `KeyMap.HeldBesides(key, deed, skip)`.) Check `A_clash_cannot_be_kept_while_the_other_deed_has_no_key` covers it, and it failed once with the rule broken.
- **Saved layouts:** the menu rebuilt every layout's pieces each frame, making new arrays every frame. Now they are kept and rebuilt only when the list of kinds changes (`LayoutStore.Pieces`).
Left as the track wrote them: the right-click reading (question 1), the Improve ground check under a bigger footprint (see "Not done"), and the icons, which reach the atlas at the join.
