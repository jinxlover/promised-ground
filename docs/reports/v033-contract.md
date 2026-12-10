# v0.3.3 contract (wave 0)

The shared ground for the seven v0.3.3 tracks, built on `main-dirtside` (v0.3.2, `d70e8025`). The full contract, with names, owners, hooks and the join order, is
`E:/Dirtside-data/v033-prep/contract.md`.

**What it is:** every shared enum value, data record, state field, hook, view field, wire field, data block and settings line the seven plans need, put in once, so the tracks
build side by side without editing the same lines. Nothing is filled: the game plays as v0.3.2 (every hook is an empty partial method, every new field unread, every new order
ignored, every new data block unread). The three new bug kinds are in `bodies.json` but nothing raises them yet (they would draw as stand-ins until their tracks bring models).

**Build:** the solution builds in Release with no new warnings; `server`: `npx tsc --noEmit` clean. No tests, the game not run (the owner's rule).

**Online:** protocol 3 to 4 (`Wire.Protocol`, `server/src/common.ts PROTOCOL`), written in `docs/ONLINE.md` first. The lobby must be redeployed at release with PROTOCOL 4.

**View border changes (the rule's report lines):**
- `src/Dirtside.Sim/View.cs`: `Act` + Haul, Land, Fall; `BodyJob` + Bombing; `RoundKind` + Stone; GroundShape.Fill's doc (From.Y above 0: turf).
- `src/Dirtside.Sim/WarView.cs`: `Purpose` + Growth; `MakeInfo.Age`; `QueueNow.Nest`; `IWar.CopyCracks`, `IWar.Ages`, `IWar.Batch` (defaults); new `AgeNow`.
- `src/Dirtside.Sim/SideView.cs`: `BugNow` + Grown, GrowNext, DeadHome, DeadNeed, Growing, GrowPart; `NestNow` + Lychs, LychsBelow; `IBugWar.LychCost`; `LessonNow.Why` 6 (doc).
- `src/Dirtside.Sim/Orders.cs`: `OrderKind` + Lych, Pit, Grow; `GroupInfo.Flight`.

**Commits:** `fc0bba0b` (rules), `ebe52142` (window and online), `37274763` (data, PROTOCOL 4), `76db0574` (KeptOut), `a15893c3` (docs), and this report's commit
(GroupInfo.Flight set in CopyGroups). **Every track branches from this report's commit, the tip of `main-dirtside` after the contract.**

**For the joiner:** join order playtest, panel, ages, pit, hill, bomber, perf. Append-only enums and lists keep both sides. The contract file wins over a plan on any name or number.
