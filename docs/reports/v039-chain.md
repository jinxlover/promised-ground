# v0.3.9 report: v039-chain (issue 33: the chain of command)

Plan: `docs/v039/plan-v039-chain.md`. Nothing here has been seen in play: Release build only (0 errors, 18 warnings, as on main). No tests and no game runs, as the plan says.

## What it does now
- **A squad whose sergeant is dead** joins the nearest group with a real sergeant within 150 m, as a band, if there is room (60 men), and walks to where that group fights. Full groups are passed over.
- **None near:** after today's 2-8 s, the most senior man but the medic stands in (highest level, then experience; a rifleman wins a tie). He steadies the men half as much as a sergeant. The squad keeps looking every second.
- **Morale** follows the sergeant: the man's own, else the nearest one in his group, else the stand-in. Before, any first man on his feet counted as the leader.
- **Rout:** no sergeant and 30% of the men or fewer. They run to a sergeant within 250 m whose group keeps more than half its nerve, and join it. None: to the nearest hospital's yard, else the ship's meeting point. If the hospital falls on the way they pick another.
- **In the yard** they hold, mend at a bed's pace without taking a bed, then join the nearest sergeant with room anywhere, or wait there as a reserve.
- **The player's hand:** K and Ctrl+number mark the leaderless squads they make (and a squad whose sergeant was taken out) so they don't join up again by themselves. J clears it. An order to a routed squad ends its run.
- **Healed men stay soldiers** (owner F). One whose squad is gone keeps his place, kit and rank, and forms up in the hospital's yard by the same rule. Nobody becomes a worker.
- **Card words:** "Routed" (red), "Healing", "In reserve".

## Changed from the plan, and why
- A sergeant who is alive but running for a moment still counts as theirs for joining and routing. The owner said "the sergeant is dead"; otherwise one fright would move his squad into another for good.
- When a real sergeant comes back (healed), he takes the lead from the stand-in.
- In the yard they are told Hold, not Stop. Stop would fix each straggler where he stood, and the base's defence could call them out while they heal.
- A squad that runs for the yard leaves its band first, so the rest of that band isn't pulled along when it later joins somebody.
- A squad with no way on to the yard is sent again every ten seconds.
- A squad that joins stops up to 12 m to its own side of the point, so two squads don't stand on one spot.
- Rallies skips a squad running or healing, not a reserve: if bugs reach a waiting reserve, its running men look for cover as usual.
- Hold fire, stance and post clicks don't end a rout; other orders do.
- `ToWorker` is gone. `_toWorker` stays only so that v0.3.8 saves still open (the save format can't drop an array); a man waiting in such a save forms up as a soldier.
- Engineers healed with their team gone stay Engineers and go to the ship's meeting point. They used to become workers.

## Known effects
- A Ctrl+number group of more than 9 men is a band, so it loses its mark after a second: if every sergeant in it dies it may join a group near by.
- A healed sergeant whose squad is gone is a group of one: he waits at the hospital, and leaderless squads within 150 m join him.
- The computer player's crate, scout and kit errands skip banded squads, so automatic joins leave it fewer errand squads.
- Only foot soldiers take part (Clearing squads too). Engineers keep the old hand-over; crews and vehicles are unchanged.
- After a load, "who steadies whom" is worked out again within a second.

## Cost
Once a second on one thread; the search runs only for leaderless squads. Nothing is allocated. Per man, one more read and one multiply.

## For the crash check at the join
The list is in the plan ("What the one crash check must exercise").
