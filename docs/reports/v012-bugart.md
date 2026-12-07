# v0.1.2 bugart (wave 1): bug models, clips and the bug glow

Worktree `E:/Dirtside-data/wt/v012-bugart`, branch `track/v012-bugart`, cut from `v012` after C0 (2c562a6). Done.

## What was done
1. **GAME_BIBLE 8.17:** register rows for the Builder bug, Tunnel bug, Flame bug and Hive guard, written before modelling. The old rows (Taper, Bier, Builder bug stand-in) point to it.
2. **Builder bug (`bug_mason`), its own design.** Two broad cupped trowel arms crusted with grey paste, a see-through throat sac full of grey-brown paste, and a low splayed stance. Real-insect roots: potter wasp and termite worker.
   - Model, gore and ten clips: idle, walk, run, work, strike, strike_b, flinch, emerge, die, die_b.
   - Its work clip: scoop at the jaw, press on the wall, smooth sideways, each trowel in turn.
   - The stand-in look slot is gone in the same change: `Look 255` (BattleSim.cs) and `BuilderLook` with the extra look on every bug kind (CrowdKind.cs).
   - The rules now give it its own body (`MasonKind` 14).
3. **Tunnel bug (`bug_bier`).** The approved body is kept. Added:
   - a wide wedge plough (iron-fed edge, scraped bright) and two cheek plates
   - ridged back plates, lying shut
   - no riders
   - new clips: burrow (dives head first and ends under the ground; held) and charge (head down, wedge forward at a run, 3.2 m/s)

   Its other clips are unchanged. Only emerge was redone, because it reads the new height.
4. **Flame bug (`bug_taper`), a real bug.** Its roots are the honeypot ant and the spitting spider. A resin belly carried high, its plates pushed apart, amber-red between them. A charred throat pipe. Soot-dark front plates. Its heat shows faintly through the soft parts (body file `glow`).
   - Model, gore and eleven clips. The spray clip rears, squeezes, then pours in surges.
   - A `mouth` point sits at the pipe's lip.
   - It is no longer made in code.
5. **Hive guard (`bug_guard`), new.** Its roots are door-head ants and termite soldiers. A thick round door-plug head shield, the shape of a Warren throat, with short heavy hooks under it and a high armoured back. It is bigger than a Blade bug and darker than any bug, in every feed.
   - Model, gore and ten clips.
6. **Biter:** a `cut` clip. It braces nose down, pins the coil with its scythes, and the chisels open, bite, grind and snap through, twice a loop.
7. **Sockets on every bug kind:** `grip_l` and `grip_r` at the forelimb tips, and `jaw` between the jaw tips. Each has a joint and a point in that joint's frame. `tools/blender/bugs/extras.py` writes them from the finished model.
8. **Bug glow:** faint pale yellow-green dots, like glow-in-the-dark ceiling stars, at night. They are not in the paint masks.
   - `paint.py` gives each kind its own pattern (`GLOW`): which parts glow, the spacing, the share and a seed, plus a stripe, ring or bands of its own.
   - `extras.py` writes the result into each body file as the glTF attribute `_GLOW`.
   - The loader carries it into `ModelPart.Glow`, then the crowd vertex's spare slot (`CrowdSkin.Glow`, attribute 8).
   - `crowd.frag` `bugDots` draws crisp dots in body space. They blur into their mean when smaller than a pixel.
   - Glow = planet.json `look.bugGlow` x `day.bugGlow` x `IWar.Night`, through the crowd's frame block (`Crowd/BugGlow.cs`).
   - It casts no light. A dead bug's dots fade over `day.bugFade`.
   - Every built kind has the dots: Blade, Shield, Tunnel, Psybug, Glue, Basket, Biter, Builder, Flame bug and guard.
9. **Porter's "basket" warning at load:** the basket is no longer named as a body part the rules don't know (body file and `finish.py`). It still comes off in the gore file.
10. **Files and budgets:**
    - `tools/release_needs.d/bugart.txt`: 67 files.
    - `check_assets.py` budgets for the three new kinds. All 20 bug files pass.

## Joint and shared files touched (for the join)
- `src/Dirtside.Sim/Battle/BattleSim.cs`:
  - `MasonKind = 14`
  - `v.Look = b.Shell` (the Look 255 removal, as briefed)
