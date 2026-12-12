# v0.3.9 contract (issue 29)

The shared ground for the first half of v0.3.9 (upkeep, hive, chain, orders, posts), built on main `77b8c2cd` (v0.3.8 and the v0.3.9 docs). Plan: `docs/v039/plan-v039-contract.md`.
**Nothing is filled: every hook is an empty partial method and no rule reads a new field or number yet. The game plays as v0.3.8.**

**What went in**
- **Saved fields** (`Battle/State.cs`, `War/HiveState.cs`): the chain, orders and posts blocks on `Squad`; `Body.Acting`; `Battery.Kept`; `HiveMind.HeldOrder` and `AnsweredAt`, sized in `SizeMind`.
  `Fresh039` (`Battle/BattleSim.V039.cs`) sets the squad's back, called from `RaiseSquad` and `NewSquad`. `Squad.Chief` is the only one not saved.
- **27 numbers** in `data/battle/`, each with a settings line and an owner: tactics `chain`, `intent`, `manning`; `weapons.commands.forcePixels`; `war.repairDepot.calm` and `callReach`;
  `war.supply.crateFrom`; `hive.bugPlayer.answerCalm`. `driveBelow` now reads "Damaged vehicles drive there below".
- **Hooks** (`Battle/BattleSim.V039.cs`). Chain: StepChain, ChainTold, ChainWord. Orders: SquadIntent, IntentTold, IntentWord, FellBackAlone, BackToLine, MenMerged. Posts: ManTick, MountAt, ManWork.
- **`_byHand`**: true while a person's own order is given. `Give` and `GiveAs` both go through `GiveByHand`.
- **Track files**, with their record only: `War/BattleSim.War.Chain.cs`, `Intent.cs`, `Man.cs`.

**Choices made**
- `MayDefend` asks `q.HoldFire` in place of `HoldsFire(q)`, as planned. The same today: nothing sets `Suspended` to true.
- FellBackAlone for a band is given the head, or the squad itself if it is in no band once the order has landed.

**Not changed:** `View.cs`, `WarView.cs`, `SideView.cs`, order kinds, icons. `Wire.Protocol` stays 7.

**Checked:** Release build, 0 errors, 18 warnings, as on main; none in a file this change touches. A one-off look at the data: all 27 numbers have a settings line and sit inside its range.
No tests and no game runs (the one crash check comes at issue 43).

**Cost a tick:** none worth counting: a bool set round a person's order, and resets when a slot is raised.
