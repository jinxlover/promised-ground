# Dirtside: rules for every agent

Sci-fi strategy: a Factorio-depth colony fighting a planet of bugs. C#/.NET 10 on BRUTAL (Vulkan). Started from a copy of
WinterLine's renderer. **Never touch `Games\WinterLine` or anything in `E:\WinterLine-data`.**

## What it is about (the user, 4 December 2026)
**The artistic core: humans are destructive and evil natured, and believe they are righteous.** Bugs recycle, re-use and live by symbiosis. Humans burn, destroy and spend lives.
Show it in ground, light, buildings and behaviour. Never say it in words. `docs/design/DOCTRINE.md`.

## Read first
1. `docs/PLAN.md`: where we are, who builds what, the gates.
2. `docs/ART.md` before making anything visible. `docs/BUG_INDUSTRY.md` before touching bugs. `docs/FILM.md`: what it all adds up to.
3. `docs/design/COLONIES.md` is the heart of the game. Where files disagree: the user's latest words (PLAN.md section 1), then
   the docs in `docs/`, then COLONIES, then the rest of `docs/design/`.

## Testing: the user's rule (4 December 2026)
- **Agents run only code-stability checks** (the user, 5 December 2026): *"the only tests I want you running are stability in code tests, like (does this crash) if it requires the game to be run, headless or otherwise, you request I do it and report back to you"*. A crash check asks one thing: does it load, run a few seconds, save, load and start drawing **without crashing, hanging or corrupting**. **Never write or run checks of how things behave** (wording, counts, angles, looks, fairness, "does the feature do what it should"): the owner judges that by playing (the owner, 8 December 2026: *"I explicity just wanted only crash checks"*). Every check run is cut off at 3 minutes (`python tools/run.py --max 3`).
- **One check at a time, never a suite** (the owner, 8 December 2026). Each update gets one check: *does this change make the game crash?*, written and run **once, after every track is joined**, never per track. Once it passes, **delete the check**. The next update gets a new one. There is no standing set of tests; `tests/README.md` says how. Anything that runs the game, with or without a window (playthroughs, smoke scripts, captures, benches, long wars), is written up as a short request to the user, who runs it and reports. Exception granted once: the breaking test of 5 December.
- **Test only major changes, large batches, or changes likely to break everything.** Not every edit. Build often, test rarely.
- **Never design a test to take more than 15 minutes.** If one overruns that is fine, but **every test has a hard cutoff: 20 minutes,
  then it is killed** and reported as "cut off", never quietly rerun. Use `python tools/run.py --max 20 -- <command>`.
- **Never split a long test into legs, or carry one on from a save, to get around the limit** (the user, 5 December 2026: that *"broke the spirit of the limit"*). One run. If it needs longer, make it smaller or ask.
- Never leave `tail -f`, watch loops or other followers running when you finish.
- Within a batch: run only the tests of the part you changed. The whole suite runs once, at integration.
- A check that has never failed proves nothing: break it on purpose once.

## Gameplay before looks (4 December 2026)
- *"Goal is for mechanics, ideas, gameplay to be perfected before models, aesthetics, looks."* **Build new things as plain stand-ins:** boxes, simple shapes, existing models, a clear colour and a label.
- A stand-in must still be **readable:** right size, front and back, what it is, what it is doing, whose it is.
- No new models, effects, art rounds or look reviews until the user asks. Don't throw away the good ones that exist.
- Speed still matters, because a slow game can't be played.
- **No placeholders going forward** (the owner, 6 December 2026, from v0.1.2 on): new things get real models and pictures, straight in, without showing the owner first. This overrides the stand-in lines above for anything new.

## Balance belongs to the user (4 December 2026)
- *"leave balance to me ... prefer getting a build into my hands to balance and use over doing rounds and rounds of internal balancing please."*
- **No balance simulations, tuning rounds or fairness tests.** Pick a sensible first number, put it in a data file, expose it in the game, move on. Test that things work, not that they are fair.
- Older lines in the docs that ask for balance runs, win rates or tuning sweeps are cancelled by this.
- When there is a choice, do what gets a playable build to the user sooner.

