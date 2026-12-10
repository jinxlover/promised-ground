# v0.3.3 track: hill (H01, the Hill bug, the bugs' Verger)

Plan: `E:/Dirtside-data/v033-prep/plan-v033-hill.md`. Contract: `E:/Dirtside-data/v033-prep/contract.md` (wins on names). Branch `track/v033-hill` from `2afece53`.

**Status: built in full.** Release build: 0 errors, no new warnings. No tests written or run, the game never run (the owner's rule). The lead runs one crash check after the join.

| Step | State |
|---|---|
| GAME_BIBLE 8.42 (before the model), register line, BUG_INDUSTRY mark | done |
| Data: lesson `hill` (growth 4), make `verger` (end of makes), settings lines | done |
| Rules: `War/BattleSim.War.Verger.cs` (every hill hook), turf ground, the big-bug lists | done |
| Window: "Vergers 1 / 2" at the Great Comb (`Play/BugPanels.Hill.cs`), the blade's clods and dust (EffectsPart, no sound) | done |
| Model, gore, body facts, textures, 10 clips, back point, asset budget (35k / 5.4k / 0.8k) | done |
| Pictures: `card.bug.verger`, `card.make.verger`, `lesson.hill`; release list | done (sheet: see below) |
| Docs: CONTROLS 1i.5 and the Great Comb row | done |

**What it does:** a 10 m Verger walks to our trench or bank line and along it (from its blade; it turns round for what lies behind). Men in the cut ahead are thrown out to both sides alive (dead and wounded lifted out); if one can't be put in the air it waits: the blade never closes over a man. Behind the blade the cut is closed and laid back as untouched ground (turf: soil marks fade), each stretch it meets is an outline again; wire pressed flat, traps thrown, mines set off, buildings ground down (gun pits, crates, piles, lights, posts smoothed over), vehicles struck. Its household walks at its pace in its lee and is linked by its circle; when it dies they falter. Joint behind the head: x2.5 from the side, behind or above. Launchers pick it and aim at the joint; tanks, the Ox, shells and calls favour it. The computer Hive grows one every 15 min after "hill" (two at most) and leads an attack with it at the longest trench line on the way.

**Choices (made, not asked):** the joint is a band across the body behind the head (a rocket on the flank there counts), never inside the front arc; traps don't hold it; its household is linked while its middle is within twice `verger.link` of it; the plain shell's look is its own heavy ore (body.json looks).

**Outside my own files (minimal hunks, marked v0.3.3 (v033-hill)):** `tools/blender/bugs/paint.py` (a "turf" paint kind, a GLOW row), `extras.py` (KINDS, SIZE), `Houses.cs` Burial (the same not-carried rule as 282), `Bugs.cs` MeleeNear.

**View border:** this track changed none of View.cs, WarView.cs, SideView.cs, Orders.cs.

**For the joiner:** `war.json` make `verger` must sit after ages' age_2..4; hive.json lesson `hill` after the old rows; `lessons.hill.growth` may duplicate ages' growth line if ages writes a wildcard (keep one). `bodies.json` backs: keep every track's row. **Icon sheet not remade here:** `make_icons.py` stops on pit's `order.lych` / `order.pit` (no icons on this base); my three pictures are found (checked). Remake the sheet at the join.

**Review (5 findings; fixed 1, 2, 4, 5; 3 in part):**
- 1 (buried men): the blade now fills only its own box: a row of fills across it, each as deep as the box, outer ones set in, so nothing closes past the men's clear zone. Banks are pressed only where they lie in the box. A stretch becomes an outline by `UndoStretch` (bookkeeping only, as the plan says) when its middle is in the box or none of its trench is left in the ground. `FillStretch` is no longer called by the Verger. The ruined-works fill and the turf behind it skip any spot with a man in a cut (`CutManNear`).
- 2 (household sent away): `Close` gives the Verger's household no side and no hold point, and the Closing wait skips it. The same skip is in the soak wave (`SplitSoak`, `RunSoak`; HiveLearn.cs), which also re-sent it.
- 3 (looks like the Tunnel bug): the shape is kept. It is low and wide with a mat, a V share, no chimneys and no upright spade; the legs are the shared big-bug kit. What was wrong was the colour: the shared "heavy" look is neutral grey, and the cards showed the unpainted texture. The Verger now has its own blue-black ore look (verger.py `ORE`, body.json plain and heavy), and its two cards are coloured as the game colours them (`render_cards.look_shell`). Both cards were rendered again.
- 4 (numbers in code): now in data, each with a settings line. tactics.verger gets `legLoss hurtAt hurtPace runFar lineAhead linkMore jointUp` (jointUp is internal) and hive.verger gets `gatherWait`. The 220 m was left as it was, because it mirrors RunAttack's own gather radius.
- 5 (panel count): the count now includes the Verger households queued at the Great Comb, which is the only place one can be made, as `VergersAlive` does. `most` is read from the battle's current numbers (`IChanging.Data`).

**Outside my own files (review):** HiveWar.cs `Close` and the Closing wait, HiveLearn.cs soak (marked v0.3.3 (v033-hill)); render_cards.py `look_shell`, cards/v012_app.py `LOOKED`.

**Crash check ideas:** F12 put Hill bugs by a trench line with men in it; F12 teach "hill", then a Verger household at the Great Comb (bugs) or wait for the Hive's.
