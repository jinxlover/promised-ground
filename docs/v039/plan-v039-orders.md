# v0.3.9 plan: orders (T05-T10: orders as intent, Q4, Q11, Q12, Q13)

**Read `docs/v039-contract.md` first. The owner's answers A-H win over this plan where they differ; changes made for them are marked "(owner A-H)".**

Design: `11-intent-orders.md` section 3, **with every fix in its "## Checked"** (they win). Paths under `src/Dirtside.Sim/` unless said; re-check line numbers on the main after the contract. Branch `basement/v039-orders` from `origin/main` **after chain has merged** (merge order). Report `docs/reports/v039-orders.md`, written first. Build often (Release). No tests, no game runs. Stage only your own files.

## The owner's words this serves
- Q4: "Right-click a building and they enter it. Right-click defences and they mount them. Right-click an area and they head that way, attacking enemies that get between them and the objective, then carrying on."
- Q11: "**Double right-click** means move and don't stop (no held key)." (The owner: "yes but Double click means dont stop not a held key".)
- Q12: "They don't open fire, but once attacked they fight freely until it is calm, then go quiet again (option 2)."
- Q13: "After a squad falls back on its own (hopeless spot, nerve), it remembers the player's last order. When rallied and calm, it goes back to carry it out; if its spot is lost, it waits nearby."

## Files you own
`War/BattleSim.War.Intent.cs` (the contract made it with `IntentData`); `Battle/BattleSim.Squads.cs` Assign (:136-200; the lines changed are :167-177); `Battle/BattleSim.Hands.cs` HoldsFire (:26); `Battle/BattleSim.Fight.cs` HurtPerson only (:125-134); `War/BattleSim.War.Steady.cs` **OpensFrom only** (:28); `Battle/BattleSim.Men.cs` **Look only** (:98-118); `Battle/BattleSim.Orders.cs` **CopyGroups' Suspended argument only**; `Battle/BattleSim.Bands.cs` **BandInfo (:182) and LineUp (:220-260) only**; `src/Dirtside/Play/CommandsIntent.cs`; `src/Dirtside/Play/CommandsOrders.cs`. Fields: `Squad.HurtAt, LineState, HasLast, LastOrder`. Hooks: `SquadIntent`, `IntentTold`, `IntentWord`, `FellBackAlone`, `BackToLine`, `MenMerged`. Your own arrays in Intent.cs, sized once to `Infantry`: `_pushFor`, `_pushSeen`, `_provokedAt`, `_lineCalmAt` (`[Save.Made]`), `_patrolAX`, `_patrolAZ` (saved).

## T05. Double right-click on a building is forced (Q11)
`src/Dirtside/Play/CommandsIntent.cs:226` `GoIn`: add `Force: _force` to the Move it gives. Then `q.Forced = o.Force` (`Battle/BattleSim.Hands.cs:32`) holds for Enter, and the Warren-wall breach (`War/BattleSim.War.Clear.cs:55` needs `o.Force`) works from the mouse as `docs/CONTROLS.md:274` says. A fix under Q6/Q11.

