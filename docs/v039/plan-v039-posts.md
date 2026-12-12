# v0.3.9 plan: posts (T11-T13: manning defences and seen bugs, Q4, Q14, Q6)

**Read `docs/v039-contract.md` first. The owner's answers A-H win over this plan where they differ; changes made for them are marked "(owner A-H)".**

Design: `11-intent-orders.md` section 3.4 and `12-autonomy-fixes.md` section 1, **with every fix in their "## Checked"** (they win; map 12 section 4 is dropped in favour of map 11's 3.4, with its two carried points). Paths under `src/Dirtside.Sim/` unless said; re-check line numbers on the main after the contract. Branch `basement/v039-posts` from `origin/main` **after orders has merged** (merge order). Report `docs/reports/v039-posts.md`, written first. Build often (Release). No tests, no game runs. Stage only your own files.

## The owner's words this serves
- Q4: "Right-click defences and they mount them."
- Q14: "Idle squads near an empty bunker, wall or post man it themselves, but only when bugs come near; otherwise they stay where they were put."
- Q6: "troops failing to look after themselves (standing idle under fire, ignoring bugs they can see, ...) are bugs under this pillar".

## Files you own
`War/BattleSim.War.Man.cs` (the contract made it with `ManningData`), `War/BattleSim.War.Defend.cs`, `War/BattleSim.War.Cover.cs`, `War/BattleSim.War.Nest.cs`, `War/BattleSim.War.Posts.cs`. Fields: `Squad.Manning, ManX, ManZ, ManPost`. Hooks: `ManTick`, `MountAt`, `ManWork`. Own arrays in Man.cs sized once: defences found (`_dfX`, `_dfZ`, `_dfKind`, `_dfRef`, `_dfTaken`, 128 each, `[Save.Made]`), `_manCalmAt[]`, `_manSince[]`, `_manGunner[]` (`[Save.Made]`), `_manMags[]`, `_manRounds[]` per body (saved: his rifle ammunition put aside while he works a nest gun). Read, never write: chain's `RoutLeg`, orders' `LineState`.

## T11. A rifle squad mans a crewless Gun nest (Q4 "mount"; Q14 "post")
Owner A: "Yes, one man fires it". (owner A-H)
- **Empty nest:** the building stands, its `Post` (Kind 2, `War/BattleSim.War.Posts.cs`) has no able, unbroken crew man at it, and no crew is walking out (`!p.Coming`).
- **`MountAt(q, o, ref took)`** (contract hook, first line of GiveHands for Move/Attack, not Shift; it runs only for the person's own orders or orders' back-to-the-line re-give, `_byHand || q.LineState == 3`, so chain's joins and routs, base defence and medics' moves through GiveHands never mount a nest by accident: critic): if `q.Trade == Trade.Soldiers` and the click falls on an empty Gun nest (index loop over `w.Buildings`, its footprint): `q.ManPost` = that post, then the plain move into cover round the building (`Send(q, Order.Reinforce, ...)`, as a right-click near a building does today), `_manSince[q.I] = q.Since`, `took = true`. A crewed nest: `took` stays false (a plain move, as today). A Move or Attack elsewhere: `q.ManPost = -1`.
- **`ManWork(i, ref b, q, fx, ref took)`** (contract hook in `Man()`, `Battle/BattleSim.Men.cs:44`, his own thread): only for the squad's chosen man (the first able, unbroken Gunner by slot, else the first Rifleman; worked out once a second in ManTick into `_manGunner[q.I]`). Not at the gun's place: walk there (`GoTo`), `took = true`. At it: on taking the gun put his rifle's `Mags`/`Rounds` into `_manMags[i]`/`_manRounds[i]`, give him belts from `p.Rounds` as the crew's loader does (`StepPosts`), then `NestGunner(i, ref b, q, p, fx)` (`War/BattleSim.War.Nest.cs:26`; its own thread writes only himself and the post's gun, and there is no crew gunner to share it with). Leaving (any end below): unspent belt rounds back to `p.Rounds`, his rifle ammunition back. `took = true` while he works it.
- **Ends** when the building falls, its crew is back (an able crew man at the post), the squad is given another order (`q.Since != _manSince[q.I]`, checked in ManTick), or he is down (the next man is chosen next second).
- Sky guns stay with their own crews (ask A). T (direct control) on the working man drives the man, not the gun (unchanged; say so).

## T12. Man empty defences when bugs come near (Q14)
`ManTick()` (contract hook, phase 12, one thread; before DefendTick at 13 so manning comes first: checked fix 4 of map 11).
1. **Collect** up to 128 of our standing defences, one index pass over `w.Buildings` (never foreach): bunkers and gun towers (`Purpose.Bunker`; a gun tower is a bunker row, `War/BattleSim.War.GunTower.cs:5`) with nobody of ours inside (`s.Held == 0`) that `CanEnter` accepts and that are not in gas; wall lines (`IsWallLine`, `War/BattleSim.War.Walls.cs:50`); empty Gun nests (T11). Then one pass over squads marks a bunker taken if any squad is walking into it (`q.Enter == s.Number`, `War/BattleSim.War.Garrison.cs:165`: carried point from map 12).
2. **Who mans:** `Trade.Soldiers`, `Aide == 0`, Standing > 0, band head or no band (a band goes whole, through `GiveToBand`, as `DefendOrder` does, `War/BattleSim.War.Defend.cs:95`), `q.Order == Order.Hold`, `!q.Holds`, `!q.Forced`, `QueueN == 0`, `!Patrols`, `Follows < 0`, `Truck < 0`, `Enter < 0`, `!Defending`, `!Manning`, `LineState == 0`, `RoutLeg == 0`, `!OnErrand(q.I)`, `LiftOfSquad(q.I) < 0`, not the steered squad, and **not already in a defence** (half its able men or more in a trench, on a step or in a building, counted as `FreeToDefend` does, `War/BattleSim.War.Defend.cs:56`). Hold-fire squads may man (manning is not opening fire).
3. **Bugs come near:** a seen bug (`q.Seen`, at most 64) within `manning.near` of its middle, or one of last second's intruders (`_intruders`, `War/BattleSim.War.Defend.cs:15`) within `manning.near`.
4. **Take** the nearest untaken defence within `manning.reach`: bunker or tower: `Enter(q, new Told(OrderKind.Move, q.I, s.X, s.Z, What: 2))` (as `War/BattleSim.War.Cover.cs:137`); Gun nest: as T11; wall: the nearest step point with no man of ours within `manning.wallGap` in the post grid (`PostNear`), then `Send(q, Order.Reinforce, x, z)`, and the wall net puts them on the step (`War/BattleSim.War.Cover.cs:34`). Then `Manning = true; ManX/Z` = where it stood; `_manSince[q.I] = q.Since`; mark the defence taken.
5. **Calm again:** for each Manning squad: no seen bug and no intruder within `manning.near` for `manning.back` s (`_manCalmAt`): a Move back to `ManX/Z` (out by the door, `War/BattleSim.War.Garrison.cs:10`), `Manning = false`, `ManPost = -1`. If `q.Since != _manSince[q.I]` (someone gave it another order): `Manning = false`, `ManPost = -1`, no walk back.
6. **`MayDefend`** (`War/BattleSim.War.Defend.cs:67`) returns false while `Manning`.
7. **Quiet idle cover stays as it is** (owner B: "Keep walking in anytime"): leave `IdleCover` (`War/BattleSim.War.Cover.cs:127-163`) alone; idle squads still walk into a bunker or onto a wall step with no bugs near. Manning when bugs come near is added on top. Only a squad that ManTick sent out (`Manning`) walks back after calm. (owner A-H)

## T13. Squads go for bugs they can see (Q6), in `DefendTick` (`War/BattleSim.War.Defend.cs`)
- After the intruder gathering (:35), for each squad that passes `MayDefend` and `FreeToDefend`, has nothing in its opening range (`q.Crowd == 0`, `!AnyAiming(q)`) and is not Manning: its nearest seen bug that is alive, not aloft (Mourners) and **outside** our influence becomes an intruder **owned** by this squad: `_intruderOwn[MostIntruders]` (pre-sized like `_intruders`, :15; -1 for the base's). Owned intruders are added without the 25 m merge in `Intruder()` (:61-64: checked fix 1), so they never fold into a base intruder.
- **Not into a crowd:** skip when the seen bugs within `manning.seenCrowd` (30 m) of it number more than `manning.seenPer` x Standing. (critic: the 30 m was a hard number in code; now data, contract.)
- The assignment loop (:39-48) gives an owned intruder only to its owner, and the base's intruders never to a squad already given an owned one.
- `Defend()` (:74-89) moves it to just short of its opening range as now (`near` 31-45 m, :83). **Leash:** skip when the point it would go to (`go`, :86) lies more than `manning.seenLeash` (110) from where it stood (`DefendX/Z` while defending, else its middle). With `near` 45 m (green) that reaches bugs out to about 155 m, the whole of sight (150 m, `data/battle/bodies.json:7`); state it in the report.
- It walks back after `selfCare.defendBack` s of quiet, as base defence does (:78-81). Orders' memory is untouched (`DefendOrder` is not by hand).
- Untouched, as `MayDefend`/`FreeToDefend` already exclude them: Hold (H), Hold fire, patrols, queues, band members, squads dug in at a live front, the commander's squads.

## Data and settings
Read only: `tactics.manning` (contract), `selfCare.defendBack`, `selfCare.defendReach`. Settings lines are the contract's.

## Docs
None in this PR (the docs PR did CONTROLS "Idle squads" and DESIGN's Occupy line). The report names what you built, the reach T13 gives, and anything changed from this plan and why.

## The computer players
- Manning and sightings are for the person's own squads (`Aide == 0`, not on an errand), as base defence is. The commander's squads keep filling bunkers through the commander (Build 4, CONTROLS.md "the commander fills bunkers"); `War/Commander.cs` untouched (parked).
- The computer player's errand squads are skipped (`OnErrand`), so its crates and scouting are unchanged.
- The bugs: untouched.

## Per-tick cost
- ManTick, once a second, one thread: one index pass over the buildings (a few hundred) into at most 128 defences; then only idle squads with a bug near test the defences (up to idle squads x 128 distances, usually a handful).
- Sightings, once a second inside DefendTick: up to 128 squads x 64 seen bugs distance checks (about 8k), plus the crowd count round the one bug each squad picked (another 64 each, about 8k at worst; critic: was not counted).
- The nest's working man: the nest gunner's own think (a target pick every 5 ticks), as a crew gunner today.
- IdleCover: unchanged (owner B).
No allocation (fixed arrays sized once); no foreach over `w.Buildings` in new code (the old `foreach` in IdleCover stays only where nothing inside it builds).

## What the one crash check must exercise (after the join)
Bugs coming near an idle squad beside an empty bunker, an empty wall and a crewless Gun nest (each manned, then calm, then walk back); a rifle squad right-clicked onto a crewless Gun nest, firing, then its crew coming back; the nest destroyed while manned; bugs seen 120 m outside the base by an idle squad (it goes, then back); save and load while a squad mans a bunker and while a man works a nest gun.

## Done when
Release build clean; PR `REVIEW: CLEAN`; report written; nothing outside your files except your hook bodies.
