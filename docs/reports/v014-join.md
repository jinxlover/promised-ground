# v0.1.4 join (storage, orders, trench, hud)

Joined into `v014` (on top of the firelight join), in order:
1. `track/v014-storage`: clean.
2. `track/v014-orders`: clean.
3. `track/v014-trench`: clean.
4. `track/v014-hud`: one conflict in `src/Dirtside.Sim/War/Planet.cs` (proving-ground map).
   - HUD counts the colonies' rich fields only (`rich`, so the new small copper field near the ship is never picked as a colony).
   - Trench reads the trench depth from the land (`earth.TrenchDepth`, from `war.json` digIn.depth) instead of the old fixed number.
   - Kept both: HUD's `rich` bound with trench's `earth.TrenchDepth`. No logic rewritten, so no checks run.

## Meeting points checked
- Trench depth: the orders track's trench filling uses only distances (lip, reach), no depth number; all sim depth reads go
  through `BattleField.TrenchDepth` / `Earth.TrenchDepth`, which the trench track sets from the data. Nothing left on 1.7 m in the sim.
- Stock totals: HUD's WarBar changes are price/time labels on cards; storage's shared stock is read through the same
  totals the bar already used. Build agrees.
- Firelight (joined earlier): shaders and report survived all four joins.

## Build
`dotnet build` of `Dirtside.sln`, Release: 0 errors.

## Questions for the owner
None from the join.
