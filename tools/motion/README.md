# Motion generation (stage 2, task 1)

Text-to-motion clips for the soldiers, made with NVIDIA Kimodo (model `nvidia/Kimodo-SOMA-RP-v1.1`, NVIDIA Open
Model License; text encoder Meta Llama 3 8B Instruct + LLM2Vec adapters, Llama 3 Community License). Nothing here
downloads or installs anything: it reuses what is already on this PC.

| What | Where |
|---|---|
| Kimodo program | ships inside Unreal 5.9: `E:\Epic Games\UE_5.9\Engine\Plugins\Experimental\Animation\Kimodo\Content\Python\kimodo` |
| Python + packages | `Desktop\AI STUFF\KimodoTest\Intermediate\PipInstall\Scripts\python.exe` (torch 2.5.1+cu124, transformers 5.1.0, peft 0.18.1) |
| Model weights | `E:\HuggingFace` (read offline) |
| Output | `E:\WinterLine-data\motion\` (`npz\`, `bvh\`, `review\`, `cache\`) |

All three are the user's: the scripts only read them and never write there (no `.pyc` files either).

## Files

- `prompts.json`: the clips, up to four attempts each (wording + seed), the chosen attempt, and the sampler
  settings (the Unreal plugin's defaults: 100 steps, guidance 2.0 / 2.0).
- `generate.py`: Kimodo -> one NPZ per attempt in `E:\WinterLine-data\motion\npz\direct\<clip>_a<N>.npz`.
- `npz_to_bvh.py`: NPZ -> BVH at 30 fps with root motion (Hips is the BVH root, metres, Y up). It first checks its
  forward kinematics against the model's own joint positions and refuses to write if they differ by over 5 mm.
- `review_blender.py`: imports a BVH or FBX in Blender (headless), measures foot slide, ground penetration,
  jitter and travel, and renders a stick figure from a game-like camera (40 degrees down) and from the side.

## Run

```powershell
$py = "$env:USERPROFILE\Desktop\AI STUFF\KimodoTest\Intermediate\PipInstall\Scripts\python.exe"
$env:PYTHONDONTWRITEBYTECODE = 1
& $py -B tools\motion\generate.py --all-attempts                 # or --clip rifle_run --attempt 2
& $py -B tools\motion\npz_to_bvh.py E:\WinterLine-data\motion\npz\direct\rifle_run_a0.npz E:\WinterLine-data\motion\bvh\direct\rifle_run.bvh
E:\Blender\4.2\blender.exe -b --factory-startup --python tools\motion\review_blender.py -- `
    --input E:\WinterLine-data\motion\bvh\direct\rifle_run.bvh --out E:\WinterLine-data\motion\review\direct --name rifle_run
```

`generate.py` sets everything it needs itself: offline Hugging Face (`HF_HUB_OFFLINE=1`), `HF_HOME=E:\HuggingFace`,
text encoder on the CPU (`KIMODO_TEXT_ENCODER_DEVICE=cpu`) quantized to NF4 by the plugin's loader, diffusion on
the GPU, and a 40-minute watchdog. It removes `HF_TOKEN` and points `HF_TOKEN_PATH` at a file that does not
exist, and it never calls the plugin's token check, so no token is read. The quantized text encoder is cached in
`E:\WinterLine-data\motion\cache\text_encoder` (about 4.4 GB) after the first run.

- `make_videos.py`: joins the Blender frames into `<clip>.mp4` (game view | side view) and stacks two routes into
  `compare_<clip>.mp4`.

## Route 2: the same clips through Unreal 5.9 (tested, not the chosen source)

`unreal/` drives Epic's Kimodo plugin in a running editor through its MCP server (`http://127.0.0.1:8000/mcp`):
`run_route2.py --log <project>\Saved\Logs\<name>.log` builds a level sequence per clip (`setup_clip.py`), sets the
generator to the same prompt/seed/100 steps/guidance (QualityMode via ObjectToolset, its enum is not exposed to
Python), clicks the Sequencer "Generate" button through SlateInspector (no scripting call starts generation), waits
for "Generation complete" in the log, and bakes FBX with `export_clip.py`.

Setup used on 2026-11-29: a copy of KimodoTest at `E:\WinterLine-data\motion\ue\KimodoCopy` (Content, Config,
`Intermediate\PipInstall`; not `Saved`), editor started with `-RenderOffScreen -nosound -unattended` and
`HF_HUB_OFFLINE=1 PIP_NO_INDEX=1`. The plugin refuses to generate unless some token string resolves, so
`HF_TOKEN_PATH` pointed at a file holding the text `offline-placeholder-not-a-real-token` (offline mode makes its
access check pass; no real token involved). First editor start compiled shaders for about 8 minutes.

Export quirks: the section's own AnimSequence has its travel stripped (the plugin moves the actor instead); baking
with `record_in_world_space=True` restores root motion. A bake of N frames comes out as N + 1 with the last frame
repeated (read with `review_blender.py --frames N`); the default range adds 2 rest-pose frames after the end.

## Things to know

- Outside the Unreal editor there is no foot-skate clean-up: the plugin's post-processing is native Unreal code
  reached through the editor. The NPZ/BVH is the raw model output; task 2's retarget locks the feet.
- Kimodo's skeleton is SOMA (30 joints used). Heading 0 faces +Z in Kimodo's Y-up frame; after Blender's BVH
  import (default axes) the character walks towards -Y.
- Same prompt + seed + settings gives the same motion on this PC (seeded), so clips are repeatable from a script.
- In the prone clip a thumb-tip marker dips about 7 cm under the ground when the hands rest on it (both routes);
  task 2's hand IK on the rifle grips replaces that hand pose anyway.
