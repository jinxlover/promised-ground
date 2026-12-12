# v0.3.9 plan: chain (T01-T04: the chain of command, Q3, Q8, Q9, Q10)

**Read `docs/v039-contract.md` first. The owner's answers A-H win over this plan where they differ; changes made for them are marked "(owner A-H)".**

Design: `10-chain-of-command.md` section 3, **with every fix in its "## Checked"** (they win). This plan is that design with the fixes folded in. Paths under `src/Dirtside.Sim/` unless said; re-check line numbers on the main after the contract.

Branch `basement/v039-chain` from `origin/main` after the contract merged. Report `docs/reports/v039-chain.md`, written first. Build often (Release). No tests, no game runs: the one crash check comes after the join. Stage only your own files.

## The owner's words this serves
- Q3: "The squad. The chain of command is the player (the commander), then the sergeant, then the men; men follow their sergeant's orders, and morale runs through it."
- Q8: "The squad tries to merge automatically with another squad that has a sergeant, within about 150 m. If none is near, the most senior man becomes acting sergeant with shakier nerve, and the squad keeps trying to merge whenever a sergeant comes near."
- Q9: "Up to the max of 60 or whatever and then they try to find another group, players can manually break up groups if they want so its ok."
- Q10: "Broken means the sergeant is dead AND 30% or fewer of the men are left. Broken men retreat toward another sergeant whose squad holds more than half its nerve, within about 250 m. If none is found, they run back to the hospital on their own to heal (no hospital: the ship). Healed men form up at the hospital and join the nearest sergeant, or wait there as a reserve for orders."