## T06. Several squads mount a wall (Q4)
`LineUp` (`Battle/BattleSim.Bands.cs:210-250`; the trench test is :233) keeps the plain click for every squad only near a trench (`TrenchNear`, which reads `_netKind`, Trench outside `TrenchPosts`, `War/BattleSim.War.Cover.cs:15-20,31-35`). Add a wall test beside the trench one: `_netKind = Wall` around a `TrenchNear` call at the click (restore it after, try/finally as Cover.cs does). (critic: `TrenchNear` lives in posts' file `War/BattleSim.War.Cover.cs` and `_netKind` in `War/BattleSim.War.FillTrench.cs:26`; orders only calls the one and sets the other around its own call, and edits neither file. LineUp runs from the window between steps, `src/Dirtside/Play/PlayPart.cs:17`, `src/Dirtside/Play/Commands.cs:283`, so the field is not raced.) and treat a hit like `trench` (each squad keeps the plain click and goes up on the step, `War/BattleSim.War.Cover.cs:34`). In the build, read how `LayTrenchShared` shares a trench between squads and make the wall share the same way so two squads don't take the same step places. One squad already works (`Battle/BattleSim.Hands.cs:158,162`).

## T07. Fight through (Q4 "right-click an area")
- `SquadIntent(q)` (contract hook in ThinkSquad, its own thread, every 5 ticks) calls `PushCheck(q)` when `q.Order == Order.Reinforce`, `!q.Forced`, `q.Enter < 0`, `q.Truck < 0`, `q.Follows < 0`, `!HoldsFire(q)`. A seen bug (`q.Seen[0..SeenN)`, at most 64, `Battle/State.cs:178`) is "in the way" when alive, not aloft, its distance along the line from the squad's middle to `(q.GoX, q.GoZ)` lies in `[-intent.behind, min(length, OpensFrom(q))]`, and it is within `intent.lane` of that line. A man of it hurt by a bug within the last `intent.clearFor` seconds (`q.HurtAt`, T09) counts too. (critic: was "struck in the last 2 s" from `q.StruckAt`, a hard number in code; now a data number and orders' own field.) If so: `_pushFor[q.I] = q.Since; _pushSeen[q.I] = (int)_tick`.
- `Pushing(q)` = `_pushFor[q.I] == q.Since && _tick - _pushSeen[q.I] < intent.clearFor * TPS`.
- `Assign` (`Battle/BattleSim.Squads.cs:169,177`): `t.Duty = q.Order == Order.Counter || Pushing(q) ? Duty.Go : Duty.Fast`. And the quick-move clause at :167 (`q.Player && q.Quick && q.Inside == 0 && ...`) gets `&& !Pushing(q)`, so a pushing squad bounds when `Bounding` says so (checked fact: a plain move sets `q.Quick` and never bounds otherwise). They walk, stop to shoot at 45 m (`Battle/BattleSim.Men.cs:52`), and run on 3 s after the way is clear. The order stays a Move: queue, Shift, ghosts and card unchanged except the word.
- **Not built** (not asked, checked item 7): a pushing squad does **not** become free to fall back by itself; `Battle/BattleSim.SelfCare.cs:254,317` are untouched.
- `IntentWord`: "Fighting through" while `Pushing(q)`.

## T08. Double right-click on the same spot (Q11)
`src/Dirtside/Play/CommandsOrders.cs:190`: `var again = _now - _rightAt < ForceWindow(c) && Vector2.Distance(input.Mouse, _rightPos) <= ForcePixels(c); _rightAt = _now; _rightPos = input.Mouse;` with a new field `_rightPos` and `ForcePixels(c)` read like `ForceWindow` (:227) from `commands.forcePixels` (contract). Nothing allocated. Default 12 pixels (ask G).

