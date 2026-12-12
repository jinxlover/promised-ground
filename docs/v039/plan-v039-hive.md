# v0.3.9 plan: hive (T17-T18: the bug player's Hive keeps its reflexes, Q5)

**Read `docs/v039-contract.md` first. The owner's answers A-H win over this plan where they differ; changes made for them are marked "(owner A-H)".**

Design: `12-autonomy-fixes.md` section 8, **with every fix in its "## Checked" item 7** (they win). Paths under `src/Dirtside.Sim/` unless said; re-check line numbers on the main after the contract. Branch `basement/v039-hive` from `origin/main` after the contract merged (it needs no other track). Report `docs/reports/v039-hive.md`, written first. Build often (Release). No tests, no game runs. Stage only your own files.

## The owner's words this serves
- Q5: "The pillar applies to them as well, even more so: the bug player steers the Hive (what it grows, where it pushes), never single bugs. The Hive's own reflexes keep working."
- The bug side of Q12 (answer when attacked, then carry on) and Q11 (a double right-click charge doesn't stop).

## Files you own
`War/BattleSim.War.Hive.cs`, `War/BattleSim.War.BugHand.cs`, `War/BattleSim.War.HiveWar.cs`. Fields: `HiveMind.HeldOrder`, `HiveMind.AnsweredAt` (the contract sized them in SizeMind). Own: `[Save.Made] int _personDefendAt`.

## What happens today
An order from the person holds the nest (`War/BattleSim.War.BugHand.cs:9`; `Take` :99-102 sets `HiveMind.Held`, `War/HiveState.cs:192-194`), and `SwarmLeaves` (`War/BattleSim.War.BugHand.cs:26`) then switches off answering a sting (`War/BattleSim.War.Hive.cs:23`), going home when its place is lost (`War/BattleSim.War.HiveGrow.cs:49`) and regroup (`War/BattleSim.War.Regroup.cs:98`). Only Auto gives it back (:105-110). Place defence (`Defend`, `War/BattleSim.War.HiveWar.cs:60-72`) runs only inside `MakeWar` and the opening, both off when the Hive is person-minded (`War/BattleSim.War.Hive.cs:48`, `War/BattleSim.War.HiveOpen.cs:164`), so for the bug player no nest ever defends a place by itself. Patrol for a person does not depend on `SwarmLeaves` (`War/BattleSim.War.Patrol.cs:47` runs `PersonPatrol` first): leave it.

## T17. Held nests answer stings, then carry on with the person's order
- **Store the person's order** only in the person's order switch (`War/BattleSim.War.BugHand.cs:47-49`), never in `GiveNest` (it has 12 callers: patrol waypoints `War/BattleSim.War.Patrol.cs:192-202`, `War/BattleSim.War.Meet.cs:24`, `War/BattleSim.War.Summon.cs:253`, founding :173; checked fix): Move/Attack: `_hive.HeldOrder[h.I] = new Told(o.Kind, 0, o.X, o.Z, Force: o.Force)`; Hold/Stop: a Hold at its spot; Back: the Move home it gets (:49). Auto: clear it.
- **`Stung`** (`War/BattleSim.War.Hive.cs:23`): a held nest stung from near (`near`, as today) answers exactly as an unheld one does, unless its `HeldOrder` was a forced charge (`Force`, a double right-click) or it is already on an Attack (`Doing == HiveMind.Attacking`). It stays held (`Held` is not cleared). Stamp `_hive.AnsweredAt[h.I] = (int)_tick` on every sting it answers.
- **Back to the order:** once a second, at a free second of `StepHive` (`War/BattleSim.War.Hive.cs:28-50`; seconds 0, 2, 4, 6, 8, 10, 12, 16, 18 are free; use 6), a plain `for` over nests: a held nest with `AnsweredAt >= 0` and `_tick - AnsweredAt > bugPlayer.answerCalm * TPS` gets `HeldOrder` again through `GiveNest`, and `AnsweredAt = -100000`. A nest with no stored order (an Auto since): only the stamp is cleared.
- Going home when its place is lost and regroup stay off for held nests: they would undo where the person pushes (plain reading of "where it pushes").
- (critic) A nest held by a meeting point (`Take` then `GiveNest`, `War/BattleSim.War.Meet.cs:24`) has no `HeldOrder`; after answering a sting it stays where the fight left it (only the stamp is cleared). Say so in the report; storing that order too would mean editing `Meet.cs`, which no track owns, so leave it.

## T18. Places defend themselves for the bug player (default of ask D: each place's own nests)
- **`Free()`** (`War/BattleSim.War.HiveWar.cs:56`): add `&& !SwarmLeaves(h)`, so only unheld nests at home turn out. Safe for the computer Hive (`SwarmLeaves` is false there, `War/BattleSim.War.BugHand.cs:26`) and `MakeWar`/the opening never run when Hive-minded.
- **Call it:** in `StepHive`, at second 8 when `PersonBugs` and `_tick >= _personDefendAt`: `_personDefendAt = _tick + hive.think` seconds (the computer Hive's rate, :49), then `Defend()`.
- **Own nests only:** in `Defend`'s send loop (`War/BattleSim.War.HiveWar.cs:68-71`), when `PersonBugs`, run pass 0 only (a place's own nests); never pass 1's pull of free nests from up to 6 km to the Hive (checked fix: a large automatic move of the person's army). Owner D: "Player controls their other nests and has to manually expand does not get free extra nests". (owner A-H)
- **Wake who you send:** in a person's war nests sleep until used (`War/BattleSim.War.Hive.cs:46`), an asleep nest's bugs don't fight (`Battle/BattleSim.Bugs.cs:70`), and `Send()` (`War/BattleSim.War.HiveWar.cs:78`) doesn't wake them. Before `Send` in the defend loop: `if (!h.Awake) { h.Awake = true; h.AbleThen = h.Fighters; }` (the wake half of `Take`, `War/BattleSim.War.BugHand.cs:101`; not `Take` itself, which would hold the nest).
- They go home after a quiet minute, as today (:66). The `Think($"...")` line in `Defend` builds a string once when a place's defence starts; that is an event, not per tick (as the computer Hive today). If `Think` is a no-op for a person's Hive, fine; otherwise leave it.

