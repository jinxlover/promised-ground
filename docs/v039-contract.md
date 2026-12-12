# v0.3.9: macro over micro, medics, and soldiers who look alive

The entry page for v0.3.9. Read this first, then your issue, then the plan your issue names. Everything is in the repo, so any PC can build it.

**Where it is built (the owner, 12 December 2026): "start the 0.3.9 work on the basement PC".** This replaces every older line, in these files or in an agent's memory, that says "not for the basement PC" or "post only after v0.3.8". v0.3.8 is merged and released.

## Who does what
- **Basement PC:** every issue labelled `pc:basement`, one pull request each, merged by itself on `REVIEW: CLEAN`. It also writes and runs the one crash check at the end.
- **Upstairs PC:** the release only (version, patch notes, play copy, zip, lobby deploy, GitHub release, the owner's message).

## Before the first branch
Main's history was rewritten on 11 December 2026 at 20:29 (same files, new hashes). Run `git fetch origin`. If your clone is older, move your local main to `origin/main` and start every branch from there. **Never merge or push a branch made from the old history:** it would bring the old commits back.

## The files (`docs/v039/`)
| File | What it is |
|---|---|
| `00-pillar-grill.md` | The owner's pillar and answers Q1-Q15 |
| `20-lineup.md` | T01-T19, the shared contract, the crash check, **the owner's answers A-H (at the end; they win)** |
| `10-`, `11-`, `12-*.md` | The maps of today's code behind the plans (each "Checked" part wins) |
| `plan-v039-*.md` | One plan per track of the first half |
| `40-owner-notes.md` | **The second half:** the owner's playtest notes of 11 December, with answers, as tracks N1-N8 |
| `infantry-gap-options.md` | Soldiers today against what we want, G1-G17 (the owner: all 17 go in) |
| `medic-study.md` | How a believable drag, stretcher and treatment look |

Where they disagree: the owner's newest words, then this page, then `40-owner-notes.md`, then `20-lineup.md`, then the plans, then the maps. An answer from the owner adds to the job. It never replaces it.

## Order of the pull requests
1. **docs** (this one).
2. **contract:** plays as v0.3.8.
3. **upkeep**, **hive** and **N1 small fixes**, in any order.
4. **chain**, then **orders**, then **posts**.
5. **N2 contract two:** the shared view fields for N3-N8, and one online protocol bump.
6. **N3 F12 readout**, then **N4 idle households** (the readout is how you find the cause).
7. **N5 medics**, then **N6 motions**, then **N7 signs and life**, then **N8 temper, rank, cover and flanking**. N6 may start early on clips alone.
8. **join:** the one crash check, fixes, then tell upstairs on the release issue.

Nothing is dropped or trimmed to make it fit. Work one pull request at a time, or two that share no files.

## Standing rules that bite here
- No AI commander work (`War/Commander.cs`), no new sounds (a man calling for a medic is an icon), no settings that switch old and new behaviour, no tuning rounds. First numbers go in `data/` with a settings line.
- Crash check only, once, after everything is in. No behaviour tests, and the game is not run to see how things behave. The owner plays it.
- Player words are short and plain. Other games are named only in these notes, never in anything a player sees, and nothing of theirs is copied.
- Re-check each file:line before you edit. They were read on main before v0.3.8.
- Keep the speed. Anything drawn per man or thought per man gives its cost in its report.

## Three questions with the owner
Build the default. If the owner answers otherwise, the upstairs agent says so on the issue.
- **N1:** a building under construction blocks shots. Default: fully, as soon as its outline has been started (an outline nobody has begun blocks nothing).
- **N1:** "Flares look kinda bad right now, shelve em for next patch". Default: squads carry none in v0.3.9; the code and data stay for later.
- **N5:** may riflemen still drag a man a few metres out of fire? Default: no. "Medics are the ones who heal/grab people/etc".
