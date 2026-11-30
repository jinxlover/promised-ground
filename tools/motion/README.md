# Motion generation (stage 2, task 1)

Text-to-motion clips for the soldiers, made with NVIDIA Kimodo (model `nvidia/Kimodo-SOMA-RP-v1.1`, NVIDIA Open
Model License; text encoder Meta Llama 3 8B Instruct + LLM2Vec adapters, Llama 3 Community License). Nothing here
downloads or installs anything: it reuses what is already on this PC.

| What | Where |
|---|---|
| Kimodo program | ships inside Unreal 5.9: `E:\Epic Games\UE_5.9\Engine\Plugins\Experimental\Animation\Kimodo\Content\Python\kimodo` |
| Python + packages | `Desktop\AI STUFF\KimodoTest\Intermediate\PipInstall\Scripts\python.exe` (torch 2.5.1+cu124, transformers 5.1.0, peft 0.18.1) |
| Model weights | `E:\HuggingFace` (read offline) |
| Output | `E:\WinterLine-data\motion\` (`npz\`, `bvh\`, `reference\`, `fbx\`, `review\`, `cache\`) |

All three sources are the user's: the scripts only read them and never write there (no `.pyc` files either).

## Files

- `prompts.json`: the clips, up to four attempts each (wording + seed), the chosen attempt, and the sampler
  settings (the Unreal plugin's defaults: 100 steps, guidance 2.0 / 2.0).
- `generate.py`: Kimodo -> one NPZ per attempt in `E:\WinterLine-data\motion\npz\direct\<clip>_a<N>.npz`.
- `npz_to_bvh.py`: NPZ -> BVH at 30 fps with root motion (layout below), and `--reference` for the rest-pose
  reference. After writing it parses the BVH file back, runs forward kinematics from the file's own offsets,
  channel order and Euler values, and compares with the model's joint positions; over 5 mm and the file is
  deleted and the run fails. `--break-order` writes wrong Euler values on purpose: the check rejects it
  (LeftToeBase 854 mm off).
- `review_blender.py`: imports a BVH or FBX in Blender (headless, 600 s time limit), measures foot slide, ground
  penetration, jitter and travel, and renders a stick figure from a game-like camera (40 degrees down) and the side.
- `make_videos.py`: joins the Blender frames into `<clip>.mp4` (game view | side view) and stacks two routes into
  `compare_<clip>.mp4`.
- `unreal/`: route 2 (below).

## BVH layout and how to retarget it (task 2: read this)

- Units metres, Y up, Kimodo's world frame: the character starts at the origin facing **+Z**; its **left is +X**.
  Blender's BVH importer (default axes) turns this into Z up, facing -Y.
- Root joint `Hips`; its position channels are the pelvis world position per frame (root motion).
- **Rest pose (all rotation channels zero) = Kimodo's standard SOMA T-pose**: standing, arms straight out sideways
  (left hand at x = +0.72 m, right at -0.72 m, 0.43 m above the hips), facing +Z. OFFSETs are those T-pose
  joint-to-parent vectors in world axes, and **every bone's local frame at rest equals the world frame** (no roll).
  A channel rotation is the joint's rotation relative to that T-pose, in its parent's space.
- Channel order `Zrotation Xrotation Yrotation`: R = Rz(z) * Rx(x) * Ry(y), degrees.
- Reference files: `E:\WinterLine-data\motion\reference\soma30_reference.json` (joint names, parents, T-pose world
  positions and offsets, axes) and `soma30_tpose.bvh` (the same pose, one frame).
- Retarget rule: do not copy these rotations onto another rig's bones by name, or relative to that rig's own rest
  pose, or with an auto-mapper that assumes a matching rest. Put `SoldierRig` in the same T-pose (or measure its
  per-bone rest-to-T-pose rotation), then transfer per-bone **world orientation deltas from the T-pose**, and/or
  solve from world joint positions (two-bone IK for limbs, feet locked on contact frames, hands on rifle grips).
- History: until fix round 1 the BVH used the plugin's "BONES-SEED" rest, whose zero pose is not a T-pose (head,
  left hand and left foot strung out along +X). The NPZ still keeps that layout in `positions`/`rotations_xyzw`
  for the Unreal comparison; the BVH now uses `local_rot_std_xyzw` + `neutral_joints30` + `root_positions`.
  World motion is identical either way.

## Run

```powershell
$py = "$env:USERPROFILE\Desktop\AI STUFF\KimodoTest\Intermediate\PipInstall\Scripts\python.exe"
$env:PYTHONDONTWRITEBYTECODE = 1
& $py -B tools\motion\generate.py --all-attempts                 # or --clip rifle_run --attempt 2
& $py -B tools\motion\npz_to_bvh.py E:\WinterLine-data\motion\npz\direct\rifle_run_a1.npz E:\WinterLine-data\motion\bvh\direct\rifle_run.bvh
& $py -B tools\motion\npz_to_bvh.py --reference E:\WinterLine-data\motion\reference E:\WinterLine-data\motion\npz\direct\rifle_run_a1.npz
E:\Blender\4.2\blender.exe -b --factory-startup --python tools\motion\review_blender.py -- `
    --input E:\WinterLine-data\motion\bvh\direct\rifle_run.bvh --out E:\WinterLine-data\motion\review\direct --name rifle_run
```

