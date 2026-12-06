# b5-fp: first person, the streaks, the Engineers' kit, the folding tool (Build 5 / v0.1, wave 1)

Code: `E:/Dirtside-data/wt/b5-fp` on `track/b5-fp`. Art: `E:/Dirtside-data/wt/b5-fp-art` on `art/b5-fp` (the lead joins it only after the owner's yes).
Plans: V 5a-5h, check5-V, Z5-critic 2 (V), C10 held-view slot, the owner's answers (arms AND legs in v0.1, AAA feel, folding tool for everybody).
The task text's setup line said `-b art/b5-fp` for the code worktree; EXEC5 says code on `track/b5-fp` and art on `art/b5-fp` in `b5-fp-art`. I followed EXEC5.

## Status
- [x] 1 The long dark streaks: `CrowdLod.Pack` gives every seam triangle wholly to the limb (body-side corners copied with the limb's part). Fixes the commander's camera too.
- [x] 2 `DirectHud.Rifle` (the grey boxes over Alerts) deleted.
- [x] 3 Side panels: C0's early returns are in place (WarPanels, WarBar, WarMap, CommandsDraw); T back to commanding brings them back. Nothing more needed.
- [x] 4 First person: `Crowd/HeldView.cs` in C0's held slot: arms and rifle in their own lens (held.viewFov 55, near 0.02), depth squeezed to the nearest sliver (never cuts a wall), in the depth prepass with zero velocity (TAA keeps it sharp), no ambient occlusion, no shadow. World near 0.08 now from steer.json held.worldNear. His own body is drawn below the eye (head hidden, turned with the look, set held.eyeForward behind and below the eye so the camera never sits in him): the legs view. Kit stays on (never hidden).
- [x] 5 AAA feel (numbers in steer.json "held", all already given settings lines by C0): recoil MOVES the rules' aim (kickPitch 0.6 deg, kickYaw 0.25 deg a shot, recover 6 deg/s, BattleSim.Steer.cs), the picture shows it eased plus a small view shake; ADS eases in over adsTime 0.18 s; walking bob tied to his real speed, breath when still, arms lag the mouse (lag 0.06 s), kick back and up settling over 0.12 s; sprint pose (his run clip's arms, sprintDrop, sprintTilt); the SLIDE (crouch while sprinting, 0.8 s, 1.3x his run easing to a crouched walk, ends crouched; a new Shift press stands him up); hit marks (hitMark 0.15 s) and a red kill mark (killMark 0.5 s) with a sound (`kill_mark` in audio.json, the existing ui_click takes, no new sound); the crosshair hides down the sights; the eye eases between stances.
- [x] 6 Engineers' kit (work.json "kit", `KitPiece`): folding entrenching tool slanted on the pack, pick upright on the left with its head at shoulder height, wire cutters on the right hip, two rolled sandbags under the pack. Plain boxes in clear colours. Handles/HandleLong gone.
- [x] 7 Folding entrenching tool for EVERYONE who digs (Engineers, workers, riflemen): in his hands while digging, off the pack meanwhile; the long trench shovel gone; drawn to work.json tool.far 160 m. New dig clips (make_clips.py DIG: on bent knees, set, chop, lever, flick left; same 1.6 s and drive/throw times). Dirt puffs moved to where the short blade is.
- [x] 8 Art (art branch, round 1, NOT approved): see "Art" below.
- [x] 9 Checks: see below.
- [x] 10 The capture command for the lead: below.

## How the first-person models are found
A man's own first-person art goes in by name, per kind, and plays his clips and wears his textures: `assets/models/<kind>.fp.glb` (arms and rifle) and `<kind>.legs.glb` (body below the eye, no head), each with a `.body.json` that is his own (same acts, same parts). Until those files land (owner's yes), his own crowd body stands in: its arms and rifle alone in the held view (every triangle of a man is one part now, so they cut out cleanly), the rest with its head hidden. The brief named the file `fp_arms.glb`; I used `soldier_rifle.fp.glb` so the same rule serves every kind of man.

