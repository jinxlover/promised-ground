# v0.1.4 track: storage (notes 9, 4, 7)

Branch track/v014-storage (worktree E:/Dirtside-data/wt/v014-storage), cut from v014. Status: done. Builds with no new warnings.

## Note 9: shared storage (done)
- Iron ore, iron, copper, coal, food, steel and the guns (howitzers, mortars) are one stock across the ship and every supply depot linked to it. A depot is linked when its influence circle touches the ship's or a linked depot's (chained). Worked out again only when a building of ours finishes or falls (new file `BattleSim.War.Store.cs`).
- Every good has its own room: the ship's plus one depot's per linked depot (`war.json` "storage", ship 300 / depot 200 a good, steel 100, guns 4 and 6; in the settings panel under War). One good can't fill the base. The old shared `goodsRoom` is gone.
- Labourers take mine, farm and pile goods to the nearest linked store, the ship included, while that good has room.
- Works and furnaces linked to the network draw their inputs straight from the stock and put what they make into it (iron, steel, guns). Nothing is carried to them; they still need their crew on site. One outside the network says "Not connected". Ammunition from the works is carried to the depots as before.
- A linked depot that is destroyed or cut off loses nothing: its goods go into the ship and only the room drops. Stock over the room stays until it is spent; nothing more is taken in.
- A depot that isn't linked keeps its own stock in its own room ("Not connected") and joins the shared stock when it is linked again.
- Prices, the top bar, the cost cards, "Enough", and a linked store's panel all read the same one number per good.
- "Waiting for a supply depot" shows only when that good's room is full.
- Refunds go into the stock. Anything that doesn't fit is set down as a pile for labourers.
- Ammunition and the bugs' economy are unchanged.
- **View line:** `src/Dirtside.Sim/View.cs` is not changed. `BattleSim.War.View.cs` changed: CopyStocks and CopyStore read the network. A works' panel no longer lists bulk goods it doesn't hold.
- Other files touched by one line: `BattleSim.War.cs` (Wreck keeps a linked depot's goods), `Battle/BattleData.cs` (loads "storage").

## Note 4: stuck haulers (done)
- Each carrier walks to his own spot just outside the wall facing him, spread along it (`carry.edgeGap` 1.5 m, `carry.edgeSpread` 1.3 m). This copies the bug workers' ring. He counts as there by the building's real outline, or when he is nearly there and pressed in a crowd.
- He is watched on every leg. If the way left doesn't shrink by `carry.stuckGain` (1 m) for `carry.stuckAfter` (20 s), or he finds `carry.pickupFails` (2) empty pickups, he gives the job up cleanly:
  - Bookings are freed and his load is set down as a pile.
  - That walk is shunned for `carry.shunFor` (60 s).
  - He becomes a free hand, counted idle, and planning gives him another job if there is one.
- His label reads "Stuck" while he makes no headway.

## Note 7: top bar (done)
- The Labourers count now reads "free / owned". Free is the same count the idle-worker button uses, including men who gave up a stuck job. It turns the warning colour at 0 free.
- The "Idle N" count is gone from the top bar. The next-idle-building key still works.

## Checks
- New in `V014StorageTests` (3 checks):
  - The check that one stock is kept and a lost depot loses nothing failed for real first: Wreck cleared the depot. That is fixed.
  - The "Not connected" check and the give-up check each failed once when broken on purpose.
- Old checks updated to the new rules (each run once and passing):
  - B4 furnace
  - B5 depot room
  - V011 steel
  - V011b supply (both)
  - V012 economy check 3
- V012 economy (all 7) run once and passing, including the no-allocation check.
- The full suite was not run.

## Only the owner's play can confirm
- Carriers no longer hang at the ship.
- Spots by the walls look right up close.
- The "Not connected" works and depots read clearly.
- How the per-good rooms feel (balance is the owner's).

## Questions for the owner
1. A mine or pile **outside** the network takes its goods to the nearest store of any kind, so a depot that isn't linked can fill its own stock. A mine inside the network uses only linked stores. Is that right?
2. A depot that is cut off hands what it held to the ship, since nothing is lost, and starts its own stock from empty. Should it keep what it held instead?
3. Guns are pooled with bulk goods. Gun works put guns straight into the stock, so labourers no longer carry them from the works. Is that right?
4. Works' made bulk goods (iron, steel, guns) go straight into the stock. Ammunition is still carried to the depots.

## Review (8 Dec 2026)
Checked each item against the owner's words. Notes 9, 4 and 7 do what was asked. Three defects found and fixed:
- **Labourers sent with no free hands (note 4).** A comment swallowed the "not enough free hands" check in `Send`. A gun team could leave short of men and drop the gun at once, and the walk never said it waited for hands. Fixed.
- **Refunds over the room became a pile inside the ship (note 9).** The pile lay at the ship's middle, where nobody could reach it. Now a refund over the room goes into the stock and stays until spent, as the owner said for stock over the room.
- **A depot cut off from the network also moved goods a carrier was promised.** That carrier then found nothing to pick up. Now only the unpromised goods go to the ship.
- The three V014 checks were run once after the fixes and pass. Both projects build.
- Left as they are: the dead `IdleCall` constant (harmless), and "Labourers" turns the warning colour as a whole at 0 free.
