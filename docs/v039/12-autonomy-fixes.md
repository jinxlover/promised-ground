# v0.3.9 prep, part 12: troops that look after themselves (Q6 gaps, Q5 bugs)

Read-only research, 11 Dec 2026. Paths are under `src/Dirtside.Sim/` unless said. Spec = the owner's answers in `00-pillar-grill.md`.
Q6 ("BIG YES"): troops failing to look after themselves are bugs, allowed in a fixes-only update. New order kinds wait for the owner.

| # | Gap | Verdict |
|---|---|---|
| 1 | Squads outside the base ignore bugs they see past their opening range | **Fix** |
| 2 | A gun pit drops its own targeting for good after one Fire order | **Fix** |
| 3 | Repair depot: nothing drives there; bible and code disagree; a dead setting | **Fix** (it overrides a 7 Dec line, see 3) |
| 4 | Squads don't man an empty bunker beside them (PLAN item 27, Q14) | **Fix** (Q14 is the owner's go) |
| 5 | Medic route: a 60 m reach, and nobody is carried when there is no hospital | **Fix** |
| 6 | Ammo crates need a hand | **Fix** for the automatic fetch; the Re-arm stance is a **new order: needs the owner** |
| 7 | Digging in | **No change.** The owner ruled on 6 Dec that troops don't dig by themselves |
| 8 | Bugs: the bug player's Hive and the nests it orders lose their reflexes (Q5) | **Fix** |

---

## 1. Squads outside the base ignore bugs they can see

**What exists.** Opening range is `OpensFrom` (`War/BattleSim.War.Steady.cs:28`): fireFrom 85 m (`data/battle/tactics.json:18`) x steady 1.1 to 0.6 (`data/battle/war.json:149`). That is 94 m for a green squad and 51 m for a veteran one. Sight is 150 m (`data/battle/bodies.json:7`), and so is rifle range (`data/battle/weapons.json:3`).
Only one thing sends an idle squad toward bugs it can't reach: base defence (`DefendTick`, `War/BattleSim.War.Defend.cs:26-50`). It takes only bugs inside our influence (`Defend.cs:33`, `:35`), or bugs that just struck one of ours (`:29`).
So a veteran squad put 300 m outside the base watches bugs from 51 to 150 m away and does nothing until they come in. The sergeant follows a bug only when the player right-clicked it (`War/BattleSim.War.Sergeant.cs:127-131`).

**What the answers require.** Q6 names "ignoring bugs they can see". Q14 says they otherwise stay where they were put, and Q13 says they come back to their spot.

**Design: sightings join base defence, on a leash.** All of it goes in `DefendTick`, once a second, on one thread.
- After `Defend.cs:35`, each squad that passes `MayDefend` (`:67`) and `FreeToDefend` (`:54`) and has nothing in its opening range (`q.Crowd == 0`, `!AnyAiming(q)`) looks at its own `q.Seen` list. It skips bugs that are aloft (Mourners) and bugs inside influence, which are already handled.
- Its nearest seen bug becomes an intruder that **only this squad may take**. Add `_intruderOwn[MostIntruders]`, pre-sized like `_intruders` (`Defend.cs:15`). The assignment loop (`:39-48`) gives an owned intruder to its owner only, so squads up to 250 m away (defendReach) are never pulled out of the base for it.
- `Defend()` (`:74-89`) already moves the squad up to just short of its opening range, then walks it back to `DefendX/DefendZ` after defendBack (20 s) of quiet. That return is Q13's "back to the line".
- **Leash:** skip if the spot it would move to (`go`, `:86`) lies more than `selfCare.seenLeash` (first number **60 m**) from where it stood (`DefendX/Z` while defending, else its middle).
- **Not into a crowd:** skip if the sighting holds more than `selfCare.seenPer` (first number **1.5**) bugs per able man. The sergeant already reports what it sees.
- **Untouched:** Hold (H, `q.Holds`), hold fire, patrols, queues, bands that aren't headed, dug-in squads at a live front, and the AI commander's squads. All of these are already excluded by `MayDefend` and `FreeToDefend`.

**Cost.** Once a second, at most Infantry (128 or fewer) x SeenN (64 or fewer, `Battle/State.cs:178`) distance checks, so about 8k float operations a second at most. Nothing per tick, nothing allocated.
**Risk.** Squads step up to 60 m off their spot. That is the point, and the leash bounds it. Bugs that bait from the edge of sight can pull a squad forward and back. defendBack and the leash stop it from creeping further.

