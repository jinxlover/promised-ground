# v0.3.3 track: ages (H02)

Done 10 Dec 2026. Worktree `E:/Dirtside-data/wt/v033-ages`, branch `track/v033-ages` from `2afece53`. Plan: `E:/Dirtside-data/v033-prep/plan-v033-ages.md` (the contract won on names).
Builds in Release, 0 errors, no new warnings. No tests written or run, the game never run (the lead's one crash check after the join).

## What it does
- **Our ages.** Four ages. Three costly research steps at the ship (Age 2, 3, 4) open them; every research row of an age needs its step. Paying a step keeps its landing spot
  beside the ship (an amber ghost, "Landing here" for building there). Learning it brings that section down from orbit on its own burning bells (14 s): men step out of the ring,
  it crushes and burns what is under it (ours too), and stands as ours with 30 beds and influence. Age 2 the Quarters, 3 the Foundry stack, 4 the Mast. A section is never taken down;
  its ruin stays for good; the age is kept. Orbital shelling needs Age 3. The research tree is laid out by age with a heading over each; the top bar shows the age.
- **The Hive's growth.** It grows three works in the open beside the Great Comb, from its stock and the dead carried home (either side): the Turning place, the Hearth, the
  Moulting hall (our soldiers: Meat pile, Smoke hole, Cocoon shed). Masons raise each like any work, so it can be shelled while it grows. Each that stands: growth +1, 1000 more room at
  the Comb while it stands, two tall warrens in its ring, and lessons open by growth (smoke, soak 1; gas, beneath 2; flame 3; HE 4). The computer Hive grows between its attacks
  keeping 200 food; the bug player grows from the Grow bar (new order Grow). Top bar, Great Comb and swarm panels show the growth.
- **F12:** "Next age now", "The Hive grows now".

## Models, pictures (all real, made in Blender on the CPU, no downloads)
- Places + ruins: `section_quarters`, `section_foundry`, `section_mast` (build_war.py), `turning_place`, `hearth`, `moulting_hall` (build_works.py). All pass the place checks.
- Falling models: `fall_section_*.glb` + textures (new `tools/blender/war/build_sections.py`, the same builders with hot bell mouths).
- Cards: the six `building.*.png`. Icons: `age_1`..`age_4` (`tools/icons/v012/v033ages.py`). Review renders: `E:/Dirtside-data/v033-prep/ages-renders/`.

## View-border lines
- `BattleSim.Ages` (public `AgeNow`) implemented; no change to View.cs, WarView.cs or SideView.cs beyond the contract's.

## Deviations (and why)
- No `tools/blender/cards/v012_v033ages.py`: the sections' cards come from `build_war.py card` and the works' from `render_cards.py` (v012_v021bugui already lists every grown bug
  building). Building on what exists.
- `GrowthRow` gained `Name` (one line in the contract's `V033Data.cs`) and the hive.json rows a `"name"`, so their numbers have settings lines (BattleNumbers keys rows by name).
- The contract's internal settings lines for number lists (`war.ages.spots.*.*.*`, `hive.growths.rows.*.at.*`, `planet.look.landing.smoke.*`) fit nothing (lists of numbers have
  no keys): replaced by `war.makes.*.age`. `planet.look.landing.engines` is a dictionary: BattleNumbers would list it as "never read" (a fault line only; nothing in the game).
- Ranges widened for the new rows: war.makes iron to 1000, war.buildings food to 2000 and seconds to 3600.
- Engine fire uses the shot flash and its torn smoke (particle 0) per bell, not the back-blast wedge (that is the red danger wedge on the ground).
- No sound, no key, no alarm.

## Review fixes (10 Dec)
- Lines (trench, wire, pipes) are never crushed by a landing section and no longer block a landing spot (they may be drawn across one). The rest of the search then finds a
  truly free spot far more often.
- The Hive's works are shown in hive.json `growths.rows` order everywhere in the window (Grow bar, panels, lessons page), read from the war's numbers (a guest: its own data files).
  Grow bar card says "Grown" for a work already grown (new bug word `why.grown`); a grown work's panel shows the growth it brought.
- Numbers out of code into data, each with a settings line where it is a single number: war.json `ages.gap` (50); hive.json `growths.at` (140, 320, used when a row has none; no
  hard ring in code, the warren ring has no code fallback either); planet.json `look.landing` reach 40, glow, smokeChance 0.35, sway, dust (4, 14, 10). The guest's sky bearing comes from
  its own war.json. Contract records grew by default fields only: `AgesData.Gap`, `GrowthsData.At`, `LandingLook.Reach/Glow/SmokeChance/Sway/Dust`.
- The falling models are found by name in `FxRounds.Models` (a model added before them can't shift them).
- "Hatchery" (a name used by another game) is now "Cocoon shed": war.json, settings, GAME_BIBLE naming table and register, DOCTRINE naming table, a comment in WarView.cs (comment only).
- Not done here, for the joiner: the icon sheet (see below).

## For the joiner and lead
- The icon sheet was NOT remade here: `make_icons.py` stops on pit's `order.lych` / `order.pit` (no icons in this tree). Remake it after pit joins; my four icons and six cards are in.
- `tools/release_needs.d/v033-ages.txt` lists the 3 GLBs, their textures and the 12 places (FxRounds loads every model at start: missing GLBs crash the picture).
- Crash check: a new war; F12 "Next age now" (the Quarters falls and lands, a truck parked there is crushed), research past it; F12 "The Hive grows now" twice; save, load, draw;
  a war as the bugs with one Grow order; Spectate starting (spectate.json `humansKnow` knows the three steps).
- Shared-file hunks are marked `v0.3.3 (v033-ages)`: Build.cs 122, Online.cs CanBuild, War.cs RuinAge/OldestRuin, Deconstruct.cs, BuildUi.cs, Overhead.cs CallWhyNot,
  Research.cs Unlocks, Spectate; PlayApp counts, WarBar Plan/card, WarPanels, FieldBook, DevPart, BugHands, LessonsPage, PlacesPart Queue, FxRounds, EffectsPart; check_assets.py
  budgets and BUG_MORE.
