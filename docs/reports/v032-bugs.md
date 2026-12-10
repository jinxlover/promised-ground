# v0.3.2 track: bugs (G05 the Psybug's summons, G08 patrols)

Branch `track/v032-bugs` from `5acdd415`. Plan: `E:/Dirtside-data/v032-prep/plan-v032-bugs.md` (the contract wins on names). Release build: 0 errors, no new warnings.
No tests written or run; the game was never run.

## Done
- **Summons (G05).** A computer patrol's Psybug that sees men within `summon.see` stops (after the Hive's seat) and rears up (Act.Summon, a new clip). Killed in `summon.seconds`: nothing comes.
  Heard: the nearest household at rest within `summon.reach` (its colony's own stock, `summon.food` paid) runs into its burrow mouth, travels underground (Inside, as a tunnel's), the ground
  heaves `summon.near` from the Psybug (never within `summon.clear` of a man; with "beneath", under one), a `bug_hole` stands during the heave (blown: `tunnel.crushed` die, the rest turn
  back; filled: all turn back), then they come up `summon.pour` a second and go for the men. After `summon.calm` with nobody seen they walk home. The hole stays; hurting it wakes the
  answer's colony (not the whole Hive). New file `War/BattleSim.War.Summon.cs`.
- **Patrols (G08).** Each standing colony keeps `patrol.each` patrols of `patrol.size`; the Hive's place `patrol.hive` once turned. Round: its gardens, out wide, the nearest other place's
  gardens (within `patrol.far`), back wide; no neighbour: a ring. Seeing men: summon, fight (`patrol.odds`, `patrol.close`, stung), or run home with the news; `patrol.calm` back to the
  round; `patrol.flee` runs home. Rested patrols go out again; lost ones replaced (paid like scouts). New file `War/BattleSim.War.Patrol.cs`.
- **The bug player:** Summon button (no key) and Patrol (P; Shift+clicks add points via the window's loop). Refusals "No Beadle free", "Summoned lately", "Busy". No automatic patrols.
- **Clip:** `assets/anim/bug_beadle_summon.wlanim` (tools/blender/bugs/beadle.py `summon`, numpy only); act in `bug_beadle.body.json`. **Icon:** `order.summon` (tools/icons/v012/v032bugs.py), sheet remade.
- **Words:** hover 11 "Summoning", 12 "Patrolling"; household card "Summoning", "Answering", "Patrolling", and "Underground" (all of it below) instead of "Lost".
- **Docs:** CONTROLS 1h.6 and the household table; GAME_BIBLE 8.36 and the word Summons; ONLINE (heaves note); CONTRACTS household row. `tools/release_needs.d/v032-bugs.txt`.

## Review fixes (after the reviewer's pass)
- **Hole blown or filled while they come up:** the rest still underground now fall back as a tunnel's do (blown: `tunnel.crushed` die; the rest come up at their own burrow). Those already up fight on and walk home after `summon.calm`.
- **One crater, not two:** a summons hole blown in gets its crater once, when it is blown (BlownIn); the summons no longer digs a second.
- **Patrol rest counts from getting home** (new `patrol.homeAt`, 60 m): a patrol running home with news, or cut down, is no longer turned back onto its round on the way.
- **"Command the bugs too" mid-summons:** a computer's summons waiting or calling is dropped (the Psybug is the person's to move); one already underground opens without the hand and its household takes the person's orders.
- **Food:** the household's free bodies are counted before the food is paid; nobody got under in `summon.late`: the food comes back.
- **Numbers:** the sting window is `patrol.stung` (5 s); the beneath search uses `summon.see` (no 60 m floor); hole re-tries step a hole's width (from `tunnel.hole`). Not moved: the 0.45 rad steps of the spot search (how finely it looks round for open ground, like the 11 tries; not a rule of play).
- **Docs:** the agent-written slogan under GAME_BIBLE 8.36 is gone (slogans are the owner's). Letter's doc comment back on Letter (HiveState.cs).
- Data: hive.json `patrol.homeAt`, `patrol.stung` with settings.json lines; V032Data.cs PatrolData two fields (this track's record only).

## Report lines (picture border)
- View.cs, WarView.cs, SideView.cs: none by this track (the contract added Act.Summon and the Doing comments).

## Contract deviations
- `_upAt` and all patrol arrays are sized lazily in the track's own file (`SizePatrols`), not in HiveMail.cs `SizeMind`: HiveMail.cs is not touched at all.
- Summons too many at once answers "busy" (the "full" word reads "Queue full").
- Added `HiveMind.SummonHole*` ring and one line in `PlaceOfWork` (HiveOpen.cs, mine) so a summons hole belongs to its answer's colony.

## For the joiner
- Touched shared files only on the contract's lines: Hive.cs, HiveOpen.cs, HiveDig.cs (MovingHeaves, `_heaves` size), HiveState.cs, BugHand.cs, Cheats.cs (Doing), Regroup.cs (Nearest),
  CommandPanel.cs (CSummon line, Nest row, one case, one word), HoverLabel.cs (one line). The icon atlas is regenerated: remake it after the join.
- Free, Defend, Employable, ColonyScouts needed nothing (Doing == Home only); the watcher pick and the scouts' re-send skip patrols.
- The crash check should include: a patrol's summons answered and one with the Psybug killed; a heave blown; the same war as the bugs (Summon, Patrol).
