# v0.3.4 track: stores

B11 Stone and the Quarry, B12 one storage ceiling (human half), B13 Goods yard and Magazine, B24 Deep shaft, Ploughed farm, "Extra carry weight", B28 labourers mend and
Back to the ship. Plan: `E:/Dirtside-data/v034-prep/plan-v034-stores.md`; contract `E:/Dirtside-data/v034-prep/contract.md` wins on names.
Worktree `E:/Dirtside-data/wt/v034-stores`, branch `track/v034-stores` from `d24b96da`. Release build: 0 errors, no new warnings. No tests, the game not run.

## Done
- **Stone:** a pooled bulk good (network, depots, room, carrying 10, words "Stone"/"stone", "Not enough stone"). Ship lands with 150 (`start.stone`). Stone fields on every
  planet (`planet.json` ore_stone used); one beside each home on the proving ground (own dice, after the other fields). Never the bugs': no colony on stone, left out of
  "ore to grow into", the Hive's "too far" check skips it.
- **Quarry** (row on): a mine that digs only stone. Every `quarry.stepEvery` stone it lowers its open front half one bench (`quarry.steps`, `stepDepth`, `inset`), by scooped
  strips recorded for the far side; the pit stays. With it in hand only stone fields light up.
- **One ceiling:** `works.json enough` 0 for every bulk good and ammunition (guns keep 4). Room is the limit.
- **Goods yard** (Improve over a depot, Age 2): its row's `stores` is its room; the network sums each linked depot's own room. Keeps the depot's ammunition share.
- **Magazine** (row on): ammunition only, own room per kind (`war.json magazine`), never in the network. Works fill it, squads, guns, runners and labourers draw from it.
  Brought down over `blowsAt` full (not taken down): a blast a tick later (`MagazineBlast`, kg 60, vs buildings 2), chains through other Magazines. Panel, fill bar, "Empty",
  "Magazine empty", "Carry here", letter "Ma". No ring (reach 0), no words about blowing up.
- **Deep shaft, Ploughed farm** (Improve rows on): `scorch` burns ground (farm 1, shaft 2 = twice); the shaft throws up to 12 spoil heaps behind it.
- **Extra carry weight:** bulk loads times `Raised("carry.bulk")`, worked out once a second; a labourer over the plain load is drawn with a second load on top.
- **Labourers mend:** right-click a hurt building with labourers in hand: "Mend this" (Labour Dir 0); they stand round it at `handBuild` pace and pay iron (MendBy).
- **Back to the ship:** Workers panel button (Labour Dir 4, no key): they walk to where the ship sets labourers down and are gone; beds free; nothing paid back; ship down: untied.
- **Computer player:** quarries from its mines list (Stone 2), one Magazine by the ammunition works 40 m from homes, a Goods yard when a bulk good is full (one an age past
  the first), Ploughed farms (3) and Deep shafts over mines with more than 20000 left (3), one outline at a time.
- **Models** (CPU Blender, reviewed in renders): quarry, magazine, goods_yard, deep_shaft, ploughed_farm, each with its ruin; pile_stone; goods_stone.glb; six cards.
  **Icons:** good.stone (+ small), extra_carry, order.sleep (`tools/icons/v012/v034stores.py`). GAME_BIBLE 8.44, CONTROLS 1j.1, `tools/release_needs.d/v034-stores.txt`.

## Choices (instead of asking the owner)
- Magazine blast's "by" is body 0 (Blast needs a body). Like a mine's burst it points at nobody: no sighting, no reach, no attack (Stung -1), no kills credited (Earned -1),
  no "sky" lesson (FarKilled skips it). Review fix.
- The Hive's per-ore "too far" check skips stone (it never takes it): fewer thrown-away planets.
- No "goods_frame" model: the owner said none is needed; a bigger load is the same load drawn twice.
- Mend's "Mend this" reads the war's live `builders.hurt` (0.98 when it can't), as the rules do. The Deep shaft's ore floor is `humanAi.shaftLeast` (20000, own Settings line).
- Labourers drawn with a doubled load follow the war's live carry numbers (Settings changes), not the data file.

## Other tracks' files touched (minimal hunks)
- `War/BattleSim.War.cs` (sky): one line, `Stock(ship, Stone, start.stone)`; the contract added the field but not the stocking.
- `War/BattleSim.War.View.cs` (hive): `GoodNames` + "Stone"; CopyStocks counts a Magazine's ammunition; ShowWar fills a Magazine's picture by its rooms.
- `War/BattleSim.War.HumanPlan.cs` (nobody's): HumanMines takes each good's mine kind (`MineFor`: the quarry on stone).
- Review fix, one-token hunks: `Battle/BattleSim.Fight.cs` (sky; lines 293, 302), `War/BattleSim.War.Lych.cs` (370, 371), `War/BattleSim.War.Mourner.cs` (thatch; 404, FarKilled; sky's
  one line there is 399, clear of it): `MineBlast` becomes `MineBlast or MagazineBlast`, and a Magazine's kills earn nobody. If a join conflicts, keep both.
- `Places/OreYard.cs`: `PlacingDigs` (only the fields the row digs). `Play/CommandsLabour.cs`: `BackToShip`. `tools/blender/war/build_homes.py`, `build_goods.py`: stone.
- Hand's files with the contract's named lines: WarBar, PlayPart, CommandsIntent, CommandPanel, WarLabels, interface.json ("Stone" on the top bar), CostCard.

## View border lines
- None added. Read only: `BuildingInfo.Digs` (WarLook letter, OreYard), `Cost.Stone`. No ONLINE.md change: everything rides on the contract's protocol 5 (Labour Dir 4, Cost.Stone, scoops as ground records, the blast as a Blast happening).

## For the joiner and lead
- Stone fields are now in the map maker's "ore that nobody can reach" refusal, which never gives way (MostLayouts 3000, then "No planet can be made"). Stone fields are placed by the
  same rules as iron, coal and copper (off rivers, lakes and passes, on flat ground) and add about a seventh more fields, so no new risk is expected; the crash check must still start
  new wars on Small, Standard and Vast. Its own "more stone is too far" refusal gives way like copper's.
- `Play/CommandsIntent.cs:104` (not this track's) still writes 0.98 for the commander's "Mend this"; the same live `builders.hurt` would fit there.
- Join first (contract order). Remake the icon sheet after the last join (`python tools/icons/make_icons.py`); cards are in `assets/ui/cards`.
- Crash check items for this track: a new war on Small, Standard and Vast finishes the New War page (stone fields placed); a quarry cutting its pit; a Magazine falling full
  (blast next tick); a Goods yard Improve; labourers sent to mend and back to the ship; save, load.