## 2. A gun pit loses its own targeting after one Fire order

**What exists.** There are two batteries, howitzers and mortars, covering every tube (`Battle/BattleSim.Fires.cs:18-22`).
- A Fire, Smoke, Walk or Hold-line order calls `Take(y)`, which sets `y.Player = true` (`Fires.cs:33`, `:45`; `War/BattleSim.War.Guns032.cs:42`, `:178`).
- The guns' own targeting skips any battery with `Player` set (`Battle/BattleSim.Squads.cs:317`). Only `OrderKind.Auto` clears it (`Fires.cs:41`).
- The window sends Auto back only for guns the player had **not** selected (`src/Dirtside/Play/Commands.cs:376-380`, `:388`).
- In a war, Ctrl+U skips guns ("Guns stay yours", `src/Dirtside/Play/CommandsAide.cs:26`, `:37`).
- **Result:** select a gun pit, fire once, and every howitzer on the map stays silent ("Ready", `Battle/BattleSim.Orders.cs:182`) for the rest of the war.

**What the answers require.** Q6 names this one. CONTROLS.md:27 keeps the one rule that applies: after **Hold**, guns "finish this shoot, then start none by themselves".

**Design.**
- Add `public bool Kept;` to `Battery` (`Battle/State.cs:298-308`). It is saved.
- Stop, Hold and Cease (`Fires.cs:39-40`) set `Kept = true`. Fire, Smoke, Walk and Hold-line set `Kept = false`, and so does Auto.
- In `Batteries()`, where a shoot ends (`Fires.cs:126`, after `FireEnded(y)`): if `!y.Kept && y.Mode == 0 && !y.HasHold`, set `y.Player = false`. The guns go back to finding their own targets, safety checks included (`Squads.cs:322`).
- A laid Hold line keeps them, as now. An "until stopped" shoot never ends by itself, so it stays the player's until Stop.
- Queued fires in the window still go first: `Firing(group).Busy` is false while not firing, so `Return()` gives them at once (`Commands.cs:377`).
- `_lent` (`Commands.cs:379`) becomes unneeded but harmless; leave it.

**Cost.** One bool test when a shoot ends. **Risk.** A player who wanted the guns quiet to save shells must press Stop or Hold fire. Say so in the patch notes.

## 3. Repair depot: the contradiction and the fix

**What exists.**
- GAME_BIBLE.md:789 says "hurt idle trucks drive there by themselves".
- `War/BattleSim.War.RepairDepot.cs:5` and `:15` say "nothing drives here by itself; the player parks a vehicle in reach".
- The self-driving was removed together with truck hauling (v0.1.2 economy W1, `docs/reports/v012-economy.md:24`). The owner's line then was that the transport goes "only where the player sends it" (`War/BattleSim.War.TruckOrders.cs:6`).
- The number lives on with nothing behind it. `repairDepot.driveBelow` 0.5 is in `data/battle/war.json:194`, read into `RepairDepotData` (`War/Build5Data.cs:35`), and shown on the settings page (`data/battle/settings.json:696`), but **no code reads it**. That is a setting that does nothing.
- There is a precedent: the Sower already drives itself to rockets when under half and not told Hold (`War/BattleSim.War.Armed.cs:110-115`).

**What the answers require.** Q6 lists "the repair depot driving" as logistics needing a hand. It is newer than the 7 Dec line, so the contract should say plainly that it overrides that line for mending only. The transport still never hauls.

**Design**, in `StepRepairDepots` (once a second, one thread):
- **Who goes:** a vehicle of ours goes when its health is below `driveBelow` of full, or a part is badly hurt (`PartsHurt`, `RepairDepot.cs:25`). It must also be:
  - parked, with its order finished;
  - not told Hold (H);
  - not driven by hand (`Steered`);
  - empty, with no squad aboard (`Rides[t].Lift == None`);
  - calm: no bug within `repairDepot.calm` (first number **80 m**).
