# v021-side report (v0.2.1: play as Humans or Bugs)

Brief: E:/Dirtside-data/v021-prep/track-v021-side.md. Worktree E:/Dirtside-data/wt/v021-side, branch track/v021-side. Builds clean (Release). No tests written or run, game never run.

## Done
- Contract A-D copied byte-identically from 00-design.md in the first commit (1aeee1d5); untouched since.
- `WarSetup.Player` (saved in the save head and play.json; not in the planet key). `PlayerSideIs`, `ShipSeenByBugs` in `War/BattleSim.War.SideSight.cs`.
- Bugs' own eyes: `WarState.BugSight` (made in SettleWar in every war), `Structure.BugKnown/BugSeenAt/BugSeenBuilt/BugSeenHp/BugSeenRuin`, `StepBugSight` (twice a second, only in a bug war: nests not wild, bug buildings, the Hive's link and towers' reach for land), `BugSaw`, `ShipGuess`.
- Fog by viewer (`Viewer` through `BugEyes`/`ViewSight`): bodies hidden (BattleSim.cs:146), DeadView, Hidden, AsSeen/BuiltSeen/RuinSeen/HealthSeen, Hides, Seen/SeenVersion/SeenAt/WatchedAt, IWar.Watched/WatchedSide/WatchedVersion, CopyKnownBugs (human squads for a bug viewer), CopyTremors (true heads for a bug viewer), CopyHeard (0 for a bug viewer), CopyBuildings/Now/ShowWar (own always, theirs once seen, as last seen), guns drawn only where a bug watches, CopyPatches (FoundBugs), `War` (BugWarNow: Ours the Hive, Theirs the ship as seen, guess round the ship, human parts 0). Tread wear is laid at once in a bug war. Every ShowAll read in these files is ShowAllNow. Human war: each branch runs today's code.
- Fast time: `Lost()` does nothing in a bug war; `BugsLost()` at the wreck line and Build.cs:601; Quiet in a bug war stops on men near an awake nest or bug building ("Men nearby").
- New Game: "Play as" tabs; quickness reads/writes `war.humanAi.delay` for the bugs (shows and writes nothing until v021-humanai joins), re-read on a side change; wording by side; "How fast the Hive grows" and "How fast bugs adapt" hidden and not written in a bug war.
- Screen "mine": `PlayContext.Me`, `BugsPlayed`, `HivePlayed`; Commands* use `_me`; Ctrl+A picks own nests; strip shows nests (card.bug.hurrier, numbered from 1); right click on a man attacks it; after each order in a bug war `BugWhy` is said through `BugNames.Shown("why."+key, usual)`; Ctrl+U sends nests back to the swarm (Auto); the commander strip, direct control (T), Deconstruct, Copy, Kit panel, Records, enemy cargo trucks and labourers stand down. WarMarks/WarLabels/HoverLabel/CutAway by side; enemy squads shown as the red sign worded "men".
- Top bar in a bug war: Nests, Bugs, Psybugs (Coming in tip), Points, Men seen; words `count.*` via BugNames.
- Win/lose: `PlayApp.PlayerWon`, `EndWords(end, side)`, save line by side. BattleTape records and replays the side.
- LandMap glow starts at the ship whoever plays.

## View.cs / WarView.cs / SideView.cs / Orders.cs lines
- SideView.cs new (contract A); Orders.cs: four OrderKinds (contract C), nothing else.
- WarView.cs: `WarSetup.Player`; doc lines on IWar's "our side" (= the viewer's), KnownBugs and PatchNow.
- View.cs not touched.

## Choices made (not spelled out in the brief)
- Records panel closes in a bug war (its rows are the humans' goods and people).
- PlaySound left as is: its ours/theirs cues are by kind of body/building (clank vs soil), not by player; there is no victory/defeat music to switch. Hides() already follows the viewer.
- InfluenceLine is drawn only by WarBar (v021-bugui's); not touched here.
- CommandsCrates/Guns/Machines act only on chosen human groups, which a bug player cannot choose; no change needed.
- War.Ours/Theirs audit: PlayApp Start and CommandsCamera Home = the player's headquarters (Hive in a bug war, wanted); ResearchTree:116 and WarMap = v021-bugui's; LandMap = the ship (fixed).
- bug_names.json keys this track asks for (v021-bugui writes them): why.*, count.nests/.short, count.bugs/.short, count.psybugs/.short, count.coming, count.points/.short, count.men/.short, sign.nest, sign.nests, say.swarm. All have English fallbacks.

## Review fixes (after dcd3bee8)
- Crash fixed: changing "Play as" on New Game re-picks the quickness tab at once (`NewWar.PickQuick`), so it is never -1 when the tabs below read it the same frame.
- Fog: wire and trap pieces (`CopyPieces`) use `KnownToViewer`/`ShowAllNow`; supply lines (`CopyLines`) between works the bugs have not found, and roads (`CopyRoads`) where no bug has looked, are not shown to a bug viewer. Human war unchanged.
- LandMap glow: in a bug war the ship's start is the circle the bugs guess it in (as the Hive's is for the humans); the ship's true spot only when there is no guess. Left: glow never shows inside the humans' influence (EdgeDepth); districts sit far from starts, so this reads only once the humans have spread far. Lead's call.
- `EndWords` now uses `PlayerWon`; no victory/defeat music exists to drive with it. Records stays closed in a bug war (it has no win/loss rows).
- A bug building not yet started reads "Waiting for builder bugs" (key `label.waiting` in bug_names.json for v021-bugui, English fallback). The Engineers line never shows for bug works (their Teams stay 0).
- Joiner: `CopyRoads` is also read by the human Commander (`Commander.Base.cs:178`) through the same view; in a bug war it gets only the roads the bugs have seen. If v021-humanai runs that Commander in a bug war, give it unfogged roads.
