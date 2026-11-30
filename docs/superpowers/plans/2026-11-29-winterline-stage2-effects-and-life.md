# Winter Line Stage 2 (Effects and Life) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The approved winter trench comes alive: soldiers move with generated human motion, tanks drive and aim, shells arrive and leave craters, and trails, fire and the rest of the explosion set play out, shown to the user in the live window.

**Architecture:** Motion is generated offline (Kimodo, on E:), retargeted in Blender onto the existing `SoldierRig`, and exported as compact clips that the game skins on the GPU. A deterministic **scene timeline** (time in, scene state out) drives movement, shots, impacts and craters, so any `--time` still captures identically. This is a scripted demonstration, not a battle: no AI, orders or rules (stage 3).

**Tech Stack:** As stage 1 (.NET 10, BRUTAL, Vulkan 1.3, Blender 4.2, xUnit), plus Kimodo (Python, its own environment on E:).

**Spec:** `docs/2026-11-28-winterline-design.md` (build order stage 2; "Picture"; "How it gets checked"). Look reference: `art\STYLE_ANCHOR.png` (approved stage 1 look).

## Global Constraints

- Project under about 5 GB; caches, motion tools, raw motion and Blender work under `E:\WinterLine-data\` (up to about 30 GB in total there).
- Ask the user before every download or install: each item, source and size. Nothing bought, no paid services. Free licences only, recorded in `assets\CREDITS.md`.
- Never copy Defilade assets, textures, sounds, logo or name. Reference images are for looking at and comparison sheets only.
- Local only: no publishing, remote or push. Work on branch `feat/stage2-effects-and-life`, started from the stage 1 tip.
- The approved stage 1 look must not get worse: still frames are compared with `art\STYLE_ANCHOR.png` and stage 1 sheets after every task. Look beats speed.
- Target 60 fps at 1920x1080 normal on the RTX 3060 "with 8 explosions on screen and about 120 soldiers". State measured numbers and whether the GPU was shared. Offer low quality before cutting the look.
- Any `--time` capture is repeatable: two identical runs hash-equal. Nothing in the scene depends on frame rate or on frames rendered before, except TAA history.
- Test invisibly: captures and the hidden-window smoke test only; never show a window unless the user asks; close only what you started. Time and memory limits on long commands. The GPU may be shared: carry on, never close other programs.
- Vulkan checks: `--validate` with `VK_LAYER_PATH` set; output must say "synchronization validation on, including shader accesses"; no errors.
- World units metres, Y up; soldier and tank front is +X, origin on the ground.
- A report never says "fixed" or "matches" without a capture that was looked at. Motion is judged from clips, not stills.
- Stage 2 ends at the user's verdict. Do not start stage 3 (battle, AI, moving front).

## Review Focus

1. A soldier or tank moving fast, or the camera cutting: no ghost trails, smearing or doubled limbs from TAA (Task 3).
2. Moving over trench edges, craters and slopes: feet and tracks stay on the ground, no sliding, floating or sinking through (Tasks 4, 5, 7).
3. The loop restarting and Space replay: craters, wrecks, tracks and positions reset together with no half-old state (Task 6).
4. Pause, a long stall, or a minimised window: no teleporting soldiers or particle bursts afterwards (Tasks 6, 10).
5. Missing or damaged clip, rig or new volume file: named `AssetException`, exit 2, readable in `Play.cmd` (Tasks 2, 3, 6).

## File Structure

```
tools/motion/            prompts.json, generate.py (Kimodo -> NPZ), npz_to_bvh.py, README.md
tools/blender/           retarget.py (BVH -> SoldierRig), export_clips.py, build_soldier.py (skinned export, variants), build_tank.py, procedural_volume.py (new presets)
src/WinterLine/Anim/     AnimClip.cs, Skeleton.cs, Pose.cs, Locomotion.cs
src/WinterLine/Scene/    Timeline.cs, PathFollow.cs, TankDrive.cs, Impacts.cs, GroundMarks.cs, TrailEmitter.cs
src/WinterLine/Render/   SkinnedMeshPass.cs, TrailPass.cs; MeshPass/TerrainPass/PostPass changes
assets/anim/             *.wlanim ; assets/soldier_skinned*.glb
```

---

### Task 1: Prove the motion source

**Files:** Create `tools/motion/{prompts.json,generate.py,npz_to_bvh.py,README.md}`.

**Interfaces:** Produces BVH files in `E:\WinterLine-data\motion\bvh\<clip>.bvh` at 30 fps, root motion included.

Already on this PC: `E:\HuggingFace\hub\models--nvidia--Kimodo-SOMA-RP-v1.1` (about 1.1 GB, NVIDIA Open Model License), a Llama 3 8B snapshot (about 15 GB) and LLM2Vec adapters. Not found: the Kimodo program and its Python packages.

- [ ] **Step 1:** Read `github.com/nv-tlabs/kimodo` (readme, licence, requirements) without installing. Confirm the cached files are the ones it needs. List every download (code and packages, with sizes) and **ask the user**.
- [ ] **Step 2:** Install into a new environment under `E:\WinterLine-data\tools\kimodo`; do not alter the system Python packages. Run with `TEXT_ENCODER_DEVICE=cpu` and `HF_HOME` pointing at the existing cache.
- [ ] **Step 3:** Generate three clips: rifle run, crouch walk, drop to prone. Convert to BVH.
- [ ] **Step 4:** Render stick-figure videos in Blender from the game's camera angle. Look: feet plant, no jitter, hands plausible for holding a rifle.
- [ ] **Step 5: Gate.** If Kimodo cannot run here or the motion is unusable, stop and give the user the choice: CMU motion capture (list files; it has little rifle or prone material) with hand fixes, or hand-keyed animation. Send the videos either way.
- [ ] **Step 6:** Commit `feat: motion generation pipeline`.

### Task 2: Retarget and export clips

**Files:** Create `tools/blender/{retarget.py,export_clips.py}`, `Anim/{AnimClip.cs,Skeleton.cs,Pose.cs}`, `tests/.../{AnimClipTests.cs,PoseTests.cs}`.

**Interfaces:**
- Consumes: Task 1 BVH; `E:\WinterLine-data\blender\soldier.blend` (rig `SoldierRig`, mesh `SoldierMesh`, bone names as `BONES` in `build_soldier.py`).
- Produces `.wlanim` little-endian: ASCII `WLAN`; u32 version=1; u32 boneCount; u32 frameCount; f32 fps; u32 flags (1 loops); per bone: u8 name length, UTF-8 name, i32 parent; per frame: f32x3 root position, then per bone f32x4 local rotation (xyzw).
- `record Skeleton(string[] Names, int[] Parents, Matrix4x4[] InverseBind)`; `record AnimClip(string Name, float Fps, bool Loops, int FrameCount, string[] Bones, Vector3[] Root, Quaternion[] Local)`; `static AnimClip AnimClip.Load(string path)`; `void Pose.Sample(AnimClip clip, float seconds, Pose into)`; `static void Pose.Blend(Pose a, Pose b, float t, Pose into)`; `float AnimClip.GroundSpeed` (metres per second from root motion).
- Clip names: `idle_ready, run, crouch_walk, kneel_aim, kneel_fire, prone_aim, prone_crawl, to_prone, from_prone, dive, hit_fall_a, hit_fall_b, blast_thrown, throw_grenade`.

- [ ] **Step 1: Failing tests:** a two-bone, two-frame fixture round-trips; sampling halfway gives the halfway rotation (shortest arc); a looping clip sampled at its length equals time 0; wrong magic, version 2, truncation and a parent index out of range each throw `AssetException` with the path.
- [ ] **Step 2:** Run, expect FAIL. Implement. Expect PASS.
- [ ] **Step 3:** Retarget with rifle hands solved by two-bone IK to the grips and feet locked during contact frames.
- [ ] **Step 4:** Generate and retarget all fourteen clips. Checks in `export_clips.py` (fail the build): planted-foot slide under 3 cm, no vertex more than 3 cm below ground, hands within 5 cm of their grips in rifle clips, loop seam under 5 degrees on every bone.
- [ ] **Step 5:** Skinned preview videos in Blender; look at every clip. Regenerate weak ones (at most three tries each), then list what stays weak.
- [ ] **Step 6:** Commit `feat: soldier animation clips`.

### Task 3: Skinned soldiers and moving-object TAA

**Files:** Create `Render/SkinnedMeshPass.cs`, `shaders/skinned.vert`; modify `Assets/GlbLoader.cs`, `Render/FrameRenderer.cs`, `Render/PostPass.cs`, `shaders/taa.comp`; `tests/.../{SkinnedLoadTests.cs,VelocityTests.cs}`.

**Interfaces:**
- Consumes: `Skeleton`, `Pose`.
- Produces: `GlbLoader` reads `JOINTS_0`, `WEIGHTS_0` and skins into `ModelPart.Skin`; `readonly record struct SkinnedInstance(Matrix4x4 Model, Matrix4x4 PrevModel, int PoseIndex, int PrevPoseIndex, Vector4 Params)`; `SkinnedMeshPass.Draw(Model model, ReadOnlySpan<SkinnedInstance> instances, ReadOnlySpan<Matrix4x4> bonePalette)`; a screen-space velocity target written by every moving thing; shadow casters report a changing `ShadowVersion` while animating.

- [ ] **Step 1: Failing tests:** weights are normalised and joint indices out of range throw `AssetException`; identity pose leaves bind-pose vertices unmoved within 1 mm; velocity of a still object under a still camera is zero, and of a 1 m move matches the projected pixel offset within 0.5 px.
- [ ] **Step 2:** Run, expect FAIL. Implement GPU skinning for colour, prepass and shadow passes. Expect PASS.
- [ ] **Step 3:** `taa.comp` reprojects with velocity and rejects history where it does not fit; volumes and particles keep their current behaviour.
- [ ] **Step 4:** Keep static shadows cached and draw moving casters on top, so the stage 1 shadow cache still pays off.
- [ ] **Step 5: Verify:** clips of a soldier running past a still camera and under a panning one, zoomed: no trails or doubling. Stage 1 still frames: print the pixel difference and explain it.
- [ ] **Step 6:** Commit `feat: skinned soldiers with motion-correct anti-aliasing`.

### Task 4: Soldiers that move, and do not look identical

**Files:** Create `Anim/Locomotion.cs`, `Scene/PathFollow.cs`; modify `Scene/Units.cs`, `tools/blender/build_soldier.py`; `tests/.../LocomotionTests.cs`.

**Interfaces:**
- Consumes: clips by name, `SkinnedInstance`, `Grounding`.
- Produces: `record SoldierTrack(int Id, string Faction, int Variant, IReadOnlyList<SoldierBeat> Beats)`; `record SoldierBeat(float Start, string Clip, Vector2[]? Path)`; `static SoldierState Locomotion.At(SoldierTrack track, float time, Terrain terrain)` (pure); `record SoldierState(Vector3 Position, float Yaw, string Clip, float ClipTime, string? FromClip, float Blend)`.

- [ ] **Step 1: Failing tests:** the same time gives the same state; along a straight path the distance covered equals `GroundSpeed` times time within 2% (no foot sliding); a clip change blends over 0.25 s; position height follows `Terrain.Height`; before the first and after the last beat the soldier holds a still clip.
- [ ] **Step 2:** Run, expect FAIL. Implement. Expect PASS.
- [ ] **Step 3:** Script the screenshot 1 squad: bounding run, going prone, kneeling fire, crawling, two thrown by the hero blast, defenders firing from the trench.
- [ ] **Step 4:** At least 6 visibly different soldiers per faction (kit parts, pack, helmet cover, tones, grime), plus snow and mud wear and less flat faces and gloves. `check_assets.py` budgets hold.
- [ ] **Step 5:** A crowd option `--soldiers 120` for benchmarks, with a distance LOD.
- [ ] **Step 6: Verify** with clips at all views; commit `feat: moving, varied soldiers`.

### Task 5: Driving tank and a second vehicle

**Files:** Create `Scene/TankDrive.cs`; modify `tools/blender/build_tank.py`, `Assets/GlbLoader.cs`, `Render/MeshPass.cs`; `tests/.../TankDriveTests.cs`.

**Interfaces:**
- Produces: `GlbLoader` keeps named nodes (`Model.Nodes`: name, parent, local transform, parts); nodes `Hull, Turret, Gun, TrackL, TrackR`, wheels `Wheel_<L|R><n>`; `record TankState(Matrix4x4 Hull, float TurretYaw, float GunPitch, float TrackOffsetL, float TrackOffsetR, float Recoil)`; `static TankState TankDrive.At(TankScript script, float time, Terrain terrain)`.

- [ ] **Step 1: Failing tests:** turret turns about its pivot (0.45, 1.80, 0); gun pitch is limited to -8..+20 degrees; track texture offset equals distance travelled on each side (they differ in a turn); hull pitch follows a slope within 2 degrees; wheel spin equals distance over radius.
- [ ] **Step 2:** Run, expect FAIL. Implement. Expect PASS.
- [ ] **Step 3:** Art pass: clearer green that reads at wide, worn edges, mud and snow caking, an invented marking; a wheeled-or-tracked troop carrier with the same nodes.
- [ ] **Step 4:** Drive, stop, aim, fire with recoil and hull rock; exhaust and track snow spray through the existing particle system.
- [ ] **Step 5: Verify** clips and benches; commit `feat: driving vehicles`.

### Task 6: Timeline and the explosion set

**Files:** Create `Scene/{Timeline.cs,Impacts.cs}`; modify `procedural_volume.py`, `build_volumes.py`, `Scene/LookTestBlasts.cs`, `SceneClock.cs`; `tests/.../TimelineTests.cs`.

**Interfaces:**
- Produces: `record TimelineEvent(float Time, EventKind Kind, Vector3 Position, Vector3 Direction, float Scale, int Seed)` with `EventKind { ShellImpact, SnowBurst, GunMuzzle, TankFire, RocketLaunch, VehicleKill, SmokeGrenade }`; `Timeline.Load/Default()`; `IEnumerable<ActiveEvent> Timeline.ActiveAt(float time)`; `VolumeInstance`, debris, lights and craters are all derived from events.
- New volume presets: `blast_directional, snow_burst, muzzle_large, vehicle_fire (loops), black_smoke_column (loops), smoke_grenade`; each with the stage 1 `.wlvol` format. Memory: report VRAM; keep the volume total under 1.5 GB.

- [ ] **Step 1: Failing tests:** `ActiveAt` is pure and ordered; an event is active from its time to its life end; wrapping the loop gives the same set as the first pass; replay and loop leave no event from the previous pass.
- [ ] **Step 2:** Run, expect FAIL. Implement. Expect PASS.
- [ ] **Step 3:** Build the presets. Directional blasts throw dirt along the shell's line, with a brief, smaller fireball. One attempt at curling flame tongues in the volume data; show it before keeping it.
- [ ] **Step 4:** A wreck that burns after `VehicleKill`.
- [ ] **Step 5: Verify:** a preview sheet per preset, then in game; at most three tuning rounds per preset. Commit `feat: event timeline and explosion set`.

### Task 7: Craters, tracks and footprints that appear when they happen

**Files:** Create `Scene/GroundMarks.cs`; modify `Terrain.cs`, `TerrainPass.cs`, `terrain.frag`; `tests/.../GroundMarksTests.cs`.

**Interfaces:**
- Produces: `float GroundMarks.HeightOffset(float x, float z, float time)`; `Vector4 GroundMarks.MaskAt(...)`; `float Terrain.HeightAt(float x, float z, float time)` used by drawing, grounding and debris.

- [ ] **Step 1: Failing tests:** no offset before its impact; the full stage 1 crater 0.1 s after; trench walls and floor are never altered; a prop grounded at time t matches the drawn height within 2 cm; replaying resets all offsets.
- [ ] **Step 2:** Run, expect FAIL. Implement as a GPU height-and-mask texture over the 100x70 m patch updated from events (no mesh rebuild per frame). Expect PASS.
- [ ] **Step 3:** Track ruts behind vehicles, footprints behind soldiers, scorch and thrown dirt around impacts.
- [ ] **Step 4: Verify** per-triangle trench agreement still passes; clips; commit `feat: craters and tracks over time`.

### Task 8: Trails, tracers and muzzle flashes

**Files:** Create `Scene/TrailEmitter.cs`, `Render/TrailPass.cs`, `shaders/trail.{vert,frag}`; `tests/.../TrailTests.cs`.

**Interfaces:** Consumes events, `SunLight`, volume depth. Produces `Vector3 TrailEmitter.PositionAt(Trail trail, float age)`; `static TrailPoint[] TrailEmitter.PointsAt(Trail trail, float time)` (closed form).

- [ ] **Step 1: Failing tests:** repeatable at any time; head follows the arc; points drift and widen with age and are gone after the trail's life; nothing exists before launch.
- [ ] **Step 2:** Run, expect FAIL. Implement. Expect PASS.
- [ ] **Step 3:** Render the reference's curling pale trails (lumpy, lit, soft, hidden correctly by terrain and smoke), tracer fire, rifle and gun flashes lighting the snow.
- [ ] **Step 4: Verify** against screenshot 1 side by side, including the hidden-behind-smoke and no-hard-edge checks from stage 1. Commit `feat: trails and gunfire`.

### Task 9: Speed with everything moving

**Files:** as profiling shows; `Bench.cs`.

- [ ] **Step 1:** `--bench` gains scenarios: scripted scene still and panning; 8 explosions with 120 soldiers, still and panning. Print per-pass GPU times, CPU frame time, worst 1% and VRAM. Record the starting table.
- [ ] **Step 2:** Optimise the largest costs without changing the normal picture (skinning, shadow redraw, volumes, particles, CPU timeline). Each change: before and after times plus pixel difference.
- [ ] **Step 3:** Make `low` reach 60 in every scenario. If normal still misses, state numbers and what visible change would close the gap; the user decides.
- [ ] **Step 4:** Commit `perf: moving scene`.

### Task 10: Window, review and the user's verdict

**Files:** modify `WindowApp.cs`, `tools/make_review.ps1`, `README.md`, `Scene/CameraInput.cs`.

- [ ] **Step 1:** Live controls add `,` and `.` for half and double speed. Smoke test covers a loop wrap, replay during an explosion, pause, a stall and minimise.
- [ ] **Step 2:** `make_review.ps1` writes 20 s clips at wide, medium, extreme and soldier views plus stills at fixed times into `E:\WinterLine-data\review\<date>\`.
- [ ] **Step 3:** Fresh-eyes review of clips by someone who built none of it: "what gives ours away, in motion?" Fix objective defects (at most two rounds).
- [ ] **Step 4:** Whole-branch code review and one fix wave.
- [ ] **Step 5:** Hand the user the clips, frame rates, what still differs and what is a stand-in (no AI, scripted battle). Offer to open the window.
- [ ] **Step 6:** Record the verdict. Do not start stage 3.

## Not in this stage
AI, orders, moving front and battle rules; medics, rescue, drag, stretcher, rope and vault animation (stage 3, after cover and squads work); physics falls; buildings and their cutaways; sound.

## Change approved by the user, 2026-11-29: "try kimodo first then try that and go forward with stage 2"
Task 1 has two routes, in this order, on the same three clips and prompts, shown side by side:
1. **Kimodo run directly** (outside Unreal).
2. **Unreal 5.9 text-to-animation** through its MCP server, exported as FBX.

Found while starting (replaces the "not installed" note and the download/install steps 1-2 of Task 1):
- Unreal 5.9 at `E:\Epic Games\UE_5.9` ships Epic's Kimodo plugin, which contains the Kimodo Python program. So
  both routes use the same model family; what can differ is settings, clean-up, retargeting and export.
- `Desktop\AI STUFF\KimodoTest` is a working test project from 2026-11-27 whose `Intermediate\PipInstall` has
  torch 2.5.1+cu124, transformers 5.1.0 and peft 0.18.1. Model files are in `E:\HuggingFace`.
- So nothing should need downloading. Both routes run offline (`HF_HUB_OFFLINE=1`); if anything is missing, ask first.
- `KimodoTest` belongs to the user: read and reuse it, do not change its assets. Work in a copy under
  `E:\WinterLine-data\motion\` for anything that writes into a project.

## Change from the user, 2026-11-29: ragdolls for killed and badly hurt soldiers
"just have a ragdoll simulatiion for troops that are severely injured/killed"
- Task 2 drops `hit_fall_a`, `hit_fall_b` and `blast_thrown` (11 clips remain).
- Falls and bodies move into stage 2 (they were stage 3, item 7 of the soldier AI list).

### Task 4b: Ragdolls (after Task 4)
**Files:** Create `Anim/{Ragdoll.cs,RagdollBake.cs}`, `tests/.../RagdollTests.cs`. Uses BRUTAL's Jolt bindings
(`Ahwoo.Brutal.Jolt` and its native package: not downloaded yet, ask the user first with sizes).

**Interfaces:** Consumes `Skeleton`, `Pose`, terrain height (including craters when Task 7 exists), timeline kill and
blast events. Produces `static BakedFall RagdollBake.Run(Skeleton skeleton, Pose start, Pose previous, float dt,
Vector3 impulse, Func<float, float, float> ground, int seed)` and `void BakedFall.Sample(float age, Pose into)`.
Falls are simulated once at load with a fixed time step and played back, so any `--time` is repeatable.

- [ ] Failing tests: the first frame equals the start pose; no joint goes more than 3 cm below ground; joint angles stay
  inside human limits (knees and elbows never bend backwards); the body is still after 4 s; the same inputs give the same
  frames; a sideways blast impulse moves the hips away from the blast.
- [ ] One capsule or box per main bone, joint limits and damping so bodies do not flop or stretch; carry over the
  animation's velocity; keep the rifle as its own dropped body.
- [ ] Verify clips: shot while running, shot while kneeling, thrown by the hero blast, landing on a trench edge.
- [ ] Commit `feat: ragdoll falls`.

Still animated, not ragdoll (stage 3): badly hurt soldiers who keep acting (crawl, limp, bandage), being dragged or
carried, getting back up.

## Change from the user, 2026-11-29: no accepted shortcomings
"No hand editing expected to come, so do it yourself make sure the challenges are overcome no shortcomings are to
be accepted". The agent does all editing; a visible fault means not done (see `docs/animation-catalogue.md`,
"The user's quality rule"). Applies to the rest of the project, not only animation.

### Task 2b: Fix every weak soldier clip (after Task 3, so they are judged in game; before Task 4)
Fix, with before/after videos in game: `throw_grenade` (rifle through hip pouches, odd rifle angles while thrown);
`prone_crawl` (rifle under the chest or hidden, frog-like legs, foot hover); `dive` (no airborne phase, boots up to
about 13 cm off on stance frames); `crouch_walk` (hunched); `kneel_fire` (mild recoil, high muzzle);
`from_prone` and `kneel_fire` rifle-penetration exceptions. Remove each `clips.json` exception by fixing the motion
or by showing the measure is wrong for that case. The user likes the other motion: do not change what has no fault.

## Change from the user, 2026-11-30: modern RTS controls
Task 10 implements the **Camera** part of the design's "Control scheme: modern RTS" section (replacing its step 1
keys), with the rebindable settings file, GPU-free tests in `CameraInput`, and README and window-title updates.
Selection and orders are stage 3.

## Change from the user, 2026-11-30: ragdolls against vehicles
Task 5 also does this (see the design's "Ragdolls with vehicles and buildings"):
- [ ] Collision shapes exported with the tank and troop carrier (`UCX_`-style named nodes or a small JSON next to
  each glb); `RagdollBake.Run` gains a list of obstacles with their pose over time, as kinematic bodies.
- [ ] Failing tests: a body thrown at a still hull stays outside it (3 cm tolerance); one falling onto the deck rests
  on it; one on a moving vehicle moves with it or slides off; a driving vehicle pushes a lying body without passing
  through; a fall starting in contact gets no launch (peak speed bounded).
- [ ] Falls near vehicles in the scripted scene are baked against them; one short clip shows it.
Buildings do not exist yet; the same obstacle interface must take static building shapes later.

## Change from the user, 2026-11-30: realistic explosions by munition (Tasks 6, 7 and 4b/8 inputs)
"different shells/explosives produce different explosions based on fuze/size/explosives etc realisitically Large
howitzer shell is expected to produce a larger shell than a small morter 155mm vs 80mm"

- Task 6 gets a data table: `record Munition(string Id, string Kind, float CalibreMm, float FillKgTnt, FillType Fill)`
  and every impact event carries `Munition`, `Fuze { PointDetonating, Delay, Airburst }`, surface type, impact
  direction and angle. The look is derived from these, in one place. Do not fake a type by only rescaling another.
- **Research first:** before setting numbers, check real references (footage descriptions and published filler
  weights) and record sources in the report. Starting points to verify: 155 mm howitzer HE carries roughly ten times
  the explosive of an 81/82 mm mortar bomb; linear blast dimensions grow about with the cube root of charge, so
  expect roughly twice or more the size in each direction (far more by volume), plus a longer-lasting cloud.
- **Fuze:** point-detonating = surface burst, wide spray, shallow wide crater; delay = bursts under ground, tall
  narrow earth column, muffled flash, deeper crater, less sideways spray; airburst = flash and dark puff above
  ground, fragments peppering the snow below, no crater.
- **Angle:** steep mortar fall gives a near-round pattern; flatter gun and howitzer fire throws it along the line
  of flight.
- **Types to cover:** 155 mm howitzer HE, 81/82 mm mortar HE, tank gun HE, tank gun anti-armour hit on a vehicle
  (small sharp flash and sparks), autocannon hits, RPG, hand grenade, mine or demolition charge, smoke round, fuel
  or ammunition fire. Real high-explosive bursts show a brief flash more than a long orange fireball; big rolling
  flames belong mainly to fuel and ammunition. Keep the approved hero look as one named case and say if realism
  would change it.
- **Surface:** snow over soil, deep snow, frozen ground, trench wall, vehicle hull, building (later), water (later)
  change colour, debris and crater.
- Everything scales from the same data: flash and light, debris count and reach, crater and scorch size (Task 7),
  smoke life, ground snow shock ring, camera-visible shock, ragdoll impulse and reach (Task 4b).
- Tests: for the same fuze and surface, 155 mm exceeds 81 mm in radius, height, crater, debris reach, light and
  cloud life; airburst makes no crater; delay makes a taller, narrower column and deeper crater than
  point-detonating; mapping is deterministic.
- Verify with one side-by-side clip: same camera and ground, 155 mm vs 81 mm, and the three fuzes.
- Stage 3 weapons use the same table. Gameplay damage numbers are stage 3.

## Change from the user, 2026-11-30: dynamic small blasts, authored large blasts (Task 6 test)
"You can make the smaller ones dynamic explosions and keep the large ones hand made animations too as a test going
forward for realism."
- **Small (agent's split):** hand grenade, autocannon hits, RPG, 81/82 mm mortar use the **dynamic generated**
  system. **Large:** 155 mm howitzer, tank gun HE, mine or demolition charge, ammunition or fuel fire use the
  **authored** volumes (made in advance by `procedural_volume.py`; the current approved hero look stays one of them).
  The split lives in the munition table, with a switch to force either system for comparison.
- Starting point: branch `exp/dynamic-explosions` (worktree `E:\WinterLine-data\experiments\dynamic-fx`, commits up
  to `e423950`). Port the code; do not merge the branch blindly. Its known faults: about 13 s load per seed (CPU
  sim), thin and short-lived next to authored ones, no dirt fingers, dull early fire, seeds 7 and 8 straight edges.
- Required for adoption: small blasts use a smaller grid; added load time for the whole small-blast set at most
  about 5 s (smaller grids, parallel baking, a disk cache keyed by seed and settings, or moving the sim to the GPU);
  a fixed pool of vetted seeds (bad ones excluded) with random turn and mirror; dirt and snow spray from the
  particle system; per-munition and fuze settings; deterministic for any `--time`.
- Verify with a side-by-side clip: each small type dynamic vs authored, plus large authored ones. The user judges
  which stays. If dynamic cannot meet the load limit or looks clearly worse, show it and ask.

## Change from the user, 2026-11-30: final proof, supply truck rocket hit and cook-off
Required before the project counts as done (design: "Final proof"). First version is delivered in stage 2; the
user decides when it looks correct. Pieces are built inside the tasks that own them, assembled in Task 8b.

- **Task 5 or 8b:** a supply truck (invented design): cab, canvas-covered bed, cargo crates and ammunition boxes,
  fuel tank, wheels; collision shapes; damaged and burnt-out states, with panels, canvas, tyres and cargo that can
  separate.
- **Task 6:** RPG impact on a soft vehicle (munition table); ammunition and fuel cook-off volumes and a lasting
  fire with a black smoke column.
- **Task 7:** scorch, melted snow ring around the wreck, debris marks.
- **Task 8:** rocket launch with backblast and a smoke trail that follows the real flight path.
- **Task 8b (assemble and prove):** research real vehicle cook-off footage first and write down the sequence and
  timings with sources. Expected shape, to be confirmed: the truck drives; rocket arrives; small sharp penetration
  flash and sparks (not a huge blast); crew react; fire starts and grows at fuel or cargo; irregular popping and
  crackling of ammunition with sparks, tracer-like streaks and fragments in random directions, jets of flame; bursts
  of rising size at uneven intervals; possibly one large secondary explosion with a fireball and shock ring that
  throws debris, doors and nearby soldiers (ragdolls colliding with the truck and ground); burning wreck, tyres
  burning, canvas gone, snow melting, black column drifting with the wind. Light and shadows follow the flames.
  Sound is outside the clip unless sound is in the project by then.
- Deliverable: one uninterrupted in-game capture, about 25-40 s, at 1080p, from the game camera, plus one close
  angle of the same event; deterministic and replayable in the live window. Fix what the user rejects.
- **Never just invisible** (the user, 2026-11-30: "cant just make stuff invisible"): a destroyed or detached part
  is never just removed or made invisible. A blown-off or destroyed wheel leaves a modelled wrecked wheel well/hub
  (broken hub, torn tyre remains); the same for tracks, hatches, panels and other parts (a modelled stump, mount or
  hole). Build these models here (truck; the carrier's burnt state if it loses wheels).
- **Real counterparts** (the user, 2026-11-30: "base vehicle models off of real life counterparts for logical sense
  but change minute details for protections against stealing copyright"): the supply truck is based on a real
  military truck (public dimensions and layout only; our own details and markings; docs/crater-cover-and-vehicle-
  damage.md section 2b). **Before Task 8b:** give the tank the same pass (pick its real counterpart; size, running
  gear, turret and hatch layout from it; small details ours). The carrier was done in Task 7's fix round.

## Change from the user, 2026-11-30: sound (new Task 8a, before Task 8b)
"creatively acquire the sound files yourself, youtube-mp3 for random sound fx etc, whatever you gotta do. I'll test
them in game myself"
- The agent gathers and makes all sound; the user only tests in game. Downloading **free-licensed** sound files is
  approved without asking each time (this approval covers sound files and the BRUTAL audio package only). List every
  file with source, size and licence in `assets\CREDITS.md`; keep raw packs on E:.
- **Not used:** ripping YouTube audio or converter sites (against YouTube's terms, unclear rights, malware risk);
  Defilade or other games' sounds. The user was told.
- Sources, in order: CC0 or public-domain libraries (for example Kenney, OpenGameArt CC0, public-domain archive
  recordings), free-for-games bundles whose licence allows it (for example Sonniss GDC), then synthesis and layering
  with the local tools (`chirp`, SoundCraft CLI). Sites needing an account: skip, or ask.
- Game audio: BRUTAL audio bindings (`Ahwoo.Brutal.OpenAl` or SDL mixer). Positional sound, distance falloff and
  low-pass, delay by speed of sound, near and far versions, zoom-dependent mix, random variation, voice limit,
  volume setting and mute key. Events come from the timeline so sound matches picture.
- Needed: rifle and machine-gun fire, tank gun, autocannon, rocket launch and flight, explosions by munition
  (155 vs 81 mm differ), debris fall, engines and tracks, truck, fire, ammunition cook-off popping and secondary
  blast, wind, footsteps in snow.
- Tests run muted. Captured proof clips include the sound (mixed offline from the same events, deterministic).

## Change from the user, 2026-11-30: quiet by default (Task 8a and every clip with sound)
"you always forget audio balancing and err on making things too loud, so make things quieter than you would normally"
- Balance is part of Task 8a, not polish. Mix well below what seems right: the agent's starting targets are an
  integrated loudness around -23 LUFS for a busy battle, true peak no higher than -6 dBTP, and master volume
  defaulting to 50% with room to go up. If unsure, quieter.
- Normalise every source file before mixing; set per-category levels in one table (ambience, footsteps, weapons,
  vehicles, explosions, fire) with an in-game volume setting and mute; limiter on the master so stacked blasts and
  the cook-off never clip or jump in level.
- Measure, do not guess: loudness and peak of each captured clip (ffmpeg `ebur128`) go in the report, including the
  loudest second (155 mm hit, cook-off secondary).

## Change from the user, 2026-11-30: tracer amounts (Task 8)
Follow the design's "Tracers" section for the scripted scene: per-weapon loading patterns (researched, sources in the
report), only tracer rounds streak, neither overdone nor absent. Report rounds fired and tracers shown per weapon.

## Change from the user, 2026-11-30: 60 fps is a final gate, after everything is combined
"make sure the entire thing meets stringent performacy checks of 60fps while keeping fidelity, thats for the final
checks though not until everything is combined do you try to adjust for that"
- **Order:** Tasks 8, 8a and 8b come first. No optimisation work before then; earlier tasks only report frame times.
  Task 9 runs once everything is combined, then Task 10's hand-over. This replaces any "offer low quality instead"
  route: **the low setting does not count as passing.**
- **Gate (the agent's definition of stringent):** 1920x1080, normal quality, on the RTX 3060 with no other heavy
  program using it; the whole combined game including sound and the supply-truck cook-off; the worst scenarios (8
  explosions with about 120 soldiers), camera still and moving, plus full loops and the live window. The **slowest 1%
  of frames must take 16.7 ms or less**, not only the average, counting processor and graphics time, with no
  long hitches at blasts, loop restarts or loading new effects.
- **Fidelity kept:** each optimisation is shown with before/after images and clips; no visible loss. If the gate
  cannot be met without a visible loss, stop and show the user the numbers and the choices; do not cut quietly.

## Change from the user, 2026-11-30: the final performance test is a D-Day beach landing
"actualkk the fnial performance test should be an in engine game scene of D-day storming the beaches of normandy.
With that saved as a test scenario as well thats the final performance test it runs an invasion of d day scenario
including stomring the beach and capturing the beach for now."
- **Replaces the scene of the 60 fps gate** above. The gate's rules (1080p normal, RTX 3060 unshared, slowest 1% at
  16.7 ms or less, no hitches, no visible fidelity loss, low setting does not count) now apply to this scenario, run
  with sound. The winter trench and truck cook-off stay as regression checks; the cook-off proof video is unchanged.
- **Required:** a scene running in the game engine of the Normandy landing in which attackers come ashore, storm the
  beach and capture it; saved as a named scenario that can be run again at any time, seeded and repeatable, and that
  writes a performance report.
- **The agent's reading (tell the user; change if wrong):** "for now" means the scenario ends with the beach taken
  (not the push inland). The first version follows a scripted battle plan, which also keeps performance runs
  comparable; stage 3's soldier AI can replace the script later.
- **What it needs that does not exist yet:** a beach map (sea, tide line, sand, shingle, bluff); water, surf, spray and
  wet sand; landing craft with opening ramps; beach obstacles, wire, bunkers and gun positions; 1944 attacker and
  defender uniforms and weapons (own assets, no hate symbols); machine-gun, mortar and artillery fire; many more
  soldiers than the winter scene (count to be set in the plan from measurements); wading, ramp exit and storming
  movement; capture state; its own sound.
- **Order:** Tasks 8, 8a and 8b first. Then the D-Day scenario gets its own short plan (researched references,
  shown to the user) and its tasks, then Task 9 runs on it, then Task 10's hand-over.
- **Confirmed by the user, 2026-11-30:** "the D day thing is just example footage shot in engine as a showcase". It is
  not gameplay: scripted storming and capture, no player control, soldier AI or capture rules needed. The real
  gameplay is stage 3 (design: Frontlines attack and defend).

## Change from the user, 2026-11-30: run through to the end, videos only at the end
"keep going with stage 2 until done then start on stage 3 dont show me final videos until all stages are done"
- Finish stage 2 in the current order, then start stage 3 **without waiting for the user's approval of stage 2**
  (replaces the design's rule that a stage waits for approval). No separate basic playable slice first.
- **No final videos are sent until all stages are done** (the agent's reading: stages 3 and 4; this includes the
  truck cook-off proof and the D-Day showcase). Still make and check them along the way and keep them under
  E:\WinterLine-data\review\. The project is still not done until the user accepts the cook-off clip.
- Report progress in words. Ask only when blocked or when a decision is truly the user's.

## Change from the user, 2026-11-30: 1944 USA and Germany
See the design's "What done means" section. **Order (agent):** Task 8a sound; then replace the present-day forces with
the 1944 US and German soldiers, weapons and vehicles that stage 2 needs; then Task 8b (the truck is now a 1944
supply truck hit by a period anti-tank rocket), the D-Day showcase, Task 9, Task 10, stage 3, stage 4.

## Change from the user, 2026-11-30: separate texture and texture-check agents
"make sure models get a seperate agent to work on their textures and another agent to verify texture work is high
quality"
- For every new or reworked model, three different agents: one builds the model, a second does its textures, and a
  third, which did neither, checks the textures. This covers soldiers, kit, weapons, vehicles and scenery.
- The checker looks at renders up close and from the game camera (sharpness and texel density, seams, stretching,
  materials that read correctly such as rubber, canvas, steel, wool and wood, period-accurate colours and markings,
  wear and winter weathering, consistency across the faction). Faults go back to the texture agent; a model is not
  done until the checker passes it. If it still fails after two rounds, report what is left rather than passing it.
