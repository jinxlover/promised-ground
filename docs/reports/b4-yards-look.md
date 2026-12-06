# b4-yards-look (Build 4, item 8: the look and build controls of belts and works)

Branch `track/b4-yards-look`, worktree `E:/Dirtside-data/wt/b4-yards-look`, cut from `build4` after the wave 4 join (f9e6b23). The game was never run.

## Done
- **Belts are painted ground tiles** (new shader `shaders/belt.*`, our own drawing in Factorio's style): dark rubber with fine ridges and a bold chevron pointing the way it runs, steel rails with an orange line, a seam at each tile. The surface **moves at the belt's speed**; it stands **still with grey chevrons without power**, and **still with dull amber chevrons when stuck** (riders on the tile that don't move). Corner tiles are drawn as **bends** (Factorio's rule: nothing feeds from behind, one side does). Ghosts: pale green rails, filled in as Engineers lay them.
- **Items on belts:** one 0.35 m box each in the good's colour, all in **one instanced draw with no shadows** (`BoxPass` gained loose boxes and `CastsShadows`). Only the riders of the stretches drawn near are asked for (`CopyRidersIn` over their box); runs out of view are skipped whole. Each item is pulled back along its belt to the frame's moment (the picture is a tick behind), so they glide instead of stepping.
- **Far away** (a stretch further than `works.farLod` metres of view width): one plate per straight stretch, each lane in the colour of what rides it, as strong as the lane is full; no items.
- **Arms:** dark foot and post, an orange bar that swings from the tile behind to the tile ahead and back while it carries, at its power's pace; grey and still without power; ghosts pale green.
- **Stand-ins with front arrows:** electric mine (drill head, chute at the front, lit while it digs), electric furnace (yellow band, coil, lit window), hand furnace (brick crown, chimney, fire mouth that glows while it works), yard box (open top with rims). Their colours in `WarLook`.
- **Works tab** in the build bar: belt, arm, yard box, electric mine, electric furnace, hand furnace, and **Take up belts and arms** (drag a square).
- **Belts:** click for one tile (R turns it); **hold left and drag** for an **L of belt** on the grid (first the way the mouse first went, then the other way); dragging over belts that run another way turns them (the rules replace their direction). Each tile shows as a green or red square with an arrow; words give tiles, price, time, or why not. The belt stays in hand.
- **R turns** arms, yard boxes and electric machines a quarter; their ghosts snap to the yard's cells as the rules will, with an arrow out of the front (an arm also shows the tile it takes from). The yards' edges show while a belt or grid thing is in hand.
- **Power view** also opens with the Works tab or a powered works thing in hand: every stretch of belt a line, **green while it runs, red without power**; every arm a ring of the same.
- **Hover words** (Build 3 labels): belt "Belt, running east / Carries iron ore and coal / Moving" (or "No power: put a pole's square over its belt", "Stuck: the belt ahead is full or stopped", "Being built, 40%"); arm "From a belt of iron ore to the electric furnace / Carrying" (or waiting, no power).

## Files outside my list
- `Places/WarYard.cs`: one line, disposes `BeltDraw` (it now holds graphics buffers).
- New files: `Places/BeltLook.cs` (what to draw, no graphics card, testable), `shaders/belt.vert`, `belt.frag`, `belt_depth.frag`, `belt_common.glsl`, `belt_shape.glsl`, `tests/Dirtside.Tests/B4YardsLookTests.cs`.
- No joint file changed. No new numbers in data (uses `works.farLod`, `belt.speed`, `belt.perLane`, `arm.swing`). No saved state added. No old/new switches.

## Checks (`B4YardsLookTests`, run once at the end; each seen failing once)
1. 51,200 items near the camera: 100 frames (with the riders asked again every third) allocate 0 bytes. Broken with one small array a frame: failed.
2. Far LOD: near, all 6,400 tiles and the items; at a tiny farLod, 200 plates, no items, no riders asked; looking away, nothing. Broken by turning the near test round: failed.
3. The belt drag's L (the corner tile turns to run the second way; a click is one tile). Broken by not stopping the first piece short of the corner: failed.
4. `belt.vert`, `belt.frag`, `belt_depth.frag` compile. Broken by a syntax slip in `belt_shape.glsl`: both fragment shaders failed.
Solution builds; no new warnings.

## Lines for docs (CONTROLS, HOW TO PLAY)
- Build bar, **Works** tab: belt, arm, yard box, electric mine, electric furnace, hand furnace. Belt: click for one tile, R turns it; hold left and drag for an L of belt; dragging over a belt turns it. R turns arms and machines a quarter. "Take up belts and arms": drag a square.
- Belts: amber chevrons moving = running; grey and still = no power; dull amber and still = stuck. Rest the mouse on a belt or arm for what it carries and why it stops. Alt (or the Works tab) shows belts green or red by power.
- The hand furnace moved from the Buildings tab to the Works tab.

## Please try this in the game
1. Works tab: put an electric mine on iron (R to face east), drag a belt from its front east and then down (an L), an arm at the end, an electric furnace after it, and a pole. Do the tiles show arrows, and do the chevrons move once powered?
2. Take the pole away: do the chevrons go grey and the items stop? Hold Alt: is the belt line red?
3. Let the furnace fill up so the belt backs up: dull amber, still?
4. Zoom right out and back: do belts turn into coloured strips and back into items, smoothly?
5. Rest the mouse on a belt and on the arm: do the words make sense?
6. Drag "Take up belts and arms" over part of it.

## Questions for the owner
1. Belt rails are steel with an orange line (our colours), not Factorio's yellow. Fine?
2. Items on a corner tile ride straight across it (the bend is drawn, the items cut the corner a little). Fine for now?
3. The far switch is by how big a tile looks (view width at that distance against `works.farLod`), not plain distance, so it works the same in commander and direct view. Fine?
4. The hover words are made from the yard's views in plain words rather than the colony's `Works.Explain` text (which uses internal names); taken as the reading closest to "hover lines from Explain".

## Review (5 December 2026)
Read the whole diff against build4, the yards' sim side (Yards.cs, Works.Belts strips and riders, arms), plan Q 3.4/3.7/3.8 and check-Q. All the item-8 asks are there: painted, arrowed, moving tiles (still when dark or stuck), bends, one instanced item pass without shadows, far strips per lane, swinging arms, the four stand-ins with front arrows, green/red ghosts, Works tab, R, the L drag that turns belts it crosses, hover words, power view. No old/new switch, no new numbers in code, nothing saved. Fixed:
1. **Belt drag mixed two grids.** A drag that began outside a yard (lattice cells counted from 0, 0) and was dragged into one (cells counted from the yard's corner), or the other way, read its two ends on different grids: the ghost drew a huge wrong L and the order went somewhere else. The drag now keeps the grid it began on.
2. **Letting go over the build bar laid belt later.** Released off the ground, the drag stayed open, and belt was laid the moment the mouse came back onto the ground, with no click. Now the drag simply ends.
3. **Take-up let go over the bar took up one cell** instead of the dragged square. It now uses the square as last seen on the ground.
4. `BeltDraw.Mark` made a closure per building each time the marks were rebuilt (per-body allocation in the renderer). Now a plain method.
Built (no new warnings); B4YardsLookTests run once: 6 of 6 passed. Not covered by a check: the WarBar fixes (input code; please try 1 and 6 above, also dragging a belt from outside a yard into it).
Left as owner questions, not defects: the far switch is by view width (`works.farLod` = 150 gives full belts within roughly 100 m of the eye), while the setting's label says "Belts drawn in full within (m)"; if the owner wants plain distance, it is a one-line change in `BeltLook.Frame` (`reach = farLod`).
