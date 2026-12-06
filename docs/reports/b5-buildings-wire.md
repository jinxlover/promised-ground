# b5-buildings-wire (Build 5, wave 4)

Items: 8 (wiring the building models), ruins fade with a hand-made ruin each (owner answer 7). Plan X 8.7 as corrected by check5-X; Z5-critic C11.
Branch `track/b5-buildings-wire` from build5 9bbb6a0 (after the wave 3 join). The earlier run stopped before making the worktree, so this one started fresh.

## Done
- **Find order fixed** (`PlacesPart`, `PlaceFiles.Choose`): a kind's own `<kind>.place` now beats its names.json line, then the stand-in, then the old prefixes.
  A stand-in is still scaled to its "across"; a kind's own model is drawn at its own size. The `steam_engine` and `pump` lines are deleted from names.json.
- **Every building's model and states**: built, rising (the shader's courses plus scaffold), damaged (the shader breaks it, rubble, smoke), from its own `.place` when there
  is one, the stand-in box otherwise. WarYard leaves a modelled kind to PlacesPart and keeps only what the model doesn't show: goods piled beside it (unless the model
  stacks them, as the supply depot's rockets and crates do) and the bunker's pips for the men inside. Ghosts of modelled kinds are the model alone (no box).
- **Bunker roof**: `bunker_roof.place` is drawn over the bunker from afar and lifted off nearer than interface.json `bunker.roofFrom`, as the box cut-away did.
- **Repair depot and supply depot**: drawn from `repair_depot.place` and `depot.place` as soon as the art is merged. No code is needed per kind.
- **Line pieces**: poles (small, medium, big) drawn from their models at each pole, pipe lengths repeated along a laid pipe, a post model at each fence post once the fence stands.
  PowerDraw, BeltDraw and FenceDraw drop what the models show. The front arrows stay, moved onto the ground before the front. The fence cap still shows whether a post thumps.
  The wires, the band line and the pale stubs of unbuilt parts stay.
- **Ruins fade** (rules): `Wreck` stamps `RuinAt`. `PlaceView.RuinAge` runs 0 to 1 over war.json `ruins.fade` (120 s). A faded ruin leaves the picture, and its place is
  reused first. A ruin is still not cover and gives no influence (as before). The soil under a building that was destroyed is scorched, and it stays burnt after the ruin
  has gone. A building taken down (Deconstruct), or an outline that was never finished, is gone at once, with no ruin to watch. The two headquarters' ruins stay: the war is over.
- **Ruins drawn**: the building's own `<kind>_ruin.place` crumbles from the top and sinks over the fade, then is gone. Without a ruin file, the building's own model is
  drawn broken by the shader over the shared rubble, and both sink. Kinds with no model (the bugs' buildings) keep WarYard's fallen boxes, now sinking as they fade.
  Broken fence posts use `sonic_fence_ruin`, and ruined pipes use `pipe_ruin` lengths.

## Joints and other files
- No change to View.cs, Orders.cs, WarView.cs or PlayPart.cs. `PlaceView.RuinAge` and `Structure.RuinAt` were already put there by C0. RuinAt is saved by the reflection save.
- I changed the rules in `BattleSim.War.cs` (`Wreck`, `Place`, plus `FadedRuin`, `RuinAge` and `RuinGone`) and `BattleSim.War.View.cs` (RuinAge filled, faded ruins dropped).
  They aren't in my owned list, but the plan's "fade, then gone and its slot freed" needs them.
- I also edited `FenceDraw.cs` (in check5-X's owned list for this plan, but not in the brief's list). Its post box is skipped when the post has a model.

## Checks (crash/break only; each seen failing once)
- `PlaceTests.AKindsOwnFileBeatsItsNamesJsonLine`: failed with the old order (stand-in first).
- `PlaceTests.ARuinFileLoadsAndFadesToNothing`: failed when the sink stopped short of the model's height.
- `PlaceTests.AMissingRuinFileFallsBackWithoutThrowing`: failed when a NaN age was let through.
- `PlaceTests.EveryWarBuildingHasItsOwnModelAndRuin`: every human war kind except the ground lines has its own model and ruin, both loading. It ran against the 49 art files,
  which I read from `art/b5-buildings` into a scratch folder outside the repo (`DIRTSIDE_PLACES`), and all passed. It failed when one ruin (boiler) was hidden.
  Until the art is merged and with no variable set, it only checks the war.json list.
- `B5RuinsTests.ARuinFadesThenItsPlaceIsFree` (sim): the ruin ages, leaves the picture, and the next building takes its place. Taken down is gone at once.
  It failed when the freed place was not reused.
- The solution builds with no new warnings. The art branch is not merged.

## Could not do
- I couldn't see any of it on screen: the game is not run by agents. The look of the crumbling and sinking, and the roof lift, are for the owner to judge.
- GAME_BIBLE rows marked *(built)*: left until the owner's yes on the art, as building-models did.
- Power poles have no ruins in the rules (a cut pole simply goes), so `small_pole_ruin` and the other pole ruins are not used.

## For the lead
- Merging `art/b5-buildings` needs no code change: the files are found by name. After the merge, run `PlaceTests` once; the whole-set check then reads the real folder.

## Please try (owner, after the art is merged)
1. Build one of each building; watch it rise inside its scaffold.
2. Shell one to half health, then to ruin: its own ruin should appear, crumble and sink over about two minutes, then the ground stays burnt.
3. Deconstruct a building: it should go with no ruin.
4. Zoom in on a bunker: the roof lifts off near the camera and the men show; from afar the roof is on with an orange pip for each man.
5. Lay a pipe and a fence, and put up poles: each length, post and pole is its model; wires and the fence's band line still show.

## Questions for the owner
1. A building taken down by Deconstruct, or an outline you gave up, now vanishes at once instead of leaving a ruin. That is my reading of "ruins fade": only destroyed buildings leave ruins. Right?
2. The ship's and the Hive's ruins stay (the war is over when either falls). Should they fade too?

## Review (wave 4 review)
Read the whole diff against build5 and plan X 8.7 / check5-X. Fixed:
1. **A faded pipe came back.** Once a ruin has faded it leaves the picture, but the pipe lengths still read every ruined pipe and took a missing age as 0, so a faded pipe was drawn again as a fresh ruin until its place was reused. Now only ruins still in the picture are drawn; a faded pipe stays gone.
2. **Fog leak.** A bug building that fell out of sight and faded vanished from the picture though the player last saw it standing. Now theirs leave only once seen fallen.
3. **No allocation per building.** `ShowsGoods` (asked each time WarYard rebuilds a site) ran a LINQ query each time; now worked out once a kind.
4. Fence posts asked for their fence's state by searching every building, post by post; now once a fence.
Checked and fine: Deconstruct and unfinished outlines go at once; headquarters' ruins stay; RuinAt saved; Find order; ruin fallback; roof lift; names.json lines deleted; "Supply depot" label. Builds clean; PlaceTests (7) and B5RuinsTests pass.