- **Where to:** the nearest standing repair depot within `repairDepot.callReach` (first number **600 m**). It drives to the bay front the way the Sower does (`Armed.cs:114`).
- **Remembering the spot:** where it stood goes in `_mendHomeX/_mendHomeZ/_mendGoing[TruckSlots]`. These are fixed arrays (TruckSlots is 80, `War/BattleSim.War.cs:145`), saved.
- **Coming back:** once whole, it drives back to that spot (Q13).
- **Orders win:** any player order to it clears the errand (`TruckOrder` and `VehicleOrder`, `TruckOrders.cs:31`, `:53`). The Sower's own rocket errand comes first.
- **Words:** "Off to the repair depot" (already written, `docs/reports/v011-text-before-after.md:354`).
- **Docs:** reword GAME_BIBLE:789 to "hurt idle vehicles", fix the comment at `RepairDepot.cs:5`, and change the settings line to "Damaged vehicles drive there below".

**Cost.** Once a second: 80 slots x depots (a handful). **Risk.** A hurt Ox leaves the line it was parked on. Hold (H) keeps it, and that goes in the patch notes.

## 4. Squads don't fill the bunker beside them (PLAN.md:42 item 27, Q14)

**What exists.** Entering a bunker by themselves is step 1 of idle cover (`War/BattleSim.War.Cover.cs:133-137`). It works only when **quiet**: `IdleNow` refuses any squad that sees a bug (`Cover.cs:95`, `q.SeenN > 0`). It also waits idleWait (6 s), looks only every 20 s, reaches only 25 m (`data/battle/weapons.json:19`), and stays inside the sergeant's 35 m area. A band never goes in (`Cover.cs:166`). Arriving squads settle beside the bunker, not in it.
Q14 turns the trigger round: man an empty bunker, wall or post **only when bugs come near**, and otherwise stay where put. This replaces the 9 Dec v0.3.1 answer ("waiting squads may enter a bunker by themselves").

**Design: `ManDefences(q)`**, spread like idle cover (each squad once a second, `Cover.cs:87`), one thread.
- **Who:** an idle squad (order Hold, not told Hold (H), not in a building or on a truck, no queue, no patrol). It must see a bug within `selfCare.manNear` (first number **100 m**) or have been struck in the last defendAlarm seconds.
- **Bunker:** the nearest standing bunker of ours that is **empty** (no man inside, `s.Held == 0`), within `selfCare.manReach` (first number **40 m**), not in gas, and that `CanEnter` accepts. The squad goes in with the same order a player gives (`Enter(q, Move What 2)`, `Cover.cs:137`).
- **Wall:** if no bunker qualifies, the nearest wall stretch within manReach that has none of ours on its step. The squad goes up on the step (`WallStep`, `Cover.cs:150`).
- **Calm again:** where it stood is saved in `q.Manned, q.ManX, q.ManZ` (saved). After defendBack seconds with no bug seen, a Move back takes them out of the door (`War/BattleSim.War.Garrison.cs:10`).
- **Remove step 1 from quiet idle cover.** Q14 says "otherwise they stay where they were put". Step 2, settling into nearby trenches when quiet, stays.
- **Posts** (gun nests, Sky guns) have their own crews (`War/BattleSim.War.Posts.cs:20-21`), and a dead crew is replaced by an order (`War/BattleSim.War.Recrew.cs:5`). Infantry mounting a post is Q4's new "mount" order: **that is another part.** Once it exists, this same trigger calls it.
- **Bands:** a band stays together, as now. That is an open point for the Q9 merge part.

**Cost.** Each squad is checked once a second. The trigger check is the min of SeenAt (64 or fewer). The building scan, an **index loop** over `w.Buildings` (never foreach), runs only when bugs are near.

## 5. The medic route

**What exists.** Medics fetch the heavy wounded and the gassed by themselves (`War/BattleSim.War.Medics.cs:5-12`). Two holes:
- A man more than `medics.reach` (60 m, `data/battle/war.json:156`) from every medic is never fetched (`Medics.cs:83`). A squad that moves on leaves its wounded to bleed out over heavyBleed (600 s).
- With no hospital standing, nobody is carried at all (`Medics.cs:13`, `WardFor`, `:88-93`). Q10, the rout part, sends broken men to the ship when there is no hospital.

**Design.**
- `WardFor` falls back to the ship's door, with a cot count of `medics.shipBeds` (first number **12**, settings line), healed as in a ward.
- Raise `medics.reach` to **150 m** (data only). The calm rule stays: medics fetch only when no bug is within 80 m.

**Cost.** None new. It is already once a second, one thread.

## 6. Ammo crates

**What exists.** Runners refill squads and crates from stores within supply.fetch (250 m) by themselves (`War/BattleSim.War.Supply.cs:235`, `docs/LOOP.md:10`). Getting a crate to the line only happens when ordered (`War/BattleSim.War.Crates.cs:21-26`, "A fetch starts only when ordered"; the owner on 6 Dec). DESIGN.md:137 planned "Re-arm: by themselves, only by a safe route".

