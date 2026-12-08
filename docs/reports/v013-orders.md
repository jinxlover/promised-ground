# v0.1.3 track: orders

Branch `track/v013-orders`, worktree `E:/Dirtside-data/wt/v013-orders`. Problem numbers are those of `E:/Dirtside-data/v012-play/playtest/REPORT.md`. Builds with no new warnings (49, all older).

| # | What was wrong | What I did | Only the owner's play shows |
|---|---|---|---|
| 3 | Clicking a transport's map sign selected nothing and cleared the hand | A transport's sign now names its transport (`WarMarks.TrucksUnder`); a click takes it as a click on it would, Shift adds, Ctrl every one on screen, twice follows it; a sign of several takes them all. A truck with a group (gun truck) goes the squad way | That the click feels right zoomed out |
| 15 | Get crate on an empty depot looked sent and did nothing | The rules say why a Get crate was refused (`FetchWhy`: "Depot empty", "None of those there", "Too few men", ...); the hands show that and don't mark the order as sent | The message on screen |
| 37 | Many squads on one click went to a block of rows, paths crossing | The rules' `LineUp` forms the chosen formation (Auto is a line): Line/Loose one line across the way, a stretch per squad; Column one column along the way, the squad furthest ahead in front; Ring one ring round the click for all (one shape, `LayShared`). Each squad takes the slot on its own side (sorted across the way / along it / round it), so ways don't cross. Guns or vehicles in the same hand get a point behind | How it looks with 10+ squads |
| 41 | Join on too many squads did nothing | Joins given together fill one squad (band) to 60, men split off the next squad to top it up (into free squad slots), the rest go on into the next; the last keeps the remainder. 10 x 11 men: 60 and 50, both selected. Never refused for size now | The panel after a big join |
| 9 | ~110 seen bugs roamed the base with idle squads 40-140 m off | Cause: squads standing idle ("Holding", not H) never moved to bugs outside their opening range, and men chose the nearest bug even when their rounds could not get through its plate (Shield/Tunnel bug fronts). Now: (a) men rank bugs by what their rounds would put through from where they stand; one they can't hurt only when nothing else is there; (b) once a second, bugs inside our influence that any squad sees, and bugs that struck our people in the last 15 s, are intruders; an idle rifle squad within 250 m attack-moves to 45 m short of the nearest, again while out of reach, and walks back after 20 s quiet. Not for squads told Hold (H), holding fire, forced, in a bunker or truck, carrying a crate, the AI commander's, or the one you drive. Any player order ends it. Numbers in `tactics.json selfCare.defend*`, in the settings | Whether they now defend the base at night as wanted |
| 34 | A rifleman sat perched on the trench's back edge for good | Cause: a man held up within "close enough" of his post stopped where he was, which on a trench is its rim. Now a man held up short of a post in a dug trench, still out of it, takes the nearest free place on its floor as his post (`IntoTrench`). A full trench also packs men half a place closer before anyone stands behind it | That nobody perches |
| 14 | The ammunition works waited for copper the ship held | The ship's hidden hold-back (`supply.shipKeeps`, 100 of each ore) is removed from the rules, data and settings: works get all the ship holds | The works filling |

**View.cs:** not changed. **WarView.cs** (the war's view contract) gained one read-only member, `IWar.FetchWhy`; `Orders.cs` (`ICommanded`) gained `CopyJoined`; `IMarks` (renderer side) gained `TrucksUnder`.

**Crash checks** (each seen failing once, then passing): `tests/Dirtside.Sim.Tests/V013OrdersTests.cs` (6) and `tests/Dirtside.Tests/V013OrdersUiTests.cs` (1). Broken on purpose: rows put back in Line; join refused past 5 squads; the "Depot empty" words blanked; the hold-back of 100 put back; IntoTrench refusing; DefendTick never called; TrucksUnder reading groups. Two older checks were brought to the new Join rule (`V012SquadTests` check 2, `V012CrashTests` cap section): a full band takes nobody more, no refusal.

## Questions for the owner
- #9: squads that fell back by themselves (hopeless) still hold where they fell back, as you set; they don't come out to defend. Should they?
- #9: should Engineers also go for bugs in the base? Now only rifle squads do.
- #9: squads in a dug trench go out for bugs in the base they can't reach, unless told Hold (H). Should they stay in?
- #41: big joins move men between squads to make exact 60s (as Ctrl+number splits do). Fine?

## Review (8 Dec)
Checked each item against the playtest evidence and the owner's notes. #3, #37, #41, #14 hold up as built. Fixed:
- **#15:** a Get crate stopped before the rules looked at it kept the last one's words (a fresh "" read as sent). Now every Get crate starts at "Can't fetch". With every squad in hand already carrying, the hands said "Too few men"; now "Already carrying". Check added, seen failing once.
- **#9:** squads only went for bugs a squad saw or that struck our people; at night the base's lights and posts see more. Bugs any eye of ours sees now inside our influence (the top bar's "Bugs seen") are intruders too. The new target choice had dropped the first battle's own rule for Shoveller and Bier fronts; put back for the first battle only (a war reckons every plate).
- **#34:** a man held up again after stepping into the trench could swap floor places for ever. He steps down once per post now (`Stepped`), then stops as before.
- Questions for the owner (added): squads holding a dug trench also go out for bugs in the base out of their reach, unless told Hold (H). Keep them in?
