# b5-ghosts (Build 5 / v0.1, wave 3)

Item 9 (the picture of Factorio-style placing), the influence edge, the waiting icon. Branch `track/b5-ghosts`, cut from build5 3ac8c36 (wave 2 joined).

## Done
- **The ghost is the building itself.** New `Places/GhostPass.cs` with `ghost.vert` (place models), `ghost_box.vert` (stand-in boxes), `ghost.frag`, `ghost_common.glsl`. It draws in C0's `Overlay` list, after TAA and the grade, so a ghost that follows the mouse never smears.
  - Two steps per frame: the ghosts' own depth, then their colour where that depth is equal. Only the nearest surface shows; inside walls don't pile up.
  - The look: the model's own light and dark, lit by the sun, mixed toward its tint and see-through, with a bright rim at grazing edges and a faint band rising through it. Where the land or a building is in front, only a faint outline shows (x-ray).
  - It casts no shadow and writes nothing to the scene's depth.
- **What the ghost shows:** the kind's place model if it has one (PlacesPart's, so the gothic models show as soon as they are merged), and WarYard's own boxes for every kind WarYard draws, built by the same code. That is exactly what will stand there.
- **The hand** (`WarBar` → `GhostHand` → `PlacesPart`):
  - Colours: green where it may go; red where it may not, with the rules' reason; amber where it would wait for goods.
  - The blocking building (`BuildGuess.Blocker`) is outlined in red.
  - R turns it 90 degrees and Shift+R turns it back.
  - Free buildings snap to a 1 m grid (`war.drawing.grid`).
  - **Dragging lays a row** (supply depots, any free building; poles already did): each copy is its footprint plus `war.drawing.rowGap` apart and shows its own colour. Only the green ones are ordered. This replaces drag-to-turn.
- **Line ghosts:** a trench is its open cut with the **spoil heap at the back, toward the base** (the ship). A bank is a low heap, a pipe sits on trestles, the sonic fence shows its posts and band, and a pole shows its mast. Ordered lines show a ghost for each stretch not yet dug.
- **Ordered (queued) ghosts:** pale blue-white. WarYard no longer draws a pad and rails for ours not yet begun. While a building rises, the ghost keeps only the part not yet built.
- **Waiting ghosts** (placed but not paid): amber, with a **flashing "!" icon** over each. The hover says "<Kind> waits for goods: short of iron. It costs ...". A queued ghost with no team on it says "Waiting for builders".
- **WarBar.cs:165's can't-pay refusal is removed.** The order is given and waits; the words say so.
- **Influence edge** (`Play/InfluenceLine.cs`): a soft line on the ground, made of three lines that fade outward. It shows **only while the building in hand points outside** (`BuildGuess.Outside`). It fades in, fades out once the pointer is back inside, and flashes for 2 s after a click refused for influence. The rules' sentence shows beside the ghost. It samples `IWar.EdgeDepth` on a 4 m grid round the pointer and works the line out again only when `InfluenceVersion` changes or the pointer moves into another block. Fixed arrays, so nothing is made each frame.
- **The builders' reach ring** (chosen Engineers or Plough, `builders.reach`) is faint and for information only.

## Joint and outside-track lines (smallest changes)
- `Dirtside.Sim/War/BattleSim.War.View.cs` (ShowWar): fills `PlaceView.Waiting` and `PlaceView.Short` from the structure (C0 named ghosts to fill them).
- `Dirtside.Sim/War/WarData.cs` `DrawingData`: `Grid` (1) and `RowGap` (1.5). `data/battle/war.json` drawing `grid`, `rowGap`, each with a `settings.json` line ("Drawing lines" group).
- `Play/InterfaceData.cs` `GhostLook`: `Queued`, `Opacity`, `Rim`, `XRay`, `Mix`, `Band`, `Bias`, `Of()`. `data/interface.json` ghost block has the same keys.
- `Places/WarYard.cs`: `Build` takes the sim instead of the live context, plus the public `Shaper()`, `Shape()` and `DrawsBoxes()`.