**Design (fix).** Once a second in `StepLifts`'s planning, a squad gets a crate by itself when all of these hold:
- it is where it was sent and calm;
- its ammo is below `supply.crateBelow` (first number **0.35**);
- there is no store with ammo within supply.fetch;
- a supply depot lies within `supply.crateFrom` (first number **600 m**);
- `InDanger` is false at the depot and at the midpoint, which is the "safe route".

It then runs the same lift as Get crate, and the team unloads where the squad stands. When there is no safe route, the sergeant says "No safe way to ammo". This overrides the 6 Dec line; the contract must name that.
**Needs the owner:** the Re-arm stance itself (DESIGN.md:137), as a switch per squad, is a new order kind.

## 7. Digging in

Keep the owner's ruling of 6 Dec: nobody digs by himself (`War/BattleSim.War.DigIn.cs:6`). Squads already move into existing trenches when idle (`Cover.cs:139-163`). **No change.**

## 8. The bugs (Q5): what stays automatic for the bug player

**What exists.**
- An order from the person holds the nest (`War/BattleSim.War.BugHand.cs:9`, `Take` at `:99-102`, `HiveMind.Held`, `War/HiveState.cs:192-194`).
- `SwarmLeaves` (`BugHand.cs:26`) then switches off its reflexes:
  - answering a sting (`War/BattleSim.War.Hive.cs:23`);
  - going home when its place is lost (`War/BattleSim.War.HiveGrow.cs:49`);
  - regroup (`War/BattleSim.War.Regroup.cs:98`);
  - patrol (`War/BattleSim.War.Patrol.cs:47`).
- Only Auto gives it back (`BugHand.cs:105-110`).
- The place-defence reflex (`Defend`, `War/BattleSim.War.HiveWar.cs:60-72`) runs only inside `MakeWar` and the opening. Both are off when the Hive is person-minded (`Hive.cs:48`, `War/BattleSim.War.HiveOpen.cs:164`), so for the bug player no nest ever turns out to defend a place by itself.

**What Q5 requires.** The person steers what the Hive grows and where it pushes, never single bugs. The reflexes keep working.

**Design.**
- **a. Held nests answer stings, then carry on** (the bug side of Q12 option 2 and Q11).
  - Store the person's last order: `HiveMind.HeldOrder[]`, sized in SizeMind and saved, set where `GiveNest` (`War/BattleSim.War.HiveDig.cs:419`) takes it.
  - In `Stung` (`Hive.cs:23`), a held nest stung from near answers like an unheld one, unless its order was a forced charge (double right-click, `BugHand.cs:47`) or it is already on an Attack.
  - Once a second, a held nest that answered and has had no sting for `bugPlayer.answerCalm` (first number **15 s**) gets `HeldOrder` again.
- **b. Place defence for the bug player.** When `PersonBugs`, `StepHive` calls `Defend()` at the hive.think rate (beside `Hive.cs:48`). In `HiveWar.cs:70`, `Free()` (`:56`) also requires `!SwarmLeaves(h)`, so only unheld nests at home turn out. They go home after a quiet minute (`:66`).
- **Stays the person's:** attacks, probes, scouts, growing, founding, digging and Learn (`MakeWar`, `HiveWar.cs:41-45`). The developer's "Command the bugs" cheat is unchanged.

**Cost.** (a) An event check inside `Stung`, plus a once-a-second pass over nests (a few hundred). (b) `Defend` is the computer Hive's existing cost, at the think rate.
**Risk.** A nest the person sent past the line turns to fight on the way. That is intended (Q11), and a double right-click exempts it.

---

**Rules kept.**
- Every new number goes in `data/` with a settings.json line (first numbers, never tuned).
- No toggles, sounds, renderer or shader work, and no AI-commander work.
- No allocation per tick, and index loops over `w.Buildings`.
- Saved fields are saved; no save compatibility is promised.
- One crash check after the join. `View.cs` is untouched.

## Checked

Independent check, 11 Dec 2026, read-only, against main at ad4d9cfa. I opened every file:line cited above. **Verdict: sound on the facts. Change seven things before it goes into the contract.** Two of the sections (4 and part of 5) repeat designs already in parts 10 and 11.

