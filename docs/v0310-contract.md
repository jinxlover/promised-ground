# v0.3.10: human aircraft, and soldiers who say what is happening to them

The entry page for v0.3.10. Read this first, then your issue, then the plan your issue names. Everything is in the repo, so any PC can build it. (In the repo this page is `docs/v0310-contract.md` and the files below are in `docs/v0310/`.)

The owner, 12 December 2026: *"plan the next version around releasing aircraft for humans look at the helldivers strike craft and call ins"*, and *"Also in the next update running comments from the soldiers about their situation when zoomed in when zoomed out they dont appear, dont overspam it look to defilade"*. The owner named both, so "fixes only" does not stop them.

## What the owner decided (word for word; nothing is open)
| About | Their words | So |
|---|---|---|
| The strip | *"Airstrip is proper scale, aircraft live in hangers you build as add-ons to the airstrip."* | 600 m, hangars snap on |
| Which aircraft | *"sure"* | Strike craft, gunship, lifter. Heavy bomber and drones later |
| Names | *"Sparrow, Billygoat, Lifter Mach 1. Those are the new names"* | Never "Lifter" alone on a button |
| Who shoots them down | *"a new Anti Air bug that fires heat seeking missiles. It's rare and expensive for the bug side"* | Rocket bug to our men, Snuffer to itself: yes to both names |
| Who decides a strike | *"airstrikes are decisions the commander makes, they can request an airstrike with speech bubbles and radio calls from you the player but they dont do it themselves"* | Sergeants ask. The player clicks |
| A line bombed without asking each time | *"No"* | **Cut. Every strike is the player's own click. No standing strike, no automatic strike, of any kind** |
| Landing men | *"Lands them and ropes, you can choose."* | Both, a row of two |
| A Lifter Mach 1 fetching wounded by itself | *"No only when crewed by medics"* | Only one with a Medic team aboard (plan 20, 5.7). Any other: when told, or on a route the player set |
| Crews of a shot aircraft | *"They die ."* | So does everybody a Lifter Mach 1 carries |
| Sound | *"Go find a better sound pipeline and make the sounds and put them in without me checking."* | No board. The sound model with its licence and the two judge models: yes |
| The soldiers' lines as written | yes | Every [LINE SLOT] stays silent until the owner writes it |

An answer adds to the job. It never replaces the rest of it.

## Who does what
- **Basement PC** (`pc:basement`): all the code of the game, one pull request each, merged by itself on `REVIEW: CLEAN`. It also writes and runs the one crash check.
- **Upstairs PC** (`pc:upstairs`): the docs, the models, the pictures (icons and cards), the clips, the sound (its mixer and wiring too), the review of the whole release, and the release itself.
- Never take an issue with the other PC's label. Comment "taking this" first (`docs/TEAMWORK.md`).

## The files (`docs/v0310/`)
| File | What it is |
|---|---|
| `20-aircraft-plan.md` | Aircraft, strip, hangars, Rocket bug: what, why, first numbers (9), tracks (10) |
| `21-comments-plan.md` | The soldiers' comments: when, how, limits, tracks C0 to C4 |
| `soldier-lines.md` | The words themselves |
| `16-sound-pipeline.md` | Mixer repairs, where each of the 88 sounds comes from, the checks |
| `10-` to `15-` | The studies behind them |

**What wins, in order:** the owner's newest words; this page; `soldier-lines.md` for what a man says; plans 20 and 21, third version; 16 for how a sound is made; `docs/ONLINE.md` section 16 for what travels online (orders, fields, ids); the studies. Version 1 of plan 20 is not in the repo: nothing in it counts.

## Order of the pull requests
| Step | Basement | Upstairs, beside it |
|---|---|---|
| 1 | - | **docs** (merged first: the review reads the top of `PLAN.md`) |
| 2 | **small fixes** | **mixer**, then **sounds**; **models: strip and hangar**, **aircraft**, **Rocket bug**; **clips**; then **icons and cards** (the cards are renders of the models). None waits for code |
| 3 | **contract** (plays as v0.3.9; online protocol 8 to 9, once) | |
| 4 | **craft**, **strip**; **lines**, **bubble**, **talk** beside them | |
| 5 | **hangar** | |
| 6 | **strike**, **down** | |
| 7 | **Rocket bug**, **cover**, **lift** | |
| 8 | **medics' lifter**, then **asks**, then **bugs and minds** | |
| 9 | **picture** (needs the models), then **hand** (needs the icons) | |
| 10 | **air comments**, **Spectate** | **sound wiring** |
| 11 | - | **review of the whole release** |
| 12 | **review fixes**, then **join: the one crash check** | fixes in its own files |
| 13 | - | **release** |

Two pull requests at a time at most on one PC, and only if they share no file. Nothing is dropped or trimmed to make it fit. The Strike, Cover and Lift tiles, the Aircraft page and the research cards stay hidden until **hand** is in, so main can be played at any moment.

