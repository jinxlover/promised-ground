# v0.3.1 track: regroup (plan 02)

**State:** built, 9 Dec 2026. Branch `track/v031-regroup` (worktree `E:/Dirtside-data/wt/v031-regroup`) from `c13d6a56`. Release build: 0 errors, no new warnings.
No tests written or run, the game not run (the lead's one crash check after the join). Nothing downloaded.

## What it does (plain)
- A bug household with a Psybug that is down to 30 of every 100 bugs it started with stops being a household of its own.
- Everyone left goes, together and at once, to the nearest single household within 500 m that has room for all of them (no splitting). Its bar fills at once; the bugs just run there.
- Room is mostly the dead: a corpse lying in the other household changes owner with the bug that leaves, where it lies, as it lies.
- Bugs busy when it goes (carrying, held, fighting, in a room, at a Tunnel bug's work) follow when they come free, for 60 s; their places in the household joined are kept for them, so no other household takes them and it never splits. Then the rest go home.
- No household near can take them all: it goes home (unless you gave it an order) and joins the first one that can, on the way or there. Its label says "Regrouping".
- The bug player sees one line, "A household joins another" (a click looks there). The selection and number groups move to the household joined. The household panel shows "Joining N".
- An order to a household that just emptied is refused with "Joined another".
- Works the same for the person, the Hive's own mind, the second player online and Spectate. Numbers: `data/battle/hive.json` `hive.regroup` (at 0.3, reach 500, wait 60, home 60 m, gone 300 s), in Settings under The Hive, "Regrouping" (worded with "nest" and "Psybug").

## Review fixes (9 Dec 2026)
1. Medbug places kept: room in a war played as the bugs now keeps empty places for the Beadles **and** Medbugs the person may still add (`Kept`: psybugsMost and chrismsMost, less those with it and walking in; Medbugs counted through the contract's `ChrismCount` hook). `Room`/`MoveAll` no longer call `ComingTo`, so medbug's `ComingTo(h, role)` change joins without a break.
2. No splitting: the places of a household joined are kept for the busy ones still to follow (`Owed`, in `Nearest`, `Takes` and `MoveAll`).
3. Fast time: the rules keep the last 16 regroups by number (`RegroupPair`, `[Made]`); the window hands over every one since its last look, oldest first. A guest still uses the frame's last pair (one regroup a second at most; a guest shows at most two frames a step).
4. Online: `RemoteWar` clears its moves once per `Step` and each frame's `One()` adds to them, so a catch-up step keeps both frames' moves (contract code; ONLINE.md line for kind 10 says so; wire unchanged).
5. "Joined another" now answers every nest order to a household that just emptied (Auto, Psybug, Found, Dig, and the orders through `NestOrder`).
6. Settings words: "nest" and "Psybug", no "knocked down".
7. Numbers to data: `hive.regroup.home` (60 m; the plan said about 40: kept 60 so a big household spread round its spot still counts as home and never stays "Regrouping") and `gone` (300 s), both in Settings. Rejected: the line's 6 s on screen is how long a message plate stays, like the 3.5 s refusal plate beside it in the same class: screen timing, not a game number.
8. Window keys: the Psybug link sound is keyed by Born (no restart on a regroup); the commands' chase of a bug follows it through `MovedNow` when it moves. Audio checked: only the link loop kept anything per bug body.

## Files
- New: `src/Dirtside.Sim/War/BattleSim.War.Regroup.cs` (the whole rule), `src/Dirtside/Crowd/MovedNow.cs`, `src/Dirtside/Play/CommandsRegroup.cs`.
- Own: HiveMail.cs (`ErrandRegroup = 7`, its walk, "running" in InspectBug), HiveHand.cs (eyes skip walkers), HiveOpen.cs (`Employable` false while regrouping), HiveGrow.cs (no new work while regrouping; `RegroupTo` cleared when a nest is freed), BugHand.cs (StepJoins walks both errands; walkers stop when their target has none of its own; "gone" refusal), BugHands.cs, BugPanels.cs.
- Guest hunks (as the contract allows): Houses.cs `Muster` (walkers don't drag or count in the middle), Hive.cs `Linked` (one hop through RegroupTo), CrowdPart.cs (slot `Born`, hashes by Born, `Rekey`/`Unlist`), GorePart.cs (victims shed by Born; bleeders, sliders and carcasses re-keyed).
- Guest hunks outside the contract's table (one line each, said here): `Battle/BattleSim.Detach.cs` (infantry's: a man split off keeps his Born and his move is noted, so he no longer pops), `Play/PlayApp.cs` (sets `Commands.Live` for the hand-over), `Play/CommandPanel.cs` (the "Joining N" line under the Beadles line in the household panel).
- Data/docs: settings.json "Regrouping" group (words, plus home and gone); hive.json home, gone; `V031Data.cs` `RegroupData` gains Home, Gone (contract file, two fields with defaults); docs/CONTROLS.md one row; docs/ONLINE.md kind 10 line.
- Review hunks outside the table: `Net/RemoteWar.cs`, `Net/RemoteWar.Read.cs` (finding 4), `Play/PlaySound.cs` (link key), `Play/Commands.cs` (`Rechase`).
- View.cs / SideView.cs / WarView.cs: not changed by this track.

## Per-body arrays on a move (plan step 5)
Copied: `_b` (Born, Sac, GrowPart, Grow, DiedAt, NextX/Z kept; Cock 0; Target/Threat -1; InTrench off), `_s`, `_aside`, `_killState` (only Cool), `_errand`/`_joinWay` (walker), `_deadX/_deadZ/_deadSeen` and `_farDead*` (corpses).
Reset at both places: `_walk`, `_onWire`, `_onTrap`, `_rush`, `_tends`, `_task`, `_hashCell` (rebuilt each tick). Not touched: `_rm*`/`_cl*` (a mover is never in a room or climbing),
`_lieNext/_lieUsed` (rebuilt every tick), `_rec.OwnHitAt` and `_liftOf` (ours only), `_medicFor` (men only). Rewritten by place: `_hive.Dead`, carriers' `_task.Other`.

## Contract deviations
- The window does not call `CopyMoved` after every step. Fast time runs many steps inside one `Run` call, so instead `BattleSim.TakeMoved` keeps every move since the window last asked (a 4096 ring, `[Made]`), and `MovedNow` asks once per picture tick (a guest's war still uses `CopyMoved`). NetHost keeps using `CopyMoved` as the contract built it.
- The weak test counts every living member, walkers coming in included (the plan's review said leave walkers out). Leaving them out made a household that had just taken in a weak one read as weak itself and pass everyone on (a chain), which the plan forbids.

## What the joiner and lead must know
- medbug: `Tends` runs before `OnErrand` in `Bug()`. A Medbug that regroups has `ErrandRegroup`; Tends must give up its tick (`took = false`) when `Errand(i) != ErrandNone`, or Medbugs won't walk with the others. Also treat `_tends[self] == -1` in Board/Ride as let go (contract 5.1).
- melee: anything kept per body Id in the window (live ragdolls) should re-key through `Crowd.MovedNow.Of(sim)` as CrowdPart does. CrowdPart now hashes by `s.Born` wherever it hashed by Id: keep that when merging.
- Detach's moves reach this PC's window and the guest (the reviewer confirmed `CopyMoved` gets them).
- medbug: its new `OrderKind.Chrism` refusal for a missing nest should use `GoneWhy(o.Group)` like the others. bugmove's per-place `_carcass` ring and other tracks' per-place arrays are not reset by `MoveInto`/`Vacate`: the joiner adds them to `Clean`.
- The crash check should reach: corpses lying in the target (swap), a carrier walking to one of them, a weak household with a bug carrying something (follow and wait), a grown Beadle still walking to it, a save taken while walkers run, a load with `RegroupTo = []`, fast time across a regroup.

## Needs the owner
Nothing.
