# v0.1.3, track text (branch `track/v013-text`)

The owner's YES items from the v0.1.2 playtest (`E:/Dirtside-data/v012-play/playtest/REPORT.md`). All done in code; never run in the game.

| # | What was wrong | What I did | Only the owner's play can confirm |
|---|---|---|---|
| 18, 39 | Squad tags said "11 left" | No count of men in any squad tag or label: short tags are "3: Holding", the long label "Squad 3, green: Holding" (bug nests too). The strip card keeps its small number and bar. | That the tags read well |
| 19 | Aim said "85 enemies seen there" and "Nobody can see it"; near circle twice the far one | One short line on the mark: "12 s", "12 s, unseen", "Next", or red "Ours inside". One rule for "seen" (`BattleSim.PatchSeen`): the middle is watched, or an enemy standing in the patch is. The aim, its circle and the real salvo all use it, so a spot where we see bugs gets the narrow circle. Enemies only count as seen where the place is seen. The howitzer tank's and the Sower's aims use the same one line (their "seen" is still judged at the middle, as before). | The circle sizes near and far |
| 20 | Orange lines across the screen close in; tags on long leader lines | Order lines end at the target and are at most `rts.leadReach` (0.45) of the view's width, fading toward the squad. A squad tag moves no further than `rts.labelReach` (40 points) from its men, or isn't drawn (the strip has it). Both numbers in `data/interface.json`. | How it looks at every zoom |
| 35 | Trench card: odd wording, "Health 100%" after a crater | The trench says only its name (its "means" is empty). Its card in hand shows the time for the piece being drawn (time per metre times length). Dug lines (trench, bank) show no health: shells never hurt their health, the crater reshapes the ground, so the number lied. | |
| 43 | "About to open fire" stayed up while firing | It goes once the rules say the squad fires ("Firing", "Attacking, firing", "On watch, firing") and stays gone while those bugs stay near. | |
| 6 | Blade bug said "Resting" in our trench while shot | New bug state "Fighting": at a man, striking, burning, spitting, or hit in the last moments. | |

**Sim changes:** `BattleSim.Fires.cs` (PatchSeen, Enemies guarded), `BattleSim.War.HiveMail.cs` (BugFights = 9). `View.cs` untouched.

**Crash checks** (each seen failing once by breaking the fix on purpose): `tests/Dirtside.Tests/V013TextTests.cs` (no counts in tags, short lines close in, aim and warning words), `tests/Dirtside.Sim.Tests/V013TextSimTests.cs` (hit bug says Fighting, seen follows a seen enemy, trench card plain). Updated `CommandTests.Drawing` to the new aim words. `OrderTests.SmokeHidesAndGunsRefuse` still passes. Build: no new warnings.

**Questions for the owner**
- #18/#39: the strip card at the bottom still shows a small number of men standing (beside its health bar). Kept, as it's a card, not a tag. Remove it too?
- #35: I also hid the health line on dug banks, for the same reason as trenches. OK?

## Review (v0.1.3 review pass)
Checked each item against the playtest evidence and the owner's notes. Kept: #18/#39 (no counts in tags or labels; vehicle panel's "Crew 3 of 4" is a panel, not a tag), #19 (one rule for "seen", the enemy count is zero where unseen, one short line), #43, #20 tags kept within 40 points of their men. Fixed:
- #6: "hit in the last moments" outranked every job, so a shot carrier or a bug falling back read "Fighting". Now at a man / striking still wins over any job; only-hit shows Fighting in place of Resting or Attacking, never over Carrying, Building, At work or Falling back.
- #35: with "Time is for each metre" gone, the build bar's hover card and the in-hand card before the first click showed a trench as "6 s", which reads as the whole trench. Now no time until a piece is drawn, then the piece's real time.
- #20: queued legs of a route (orange for queued attacks) were still drawn full length and could streak across the screen close in. They now use the same short line ending at the waypoint (squad routes, the chosen squads' queues, a single man's queue).
Not changed, noted: the howitzer tank and the Sower still judge "seen" at the middle (no enemy count is shown for them, so nothing contradicts). Checks: V013TextSimTests, V013TextTests, CommandTests.Drawing pass. View.cs untouched.
