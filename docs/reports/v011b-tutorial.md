# v011b, track tutorial (the tutorial-run notes, 6 December 2026)

Branch `track/v011b-tutorial`, worktree `E:/Dirtside-data/wt/v011b-tutorial`, from v011b (c6cb8b4).
Notes: `E:/Dirtside-data/v011-play/tutorial-run/NOTES.md`. Every note below fixed in `src/Dirtside/Play/Tutorial.cs` unless named.

| Note | What was done |
|---|---|
| 1 | Box buttons are as wide as their words; one that doesn't fit beside the others goes on its own line. "End tutorial" is never cut. |
| 8 | Step 7 lights the whole starter base at once (no more one building at a time), the view takes in ship and base below the box. The box moves to the left or right top when it would cover what is lit. |
| 9 | Step 8 points at the Engineers' card at the bottom (strip held up; `CommandsDraw.cs` names it `squads.engineers`), Engineers lit on the land. One Engineer clicked alone also passes the step. |
| 14 | One name: "build zone". The view goes to the zone's edge and the edge line is drawn while the step is on. |
| 15, 26 | A step already done when it begins shows Next and waits (no more passing unseen). A step done while on stays leastSeconds saying "Done.". The works' step needs the player's own click on Rounds (`recipe rounds`). Time still drops to 1x when a step ends (owner's A3 22 yes) and the next step says "Speed back to 1x.". |
| 16 | Arrow logic unchanged: it only points at a button wholly on the window; the panel fit is the window track's. |
| 19 | The depot step frames the depot (whole, below the box) when it begins. |
| 22, 24 | "The lit squad" is the squad the player picked (else nearest the ship). The crate step frames it when it begins and keeps it lit while Engineers, Build and Ammo crate are clicked. The view never moves once the player has begun a step. |
| 31 | Steps 23-30 frame the squad being ordered and keep it lit; while it moves the view follows it (a glide at most every 2 s). |
| 32 | The Shift line is its own step, "queue" (needs a Shift order; new deed `order queued` in `CommandsOrders.cs`). |
| 35 | The added hint is kept. |
| 36 | The buttons come right after the step words; hint, place, done and speed lines go below them, so a line coming or going never moves a button. (Cause: the hint line timed out after 6 s and the buttons jumped up a line.) |
| 38 | Split in two: "men" (click one soldier, right-click: only he goes; passes on that order) and "split" (Ctrl+1). Wording follows CONTROLS.md 1d, "a new squad on that number": "Hold Ctrl and press 1: the soldiers you selected become a new squad. Press 1 to select it again." It no longer promises the squad's name. |

Data: `data/interface.json` tutorial: `lower` (0.12), `room` (1.6). View.cs not touched. 33 steps now.

## Checks (`tests/Dirtside.Tests/V011bTutorialTests.cs`, plus updated `V011TutorialTests`, `B5TutorialTests`)
Each seen failing once on purpose: box lines above the buttons (Box_buttons_stand_still_and_fit), done-at-start passing by itself (A_step_done...), crate step without its framing (The_view_goes_first...), lone Engineer not counted (One_Engineer...), works' step without the click (A_step_done...). All 15 tutorial/panel/card checks pass. `PlaySmoke.Panels.cs` walk updated for the new steps (not run: the owner runs the game).

## For the owner to see in game
The box moving aside, the framing below the box, the build zone line, the squad followed in 23-30.

## Review (6 December 2026)
Checked each note this track owns (1, 8, 9, 14, 15, 16, 19, 22, 24, 26, 31, 32, 35, 36, 38) against the code. Three defects fixed in `Tutorial.cs`:
- **Note 38, "men" passed without the man's order:** an order to the whole squad, then a click on one soldier, passed the step at the click. It now passes only on an order given while one man is in hand.
- **Notes 36 and 8, the box could jump under the mouse again:** the box moved aside when it covered what is lit, and back when it no longer did. With a walking squad, or a hint line making the box taller, it could flip between middle and side, which moves the buttons. Now once it moves aside it stays there until the step ends.
- **Note 31, the view fought the player:** the follow in the order steps pulled the view back every 2 s to a squad standing still if the player looked elsewhere. It now follows only while the squad really moves (2 m or more between looks).
Check `Men_step_needs_the_man_ordered` added; seen failing with the old "men" rule and again with the follow ungated. The 5 V011b tutorial checks pass.
Left as they are: note 16 depends on the window track fitting the Engineers' panel (note 10). Note 38's "Ctrl+1 made Squad 14": a squad's name is its own number and "Squad 1" already exists, so naming it by the key would give two squads the same name. The step now promises only the key ("Press 1 to select it again"). A step finished after its 3 seconds passes at once without "Done." (the next step shows), as before.