## Graphics card and PC
- One job at a time on the graphics card. `python tools/run.py --gpu --max 20 -- <command>` waits its turn, kills at the cutoff, and is the only way to run
  the game, a capture, a bench, or a Blender GPU render. Compiling and headless simulation don't need it.
- Headless, hidden and silent always. Never open a visible window, move the mouse, play sound aloud, or close anything you didn't open.
- Blender: `E:\Blender\4.2\blender.exe -b`. Prefer CPU geometry work; keep bakes short.
- Ask before downloading or installing anything. NuGet is an allowlist. No paid generation.

## Working in copies
- Each track has its own worktree in `E:\Dirtside-data\wt\<track>` on branch `track/<track>`. Use full paths or `git -C`. Stage only your own files; never `git add -A`.
- Never put a junction or symlink inside a worktree. Never delete a worktree you didn't make.
- **Write your report file early** (`docs/reports/<track>.md`, one screen) and update it as you go, so a cut-off run can be picked up. Commit small and often.
- If a worktree already has commits from an earlier run, read its report and continue; don't start over.

## Code
- `src/Dirtside.Sim`: the rules. No graphics, no packages. 20 ticks a second. **The seed only makes the map** (the user, 5 December 2026: *"i dont have any desire for the seed system to affect anything other than resource location spawns and HQ spawns around the map and map differences"*): the planet, its land, resources and where the headquarters stand come from the seed. The war itself does **not** need to come out the same twice. Don't spend work keeping it so, and don't refuse an idea for it (the camera may decide where real bugs form, threads may race, the graphics card may help). Same-war hash tests are no longer required; drop or replace them when they get in the way.
- `src/Dirtside`: draws what the simulation says. It never decides anything about the game.
- They meet only in `src/Dirtside.Sim/View.cs`. Changing that file needs a line in your report.
- Numbers about the game live in `data/`, not in code.
- Everything the player can make, build, fit or hold has an icon or picture on the sheet (`tools/icons/make_icons.py`). Add it in the same change.
- The simulation must not allocate each tick; the renderer must not allocate per body.
- No settings that switch between old and new behaviour (the owner, 5 December 2026); numbers and the gore level are fine.

## Every design has a practical reason (the user, 4 December 2026)
- Nothing gets modelled until its reason is in the register in `docs/design/GAME_BIBLE.md`: the problem, the shape that solves it, the price it pays.
- Gravity is 0.9 of Earth's: **8.83 m/s2**, for rules and picture alike. Weight falls by a tenth; mass does not.
- No Gravediggers, drop coffins, shovel emblems, brimmed miner helmets or brown plate. The user rejected them.

## Build on what exists (the user, 4 December 2026)
- Look first for what is already designed, coded or being worked on, and **add to it.** Don't overwrite it wholesale unless absolutely necessary. If you must, say what was replaced and why.

## Originality
Warhammer, Tyranids, Helldivers and Defilade are **inspiration for feeling, shape language and quality.** Every design, name, symbol,
sound and model is ours. No eagles, skull-and-wing badges, huge round shoulder armour, or recognisable creatures from those games.
Never use their files. Never name them in anything a player sees.

## Style of writing
Docs are short and plain; the owner isn't technical. Jokes and slogans are `[LINE SLOT]`: the owner writes or clears them.
Commit messages end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## GitHub and more than one PC (the owner, 11 December 2026)
The code lives at github.com/jinxlover/promised-ground (public), branch `main`. **All work goes in as a pull request** that the Claude review on GitHub reads; merge only after it says `REVIEW: CLEAN`. Never push to `main` directly, never force-push, never put a secret in git. Tasks are GitHub issues, one PC each. Only the upstairs PC releases. How: `docs/TEAMWORK.md`.