- `src/Dirtside.Sim/Battle/BattleSim.Muster.cs:104` (bugs W1 owns this file): `Role.Mason => MasonKind`, one token. Without it the Builder bug would still be drawn as a Basket bug.
- `src/Dirtside/Crowd/CrowdPart.cs` (shared with economy): one line in `Frame` sets the pass's bug glow.
- `CrowdPass.cs`:
  - the vertex input (attribute 8)
  - `FrameData.BugGlow`
- `crowd_common.glsl` `CrowdFrame.bugGlow`
- `Assets/GlbLoader.cs`: `ModelPart` gains `Glow`, read from `_GLOW`, kept by Merge and `CrowdMesh.Coarser`.
- `data/battle/bodies.json` (C0 block): `bug_mason` height 1.6 to 1.2, so it matches the model.
- `tools/blender/check_assets.py`: three budget entries.
- `View.cs` was not changed.

## For other tracks
- **defences W3:** the Biter's `Work` act plays `cut`. A Biter biting wire should be set to `Act.Work`.
- **bugs W1:** the Tunnel bug's `Burrow` (held at the end, underground) and `Emerge` acts.
- **kills W3:**
  - `Charge` plays `charge`.
  - `grip_l`, `grip_r` and `jaw` are on every bug kind. Read them with `CrowdPart.TrySocket`.
  - The Flame bug's `Fire` act plays `spray`. Its `mouth` socket point is the pipe's lip.
- **rooms W4:** `bug_guard` is in bodies.json and has its files. Its default looks are dark.

## Clips for the humans track
None. This track made no human moves.

## Crash checks (`tests/Dirtside.Tests/BugArtTests.cs`, each seen failing once)
- **Every bug kind loads its own files:** model, gore, body file and every clip it names, none drawn in code (CrowdInsect) or painted. A missing file names itself.
  - Failed for the three kinds before their models existed.
  - Failed for a broken Flame bug body file.
- **Every bug kind carries glow dots and the three sockets.** Failed with the Blade bug's old model, which had no glow.
- **The crowd shaders compile with the glow.** Failed with a line of junk added to crowd.frag.
- **Bugs glow only at night.** Failed with the night ignored.
- **Asset budgets:** `check_assets.py --only bug_` passes. Failed with a lowered Builder bug budget.
- One existing war check was run once for the Builder bug's new kind index: V011CrashTests.AWarWithEveryV011ThingRunsAndSavesAndLoads, passed.
- The solution builds with no new warnings.

## Could not do / notes
- No glow is visible until night W1 makes `IWar.Night` return a value. Today it returns 0.
- ART.md and DOCTRINE.md still say "never glowing green". B4 section 7 gives those doc lines to the lead at integration.
- The Flame bug's model stands about 1.9 m to the top of its belly, but bodies.json keeps the rules' 1.6. Changing it is a rules number.

## Please try (the owner, in game)
1. Start a New Game and let a colony grow. Look for Builder bugs at a growing bug work: two grey trowels, a round pale throat, working the wall.
2. Find a Tunnel bug: a wedge blade in front, ridged shut plates, no riders. When it goes under, it should dive head first.
3. Find a fire nest's Flame bug: a heavy red-amber belly, with a pipe under the head that pours.
4. At night, from close up, every bug should carry faint pale yellow-green dots. Each kind has its own pattern, and a dead bug's dots go out within a few seconds. From high up they read only as a faint haze.

## Questions for the owner
1. The Biter cuts wire with its "Work" move, since the rules have no separate "cut" act. Is that right?
2. Should the Flame bug's size in the rules (1.6 m) grow to match its model (1.9 m)?

## Review (wave 1)
- Checked: every bug kind has model, gore, body file, clips, glow and the three sockets; the new clips are their own (no copied files); `release_needs.d/bugart.txt` names only files that exist; the Look 255 and `BuilderLook` stand-in are fully gone; GAME_BIBLE 8.17 rows are in.
- Fixed: when the Builder bug left the Basket bug's body, men stopped putting it first when choosing whom to shoot (`BattleSim.Men.cs` scored only `PorterKind`). It is now `PorterKind or MasonKind`, as before. Sim builds; no check covers target choice, and none was run.
- Left as noted: no glow is seen until night W1 makes `IWar.Night` work; the Biter wire cut plays on `Work`, and the Tunnel bug's `Burrow` and `Charge` clips need the rules (defences W3, bugs W1, kills W3) to set those acts.