## Checks (`tests/Dirtside.Tests/B5GhostTests.cs`, 8 cases, all pass; each seen failing once)
- The ghost batch and the shaping (WarYard boxes, line ghosts) make nothing each frame with 0, 1 and 2,000 ghosts. Broken by copying a lot's boxes to an array: failed, 13,920 bytes.
- Every `Purpose` has a ghost that stands above the ground. Broken by emptying WarYard's default shape: failed for Post.
- The trench's spoil lies toward the base. Broken by flipping the side: failed.
- The influence edge shows only for a point outside, fades out, flashes on a refusal, and makes nothing over 100 frames. Broken by always showing it: failed.
- Rows and the grid space buildings apart. Broken by dropping the gap: failed.
- The ghost shaders compile. Broken with a bad word in ghost.frag: failed.
- These two failures were real, not planted, and are fixed: line ghosts got all-zero numbers (a C# struct's `new()`), and the test made a delegate each frame.
- Also run: B5PanelTests, SettingsTests and B3LabelsOreTests pass. The solution builds with no new warnings.

## Not done / depends on others
- Until **place-rules** (same wave) lands, the rules still drop an unpaid order and never set `Outside` or `Blocker`. The picture reads them as soon as they are filled.
- Moving parts of place models show at rest in the ghost (no part animation).
- docs/CONTROLS.md and HOW TO PLAY rows (drag a row, R / Shift+R, waiting ghosts) are the docs track's (W5). The in-game keys list is updated.
- The influence line follows the land through `ui.Line`, which is drawn on top. It is not depth-tested like the 3D ghost.
- The GPU side of the ghost pass (barriers, pipelines) can only be seen in the game. Nobody has run it yet.

## Please try this in the game
1. Pick a supply depot from the Build menu and sweep it over open ground, ore, water's edge, steep ground and other buildings. Is the ghost beautiful, and is the reason clear? Is what blocks it outlined?
2. Press R and Shift+R. Hold left and drag for a row of supply depots: the red ones are skipped.
3. With too little iron, put a building down. It stays as an amber ghost with a flashing "!"; hover it to see what is short. Order three and watch them rise inside their own ghosts.
4. Draw a trench: its ghost shows the spoil on the base side. Draw a fence, a pipe and a bank.
5. Point a mine far outside the base: the edge appears with the owner's sentence, and goes when you come back inside.

## Questions for the owner
- Ordered ghosts are pale blue-white and waiting ones amber. Fine, or another colour?
- The drag now lays rows instead of turning the building (R turns it). OK?

## Review (wave 3 review pass)
Read the whole track against X 9.1-9.7, check5-X, Z5 item 19 section 7 and C6. The core is there: the hand and ordered ghosts through GhostPass in the Overlay list, R / Shift+R, the 1 m grid, drag rows (only green ones ordered), the trench spoil toward the base, waiting ghosts with the flashing icon and the hover, "Waiting for builders", the influence edge only when pointing outside, the reach ring as information, and WarBar.cs:165's refusal gone. Fixed:
- **Ordered ghosts used the wrong details.** WarYard rolls each building's details from its own number; the ghosts of ordered buildings were shaped with -1, so the ghost did not show exactly what would stand there. They now use the place's own number (the hand still uses -1: it has none yet).
- **The trench's spoil heap was the wrong size and too far out.** `plough.spoil` is [metres out from the line, radius, height] (AD 5), but the ghost read it as [width, gap past the lip, height], so the heap stood TopHalf + 2.4 m out and 2.4 m wide. It now stands 2.4 m out with a 1.2 m radius, as the Plough dumps it.
- **The influence edge was worked out round the map's corner** while it faded out with the pointer over a panel (no ground point, so (0, 0)). Now it stays where it was.
- B5GhostTests (8) pass after the fixes.
Left to others, as planned: place-rules (W3) fills `Waiting`, `Short`, `Outside`, `Blocker`, `EdgeDepth` and the hammer; the panel track places the Build menu above the command panel.