## Art (round 1; never called approved)
`tools/blender/humans/build_fp.py` (track) cuts, from our own rifleman on the shipped skeleton: `soldier_rifle.fp.glb` (forearms, hands and rifle, cut at the elbows and closed, plain iron sights added: a taller front post and two rear ears) and `soldier_rifle.legs.glb` (his body without its head, collar closed), each with a copy of his body.json. Committed on `art/b5-fp` (c48e54f) only. With them present the game's load check passes (HeldViewTests.First_person_models_load_when_they_are_there, seen failing once on a broken file).
Stills from the eye, placed by the game's own rules, in `E:/Dirtside-data/build5-prep/fp-renders/round1/`: fp_1_hip, fp_2_sights, fp_3_reload, fp_4_sprint, fp_5_legs_standing, fp_6_legs_walking, fp_7_models_outside (`OWNER_LOOP.md` beside them, with three questions). Blender CPU, shape renders on grey ground (the planet look is not approved). No new motion was needed, so Kimodo was not used: the hands play his own aim, fire, reload and run clips; the dig strokes were keyed in make_clips.py.
What the renders taught the code: the sprint lifts the run clip's carry to the hip spot (else the rifle hangs out of sight), sprintDrop is 0 and no extra muzzle dip; down the sights the eye is held.sights 0.093 m above the grip, on the new front post (the old stand-in rifle shows its own block there).

## Files outside my list (one line each)
- `Orders.cs` (joint): `SteerNow` gains `KickPitch, KickYaw, Slide` at the end (defaults 0).
- `Crowd/CrowdPass.cs`: the held body (`Hold`, `DrawHeld`, its prepass draw, `HeldParts`), one extra body slot; nothing else changed.
- `shaders/crowd_velocity.vert`: material bit 32 (held) = moves with the camera (zero velocity).
- `Render/MeshPass.cs`: `BodyName` also maps `x.fp` / `x.legs` to x's textures.
- `Play/PlaySound.cs`: plays `kill_mark` once per new `DirectHud.Kills`. `data/audio.json`: `kill_mark` (ui_click takes, -10 dB).
- `Play/PlaySmoke.Script.cs`: script words `rightdown`, `rightup`. `data/battle/steer.json`: held.sights [0, -0.093, 0.25], held.sprintDrop 0 (both already had settings lines). `tests/.../B4WorkerLookTests.cs`: `ShovelFar` is now `ToolFar`.

## Checks (each broken once on purpose, seen failing for the right reason, put back, seen passing)
Run with `python tools/run.py --max 3 -- dotnet test ... --no-build --filter ...`:
- `CrowdSeamTests` (5 men: every triangle one part; seams go with the limb): broken by skipping the split: failed ("triangle 1367 has corners in parts 3, 255, 255").
- `HeldViewTests.The_hands_have_a_rifle_and_clips`: passes (rifleman, gunner).
- `HeldViewTests.Holding_and_the_legs_make_no_garbage_and_stay_numbers` (300 frames of hip, sights, walk, sprint, slide, reload, fire, straight up and down): broken by a `new float[1]` in Pose: failed (9600 bytes).
- `HeldViewTests.Down_the_sights_the_front_sight_is_on_the_middle`: broken by 1 cm aside: failed (11.4 px).
- `HeldViewTests.Every_piece_of_kit_stays_below_the_head` (5 men): broken by the pick head 0.5 m up: failed (1.87 m above 1.57 m).
- `HeldViewTests.The_crowd_shaders_compile` (crowd.frag, crowd.vert, crowd_velocity.vert, crowd_depth.vert): broken by a missing semicolon: failed.
- `DirectTests.SlideAndRecoilComeBackToRest` (a slide starts and ends; fire lifts the aim; it returns to 0; all finite): broken by no recovery: failed. The other DirectTests (no garbage in the steer path, both views) pass with the new code.
- Also run once, untouched: `B4WorkerLookTests` (dig clip length, work.json), `SaveTests` (new steer fields are marked), `AudioTests`, `SoundsTests`: pass.
- Solution builds; no new warnings in changed files (full rebuild of the game project).