`generate.py` sets everything it needs itself: offline Hugging Face (`HF_HUB_OFFLINE=1`), `HF_HOME=E:\HuggingFace`,
text encoder on the CPU (`KIMODO_TEXT_ENCODER_DEVICE=cpu`) quantized to NF4 by the plugin's loader, diffusion on
the GPU, and a 40-minute watchdog. It removes `HF_TOKEN` and points `HF_TOKEN_PATH` at a file that does not
exist, and it never calls the plugin's token check, so no token is read. The quantized text encoder is cached in
`E:\WinterLine-data\motion\cache\text_encoder` (about 4.6 GB) after the first run (first run ~10 min, then 4 s).
Rerunning generation gives identical NPZ arrays; rerunning conversion gives byte-identical BVH files.

## Route 2: the same clips through Unreal 5.9 (tested, not the chosen source)

`unreal/` drives Epic's Kimodo plugin in a running editor through its MCP server (`http://127.0.0.1:8000/mcp`):
`run_route2.py --log <project>\Saved\Logs\<name>.log` builds a level sequence per clip (`setup_clip.py`), sets the
generator to the same prompt/seed/100 steps/guidance (QualityMode via ObjectToolset, its enum is not exposed to
Python), clicks the Sequencer "Generate" button through SlateInspector (no scripting call starts generation), waits
for "Generation complete" in the log, and bakes FBX with `export_clip.py`.

Project: a copy of KimodoTest at `E:\WinterLine-data\motion\ue\KimodoCopy` with `Content`, `Config` (minus the
Android `SecurityToken` line), the `.uproject` renamed `KimodoCopy.uproject` and `Intermediate\PipInstall`. Never
copy `Saved\` (the user's Kimodo token lives in its `EditorPerProjectUserSettings.ini`). Optionally seed
`Intermediate\AnimGenOffline\KimodoTextEncoderCache` from `E:\WinterLine-data\motion\cache\text_encoder` to skip
the NF4 rebuild. Launch exactly like this (new PowerShell, nothing else open on that project):

```powershell
# Placeholder so the plugin's "is a token configured?" gate passes offline. It is not a credential.
Set-Content E:\WinterLine-data\motion\ue\hf_offline_placeholder.txt 'offline-placeholder-not-a-real-token' -NoNewline
$env:HF_HOME = 'E:\HuggingFace'
$env:HF_HUB_OFFLINE = '1'; $env:TRANSFORMERS_OFFLINE = '1'; $env:HF_HUB_DISABLE_TELEMETRY = '1'
Remove-Item Env:HF_TOKEN, Env:HUGGING_FACE_HUB_TOKEN -ErrorAction SilentlyContinue
$env:HF_TOKEN_PATH = 'E:\WinterLine-data\motion\ue\hf_offline_placeholder.txt'
$env:PIP_NO_INDEX = '1'; $env:PYTHONDONTWRITEBYTECODE = '1'
Start-Process 'E:\Epic Games\UE_5.9\Engine\Binaries\Win64\UnrealEditor.exe' -WindowStyle Minimized -ArgumentList `
  '"E:\WinterLine-data\motion\ue\KimodoCopy\KimodoCopy.uproject" -RenderOffScreen -nosound -unattended -nosplash -log=KimodoCopy.log'
```