## T09. Hold fire, option 2 (Q12)
- `Squad.HurtAt = (int)_tick` in one place: `HurtPerson` (`Battle/BattleSim.Fight.cs:125`), when `harm is LossCause.Bites or LossCause.BugFire or LossCause.BugSpit` (`War/BattleSim.War.Records.cs:6`) and the man is ours in a squad (`(uint)b.Group < (uint)_squads.Length`). (critic: every bug harm already reaches HurtPerson with its cause, from Fight.cs:111 and the other bug weapons' files, so no file outside orders' own is touched; the old wording left "the hit path of bug fire and spit" in unnamed files.) It may run on many threads; a torn int is harmless (a tick stamp), as `StruckAt` (:110) is today; say so in the report.
- In `SquadIntent`, when `q.HoldFire`: provoked now if `_tick - q.HurtAt < TPS` (hurt since about its last look), or a seen bug lies within `intent.quietRange` of the squad's middle (min over `q.Seen`, at most 64), or it is already provoked and `q.Near + q.Crowd > 0`. Provoked: `_provokedAt[q.I] = (int)_tick`. (critic: `provokedNear` 8 m dropped. Today they already fire at a bug within 12 m under Hold fire, `War/BattleSim.War.Steady.cs:28`; a bug that close is the attack. One number, `quietRange`, for both.)
- `HoldsFire` (`Battle/BattleSim.Hands.cs:26`) becomes `q.HoldFire && !(_w is not null && Provoked(q))`, `Provoked(q) = _tick - _provokedAt[q.I] < intent.calm * TPS`. The dead `q.Suspended` term goes (checked: it is never set true, `Battle/BattleSim.Hands.cs:83-86,101,139,141` and others; the owner's v0.1.2 rule that hold fire lasts through moves, :84, stays). Every reader of `HoldsFire` then frees itself while provoked: range (`War/BattleSim.War.Steady.cs:28`), grenades (`Battle/BattleSim.Men.cs:117`), suppressing (`War/BattleSim.War.Sergeant.cs:264`), open fire (`Battle/BattleSim.Squads.cs:16`). `MayDefend` already reads `q.HoldFire` (contract), so a provoked squad never goes hunting.
- `War/BattleSim.War.Steady.cs:28`: the hard 12 becomes `_d.Intent.QuietRange` (the man's own stretch for marksmen and gunners, `Battle/BattleSim.Men.cs:106`, stays).
- A man told Hold fire alone (`QuietOf(i) == 1`, `Battle/BattleSim.Men.cs:117`): freed too while his squad is provoked (`QuietOf(i) != 1 || Provoked(q)`), and the same at his range line in Look (:102-106).
- The card: `GroupInfo.Suspended` (`Battle/BattleSim.Orders.cs:138`, `Battle/BattleSim.Bands.cs:182`) becomes `q.HoldFire && Provoked(q)`, so the muzzle goes hollow while they fight (`src/Dirtside/Play/CommandsDraw.cs:279`, no picture change).
- Vehicles on hold fire (`War/BattleSim.War.Tank.cs:73`, `War/BattleSim.War.Armed.cs:204`, `War/BattleSim.War.Thatch.cs:101`) unchanged: Q12 is about troops. Men at a room's window read `HoldsFire` (`Battle/Rooms.cs:446`), so they fire back too while provoked (Q12: "fight freely"); men riding a truck keep today's rule (`Battle/BattleSim.Men.cs:342`).

## T10. Back to the line (Q13)
- **Remember** (`IntentTold`, contract hook; only orders by hand: the person's `Give` and the far person's `GiveAs`): Move, Attack, Follow, Entrench: `q.LastOrder = o; q.HasLast = true; q.LineState = 0`. Patrol: the same, plus `_patrolAX/Z[q.I]` = where the squad stands now (its first end, `Battle/BattleSim.Hands.cs:89`). Stop: stored as a Move to where it stands. Hold (H) and Back (O): `HasLast = false` (H never falls back by itself, `Battle/BattleSim.SelfCare.cs:252`; O is the player's own fall back). Face, Stance, HoldFire, Post: leave it. Fire here never reaches the hook (`Battle/BattleSim.Orders.cs:49` returns first): not remembered; say so. The Shift queue is not kept (as today).
- **Fell back by itself** (`FellBackAlone`, contract hook in FallBackNow's person branch and in GasOut, `War/BattleSim.War.Garrison.cs:302`): if `q.Aide == 0 && q.HasLast`: `q.LineState = 1` (on the band head for a band). The commander's squads go back through the commander's seat as today (`Battle/BattleSim.SelfCare.cs:272-277`).
- **`BackToLine()`** (contract hook, phase 15, one thread). For each squad with `LineState != 0` (band heads only): Standing 0: forget. `RoutLeg != 0` (chain's routed squads) or `Manning` (posts'): leave it this second. Then:
  - **Rallied and calm:** arrived (`q.Order == Order.Hold`), no broken man, `q.Nerve >= people.shaken`, `q.Near + q.Inside + q.Crowd == 0` for `intent.calm` s (own `_lineCalmAt`, since `q.Quiet` ignores Crowd, `Battle/BattleSim.Squads.cs:17`), and `selfCare.rest` s since `_fellAt` (`Battle/BattleSim.SelfCare.cs:51`). Ammo: it waits only while its own runner is fetching (`q.Fetcher >= 0`); with no store in reach it goes anyway (plain reading; checked item 9).
  - **Spot lost:** `intent.lostBugs` or more bugs our side sees within `intent.lostReach` of the order's point (`_w.Sight.Bugs` households, `Able` summed, as `War/BattleSim.War.Defend.cs:35` reads them), or an Enter target `CanEnter` refuses or whose ports are gassed (`PortsGassed`), or a Follow target with nobody standing. Lost: a Move to a point `intent.waitShort` short of the spot on the line back toward the squad, only if that point is nearer the spot than where it stands; `LineState = 2`; look again each second.
  - **Else:** set `LineState = 3` **first** (critic: posts' `MountAt` takes a re-given order only when `_byHand || q.LineState == 3`, so a squad that was right-clicked onto a crewless Gun nest mans it again), then re-give `LastOrder` (Patrol: a Move to `_patrolAX/Z`, then the Patrol queued with `Then: true`) through `GiveSquad`, or `GiveToBand` for a band head (set 3 on every member first). `_byHand` is false here, so `IntentTold` does not overwrite the memory. `LineState` stays 3 until the squad is no longer on that move, then 0. If it falls back again, the hook sets 1 again.
- **Forget** when: a new order by hand (above), Standing 0, its men merge into another squad (`MenMerged(from, into)`, contract hook after `MergeInto` in Remnants: forget `from`'s; `into` keeps its own), or chain joins it to a group (chain clears `HasLast`, contract rule).
- `IntentWord`: "Waiting near" (2; not "Waiting", a vehicle word, `War/BattleSim.War.Drive.cs:667`), "Back to the line" (3).

## Data and settings
Read only: `tactics.intent` (contract; no `provokedNear`, critic), `people.shaken`, `selfCare.rest`, `commands.forcePixels`. Settings lines are the contract's.

## Docs
None in this PR (the docs PR fixed CONTROLS.md :22, :28 and the "never lost by accident" paragraph). The report names what you built and anything changed from this plan and why.

## The computer players
- Fight through and Hold fire's provocation are rules for every human squad, so the computer player's squads (the commander's, `Aide != 0`) get them too. No change to `War/Commander.cs` (parked) or `War/BattleSim.War.HumanArmy.cs`.
- Back to the line: only orders by hand are remembered (the person here, the far person online: the contract sets `_byHand` in `GiveAs`, `War/BattleSim.War.Online.cs:73`). The computer player's orders come through `GiveAny` without it and are never remembered.
- The bugs: untouched (their side of Q12 is hive's).

## Per-tick cost
- Fight through: each squad on a plain move, every 5 ticks on its own thread: up to 64 seen bugs, a dot and a cross each (worst 128 squads x 64 / 5 = about 1,600 tests a tick).
- Hold fire: each hold-fire squad every 5 ticks: a few compares and a min over its seen bugs (at most 64).
- HurtAt: one compare and one int write per hurt on a man, in HurtPerson.
- Back to the line: once a second, only squads that fell back by themselves: compares, plus a pass over seen households per squad checking a spot.
- Double-click: the window, once per right-click.
No allocation; index loops only; `_w.Sight.Bugs` read as a span (as Defend.cs does).

## What the one crash check must exercise (after the join)
A plain move through bugs (fight through, then on); a forced move into a bunker by a double right-click; several squads right-clicked onto a wall; a hold-fire squad bitten, then calm; a squad that falls back by itself and returns to a Move, a Patrol and an Enter; one whose spot is lost (waiting near); a squad gassed out of a bunker; save and load mid-fall-back and while waiting near.

## Done when
Release build clean; PR `REVIEW: CLEAN`; report written; nothing outside your files except your hook bodies.

## Owner H: Hold fire answers for neighbours too (owner A-H)
The owner: "Also neighbours". T09's "once attacked" is true for a Hold-fire squad when a man of it is hurt by a bug, a bug is within `intent.quietRange`, **or a squad of ours within `intent.beside` metres (contract, first number 30) is attacked in the same sense**. It goes quiet again `intent.calm` seconds after all of that stops. Read the neighbours' stamps (`HurtAt`) from last think, index loop over squads, only for squads with Hold fire on; never chain it (a squad roused only by a neighbour does not rouse the next one).
