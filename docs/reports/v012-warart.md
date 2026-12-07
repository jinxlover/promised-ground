# v0.1.2 warart (wave 1): models and pictures

Branch `track/v012-warart`, worktree `E:/Dirtside-data/wt/v012-warart`, cut from `v012` after C0 (2c562a6). Done.

## Done
- **GAME_BIBLE 8.16** register rows first: coal-fired furnace, ammo crate, spotlight, barbed wire (four states), tank traps. Rows 808/809 point to it.
- **Advanced furnace** (`build_war.py`): tall brick furnace, firebox with an iron door, slot that glows while it works, coal hopper and chute, tapping spout, stacked steel bars (they show what it holds), tall stack. No mast. Its own ruin. The powered kinds (pump, boiler, engine, poles, electric mine and furnace, fence, pipe) left `build_war.py`.
- **Ammo crate** (`tools/blender/war/build_crate.py`): outside size kept (1.6 x 1.0 x 0.8). Open crate with three bays: cartridge boxes, shells, rockets. Each bay is a STACK part that empties from the top. Iron bands, four rope handles at the corners. Ruin: burst, boxes spilled.
- **Spotlight** (`build_defences.py`): splayed riveted iron tower, deck at 5.9 m, lamp at about 7 m, ladder, sandbag lip, switch box with orange panel. Separate pieces: yoke (turns), drum lamp under its hood (tilts), slatted shutters. Ruin.
- **Barbed wire**: one 3 m piece in four states (whole, sagging, cut with curled ends, pressed flat), corkscrew picket, end picket.
- **Tank traps**: the existing `tank_trap` model on a small iron foot; a thrown-aside one on its side with a bent rail and torn foot.
- **Cards** (`assets/ui/cards`): crate, advanced furnace, spotlight, barbed wire and tank traps, all from their models. Trench line and bank from the game's own shapes: `Earth.TrenchHeight`/`Parapet`, timber laid as `TrenchWorks.Timber` lays it, mounds as `LayPiece` heaps them. The Construction Vehicle and the CX-12 transport (`make.transport`, also its icon in the panel and strip) re-rendered with their own textures and normal maps (`tools/blender/cards/v012_warart.py`). `render_cards.py` loses its stand-ins and now calls `make_labourers` for the Engineers card (an old bug).
- **No-stand-in check** `NoStandInPlacesTests`: no war kind is drawn as WarYard boxes or a names.json stand-in; each has its own model and ruin; wire and traps have all their pieces. PlaceTests' two exceptions are gone. `WarYard` never boxes wire or traps (`PiecesOf`, `WirePieces`, `TrapPieces`).
- `tools/release_needs.d/warart.txt` lists all 20 place files. `check_assets.py` has budgets for the new places and pieces.

## Checks (each run with `run.py --max 3`)
- `NoStandInPlacesTests.TheNewPlacesLoadWithTheirRuinsAndPieces`: passes. Broken once by putting the empty box in place of the crate.
- `NoStandInPlacesTests.TheCheckNamesAKindWhoseModelIsGone`: passes. It deletes a model in a temp copy and sees the check catch it.
- `NoStandInPlacesTests.NoKindOfOursIsDrawnAsBoxesOrAStandIn`: names only **home, bunkhouse, block, pile**. Those models are economy W1's. Broken once by removing `spotlight.place` through `DIRTSIDE_PLACES`, and it named it.
- `NoStandInPlacesTests.NoBugKindIsDrawnAsBoxesOrAStandIn`: names only the **warren** kinds (warrenart W2).
- `PlaceTests.EveryWarBuildingHasItsOwnModelAndRuin`: stops at `home` (economy W1). It was already red after C0.
- `check_assets.check_places()`: no problems.
- Release build: no new warnings.

## For the join and later tracks
- **Crates W2:** `crate.place` parts 1-3 are the bays (cartridges, shells, rockets). Today they all fill from `Full`. To show a switched-off kind as empty, draw `crate_box.place` plus `crate_cartridges`, `crate_shells` and `crate_rockets.place` (same frame, one STACK part each), each with its own kind's share. The carried crate is the same pieces, drawn from `LiftNow`. `crate.place`'s head gives `"bays"` and `"handles"` (four hand points, in game metres).
- **Defences W3:** `spotlight.place` is the tower only. Draw `spotlight_yoke` at the head's `yokeAt` (turns about Y), `spotlight_lamp` at `lampAt` in the yoke's frame (tilts about X, lamp ahead +Z), and `spotlight_shutters` in the lamp's frame while they are shut. Wire pieces run along X from -1.5 to 1.5 with their picket at -1.5; close a line with `barbed_wire_picket`. Traps: `tank_traps_standing` and `tank_traps_thrown`. `Purposes.IsLine` (WarView.cs, a joint file) still leaves out Wire and Traps. WarYard no longer boxes them either way.
- `docs/design/GAME_BIBLE.md` (textdocs owns docs) has the new 8.16 section. `tools/blender/check_assets.py` has one `PLACE_CLASS.update` line.
- The icon sheet (`make_icons.py`, no `--check`) is redrawn at the join, once the other tracks' icons exist.

## Clips for the humans track
None: this track adds no human moves.

## Please try (owner)
1. Build an advanced furnace and give it iron and coal: the door slot glows while it works and steel bars stack on the left.
2. Look at the build bar cards for spotlight, barbed wire and tank traps, and the Construction Vehicle and transport cards.
3. Let bugs destroy an advanced furnace and an ammo crate: each falls into its own ruin.
4. Once the crates and defences tracks are in: a crate empties bay by bay, a spotlight turns its lamp, wire shows its four states.

## Questions for the owner
1. With power gone, the spotlight keeps a small switch box with the orange panel at its foot, as its register row says. Keep it, or drop it?
2. The Construction Vehicle's textures are plain grey under the army's paint, so its new card looks much like the old one. Is that fine, or should it be weathered?

## Review (wave 1)
- Found and fixed: the crate's two iron bands each end ran as one bar right through the crate, across the cartridge and rocket bays (seen in the card; it would show in an emptied bay). They are now on the outside of the front and back only, rivets facing out. `crate.place` and `crate_box.place` rebuilt, crate card re-rendered.
- Found and fixed: the tank traps card said "one thrown aside" but showed none; it now has the thrown-aside trap with its bent rail beside the rows. Card re-rendered.
- Checked and fine: coal-fired furnace (no mast, glowing slot, chute, ruin); crate outside size kept (1.6 x 1.0 x 0.8), four rope handles, three STACK bays and their pieces; spotlight tower, yoke, lamp, shutters, ruin; wire in four states and corkscrew pickets; traps on a foot and thrown; trench, bank, CV and transport cards; no-stand-in check and PlaceTests exceptions gone; release_needs.d/warart.txt.
- Known and left: wire and traps are drawn by nobody until defences W3 (WarYard no longer boxes them), and the spotlight lamp only once defences W3 draws the pieces. That is the plan's split, not a gap here.
- Check run once after the fix (`run.py --max 3`): `NoStandInPlacesTests.TheNewPlacesLoadWithTheirRuinsAndPieces` passes.