## The capture, for the lead (never run by agents)
`python tools/run.py --gpu --max 20 -- src/Dirtside/bin/Release/net10.0/Dirtside.exe --play-smoke E:/Dirtside-data/build5-prep/fp-shots --script tools/fp.smoke.txt`
(build Release first). Hidden and muted like every play-smoke run. Pictures: fp_1_hip, fp_2_legs, fp_2_legs_walk, fp_2_up, fp_3_sights, fp_4_walk, fp_4_sprint, fp_4_slide, fp_5_shot, fp_5_burst, fp_6_reload, fp_7_crouch(_sights), fp_7_prone(_sights), fp_8_shoulder, fp_9_commander.

## Please try (the owner)
1. Blow up a squad with bugs near, then look at the bodies from first person and from above: no long dark streaks.
2. T into a man: no grey boxes; the side panels are gone; T twice brings them back.
3. Hip fire, hold right to aim down the sights, walk, sprint (Shift), slide (C while sprinting), reload (R): does it feel tight? Does the aim climb and come back? Is the bob too much? (steer.json "held", or the settings page.)
4. Look down: his legs and body move with walking, running, crouching, lying and sliding, and his kit shows where you would see it.
5. Press against a trench wall: the rifle never cuts into it.
6. Kill a bug: a red mark and a click.
7. Zoom in on an Engineer team from the side and behind: a folding shovel, a pick, sandbags, cutters; nothing above the head. Watch anyone dig: a short tool, on bent knees.

## Questions for the owner
1. The kill sound is the interface click, louder (no new sound without your yes). Want a new one on the listening board?
2. While a man fires a rocket in first person, the tube is still drawn on his shoulder from his own body (gear stays); it may pass close to the eye. Fine, or should the tube be held in the hands' own view too?
3. Recoil returns fully to where you aimed (6 degrees a second). Call of Duty returns only part of the way; say if you want that.
4. Looking down you mostly see his chest plates and belt (the soldier is bulky); his legs show past them as he walks. Keep, or set his body further back (held.eyeForward)?
5. The art round 1 questions are in `E:/Dirtside-data/build5-prep/fp-renders/OWNER_LOOP.md`.

## Not done / for the lead
- The art is not joined: it waits for the owner's yes (then merge `art/b5-fp`; the code picks the files up by name, nothing else to change).
- The one hidden capture (above) is the lead's. Agents never ran the game.

## Review (wave 1 review, 5 December 2026)
Read the whole diff against build5 (sim slide and recoil, HeldView, legs view, seam split, kit, folding tool, HUD, sound, capture script) and the art branch. Items 1-7, the AAA feel and arms AND legs are all there in full; no owner rule broken found. Fixed:
- **Docs never moved off the long shovel** (check5-V asked for it; CLAUDE.md: nothing is modelled without a register row): GAME_BIBLE 8.14 gains rows for the folding entrenching tool and the Engineers' kit, the 8.13 trench shovel row says it was replaced, the Engineers row reads the new load; PLAN.md section 1 digging line and ENGINEERS.md say the folding tool. Stale comments in CrowdPart.cs and make_clips.py.
- **The flamer kicked the held view on every gout** while the rules give the flame no kick: the picture now skips the flamer's shots (What 6).
Build passes; DirectTests run once (7 pass).
Left for the lead / owner (not defects in this track's code):
- A rocket kill gives no hit or kill mark (blast hits name no shooter in the rules' Hit happening).
- Only the rifleman has first-person art (round 1); gunner, flamer, sergeant and Engineers use their own bodies' arms until art for them is asked for.
- Sliding plays the crouched take-cover pose on the legs (no slide clip; no Kimodo motion was made). Looking down mid-slide shows crouched legs, not legs thrown forward. Owner question: want a proper slide pose?
