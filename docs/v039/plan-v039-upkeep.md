# v0.3.9 plan: upkeep (T14-T16: guns, repair depot, crates, Q6)

**Read `docs/v039-contract.md` first. The owner's answers A-H win over this plan where they differ; changes made for them are marked "(owner A-H)".**

Design: `12-autonomy-fixes.md` sections 2, 3 and 6, **with every fix in its "## Checked"** (they win). Paths under `src/Dirtside.Sim/` unless said; re-check line numbers on the main after the contract. Branch `basement/v039-upkeep` from `origin/main` after the contract merged (it needs no other track). Report `docs/reports/v039-upkeep.md`, written first. Build often (Release). No tests, no game runs. Stage only your own files.

## The owner's words this serves
- Q6: "BIG YES": troops failing to look after themselves ("guns dropping their own targeting after one order, logistics needing a hand") are bugs under this pillar, allowed in fixes-only updates.
- T15 and T16 undo two earlier rulings (7 Dec: nothing drives to the repair depot by itself, `War/BattleSim.War.RepairDepot.cs:5,15`; 6 Dec: a crate fetch starts only when ordered, `War/BattleSim.War.Crates.cs:21-26`). Q6 covers them; the owner confirmed both (C: "Yes, flip both"). (owner A-H)

## Files you own
`Battle/BattleSim.Fires.cs`, `War/BattleSim.War.Guns032.cs` (the two `Take` calls, :42 and :178), `War/BattleSim.War.RepairDepot.cs`, `War/BattleSim.War.TruckOrders.cs` (read only after the critic: `TruckHeld`), `War/BattleSim.War.Crates.cs`, `War/BattleSim.War.Supply.cs`, and one word line in the vehicles' card words (`War/BattleSim.War.Drive.cs`, near :667). Field: `Battery.Kept`. Own arrays (fixed, sized `TruckSlots` = 80, `War/BattleSim.War.cs:145`; saved): `_mendGoing`, `_mendHomeX`, `_mendHomeZ`, `_mendSince` (critic); per squad `_crateSelfSaid` (`[Save.Made]`).

