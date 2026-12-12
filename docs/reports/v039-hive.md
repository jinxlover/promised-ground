# v0.3.9 hive (issue 31)

The bug player steers the Hive; its own reflexes keep working (the owner's Q5). Plan: `docs/v039/plan-v039-hive.md`.

**What went in**
- **A nest under your order answers a sting** (`HeldStung`, `HeldBack`, `War/BattleSim.War.BugHand.cs`): stung from near, it turns on who did it, then goes back to your order after `bugPlayer.answerCalm` (15)
  seconds without a sting from near. A charge never stops for it, nor does an attack.
- **Places defend themselves** (`StepHive`, `War/BattleSim.War.Hive.cs`; `Defend`, `War/BattleSim.War.HiveWar.cs`): an attacked colony, or the Hive, wakes its own idle nests and sends them out; they go home after
  a quiet minute. Only that place's own nests, never one under your order.

**Where it differs from the plan, and why**
- A charge is read from the nest itself (`Household.Forced`), not from the stored order: a nest whose charge has ended would otherwise ignore stings for good.
- A nest given a Move or Hold after an Attack still carries the mark "attacking" (the order does not clear it). It answers too.
- A Hold is kept as a Move to its spot: a Hold order holds wherever the nest stands, so it would not bring it back.
- `Take` clears the kept order, so a patrol, a founding or a meeting point never ends in an older order. It also takes the nest out of its place's defence: without that, `Defend` would send it out again
  over the order you just gave.
- A nest on patrol is left as it was: it already fights what it meets.
- The kept orders are sized on first use when a war was saved before v0.3.9.

**Plain readings:** going home when its place is lost, and regrouping, stay off for a nest under your order (they would undo where you push). A nest sent to a meeting point has no kept order: after a sting it
stays where the fight left it.

**Not changed:** the computer Hive (every new line needs a person playing the bugs or a nest under order), attacks, scouts, growing, digging, the human side, data, `View.cs`. `Wire.Protocol` stays 7.

**Checked:** full Release build, 0 errors, 18 warnings, as on main; none in a file this change touches. No tests and no game runs, so none of this has been seen in play (the one crash check comes at issue 43).

**Cost:** one test a sting; once a second a pass over the nests' stamps; the computer Hive's own defence look, at its rate, when a person plays the bugs. Nothing allocated per tick.