## Lanes: several sessions at once
The owner, 12 December 2026: *"You're also allowed to tap other sessions on the downstairs PC to join you and submit work so that you can have multiple multi-agent workflows at once"*. Each basement session takes one lane, works in its **own worktree** (`E:/Dirtside-data/wt/<track>`), and runs workflows of its own inside it. Two sessions never hold one issue: the comment "taking this", with the lane's letter, is the claim. With one session, go down the table of steps above.

| Lane | Issues, in order |
|---|---|
| **A, the air** | small fixes, contract, craft, strike, Rocket bug, medics' lifter, asks, bugs and minds |
| **B, the ground under it** | strip, hangar, down, cover, lift, picture |
| **C, the men's words and the hand** | lines, bubble, talk, hand, air comments, Spectate |

Lanes B and C start when **contract** is merged. An issue still waits for everything it depends on, whichever lane that is in. A lane with nothing free helps another: say so on the issue. The graphics card is shared: `tools/run.py --gpu` queues on one PC.

## Notes for the next agent
`docs/DEV_NOTES.md`. The owner wants notes for future patches written as we go. Read it before your first edit. When your track taught you something the next agent would have to find out again, add the line in the same pull request.

## Rules that bite here
- Never push to `main`, never force-push, never put a secret in git. No version change and no lobby deploy outside the release issue.
- **Re-check each file and line before you edit.** They were read on `main` at `5fa35370`.
- **New code in new files.** A shared file is changed only by the track named for it (plan 20, 10). `Overhead.cs` belongs to **strike**, `Labels.cs` to **bubble**, `View.cs`, `WarView.cs`, `Orders.cs` and `Wire.cs` to **contract**; a change there by anybody else is a line in the report.
- **The lesson of v0.3.9: clear what you keep.** Its one crash was a medic moved to another place in the list with his old job left behind. So every new array kept by body, squad, building, aircraft, bay, strip piece or request is cleared **wherever such a slot is moved, freed or used again**: `NewSquad`, `MergeInto`, `CareMoves`, a split or merged squad, a fallen building, a lost or unmade aircraft, a loaded save. Each report ends with a table: array, kept by what, the line that clears it. No table, no merge.
- **Numbers** live in `data/`, each with a settings line. First numbers only: no tuning rounds. No setting that switches old and new behaviour, and none that can go low enough to act as one.
- **Nothing allocated** per tick, per frame, per body or per sound.
- **No checks of how things behave, and the game is not run.** Release build, 0 errors, no new warnings. One crash check, once, after everything is in; then it is deleted. Anything that runs the game is a short written request to the owner.
- **Real models and pictures, no stand-ins.** The register line in `GAME_BIBLE.md` is written before the model is made.
- Player words are short and plain. Other games are named only in these notes, and nothing of theirs is copied. No spoken voices.
- Old saves may break. No AI commander (`War/Commander.cs`) work. No sound played aloud, no window opened.
- Downloads: the recordings and models named in `16-sound-pipeline.md` and Mixamo moves are allowed. Anything else, anything paid, any install: ask first.
- Keep it resumable: write `docs/reports/v0310-<track>.md` early, commit small, push often. If a branch exists already, read its report and go on from there.
- Commit messages end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Before the release: a review with a sceptic for each area
v0.3.9's pull requests were each `REVIEW: CLEAN`, and reading the release as a whole still found a crash and about eleven faults. So, before the crash check, fresh agents who built none of it read everything new since v0.3.9 **together**, one area each:
1. Slots and leftovers: every table of the rule above, checked against the code.
2. Passengers: `Where` 7, riders, medics aboard, men on ropes, dying aboard, save and load in the air.
3. Strip, ground and hangars: pieces, breaking, mending, slots of fallen hangars, the guest's ground.
4. Strikes and orders: no path by which a strike flies without the player's click, the person's or the computer's own.
5. Rocket bug and darts. 6. Online and saves: every gate, every new field both ways. 7. Picture, labels, overlaps. 8. Sound: no allocation, limits, the side that may hear it. 9. Comments: leaks, limits, `AskNow`.

**Every finding goes to a second agent whose only job is to prove it wrong** from the code. What survives is fixed; the rest is listed with the reason.

## The one crash check
Last, after the review's fixes, so it runs on what is released. What it walks through is in plan 20, section 10, and plan 21, section 8. It must fail once when broken on purpose. Its log says which scenes were reached: v0.3.9's first run passed with several scenes never happening. Rules only, no window, 3 minutes at most. Nothing that draws is covered: the owner sees that first, and the report says so.

## Default to know about
A Billygoat told to **Cover** a place fires at bugs inside that circle and comes back after reloading until the player stops it. It is an escort the player sends, so it stays as planned. If the owner says their "No" was meant for that too, it becomes one visit for one click: one rule in **cover**.