**Cites confirmed.**
- Fire range numbers: `Steady.cs:28`, `tactics.json:18`, `war.json:149` (green 94 m, veteran 51 m). Sight 150 is `bodies.json:7`, and rifle range 150 is `weapons.json:3`.
- Base defence code: `Defend.cs` 26-50, 54, 67 and 74-89.
- Guns: `Fires.cs` 31-41 and 126, `Squads.cs:317` and `:322`, `Guns032.cs` 42 and 178, `Orders.cs:182`, `State.cs:298-308`, `Commands.cs:376-389`, `CommandsAide.cs` 26 and 37.
- Repair depot: `RepairDepot.cs` 5 and 15, `GAME_BIBLE.md:789`, `war.json:193-194`, `settings.json:696`, `Build5Data.cs:35`. Nothing in the code reads DriveBelow. Also `Armed.cs:110-115` and `v012-economy.md:24`.
- Idle cover and garrisons: `Cover.cs` 95 and 133-137, `weapons.json:19`, `Garrison.cs:10`, `Posts.cs:20-21`, `Recrew.cs:5`, `DigIn.cs:6`, `Crates.cs:21-26`, `DESIGN.md:137`.
- Bugs: `BugHand.cs` 9, 26, 47 and 99-110, `HiveState.cs:192-194`, `Hive.cs` 23 and 48, `HiveGrow.cs:49`, `Regroup.cs:98`, `HiveWar.cs:41-72`, `HiveOpen.cs:164`, `HiveDig.cs:419`.

**Small line slips (no effect on the design).**
- The medic reach test is `Medics.cs:78`, not :83. `WardFor` starts at `:83`, not :88. The "No hospital: they lie where they fell" line is `:10-11`, not :13.
- `VehicleOrder` is `TruckOrders.cs:54`.
- The 9 Dec v0.3.1 bunker answer quoted in 4 is not in `docs/`. The code calls it "the owner (01 Q2)" (`Cover.cs:135`).

**Corrections.**
1. **Section 1: the 60 m leash is too short.** It does not close the gap it names. `Defend()` stops `near` short of the bug: 45 m for a green squad, 31 m for a veteran (`Defend.cs:83`). So 60 m reaches bugs only up to about 105 m (green) or 90 m (veteran), and bugs from there out to 150 m are still ignored. A green squad gains only 94 to 105 m. Plain reading of "ignoring bugs they can see": set the first number to cover sight, `seenLeash` **110 m** (150 - 45 + a margin), and state the reach this gives in the contract.
   It also needs an order with part 11. Part 11 section 3.4 runs `ManTick` at phase 14, after `DefendTick` (13), and says "defences come before going out after intruders". If sightings go into `DefendTick`, a squad given an attack-move at 13 is no longer idle at 14, so Q14 manning never happens. Fix: an owned sighting skips any squad that has an empty defence within part 11's `intent.manReach`.
   Owned intruders must also skip `Intruder()`'s 25 m merge (`Defend.cs:61-64`), or they fold into a base intruder that any squad may take.
   Q13 is fine: part 11 section 3.3 remembers only `_byHand` orders, and `DefendOrder` is not by hand.
2. **Section 2: Stop must not keep the guns.** CONTROLS.md:26-27 says only **Hold** (and Hold fire, F, which the guns get as `OrderKind.Hold`, `CommandPanel.cs:348`) means "start none by themselves". Stop only means "stop firing at once".
   Set `Kept = true` on Hold and Cease only. Stop sets `Kept = false` and `Player = false` at once, so the guns go back to their own targeting.
   Without that, a player who once pressed Hold or laid a Hold line has no way to give the guns their targeting back except firing another mission. Ctrl+U skips guns (`CommandsAide.cs:26`). Say this in the patch notes.
3. **Section 3: "parked, with its order finished" is not defined.**
   - `TruckOrder` sets `_truckHeld` and it stays set: the vehicle "waits on the player's word" (`TruckOrders.cs:9`, `:31-39`). Choose one: either a vehicle with `TruckHeld` set never goes, or the errand clears it. State which.
   - Leave the CX-12 transport out. Its rule "goes only where the player sends it" (`v012-economy.md:26`) is separate from hauling.
   - Each vehicle kind drives by its own code: Sower `Armed.cs`, Ox `Tank.cs`, howitzer tank `GunTank.cs`, Plough and Thatch. So send it the way the player's wrench click does (`CommandsIntent.cs:95`, `Want.Wrench`, "Off to the repair depot", `:249`), as one order through the sim, flagged as not by hand. Don't use the Sower's private `Drive()`.
   - New code in `StepRepairDepots` must not add to `w.Buildings`. The existing `foreach` (`RepairDepot.cs:18`) is safe only while nothing inside it builds.