Why the user's real token cannot be picked up: the copy has no `Saved\`, so the plugin's token setting is empty
and the worker clears `HF_TOKEN`; `HF_TOKEN_PATH` then makes huggingface_hub read only the placeholder file, never
`E:\HuggingFace\token` or the default `~\.cache\huggingface\token`; and `HF_HUB_OFFLINE=1` stops every network
call, so nothing is sent anywhere (the plugin's access check fails to connect and is treated as a pass). If anyone
ever types a token into the copy's Editor Preferences, delete the copy's `Saved\Config` before reusing it.
The first editor start compiled shaders for about 8 minutes; the MCP server answers once the log shows the
toolsets registered. Close it with `unreal.SystemLibrary.quit_editor()` through MCP.

Export quirks: the section's own AnimSequence has its travel stripped (the plugin moves the actor instead); baking
with `record_in_world_space=True` restores root motion. A bake of N frames comes out as N + 1 with the last frame
repeated (read with `review_blender.py --frames N`); the default range adds 2 rest-pose frames after the end.

## Things to know

- Outside the Unreal editor there is no foot-skate clean-up: the plugin's post-processing is native Unreal code
  reached through the editor. The NPZ/BVH is the raw model output; task 2's retarget locks the feet. (Unreal's
  clean-up did not measurably reduce slide on these clips either.)
- Kimodo's skeleton is SOMA (30 joints used). Heading 0 faces +Z in Kimodo's Y-up frame; after Blender's BVH
  import (default axes) the character walks towards -Y.
- In the prone clip a thumb-tip marker dips about 7 cm under the ground when the hands rest on it (both routes);
  task 2's hand IK on the rifle grips replaces that hand pose anyway.

## Soldier clips (stage 2, task 2)

`tools/motion/clips.json` picks an attempt and settings per clip; `tools/blender/export_clips.py` (with
`retarget.py`) turns them into `assets/anim/<clip>.wlanim` and `assets/models/soldier_skinned[_b].glb`:

```powershell
$b = 'E:\Blender\4.2\blender.exe'; $a = '-b','--factory-startup','--disable-autoexec','E:\WinterLine-data\blender\soldier.blend','--python','tools\blender\export_clips.py','--'
& $b @a solve      # retarget -> E:\WinterLine-data\motion\retarget\<clip>.npz   (add --clip NAME, --force)
& $b @a export     # glbs + .wlanim + checks (exit 1 and no .wlanim for a clip that fails); checks.json
& $b @a render     # review\clips\<clip>.mp4 (game camera 40 deg down | side view); then: reel -> review\all_clips.mp4
& $b @a attempts   # contact sheet of every generated attempt (review\attempts_t2\)
```

Retargeting follows the rule above (world-orientation transfer from the T-pose, then IK from world positions); the
rifle is placed from the chest (ready / aim modes), not from Kimodo's hands, which are not a usable rifle frame. The
.wlanim layout and game conventions are documented on `AnimClip` (src/WinterLine/Anim/AnimClip.cs).

Task 2b (fixing weak clips) added scripted corrections on top of the generated motion, each a clips.json key listed
in its `_comment`: `ready_frame` / `pocket` / `ready_dir` (throw: low ready held in the left hand alone),
`spine_lift` (straighter back), `recoil` (per-shot muzzle climb and upper-body rock), `airborne` (a flight parabola
between take-off and landing), `locks: geometry` / `flat_feet` / `lock_at` / `feet_keep_height` (feet planted from
the source geometry) and the `crawl_*` keys (rifle dragged on the ground beside the left shoulder, `crawl_anchor`).
`body_clear` (on for every clip) lifts / tilts the head and moves the left elbow until face and forearm stay out of
the receiver and stock; prone_crawl and dive also use new Kimodo attempts (prompts.json, `_task2b`).

Rifle-in-body check (export_clips.py `RifleContact`; report only since 2026-11-30, the user accepts small clipping, so it no longer fails a clip): every pair of crossing faces (BVH triangle overlap) is
measured by penetration depth (body corners inside the rifle, rifle corners behind the body face, each capped by the
distance to the other's nearest surface); deeper than 4 mm fails. Allowed only: the hands (and wrists, 8 cm) that
hold the rifle on that frame; a shouldered butt in the pocket (right hand holding, within 16 cm of the right
shoulder joint, up to 4.5 cm) and the cheek on the stock while aiming (up to 3 cm), both bounded by close crops
where that contact stays hidden. `export_clips.py ... gatetest`: the clean pose passes; the rifle through a forearm,
a thigh, a hip pouch, the pack edge, a free hand, a free arm under the stock, the butt into belly or thigh, a pouch
corner 2 cm into one receiver face and the barrel 6 mm into a forearm or thigh each fail.