## T14. Guns get their own targeting back (Q6)
Today one Fire order takes the battery for good: `Take` sets `y.Player = true` (`Battle/BattleSim.Fires.cs:33,45`; `War/BattleSim.War.Guns032.cs:42,178`), the guns' own targeting skips a battery with `Player` set (`Battle/BattleSim.Squads.cs:317`), and only `OrderKind.Auto` clears it (`Battle/BattleSim.Fires.cs:41`), which the window sends only to guns not in hand (`src/Dirtside/Play/Commands.cs:376-380`).
- Fire, Smoke (:31-35), Walk and Hold line (Guns032.cs :42, :178): `y.Kept = false`.
- Hold (both lines, :39-40; F reaches the guns as `OrderKind.Hold`, `src/Dirtside/Play/CommandPanel.cs:348`) and Cease: `y.Kept = true` (CONTROLS.md:27: "Finish this shoot, then start none by themselves").
- Stop: stops at once as now, then `y.Player = false; y.Kept = false` (checked fix 2: Stop is "stop firing at once", CONTROLS.md:26; this is also the player's way to give the guns their targeting back, since Ctrl+U skips guns, `src/Dirtside/Play/CommandsAide.cs:26`).
- Auto: `y.Kept = false` (as well as what it does).
- In `Batteries()` where a shoot ends (`Battle/BattleSim.Fires.cs:126`, after `FireEnded(y)`): `if (!y.Kept && y.Mode == 0 && !y.HasHold) y.Player = false;`. The guns then find their own targets with their safety checks (`Battle/BattleSim.Squads.cs:322`). A laid Hold line keeps them; an "until stopped" shoot never ends by itself. The window's `_lent` (`src/Dirtside/Play/Commands.cs:379`) is left alone (harmless).
- Patch-notes line (the lead's): "Guns go back to their own targets after a shoot you ordered. Press Hold (H) or Hold fire (F) to keep them quiet."

## T15. Hurt idle vehicles drive to the repair depot and back (Q6)
In `StepRepairDepots` (`War/BattleSim.War.RepairDepot.cs:13`, once a second, one thread), **after** the existing depot loop, as a separate index loop (the existing `foreach (var s in w.Buildings)`, :18, is safe only while nothing inside it builds; add nothing inside it):
- **Who goes:** a vehicle slot `t` whose body is able, ours, with `Hp < Full * repairDepot.driveBelow` or a part badly hurt (`PartsHurt(t)`, `War/BattleSim.War.Armour.cs:412`); parked (as :25, speed under 0.5 m/s) with its order finished; not told Hold; not driven by hand (`Steered`); nobody aboard (`_w.Rides[t].Lift == Lift.None`); no bug within `repairDepot.calm`; not `TruckHeld(t)` (`War/BattleSim.War.TruckOrders.cs:25`: a truck the player placed waits on the player's word; checked fix 3); not the CX-12 transport (its rule "goes only where the player sends it", `docs/reports/v012-economy.md:26`); not already in reach of a depot; the Sower's own rocket errand comes first (`War/BattleSim.War.Armed.cs:110-115`).
- **Where:** the nearest standing repair depot of ours within `repairDepot.callReach`. Send it with the very order the player's wrench click gives (`src/Dirtside/Play/CommandsIntent.cs:242`: a Move to a point 14 m round the depot) through `GiveAny` (the rules' path; `_byHand` false), so each vehicle kind drives by its own code (Sower, Ox, howitzer tank, Plough, Thatch). Never call a kind's private `Drive()`.
- **Remember:** `_mendGoing[t] = true; _mendHomeX/Z[t]` = where it stood; `_mendSince[t]` = its squad's `Since` right after the mend's own order (critic: new own array, `TruckSlots`, saved).
- **Back:** once whole (`Hp >= Full` and `!PartsHurt(t)`) and calm, a Move back to `_mendHomeX/Z[t]` the same way; `_mendGoing[t] = false`.
- **Orders win** (critic, replaces the `VehicleOrder` + `_byHand` test): each second, a vehicle with `_mendGoing` whose squad's `Since` is no longer `_mendSince[t]` was given another order by someone: `_mendGoing[t] = false`, no drive back. This catches the person's orders, the far person's, and the computer player's: the commander's orders go `GiveAide` -> `GiveSquad` (`War/BattleSim.War.Aide.cs:66`) and never pass `VehicleOrder` (`Battle/BattleSim.Orders.cs:23`), so the old wording let a mended computer-player vehicle drive back over its new orders. In the build, check that each vehicle kind's order path sets `q.Since` (`Give`, `Battle/BattleSim.Squads.cs:31`); if one does not, say so in the report and test `_mendGoing` against that kind's own order field instead.
- **Word:** the vehicle's card says "Off to the repair depot" while `_mendGoing` and away from the depot (the window already uses those words, `src/Dirtside/Play/CommandsIntent.cs:249`), one line in the vehicles' word function (`War/BattleSim.War.Drive.cs`, near :667).
- The setting `repairDepot.driveBelow` (`data/battle/war.json:194`, read into `RepairDepotData`, `War/Build5Data.cs:35`, never read by code until now) becomes real; the contract reworded its settings name. Fix the comments at `War/BattleSim.War.RepairDepot.cs:5,15`.
- Patch-notes line: "Damaged vehicles parked idle drive to a repair depot and back by themselves. Hold (H) keeps one where it is."

## T16. Squads fetch a crate themselves by a safe route (Q6; DESIGN.md:137)
`CratesSelf()`, a new method in `War/BattleSim.War.Crates.cs`, called once a second from `StepLifts` (:240, one thread, before anybody moves): `if (_tick % ISimView.TicksPerSecond == 16) CratesSelf();`.
- **Who:** `Trade.Soldiers`, `Aide == 0`, Standing > 0, `q.Order == Order.Hold` (where it was sent), `!q.Forced`, no queue, `Truck < 0`, `Enter < 0`, calm (`q.Near + q.Inside + q.Crowd == 0` and `_tick - q.Quiet` over `selfCare.handsBack`), `q.Ammo < squads.lowAmmo` (0.3, reused: checked fix 6), no lift already (`LiftOfSquad(q.I) < 0`), no store with ammunition within `supply.fetch` (`CanFetch(q)` false, `Battle/BattleSim.Squads.cs:186`: its runner can't reach one), not on an errand (`OnErrand`), not `Manning`, `LineState == 0`, `RoutLeg == 0`.
- **Where:** the nearest supply depot of ours with ammunition within `supply.crateFrom`, index loop over `w.Buildings`.
- **Safe route:** `!InDanger(depot)` and `!InDanger(midpoint)` (`Battle/BattleSim.SelfCare.cs:129`). Then the same lift as the player's Get crate: an `OrderKind.Fetch` to the depot through `GiveAny` (not by hand). When the carrying team is back within `supply.crateSetFrom` (8 m, existing, `data/battle/war.json:145`) of its squad's middle and it is calm, set it down there (the same Unload the player gives, at the squad's middle). (critic: was a hard 10 m.)
- **No safe route:** a feed line at most once a minute per squad (`_crateSelfSaid`), using the existing fetch choice and reason values (no new `Choice`/`Why`, so no wire change). The card word stays as today.
- Risk to name in the report: the team is `supply.crateTeam` (4) of 9 men, who can't fire while carrying (`data/battle/war.json:145`), for up to 1.2 km there and back. Patch-notes line: "Squads low on ammunition with no store near fetch a crate themselves, only by a safe way."
- The per-squad Re-arm switch (DESIGN.md section 4) is a new order kind: **Later**, not here.

## Data and settings
Read: `war.repairDepot` (driveBelow, calm, callReach), `war.supply` (fetch, crateFrom, crateTeam), `tactics.squads.lowAmmo`, `selfCare.handsBack`. New numbers and settings lines are the contract's.

## Docs
None in this PR (the docs PR fixed GAME_BIBLE.md:789 and DESIGN.md's Re-arm line). The report gives the three patch-notes lines above.

## The computer players
- T14 is rules for every battery; the computer player's guns also return to their own targeting after a shoot.
- T15 applies to every vehicle of ours that is idle and not on an errand, the computer player's included (its errands give orders, which clear the mend errand). No change to `War/BattleSim.War.HumanArmy.cs`.
- T16 is for the person's squads only (`Aide == 0`, not on an errand); the computer player keeps its own crate errands (`War/BattleSim.War.HumanArmy.cs:98`).
- The bugs: untouched. The AI commander: untouched (parked).

## Per-tick cost
- T14: one bool test when a shoot ends.
- T15: once a second, 80 vehicle slots, and for each hurt idle one a pass over the buildings for the nearest depot (a handful of depots).
- T16: once a second, a few compares per squad; the depot search and two danger tests only for calm squads low on ammunition.
No allocation; index loops; nothing added inside the old `foreach` over `w.Buildings`.

## What the one crash check must exercise (after the join)
A gun pit given Fire whose shoot ends (own targeting again), then Hold, then Stop; a hurt idle Ox and a Sower with a depot in reach (drive there, mend, back), one destroyed on the way; a squad low on ammunition far from a store with a depot near (fetch, carry, set down), and one whose way is in danger; save and load while a vehicle drives to the depot and while a team carries a crate.

## Done when
Release build clean; PR `REVIEW: CLEAN`; report written (with the patch-notes lines); nothing outside your files.
