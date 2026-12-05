# Track loop/hands: report

Copy: E:/Dirtside-data/wt/loop-hands, branch loop/hands, now on loop/base c704f64. **State: second run, building the whole brief (CONTROLS.md).** The question at the end of the first run is answered: yes, all of it.

## Second run: plan and progress (kept current)
1. Rules: queue of 8 with Shift, Stop, Face, Post, Patrol, Follow, hold fire suspended by attacks, fall back away from the bugs, no fixed "west". **in progress**
2. Rules: CopyPosts for many squads, one calculation for answering and carrying out; formations Line, Loose, Column, Ring; lines drawn with the mouse.
3. Gun truck: every order; the gunner sees and shoots from up on the truck.
4. Window: every key through c.Map, both layouts, tap rule, right button on release, ghosts, formations row, one-second hold, red and yellow warnings, Ctrl+A, idle keys, Tab, Shift+number.
5. First question, keys page (KeysPage.cs), WASD only in that layout. Strip at 50+ squads.
6. Proofs: rule tests, ghost test (broken once), hidden-window key script in both layouts.

## First run (kept for the record)
### What started the first run, and what I build
The run was started by the user's four words *"Add one armed vehicle"*. The brief for this track is the whole of
CONTROLS.md (orders on keys, ghosts, two layouts, keys page, strip at 50 squads), which is far more than those words.
The harness says the user's words win. So this run builds only what HANDS owes the armed vehicle:
- **The soldiers' rules for opening fire** (the vehicle gets them too): green opens early, far and badly; veterans and
  officers wait and hit more. `Steady.cs`, numbers in `war.json` steady.
- **Its ordinary orders** (move, attack, attack-move, hold, fall back): these exist for squads already.
- **Broken men and crews run away from the bugs**, not to the ship 18 km off (`RearOf`).

## The question for the owner
Should this track also build the rest of CONTROLS.md now (all the keys, ghosts, formations, two layouts, keys page)?
That is many hours of work you did not ask for in this run. Say so and it starts from here.

## Done
- **Who opens fire when** (`BattleSim.War.Steady.cs`). Experience is the bugs a squad has brought down (counted where a
  round kills, one guarded line in `BattleSim.Fight.cs`). Officers: `steady.landed` (2) land with the ship, more are made
  at the ship (`Commission`: the nearest squad of soldiers without one; its leader takes the post, lost when he dies).
  An officer counts for his squad and every squad within 40 m. The label says *green / seasoned / veterans* and *officer*
  (only in a war). New numbers on F1: officers who land, how far broken men run.
- **Broken men run 150 m away from the bugs their squad knows of** (`RearOf`), or towards home if they know of none,
  never all the way to the ship. The old battle still uses the squad's rear.
- Shared files touched: `State.cs` (Squad: Officer, OfficerId, Sure, Led, FleeX, FleeZ), `BattleSim.War.cs` (one line in
  `SettleWar`: officers land), `BattleSim.Fight.cs` (one line: a kill counts for the shooter's squad, war only),
  `WarData.cs` (`SteadyData` + Landed, Flee). `View.cs` and `Orders.cs` untouched.

## Measured
- Twelve bugs walk at a lone squad: first shot **green 92 m, veterans 56 m, green with an officer 71 m** (opens from 94, 51, 72).
- Broken men: run point 150 m straight away from the bugs; with the old rule they ran east towards the ship. Both tests
  failed when the rule was broken on purpose.
- Old battle unchanged: `battle --hash --country` gives 7AF4A401445AFBE1 before and after, same on 1, 3 and 10 threads.
- 16 tests pass (WarTests, SaveTests with EverythingIsSavedOrMarked, WarHandsTests).

## For whoever builds the armed truck (BUILD) and joins
- **Make its crew a squad** (an index below `Infantry`, raised like any squad). Then it has, with no more work:
  move, attack, attack-move, attack this, hold, fall back (`Give` in `BattleSim.Orders.cs`), and the soldiers' rule for
  opening fire (`Look` in `Men.cs` uses `OpensFrom(q)`, `Shot` uses `Aims(q)`), experience from its kills, and an
  officer's help when one is within 40 m. Officers join only `Trade.Soldiers` squads.
- **Not done here:** a gunner riding a truck doesn't look or shoot today (`Men.cs`: `if (b.Riding) { RidesAlong(...); return; }`).
  The truck's own gunner must be let through to `Look` and `Shoot` there. That belongs with the truck.

## Not built (waits for the owner's answer above)
Goals 2 to 6 of the brief: orders on keys through `c.Map`, queue, Stop, Face, Post, ghosts with `CopyPosts`, formations,
two key layouts and the keys page, the one-second hold and warnings, the strip at 50 squads, the hidden-window key script.
