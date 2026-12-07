# v0.1.2 track: Mixamo moves on a better skeleton (B11)

Plan: `E:/Dirtside-data/v012-prep/B11-mixamo.md` and its critic. Owner's words: memory `mixamo-first`, `v012-notes`.

## Step 1: the skeleton (done)
- **39 joints on Mixamo's layout and names** (`tools/mixamo/skeleton.json`): Hips, Spine, Spine1, Spine2, Neck, Head; each
  side Shoulder, Arm, ArmTwist, ForeArm, ForeArmTwist, Hand, HandThumb1-2, HandIndex1-2, HandMiddle1-2 (ring and little
  finger weighted to Middle), UpLeg, Leg, Foot, ToeBase; Rifle under LeftHand. Twist joints are leaves (ForeArm still
  hangs from Arm, Hand from ForeArm), so the ragdoll, IK and gore chains keep Mixamo's parents.
- **Joints moved, from the body itself** (not X Bot's proportions: our base body has shorter legs, crotch at 0.75 m):
  hips 0.897 -> 0.93 m, hip joints 0.837 -> 0.867 m (off the groin line into the pelvis), knees 0.47 -> 0.50 m (onto
  the kneecap; thigh 0.37, shin 0.43), spine 2.5-3.5 cm back toward the backbone, shoulder joints 1.3 cm up and 0.6 cm
  out. Head, neck, elbows, wrists, hands, feet and the Rifle joint are where they were (Rifle's bind is exact, so
  muzzle points and weapon data hold). Elbow left alone on purpose: our forearm being shorter than the upper arm is
  right for a man (B11's "fault" there was a comparison with X Bot's mannequin).
- **Weights**: Blender heat weights on the CC0 base body (`tools/blender/humans/heat_weights.py`), skull rigid on Head,
  moved onto each model by `tools/mixamo/reskin.py`: rigid plates, pouches, helmet, rifle stay rigid on their joint;
  the rest takes the base body's weights from the same limb only; only what hung on Head before hangs on Head (gore).
- **Models redone (14)**: soldier_rifle, soldier_gunner, soldier_flame, soldier_sergeant, worker, soldier_rifle.fp,
  soldier_rifle.legs, soldier_skinned, soldier_skinned_b (the shell the suits are built from, and the look test), and
  the unused 1944 bodies (soldier_de_*, soldier_us_*) so nothing is left on the old skeleton. Meshes, UVs, textures,
  levels of detail untouched; only skin and weights rewritten.
- **Clips**: all 99 human clips moved onto the new skeleton (`tools/mixamo/convert_old_clips.py`: turns copied in world
  space, hands and feet held by IK, elbows and knees bent their hinge's way); thrown falls rebaked with
  `tools/thrownbake` on the new skeleton. These are stand-ins until the Mixamo moves replace them. Known: hands or
  feet miss by up to 3.4 cm in prone_crawl and 4.6 cm in emerge (limbs at full stretch); both are replaced by Mixamo.
- **Seated poses**: root 0.59 -> 0.61 m (the pelvis's own point moved 3 cm up inside it).
- **All of it again**: `python tools/mixamo/make_rig.py` (from v0.1.1's files in git; CPU only).
- **Skeleton sheet** (old vs new on the soldier: rest, aim, kneel, dig, run, arms overhead, wrists turned, close-ups):
  `E:/Dirtside-data/v012-prep/mixamo-rig/skeleton_sheet.png`, made by `tools/mixamo/skeleton_sheet.py`.

### Code
- No game code assumed 29 joints: sockets (Rifle, Spine2, Head), ragdoll bodies and bake, kit, held view, crowd bone
  rows and shaders all go by name or by the file's count. 39 is under the crowd's 48; clips stay under 255 a kind.
- `View.cs` untouched. Body files: arm gore parts now carry ArmTwist, ForeArmTwist, HandThumb2, HandMiddle1-2.
- Tools kept in step: `build_soldier_1944.ARM_BONES` (the suit builder's arm test), `build_fp.HANDS`, `make_clips.PARTS`.
  The old Kimodo pipeline (`retarget.py`, `export_clips.py`) is left as it was: Mixamo replaces it.
- Bone rows today: 1440 frames x 39 joints x 48 bytes = 2.6 MB a soldier kind.

### Checks (`tests/Dirtside.Tests/B11SkeletonTests.cs`, each seen failing once)
1. Every human model has the 39-joint layout, twist joints as leaves, one bind for all. Broken: v0.1.1's soldier_rifle.glb back (4 of 5 failed).
2. Every human clip on disk fits it. Broken: v0.1.1's kneel_aim.wlanim back.
3. Every man loads every clip and every extra (the loader skips a broken extra without a word); Walk/Run/Crawl/Carry
   have a speed. Broken: the old kneel_aim (named the silent skip), Run's speed set to 0.
4. Gore parts name real joints; each arm part takes its new joints. Broken: LeftArmTwist removed from arm_l.
5. The ragdoll carries each new joint on its limb; a thrown fall bakes on the new skeleton.
`SkinnedLoadTests` now wants 39. The tests of the human assets (21 classes, 205 tests) pass.

## Step 2: the clips (done)
- **Converter** `tools/blender/mixamo_clips.py` (numpy; Blender only reads the FBX: `tools/mixamo/extract_fbx.py`). Settings and
  the Mixamo file of every move: `tools/mixamo/clips.json`; rifle grips: `tools/mixamo/grip.json` (`calibrate`, from step 1's aim).
  Per clip: Mixamo's turns on our joints at our size, feet locked while planted (legs by IK), in-place walks get their forward
  speed back from the planted foot, the rifle turns with Mixamo's holding hand and our hands go on its grips, deaths capped at 1 m,
  loops cut to one closed cycle, ForeArmTwist takes half the wrist's roll. Checks per clip (foot slide, under ground, grip,
  loop seam, knee/elbow backwards, travel cap, decoded file within 1 mm): all pass; results `E:/Dirtside-data/work/mixamo/report.json`.
  Each check was seen failing (slide, seam, under, grip during the work; knee reversed: 64 frames; decode 2 mm off: caught).
- **The rifle hangs from the left hand** (step 1's skeleton), so our left hand never leaves it: in reloads Mixamo's left-hand
  magazine change becomes the rifle tilting in both hands. Where the hands are busy (treating, lifting, carrying, lying hurt,
  climbing out) the rifle is put away (hidden), as it already was for digging.
- **Kept, not Mixamo:** the dig (Mixamo has only a standing long-shovel dig; the owner chose the short folding tool, and the dirt
  puffs are timed to ours), the thrown falls (physics, rebaked from the new idle), the WinterLine look-test clips with no kind
  prefix (`idle_ready`, `kneel_fire` ...: only look tests read them).
- **Picture code** (`CrowdKind.cs`, `CrowdPart.cs`; `View.cs` untouched, no rules changed): Walk is now the upright walk; a man
  whose pose is Crouch plays the crouched walk, and stopped, the crouch idle (no longer the walk held still); kneeling or prone he
  fires and reloads in his stance; a change of stance plays the move between once (stand to kneel, kneel to stand, down to prone,
  up from prone). The stance rule itself (stand up and run unless set crouched/prone and given a one-click move; speed by stance)
  is the rules' job and belongs to the entrench track (EXEC012 wave 2), not this one. There is no sprint act in the rules, so no sprint clip.
- **Checks** (`tests/Dirtside.Tests/B11ClipTests.cs`, each broken once): every act the rules give a man has its own clip (broken:
  Lift taken out of the gunner); Walk/Run/Crawl/Carry and the crouched walk travel forward at the speed body.json says (broken: an
  in-place walk); every soldier has crouched walk, low-stance fire and reload and the four moves between (broken: a file deleted);
  deaths carry him at most 1 m (broken: travel doubled); every loop closes (broken: a head turned on the last frame); every move in
  clips.json was written for every man (broken: kneel_fire deleted). `B4WorkerLookTests` now expects the rifle put away for Work.
  The 201 tests of human models and clips pass. Release list `tools/release_needs.txt` names every man's clip.
- Not done here: the owner's look at the skeleton sheet (never sent); Adobe's terms quoted from the owner's Chrome before shipping.
- Strips of every clip on our soldier: `E:/Dirtside-data/work/mixamo/strips` (s1-s6 soldier, w1-w2 worker), made by `tools/mixamo/clip_strips.py`.

## Review (steps 1-2)
Looked for: joint-count assumptions, missing clips, zero speeds, raw FBX in git, stiff or broken clips, skeleton faults.
- **Clean:** no code assumes 29 joints (ragdoll, sockets, kit, held view go by name; 39 < 48). Every act the rules give a
  soldier or worker has its own clip; Fly falls back to Run as before. Walk speeds can't be zero where code divides (only
  plays with Speed > 0 are divided by). No FBX, npz or blend in the branch (228 files: clips, models, json, code, tools).
  Bone rows now ~5.5 MB a soldier kind (2958 frames), fine. Skeleton sheet: shoulders and hips look right in every pose.
- **Fixed: crouch idle frozen.** The picture held any Crouch pose on one frame (made for the old walk held still), so the
  new Mixamo crouch idle stood as a statue. Now only a held crouch pose is frozen. New check (crouch idle not held); seen failing once.
- **Fixed: stand to prone jumped.** Stand to prone played kneel-to-prone from a standing man, prone to stand ended kneeling
  and popped up. Both now go through the kneel (two moves). `IdleTable.Then`; check updated.
- **Fixed: rifle snaps.** Where a hand leaves the rifle (reloads, flinches, deaths, throw, strike, crouched walk) the rifle
  turned 20-30 degrees in two frames (up to 500 deg/s). The two-hand weight is now eased over a third of a second; peaks
  now ~200 deg/s, throw grip miss 4.0 -> 0.1 cm. 14 clips x 4 soldier kinds reconverted; all converter checks pass.
- **Guard:** a between-stances clip index is checked against the kind's clip count.
- Left as is: kneel reload still tips the rifle about 84 degrees (Mixamo's own move; muzzle goes down while the mag is changed).