## Stays the person's (untouched)
Attacks, probes, scouts, growing, founding, digging and Learn (`MakeWar`, `War/BattleSim.War.HiveWar.cs:41-45`). The developer's "Command the bugs" cheat is unchanged.

## Data and settings
Read: `hive.bugPlayer.answerCalm` (contract), `hive.think`, `hive.hear`, `hive.guard`. Settings line is the contract's.

## Docs
None in this PR (the docs PR adds the bug player's lines to CONTROLS 1m). The report names what you built and the one plain reading (going home and regroup stay off for held nests).

## The computer players
The computer Hive: unchanged (every new line is behind `PersonBugs` or a held nest, and `SwarmLeaves` is false for it). The human side: untouched. Online: the host runs both; a far bug player's nests are `PersonBugs` too (`SwarmLeaves`, `War/BattleSim.War.BugHand.cs:26`: "a person here or far away").

## Per-tick cost
One extra test per sting (an event). Once a second, a `for` over the nests (a few hundred) for the answered ones. Place defence: the computer Hive's existing `Defend` cost, at the hive think rate, pass 0 only. No allocation (the existing `foreach (var h in _houses)` in Defend walks an array the loop doesn't change; new code uses index loops).

## What the one crash check must exercise (after the join)
A bug-player war: a nest given a Move, stung from near on the way (answers, then goes on), one given a charge (does not stop), one given Auto after; a colony attacked by our squads (its own sleeping nests wake and turn out, then go home); save and load while a nest is answering.

## Done when
Release build clean; PR `REVIEW: CLEAN`; report written; nothing outside your files.