4. **Section 4 repeats part 11 section 3.4 (Q14), with different numbers and a different ruling.**
   - Part 11 uses `intent.manNear` 120, `intent.manReach` 40 and `intent.manBack` 30, at phase 14. Part 12 uses `selfCare.manNear` 100, `manReach` 40 and defendBack 20, on the idle-cover stagger.
   - Part 11 asks the owner (its open question B) whether quiet idle cover should stay. Part 12 removes step 1 outright, keeps step 2, and does not notice that step 2 also puts men on **wall** steps when quiet (`Cover.cs:150-151`). That breaks its own reading of "stay where they were put".
   - **Drop section 4 here, and leave Q14 to part 11.** Carry two points over to part 11: "empty" must also skip a bunker that another squad is walking into (`q.Enter == s.Number`, `Garrison.cs:165`); `s.Held` counts only the men inside. And bands stay whole.
5. **Section 5 clashes with part 10.** Part 10 (section 3.3 step 4, and its question 3) heals routed men in a "yard" at the hospital or the ship's meeting point **without beds**, and leaves medic carries as they are (its question 1).
   - Part 12's ship ward with `shipBeds` 12 adds bed-healing at the ship for every medic carry. Nobody asked for that, and it makes a hospital optional for healing.
   - Drop the ship ward, or fold it into part 10's yard and its question 3.
   - Raising `medics.reach` from 60 to 150 changes an existing number. That is the owner's balance call, not a fix. List it as a suggestion with a question, or leave it.
6. **Section 6 reverses the owner's own 6 Dec ruling** ("A fetch starts only when ordered", `Crates.cs:21-26`; the automatic squad fetch was removed on purpose, `v012-economy.md:24`). Q6's "BIG YES" covers "logistics needing a hand", but a deliberate ruling this specific should get a one-line confirmation in the ask-now list. Do the same, more lightly, for the repair-depot drive in section 3.
   - The risk is not mentioned: the team is 4 of 9 men (`war.json:145`, crateTeam), and they can't fire, for up to 1.2 km there and back.
   - Reuse `squads.lowAmmo` 0.3 (`tactics.json:20`) instead of a new `crateBelow`.
7. **Section 8: four corrections.**
   - **Patrol:** under a person, patrol does not depend on `SwarmLeaves`. `Patrol.cs:47` runs `PersonPatrol` first; the `SwarmLeaves` test there applies only to the developer's cheat.
   - **(a) Where to store the order:** don't set `HeldOrder` in `GiveNest`. It has 12 callers, including patrol waypoints (`Patrol.cs:192-202`), `Meet.cs:24`, `Summon.cs:253` and founding (`BugHand.cs:173`). Set it only in the person's order switch (`BugHand.cs:47-49`).
   - **(b) Asleep nests:** in a person's war, nests sleep until used (`Hive.cs:46`). An asleep nest's bugs don't fight (`Bugs.cs:70`), and `Send()` (`HiveWar.cs:78`) doesn't wake them. Defence must wake a nest it sends (as `Take` does, `BugHand.cs:101`), or it walks out and doesn't fight.
   - **(b) The 6 km pull:** `Defend()` also pulls free nests up to 6 km to help the Hive (`HiveWar.cs:70`). That is a large automatic move of the person's army. Say so, or limit the person's Hive to each place's own nests (pass 0).
   - Adding `!SwarmLeaves` inside `Free()` is safe. `MakeWar` and the opening never run when `HiveMinded` (`Hive.cs:48`, `HiveOpen.cs:164`), and for the computer Hive `SwarmLeaves` is false.

**Against the owner's answers.**
- **Asked for, and present:** "ignoring bugs they can see" (1), "guns dropping their own targeting" (2), "logistics needing a hand" (3, 5, 6) and Q5 reflexes (8).
- **Added without being asked:** the ship ward and the medic reach change (5), and the seen-crowd limit (1). The crowd limit is fine as a safety rule.
- **Q6's "never returning to the line"** is part 11 section 3.3, not here. That is fine.
- **Rules:** no toggles, no new sounds, no renderer or shader work, no AI-commander work. New numbers are listed for data and settings. Costs are stated and are once a second at most.
