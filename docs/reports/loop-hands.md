# Track loop/hands: report

Copy: E:/Dirtside-data/wt/loop-hands, branch loop/hands, now on loop/base c704f64. **State: second run, building the whole brief (CONTROLS.md).** The question at the end of the first run is answered: yes, all of it.

## Second run: the whole brief (5 December 2026)
**State: built and checked, not yet joined.** Everything of goals 2 to 7 below stands; goal 1 (who opens fire, officers, broken men) was the first run's and is kept.

**Try it:** a new war, select a squad. Right click: go. Hold the right button and drag: ghosts show where each man will stand; let go. A then click (Classic; R with WASD): attack-move, before the war hold the button one second. S (Y): stop. Shift with any order: next. Z X C V or the buttons bottom left: formations. Menu > *Keys, how to play*.

### What was built
- **Rules (`BattleSim.Hands.cs`, new):** a queue of 8 per squad (Shift), **Stop** (drops the queue too, halts where they stand), **Face** (turn on the spot), **Post** (each man's place for the order in the same tick), **Patrol**, **Follow**, **formations** Line, Loose, Column, Ring, and **lines drawn with the mouse** (Move/Attack What = 1). `CopyPosts` for many squads at once: squads on one line share it by their men, never two men in one hole, and asking puts everything back. The same function (`PostsFor`) answers and carries out. Hold fire is **suspended** by an attack order and back when it ends, or at once on Stop, Hold or a move (only in a war).
- **No fixed directions in a war:** squads face the way they go or were told (`q.Face`), never "west"; **fall back (T)** goes to the nearest depot, bank or the ship that lies away from the bugs the squad knows of, and T again goes one further (`BackTo` in Steady.cs; build's `Rear` is no longer called). The old battle keeps its west.
- **Gun truck:** every order works on it (queue, Stop tested); its gunner looks and shoots from **2.6 m** up on the truck (`war.steady.eye`, F1), not from the ground.
- **Window:** every order key through `c.Map`; Classic A and S count only when **tapped** (< 0.3 s); right button acts on **release**; right click always moves, on a bug attacks, on a squad of ours follows; right-drag from a selected squad turns it; short drag with one squad only points (or always, as a choice on the keys page); **ghosts** from `CopyPosts`, sent as `Post` for each man then the order; **formations row and keys** (the lit one again: Auto); **order buttons** with their keys; the **one-second hold** before the war (red ring fills), switchable; **red** marks where an order or a queued point brings a squad into opening range of known bugs, **yellow** when bugs walk up to a squad (label "About to open fire. F holds them"); queued orders drawn numbered; Ctrl+A takes guns too, not Engineers; comma / full stop idle squad / Engineers; Tab next kind; Shift+number adds to a group; Ctrl+U back to the computer; L, Home, Backspace through the map too. Labels say hold fire and what waits.
- **Two layouts, the first question, the keys page** (`KeysPage.cs`): two big buttons on the first start, a page with every key (click, press another; taken: swap), *Classic again*, *WASD again*, and the two choices. **W A S D move the view only in the WASD layout.**
- **The strip at 50+ squads:** rows of cells no narrower than 38 points, up to four rows. 53 squads: 2 rows of 27 at 1600 wide, 58 points each at 1280 (`strip50.png`).

### Measured (all through `tools/run.py`)
- Rule tests (`WarOrdersTests`, 5): queue A then B then C, nine refused at eight; Stop halts (every man within 2.5 m) and empties the queue; Face turns everybody within 0.35 rad, nobody leaves his place; **ghosts: 33 men of three squads on one line, at most 1.37 m from their ghosts; a ring of 11, 1.35 m; a column of 11, 1.36 m**; the gun truck queues, stops, and **fires from 2.55 m**. Broken on purpose (Post ignored): a man stood 5.4 m from his ghost, the test failed.
- Kept from the first run and passing: green opens fire at 92 m, veterans 56, green with an officer 71; broken men run from the bugs, not to the ship. 27 rule tests (Orders, Hands, Save with `EverythingIsSavedOrMarked`, Order, Armed, War) pass; window: CommandTests, Tape, Camera, Saves, Settings: 40 pass.
- **Old battle unchanged:** `battle --hash --country` 7AF4A401445AFBE1 on 1, 3 and 10 threads after the rules changed.
- **Hidden window, every key in both layouts** (`tools/hands.smoke.txt`): **81 checks, 0 wrong.** Pictures in `E:/Dirtside-data/out/loop-hands/keys1` (first_question, classic_ghosts_held, classic_ring_held, keys_page). Strip: `tools/strip.smoke.txt`, 11 checks, 0 wrong.
- `planet --age` (4 threads, while other runs shared the PC): **cut off at 20 minutes in hour 5 of 10.** Hour 1: 465 MB kept, 1.47 ms a tick, 34x; hour 3: 577 MB, 2.72 ms; the war was lost at 3:20 (nobody gave orders); hour 5: 581 MB kept, ground 2,751 pages and falling, save 10.5 MB (13 ms still). Memory flat from hour 2; the ground does not grow.
- Also passing after the change: the generic hidden-window smoke (168 checks, 0 wrong, a recording replayed exactly) and the panels and tutorial smoke (55 checks, 0 wrong). A test that the same orders (ghosts, queue, patrol, face, stop) give the same war on 1 and 4 threads.

### For the joiner
- **Contracts, only added:** `Orders.cs`: `GroupInfo` gains `Suspended`, `Queued` (at the end). `State.cs` Squad: the queue fields (marked hands). `BattleSim.cs` Step: one call `Queues()` before the commander. `BattleSim.Orders.cs`: `Give` hands squad orders to `GiveHands`; `Send` now places through `PostsFor` (same result for plain orders). `Fires.cs`: Stop for guns; Hold in a war lets the shoot finish. `Men.cs`: two lines (idle look, the riding gunner's eye and muzzle). `Squads.cs`: two (hold fire, the arc's "west" only in the old battle). `WarData.cs`/`war.json`/`settings.json`: steady gains loose, tight, wide, ring, eye. Window: `PlayApp.cs` one line (camera letters by layout) and the look keys' text; `PlayMenu.cs` two lines (first question, keys page); `Ui.cs` one getter (`Typed`); `WarMap.cs`, `WarSight.cs` keys through the map; `Tutorial.cs` two texts. View.cs untouched.
- **Smoke scripts changed:** the generic smoke answers the first question (WASD, so its W check holds) and clicks *Keys, how to play*; the panels smoke answers Arrows first; `PlaySmoke.Commands.cs` uses T and Ctrl+U.
- `HOW TO PLAY.md` is in the main folder, not in this copy: its key list should take the new keys (A attacks, S stops, T falls back, Ctrl+U, Shift, Z X C V, right-drag).
- Options are kept with the keys in `play.json` (`option.hold`, `option.drag`), no new settings field.

### Not built, or only partly (honest list)
- Moving guns (pack, drag, set up), guns' hold fire, turning guns; minimap orders (A then left on the map); hold Alt to show orders and health; meeting points by right click on a building; the build bar's own rules beyond what panels built; aiming keys for guns (B smoke, N next shell). Ctrl+U does nothing in a war (the rules ignore Auto there).
- Ghosts are rings and a tick for the way each man looks, not see-through soldiers (stand-ins, as CLAUDE.md asks). "Can't get there" is not shown red. Many squads: ghosts appear at once; nothing waits for a slow answer.
- Formation "Auto" is a line. Troops keep no formation while walking; they go to their own ghost places.

## First run (kept for the record)
### What started the first run, and what I build
The run was started by the user's four words *"Add one armed vehicle"*. The brief for this track is the whole of
CONTROLS.md (orders on keys, ghosts, two layouts, keys page, strip at 50 squads), which is far more than those words.
The harness says the user's words win. So this run builds only what HANDS owes the armed vehicle:
- **The soldiers' rules for opening fire** (the vehicle gets them too): green opens early, far and badly; veterans and
  officers wait and hit more. `Steady.cs`, numbers in `war.json` steady.
- **Its ordinary orders** (move, attack, attack-move, hold, fall back): these exist for squads already.
- **Broken men and crews run away from the bugs**, not to the ship 18 km off (`RearOf`).

### The question for the owner (answered: yes, all of it)
Should this track also build the rest of CONTROLS.md now (all the keys, ghosts, formations, two layouts, keys page)?
That is many hours of work you did not ask for in this run. Say so and it starts from here.

### Done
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

### Measured (first run)
- Twelve bugs walk at a lone squad: first shot **green 92 m, veterans 56 m, green with an officer 71 m** (opens from 94, 51, 72).
- Broken men: run point 150 m straight away from the bugs; with the old rule they ran east towards the ship. Both tests
  failed when the rule was broken on purpose.
- Old battle unchanged: `battle --hash --country` gives 7AF4A401445AFBE1 before and after, same on 1, 3 and 10 threads.
- 16 tests pass (WarTests, SaveTests with EverythingIsSavedOrMarked, WarHandsTests).

### For whoever builds the armed truck (first run)
- **Make its crew a squad** (an index below `Infantry`, raised like any squad). Then it has, with no more work:
  move, attack, attack-move, attack this, hold, fall back (`Give` in `BattleSim.Orders.cs`), and the soldiers' rule for
  opening fire (`Look` in `Men.cs` uses `OpensFrom(q)`, `Shot` uses `Aims(q)`), experience from its kills, and an
  officer's help when one is within 40 m. Officers join only `Trade.Soldiers` squads.
- **Not done here:** a gunner riding a truck doesn't look or shoot today (`Men.cs`: `if (b.Riding) { RidesAlong(...); return; }`).
  The truck's own gunner must be let through to `Look` and `Shoot` there. That belongs with the truck.

### Not built in the first run (built in the second)
Goals 2 to 6 of the brief: orders on keys through `c.Map`, queue, Stop, Face, Post, ghosts with `CopyPosts`, formations,
two key layouts and the keys page, the one-second hold and warnings, the strip at 50 squads, the hidden-window key script.