## Files you own
`War/BattleSim.War.Chain.cs` (the contract made it with `ChainData`), `War/BattleSim.War.Sergeant.cs`, `Battle/BattleSim.Men.cs` **Feel only** (:73-84), `War/BattleSim.War.Steady.cs` **Rallies only** (:37-46), `Battle/BattleSim.Bands.cs` **Part only** (:85), `Battle/BattleSim.Detach.cs` **NewSquad and Muster only** (:70-103), `src/Dirtside/Play/CommandsDraw.cs:295`. (critic: `War/BattleSim.War.Aide.cs` removed: it is the AI commander's door, `GiveAide` :62, and the commander stays parked, Q3. See 4.) Fields: `Squad.Split, Routed, RoutLeg, RoutTo, RoutX, RoutZ, Chief`; `Body.Acting`. Hooks: `StepChain`, `ChainTold`, `ChainWord`.

## What "a real sergeant" is
`RealLead(q)`: `var l = SquadLead(q)` (`Battle/BattleSim.Squads.cs:202-206`); real when `l >= 0 && !_b[l].Acting`. The acting mark lives on the man (checked fix 3), so a stand-in who is copied into another squad by Ctrl+number or Remnants (`Battle/BattleSim.Detach.cs:92,140`) stays a stand-in. Only ever call `SquadLead` on another squad from the one-thread pass, never from a squad's own thread (checked risk 2).

## 1. `StepChain()` (`War/BattleSim.War.Chain.cs`; once a second, one thread, phase 10 after Remnants)
Fixed arrays sized once to `Infantry` (`ChainSize()`, like `SergeantSize`, `War/BattleSim.War.Sergeant.cs:50`): per band head `_chMen`, `_chNerve` (weighted by men), `_chLedN` (real sergeants in the group), per squad `_chLead` (its real sergeant body or -1). Plain `for` loops; `w.Buildings` by index (as `War/BattleSim.War.Medics.cs:54`). Nothing allocated.

**Pass 1, tally (every squad slot):** for each squad with `Standing(q) > 0`: `_chLead[k] = real lead or -1`; head = `q.Band >= 0 ? q.Band : k`; add Standing, nerve x Standing, and real-led count into the head's slots. Then `q.Chief` for each squad: its own real lead; else the nearest real sergeant among its band's members (`_chLead` of members of the same head, at most the band's squads: checked fix 9); else its own acting lead (`SquadLead`); else -1. Chief is read by Feel (2 below), up to 1 s stale (harmless; Feel already checks the body is alive and up).

**Pass 2, each Soldiers squad** with Standing > 0, `Trade == Trade.Soldiers` (Engineers keep today's hand-over: ask E), not `q.Spare && q.Used == 0`, `q.Truck < 0`, `q.Enter < 0`, not the steered squad (`_steerI >= 0 && q.I == _steerGroup`, as Remnants, `Battle/BattleSim.Detach.cs:119`), not on a computer player's errand (`OnErrand(q.I)`: errand squads are Aide 0, `War/BattleSim.War.HumanArmy.cs:46`; checked fix 5):
1. **Led:** its head's `_chLedN > 0`. If `Routed` and it got a real sergeant: `Routed = false`. Done.
2. **Rout** (`!Routed`, `Standing(q) <= routShare * Filled(q)`, `War/BattleSim.War.Kit.cs:38`): `Routed = true`, then
   - **steady group:** nearest head with `_chLedN > 0`, group nerve / `people.nerve` > `steadyNerve`, same hand (below), room (`_chMen[head] + BandAble(q) <= MostInSquad`, `Battle/BattleSim.Bands.cs:71,94`), its sergeant within `routReach` of this squad's middle, and the target passes the join tests (below). Found: `JoinGroup(head, q)`, a forced Move to that sergeant through `GiveHands` (`q.Forced = true` after), `q.RallyX/Z` = the sergeant (so broken men run to him too: checked fix 7). Log `Choice.Withdraw, Why.ManyDown`.
   - **else the yard:** the nearest standing hospital of ours (any beds, index loop over `w.Buildings`, `Purpose.Hospital`), else the ship's meeting point (`ship.RallyX/Z`, `War/BattleSim.War.Medics.cs:121`). `RoutTo` = its Number or -1; `RoutX/Z` = a point `yard` / 2 in front of its door. A forced Move there through `GiveHands`, then `RoutLeg = 1` (set **after** the move: checked fix 2), `q.RallyX/Z` = the yard. A commander's squad (`Aide != 0`) also gets `AideBack(k, int.MaxValue)` (`Battle/BattleSim.SelfCare.cs:298`) so the commander leaves it alone for the whole rout (to a sergeant or to the yard); StepChain gives it back with `AideBack(k, 0)` when it joins a group or reaches leg 3 (critic: this replaces the GiveAide edit; nothing in the commander's files changes).
3. **Join** (`!Split`, `RoutLeg is 0 or 3`: a squad running to heal is never absorbed on the way, checked fix 6): nearest head with `_chLedN > 0`, same hand, room, that group's nearest sergeant within `mergeReach` of this squad's middle, passing the join tests. Full groups are skipped (Q9). Found: `JoinGroup` and a plain Move to the head's area (`_sgAreaX/Z[head]` if set, else the head's middle) through `GiveHands` (as `War/BattleSim.War.Medics.cs:122`). Log `Choice.Regroup, Why.LeaderDown`. None: nothing; the sergeant's hand-over (3 below) makes an acting man, and this pass tries again next second.
4. **Yard legs:**
   - Leg 1: `RoutTo >= 0` and that hospital fell: pick again (as step 2's yard). Within `yard` m of `RoutX/Z`: Halt (a Stop through `GiveHands`), `q.Forced = false`, `RoutLeg = 2`.
   - Leg 2: each able man below `Full` gains `Full / medics.heal` health a second (no bed; beds stay for medics' carries, `War/BattleSim.War.Medics.cs:98`). All whole: form up: the nearest real-led group anywhere with room and same hand (join tests): `JoinGroup` and walk there, `RoutLeg = 0`. None: `RoutLeg = 3`, Hold at the yard. (critic: reserves at one yard are **not** banded together; Q10 says only "wait there as a reserve for orders", and banding leaderless squads gives them no sergeant. Each waits on its own; the player can J them.)
   - Leg 3 (reserve): only step 3 (a sergeant within `mergeReach`) moves it.

**Join tests (the target group's head):** passes Remnants' target tests (`Battle/BattleSim.Detach.cs:123`): Standing > 0, `Truck < 0`, `Enter < 0`, `!Forced`, not the steered man's band, `Trade == Trade.Soldiers`, not on an errand, and not itself `RoutLeg is 1 or 2`.
**Same hand:** the same `Aide` value (critic: was "both 0 or both not 0". The computer player gives `Aide` 1 and 2 different jobs, `War/BattleSim.War.HumanArmy.cs:98` crates take `Aide == 2`, :208 kit takes `Aide == 1`; joining across them and rewriting `Aide` would reach into the computer player's army, which stays untouched). Online the host runs both sides; the far person's squads are a different side and never meet.
**`JoinGroup(head, q)`** (checked fix 4: the whole band joins, as `GiveBand` does, `Battle/BattleSim.Bands.cs:24-38`): `var was = q.Band; if (was >= 0) for k: if (_squads[k].Band == was) _squads[k].Band = head; else q.Band = head; _squads[head].Band = head;` For every squad that joined: (critic: no `Aide` rewrite; same hand already means the same value) `Lead = -1` if its lead is acting (the stand-in steps down, keeping his chevron and his `Acting` mark), `HasLast = false; LineState = 0` (its own remembered order is gone; orders' fields, cleared here by contract rule). No `_joinAt` bookkeeping, no `TakeBack`. Room is checked with `BandAble` before.

## 2. Morale through the chain (Q3, Q8 "shakier nerve"): `Feel` (`Battle/BattleSim.Men.cs:73-84`)
Replace `q.Leader` with `q.Chief` in the "leader near" test (:75). The bonus `leader` feeds four places: drain (:76), regain (:77), crowd fear (:80) and `_fadeFast` (:84): all four now follow Chief (checked fix 8). When `_b[q.Chief].Acting`, scale: drain factor `1 - 0.3f * actingSteady` in place of 0.7 (at :76 and :80), regain `p.LeaderBack * actingSteady` (:77). No chief: no bonus. `q.Leader` keeps its meaning everywhere else (`Battle/BattleSim.Squads.cs:35`, posts, the feed, `leaderDown` at `Battle/BattleSim.Fight.cs:138,199`).

## 3. The sergeant's look (`War/BattleSim.War.Sergeant.cs:145-171`; many threads, own squad only)
- In `Sergeant`, when `lead < 0` and `(uint)head < _chLedN.Length && _chLedN[head] > 0` (Pass 1's array, read-only here): think as led (`Think(q, fx, true)`), no slow-down, no promote. Soldiers only; Engineers keep their line at :150.
- Otherwise today's hand-over timer (`handOverGreen` 8 s .. `handOverVeteran` 2 s), then `Promote` picks the **most senior** able, unbroken man who isn't the medic: highest `Level`, then `Xp`; a rifleman wins a tie. It gives him `Role.Leader` only if he is a rifleman or gunner's mate (as today, :168), sets `b.Acting = true`, `SetLead`. Log stays `TakeLead, LeaderDown`.

## 4. The player's hand (Q9)
- **K (Part)** (`Battle/BattleSim.Bands.cs:85`): before the band falls apart, every member with no real lead of its own gets `Split = true`. Its new leader comes by today's hand-over (2-8 s, `War/BattleSim.War.Sergeant.cs:153-154`). (critic: "made acting at once" removed: not asked, and it changed today's timing.)
- **Ctrl+number:** in `Muster` (`Battle/BattleSim.Detach.cs:70-79`, called only by `DetachOrder`, :62), each new squad from `NewSquad` (:75) gets `Split = true`; not from TopUp (`Battle/BattleSim.Bands.cs:66`). (critic) **And the squad the men came from:** if its real sergeant was among the men taken (it has no real lead after the split), it gets `Split = true` too. Without this, taking the sergeant out with Ctrl+number leaves the old squad leaderless right beside him, and Pass 2 joins it straight back to him within a second, undoing the player's split (Q9: "players can manually break up groups").
- **J (Join)** clears `Split`. Join never reaches GiveSquad (it is routed earlier, `Battle/BattleSim.Orders.cs:26`), so do it in Pass 1: a squad with `Split` and `Band >= 0` gets `Split = false` (the chain never bands a Split squad, so only the player's J, or Ctrl+number on more than 9 men, `Battle/BattleSim.Detach.cs:70-79`, puts one in a band). Known edge, put it in the report: a Ctrl+number group of more than 9 men loses its Split mark after a second, so if every sergeant in it dies it may join a group nearby (Q8).
- **Any order by hand** to a routed squad (`ChainTold`, contract hook in GiveSquad with `_byHand`): `RoutLeg = 0`; `Routed` stays (no second rout until it has had a sergeant). The commander never orders a routed squad: it holds `AideBack(k, int.MaxValue)` until the rout ends (2 above), so `GiveAide` is not touched (critic). The rules' own moves go through `GiveHands` and never reach these.

## 5. Rallies (`War/BattleSim.War.Steady.cs:37-46`)
Skip every squad with `Routed && RoutLeg != 0` or a rout-to-sergeant move under way (`Routed && q.Forced`): its rally point was set by StepChain and must not be moved each second (checked fix 7).

## 6. Words (Q10)
`ChainWord` (contract hook, before "Running (forced)": checked fix 10): leg 1 "Routed" (also while running to a steady sergeant), leg 2 "Healing", leg 3 "In reserve". `src/Dirtside/Play/CommandsDraw.cs:295`: "Routed" in red ("In reserve" is already coloured). No new feed words (Regroup and Withdraw are worded already).

## Data and settings
Read only: `tactics.chain` (contract), `squads.most`, `sergeant.handOverGreen/Veteran`, `medics.heal`, `people.nerve`. No new numbers. Settings lines are the contract's.

## Docs
None in this PR (the docs PR did them). Your report names: what you built, the K wait removed, the plain readings, and anything you changed from this plan and why.

## The computer players
- The computer player's fighting squads are the commander's (`Aide != 0`, `War/BattleSim.War.HumanArmy.cs:6-10`): they join and rout like the person's, within their own hand. `War/Commander.cs` is not touched (parked); its memory of a joined squad goes stale, harmlessly.
- Known effect to put in the report: the computer player's crate, scout and kit errands skip banded squads (`War/BattleSim.War.HumanArmy.cs:98,136,208`), so automatic joins leave it fewer errand squads. Not a crash; no change.
- The bugs: untouched.

## Per-tick cost
Per tick: nothing new except Feel's Chief read and one multiply (per man, on his think, about every 0.25 s). Once a second, one thread: Pass 1 about 2,300 reads, plus Chief for squads in a band without their own sergeant (a loop over the squads of its band head: worst 128 x 128 = 16k compares, usually a few hundred; critic: was not counted); Pass 2's nearest search only for leaderless squads (usually 0-5; worst 128 x 128 = 16k distance tests); yard healing only for men in a yard; the hospital search only when a rout starts. No allocation, no LINQ, no foreach over a list the step can change.

## What the one crash check must exercise (after the join)
A sergeant killed with a led squad 100 m away (join); a sergeant killed with none near (acting, then a sergeant walks near: join); a sergeant and 7 of 9 killed (rout to a steady sergeant; and with none, to the hospital); the hospital destroyed during leg 1; healing in the yard; a reserve of two squads; K on a joined group and Ctrl+number on its men; a computer-player war; save and load mid-rout and mid-heal.

## Done when
Release build clean; PR `REVIEW: CLEAN`; report written; nothing outside your files except your hook bodies.

## Owner F: every healed soldier stays a soldier (owner A-H)
The owner: "Yes, they rejoin as soldiers". Q10's rule is for everyone: a man healed in a hospital bed whose squad is gone joins the nearest sergeant's group with room, or waits at the hospital as a reserve. He never becomes a worker (today: `ToWorker`, `_toWorker`, `War/BattleSim.War.Medics.cs:8-11, 25, 52`). Chain owns `War/BattleSim.War.Medics.cs` for this change only. Gas sleepers whose squad is gone follow the same rule. Keep `ToWorker` only if something else still calls it; else delete it.
