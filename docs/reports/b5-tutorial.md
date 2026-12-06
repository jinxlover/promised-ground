# b5-tutorial (wave 5): items 17 and 25, the new panel names

Branch `track/b5-tutorial`, cut from `build5` at 73144f8 (wave 4 joined).

## Done
- **Item 17, ammunition taught in short lit steps** (`src/Dirtside/Play/Tutorial.cs`), replacing the old `depot` and `trucks` steps:
  - `depot`: squads and guns take ammunition only from a supply depot or store near them; build one close to the soldiers. While it is in hand, the soldiers are lit with about the depot's reach round them (`land:reach`, the reach from data).
  - `chain`: works makes it, trucks carry it to supply depots, a squad sends a runner when low, guns take shells the same way. The works, a truck and the depot are lit in turn.
  - `guns`: soldiers keep their guns; only ammunition moves.
  - `read`: click the supply depot; "Minutes of fighting left" and "Keep it filled" are lit in turn; done when the slider is moved.
  - `strip`: the numbers along the top (points at `strip.ammunition`).
  - `rockets`: the Sower's rockets are made at the ammunition works after Rocketry, and it fills up at a supply depot or the repair depot.
  - `box` (kept) now points at the Supply panel.
- **Item 25**: `squad` step says "A new squad needs 11 idle workers. Wounded men come back from the hospital." New `hospital` step: build one behind the line; medics carry the badly wounded there and they go back to their squad. No "Fill a squad", no "no other way".
- **New panel names**: `bar` points at Build in the bottom-right panel (Engineers first if not selected), and says the menu opens above it; every "open Build" pointer does the same. New steps: `influence` (the border, what may go outside it), `deconstruct` (points at Deconstruct; where the drag starts decides), `men` (one soldier, Ctrl+click, Ctrl+number; done on Ctrl+number). `select` points at the squad cards. Words fixed: Attack move button, formations row under the panel, the Sower takes the same orders, men dig in where they stop.
- `ui.Call` names: `depot.minutes` on the supply depot's minutes line (`WarPanels.cs`). The line now reads "Minutes of fighting left: ..." so it matches the tutorial's words.
- `PlaySmoke.Panels.cs`: the tutorial walk follows the new steps (not run: the game is the owner's to run).

## Outside my files (one line each)
- `src/Dirtside/Play/Ui.cs`: `Text` can be named with `ui.Call` (so a line of words can be pointed at). Nothing else changes.
- `tests/Dirtside.Tests/B5PanelTests.cs`: its tutorial-name test also selects the Engineers and opens their menu, since the tutorial now points there.

## Checks
- `B5TutorialTests.Every_tutorial_pointer_resolves_to_a_real_name`: every name a step points at (written in Tutorial.cs or given by its pointer at each step) is a real window name; every `land:` thing is one the tutorial can find; every step's pointer and test run without throwing. **Seen failing once**: the first `strip.rounds` (the good is shown as "Ammunition", so the real name is `strip.ammunition`) was caught. Passes, with B5PanelTests' tutorial test.
- Build: no new warnings.

## Please try (owner)
1. Start the tutorial. After the Engineers step, the Build button in the bottom-right panel is lit; its menu opens above.
2. Play on to the supply depot steps: the depot, the chain (works, truck, depot lit in turn), click the depot and move Keep it filled, the top strip, rockets.
3. At the ship: the squad step's words, then the hospital step.
4. After formations: click one soldier, Ctrl+1.

## Questions for the owner
- The squad step names 11 workers as written by you; if the squad size in data changes, the words need changing too.
- The hospital's own description in `data/battle/war.json` still says "Medics bring gassed men here to sleep it off. A stand-in." (not my file; for the lead).
- The hospital step asks the player to build one (lit like the others). Say if you'd rather it only be read.
- `[LINE SLOT]`: no jokes or slogans were added.

## Review
Read against AE 16-17, AB 10/Z5 section 2 and the owner's item 17. All asked-for steps are there in full; words match the owner's ("11 idle workers", hospital, no Fill a squad, no "no other way"). Fixed:
- `chain` step: "land:truck" could light a Sower (it is a truck body too). Now only a hauling truck (BodyView.Look 0).
- `rockets` step pointed at nothing; item 17 asks every step to be lit and pointed at. It now lights the ammunition works, which makes the rockets.
- `read` step only finished on a click released over the slider track; a drag that ends past the end of the track (dragging to 100%) left the player stuck. The slider now also says "depot want" when it changes the value (`WarPanels.cs`), and the step counts either.
- Build clean; B5TutorialTests passes (run once after the fixes).
