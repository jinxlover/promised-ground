# v011b-supply: hauling and the supply panels (tutorial-run notes 21, 27, 29, 30, 34)

Branch `track/v011b-supply`, worktree `E:/Dirtside-data/wt/v011b-supply`, cut from v011b (c6cb8b4). Done.

## The cause (notes 27, 29, 34)
Two faults in `PlanHauls` (`BattleSim.War.Haul.cs`):
1. **Ore homeward could end in a supply depot.** A mine's load went to "the nearest store nearer the ship with room", and a supply depot's 200 goods room counted. The starter depot sat between the coal mine and the ship, so two of the three trucks hauled coal into it until it was full, and every other route waited for a truck.
2. **A furnace's iron went home before a works got it.** The makers loop made the furnace's "iron to the ship" job before the ammunition works' "iron from the furnace" job, both at the same priority, so the ship job took the iron and the works' route read "nothing to bring". The ship keeps 100 iron for building, so the works was never fed from there either.

## What was done
- Homeward ore, coal and food go only to the ship (or a works that wants them nearer). Never into a supply depot by truck; belts may still leave goods there (its goods room), and trucks take those out as before.
- Works' inputs are planned first and go before everything else (after the player's First); what a maker made goes to the ship only after what other works were promised of it (`Promised`).
- Starter kit (`BattleSim.War.cs StarterKit/KitOne`): the supply depot is placed last, 22-50 m from the ammunition works (falls back to anywhere in the ring). The works lands with 40 iron and 40 coal, the hand furnace with 10 coal. New numbers `war.json starterKit.worksIron`, `worksCoal`, `furnaceCoal`, each with a `settings.json` line. The kit's layout differs from v0.1.1 (the depot now comes after the works).
- Note 21: the supply depot's panel names each line ("Ammunition 0 / 200", "Shells 12 / 200"; `Ui.Holding` takes an optional name). Its hover label lists only what it holds (no zeros, no "+N"), says "Empty" in red when it holds nothing, and "Open" is gone.
- Note 30: the Supply panel is now: trucks and workers on one line, One more truck, "First: X" only when set, "Running low: coal, iron" only when something runs out within 5 minutes, and only the routes that are held up or cut ("Mine to the ship: every truck is busy"). The per-good stock lines and the "on its way / nothing to bring" lines are gone.
- Docs: patch notes (starter kit, works fed first, Supply and depot panels) and the HOW TO PLAY line on the Supply panel.

## Crash checks (`python tools/run.py --max 3`)
- New `Dirtside.Sim.Tests.V011bSupplyTests` (2): the starter kit puts ammunition in its supply depot within 3 game minutes (106 s) and no ore goes into it; with the kit landing empty, the furnace's iron sets off for the works. A laid-out tutorial base: no coal into the supply depot, the furnace's iron goes to the works and not home first. **Seen failing:** before the fix ("no ammunition reached the supply depot", works "Waiting for iron and coal"); with the old `Haul.cs` ("trucks carried coal into the supply depot: 150"); with the kit stock at 0 ("Waiting for iron").
- New `Dirtside.Tests.V011bSupplyPanelTests` (1): depot panel lines named, label lists only what it holds, Supply panel at most 4 lines. **Seen failing** with the old `WarPanels.cs` and `WarLabels.cs` (the lines read "Rounds 0 / 200").
- Passed: Sim `WarSupplyTests`, `B5SupplyTests`, `V011CrateTests`, `V011CrashTests`, `V011OwedRulesTests`, `B4OreFurnaceTests`, `ChangeTests`; window `B5PanelTests`, `V011CardTests`, `B5ContractsTests`, `V011TutorialTests`, `B5TutorialTests`.
- `dotnet build Dirtside.sln -c Release --no-incremental`: 0 errors, 49 warnings (as before; none new).

## Joint files
`View.cs`: untouched. `Ui.cs`: `Holding(..., string? name = null)` added at the end of its parameters.

## Left for others
- Note 25 (the depot panel stays open after selecting Engineers) is selection, not hauling: not touched here.

## Review (6 Dec 2026)
- Notes 21, 27, 29, 30, 34 checked against the code: all fixed in full. Ore never goes into a supply depot by truck (the only `depot` kind is the supply depot); works' inputs are planned and sent before goods go home; `Promised` stops a maker's output going home when a works was promised it; the kit's depot stands by the works and the kit lands stocked (numbers in `war.json`, each with a settings line). Supply panel lines always carry a reason (held up: "Every truck is busy" / "Waiting for workers"; cut: "A truck was lost here"), so no empty "X to Y:" line.
- No crash risks or per-tick allocation found (`Promised` is a loop over the planned jobs, once a second).
- Fixed in review (docs only): the patch note on hauling lost its "(before, ...)" explanation; `docs/BUILD011_TRY.md` and `docs/LOOP.md` still described the old Supply panel ("... carrying", "who carries what"), now say it shows only held-up routes.
- Check: `V011bSupplyTests` passed once (`--max 3`). No code changed in review, so nothing else rerun.
- Note 25 stays with the selection track.
