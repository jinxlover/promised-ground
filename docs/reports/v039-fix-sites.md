# v0.3.9 fixes: building sites and errands (v039-fix-sites)

From the release review (`E:/Dirtside-data/v039-prep/release-review.txt`). Release build only: 0 errors, 18 warnings, as before. Nothing was run, so none of this has been seen in play.

**1. Engineers go back to their work.** Whenever a team is given a job or takes one (build, mend, repair, improve, plate, a hole, a queued job), it forgets the old move it was holding on to (`JobTaken`, `War/BattleSim.War.Intent.cs`). After falling back it returns to building. An order waiting behind the job with Shift is kept. In a band led by riflemen, the band's own last order still stands.

**2. Crate teams find their way.** On the way to the depot all four now follow the long way round rivers, walls and cliffs. The player's Get crate uses the same walk. Walking round something counts as progress, for at most `supply.crateRound` (600 m) without coming nearer; a team that truly stands still gives up as before. The same holds on the way back while the squad stands still. A carrier who really walks is no longer counted as held up, so the team isn't turned aside or made to stand for 12 s halfway round a wall and then set the crate down there (a second review found this). After its own fetch fails, a squad waits `supply.crateRetry` (60 s). Both numbers are in the balance panel.

**3. Parked vehicles drive out.** A vehicle whose middle is inside a building's block may plan a way through that one block, by the nearest side. All other buildings stay shut to it.

**4. Nobody is sealed in** (`War/BattleSim.War.StepOut.cs`). When a block goes up (work begins, or it is finished), every place kept inside it moves out through the nearer wall, and they walk there:
- squads' posts, the cover spots men chose for themselves (given up; they walk back to their posts), lone men's spots and patrol ends, idle labourers and those sent to stand there, resting bugs.
- **Wounded men inside:** medics and bearers may step into the block their man lies in, and carry him out.
- **A vehicle too damaged to leave:** its Engineers may step in to repair it.
- **A packed gun:** its crew may step in and drag it out. Guns in their pits and their crews are never inside a block.

**Known limits**
- Bugs in a nest deep asleep walk out when the nest wakes.
- A squad told Stop while it is still walking out stays inside until it gets another order, or the building is finished.
- Wall pieces, dug and laid stretch by stretch, are not part of this.
- A Medic team sent to a man still remembers its old move, as Engineers did. That is not fixed here.

**Saved:** three fields of a crate team, each squad's crate wait, and two fields of each body's walk. **Cost:** nothing each tick beyond one check for a medic, Engineer or gun crewman near his goal; the clearing runs only when a block goes up.
