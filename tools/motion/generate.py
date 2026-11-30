"""Generate Winter Line test clips with Kimodo directly (no Unreal editor), writing one NPZ per attempt.

Runs the Kimodo program that ships inside Unreal 5.9's Kimodo plugin, with the packages already installed
for the KimodoTest project. Nothing is downloaded or installed; the Hugging Face cache is read offline.

Usage (see README.md for the full command):
    <KimodoTest venv python> generate.py [--clip NAME] [--attempt N] [--out DIR]

Notes
- The text encoder (Llama 3 8B + LLM2Vec) runs on the CPU, quantized to NF4 by the plugin's own loader
  (the plugin's low-memory path); diffusion runs on the GPU. The quantized encoder is cached under
  --cache (about 4.4 GB) so later runs load in seconds.
- The plugin's foot-skate clean-up is native Unreal code, so it cannot run here: post_processing is off
  and the NPZ holds the raw model output.
- No token is read: HF_TOKEN is removed and HF_TOKEN_PATH points at a file that does not exist.
"""

import argparse
import json
import os
import sys
import threading
import time

ENGINE_KIMODO = r"E:\Epic Games\UE_5.9\Engine\Plugins\Experimental\Animation\Kimodo\Content\Python\kimodo"
DATA_ROOT = r"E:\WinterLine-data\motion"
WATCHDOG_SECONDS = 40 * 60


def _prepare_environment(cache_dir):
    os.environ["PYTHONDONTWRITEBYTECODE"] = "1"
    sys.dont_write_bytecode = True
    os.environ["HF_HOME"] = r"E:\HuggingFace"
    os.environ["HF_HUB_OFFLINE"] = "1"
    os.environ["TRANSFORMERS_OFFLINE"] = "1"
    os.environ["LOCAL_CACHE"] = "True"
    os.environ["HF_HUB_DISABLE_TELEMETRY"] = "1"
    os.environ.pop("HF_TOKEN", None)
    os.environ.pop("HUGGING_FACE_HUB_TOKEN", None)
    os.environ["HF_TOKEN_PATH"] = os.path.join(DATA_ROOT, "no_token_here")  # never created
    os.environ["TEXT_ENCODER_MODE"] = "local"
    os.environ["KIMODO_TEXT_ENCODER_DEVICE"] = "cpu"
    os.environ["KIMODO_TEXT_ENCODER_CACHE_DIR"] = cache_dir
    os.makedirs(cache_dir, exist_ok=True)
    if ENGINE_KIMODO not in sys.path:
        sys.path.insert(0, ENGINE_KIMODO)


def _start_watchdog(seconds):
    def _expire():
        print(f"[generate] watchdog: {seconds}s limit reached, exiting", flush=True)
        os._exit(3)
    timer = threading.Timer(seconds, _expire)
    timer.daemon = True
    timer.start()
    return timer


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    parser = argparse.ArgumentParser()
    parser.add_argument("--prompts", default=os.path.join(here, "prompts.json"))
    parser.add_argument("--clip", action="append", help="clip name (repeatable); default all")
    parser.add_argument("--attempt", type=int, action="append", help="attempt index (repeatable); default the chosen one")
    parser.add_argument("--all-attempts", action="store_true")
    parser.add_argument("--skip-existing", action="store_true", help="skip attempts whose NPZ already exists")
    parser.add_argument("--out", default=os.path.join(DATA_ROOT, "npz", "direct"))
    parser.add_argument("--cache", default=os.path.join(DATA_ROOT, "cache", "text_encoder"))
    args = parser.parse_args()

    _prepare_environment(args.cache)
    _start_watchdog(WATCHDOG_SECONDS)
    os.makedirs(args.out, exist_ok=True)

    with open(args.prompts, encoding="utf-8") as f:
        spec = json.load(f)
    settings = spec["settings"]
    fps = int(spec["fps"])

    import numpy as np
    import psutil
    import torch
    import kimodo_generate as kg
    from kimodo.tools import seed_everything
    from kimodo.geometry import matrix_to_quaternion

    proc = psutil.Process()
    t0 = time.perf_counter()
    model, frame_rate, device = kg._get_model(text_encoder_precision="nf4")
    load_seconds = time.perf_counter() - t0
    if frame_rate != fps:
        raise SystemExit(f"model runs at {frame_rate} fps, prompts.json asks for {fps}")
    skeleton = model.skeleton
    print(f"[generate] model on {device}, loaded in {load_seconds:.1f}s, "
          f"RAM {proc.memory_info().rss / 2**30:.1f} GB", flush=True)

    jobs = []
    for clip_name, clip in spec["clips"].items():
        if args.clip and clip_name not in args.clip:
            continue
        if args.all_attempts:
            indices = range(len(clip["attempts"]))
        elif args.attempt:
            indices = args.attempt
        else:
            indices = [clip["chosen"]]
        for index in indices:
            if args.skip_existing and os.path.exists(os.path.join(args.out, f"{clip_name}_a{index}.npz")):
                continue   # resumable: a cut-off run picks up where it stopped
            jobs.append((clip_name, clip, index))

    # Bone layout shared by every clip: synthetic floor root + the 30 SOMA joints.
    joint_names = ["root"] + list(skeleton.bone_order_names)
    soma_parents = skeleton.joint_parents.detach().cpu().numpy().astype(int)
    parents = [-1] + [0 if p < 0 else int(p) + 1 for p in soma_parents]
    skel_slice = skeleton.get_skel_slice(skeleton.somaskel77)

    summary = {"device": str(device), "load_seconds": load_seconds, "clips": []}
    for clip_name, clip, index in jobs:
        attempt = clip["attempts"][index]
        num_frames = int(round(clip["seconds"] * fps))
        seed_everything(int(attempt["seed"]))
        if torch.cuda.is_available():
            torch.cuda.reset_peak_memory_stats()
        t1 = time.perf_counter()
        with torch.no_grad():
            output = model(
                attempt["prompt"], num_frames,
                num_denoising_steps=int(settings["diffusion_steps"]),
                num_samples=1,
                constraint_lst=[],
                post_processing=False,
                root_margin=float(settings["root_margin"]),
                contact_threshold=float(settings["foot_contact_threshold"]),
                cfg_type="separated",
                cfg_weight=[float(settings["cfg_text_weight"]), float(settings["cfg_constraint_weight"])],
                return_numpy=False,
                first_heading_angle=0.0,
            )
        gen_seconds = time.perf_counter() - t1

        posed77 = output["posed_joints"][0].detach().cpu().numpy().astype(np.float32)
        contacts = output["foot_contacts"][0].detach().cpu().numpy().astype(np.float32)
        root_positions = output["root_positions"][0].detach().cpu().numpy().astype(np.float32)
        output["local_rot_mats"] = skeleton.from_SOMASkeleton77(output["local_rot_mats"])
        # Standard T-pose frame: identity local rotations + neutral_joints offsets = Kimodo's standard T-pose,
        # with every bone's rest frame aligned to the world axes. This is what npz_to_bvh.py writes.
        std_mats = output["local_rot_mats"][0].detach().cpu().double()
        local_rot_std = matrix_to_quaternion(std_mats).numpy()[..., [1, 2, 3, 0]].astype(np.float32)  # (T,30,4) xyzw
        positions = np.empty((len(joint_names), num_frames, 3), dtype=np.float32)
        rotations = np.empty((len(joint_names), num_frames, 4), dtype=np.float32)
        kg._build_positions_array(output, skeleton, num_frames, 0, positions[1:])
        kg._build_rotations_array(output, skeleton, num_frames, 0, rotations[1:])
        kg._split_root_bone_in_place(positions, rotations, skeleton)

        gpu_peak = torch.cuda.max_memory_allocated() / 2**30 if torch.cuda.is_available() else 0.0
        out_path = os.path.join(args.out, f"{clip_name}_a{index}.npz")
        np.savez_compressed(
            out_path,
            joint_names=np.array(joint_names), parents=np.array(parents, dtype=np.int32),
            positions=positions, rotations_xyzw=rotations, fps=np.float32(fps),
            posed_joints30=posed77[:, skel_slice], foot_contacts=contacts,
            local_rot_std_xyzw=local_rot_std, root_positions=root_positions,
            neutral_joints30=skeleton.neutral_joints.detach().cpu().numpy().astype(np.float32),
            prompt=np.array(attempt["prompt"]), seed=np.int32(attempt["seed"]),
            units=np.array("metres, Y up, Kimodo frame; heading 0 faces +Z"),
        )
        record = {"clip": clip_name, "attempt": index, "prompt": attempt["prompt"], "seed": attempt["seed"],
                  "frames": num_frames, "generate_seconds": round(gen_seconds, 2),
                  "gpu_peak_allocated_gb": round(gpu_peak, 2),
                  "process_ram_gb": round(proc.memory_info().rss / 2**30, 2), "npz": out_path}
        summary["clips"].append(record)
        print("[generate] " + json.dumps(record), flush=True)

    mem = proc.memory_info()
    summary["process_peak_ram_gb"] = round(getattr(mem, "peak_wset", mem.rss) / 2**30, 2)
    log_path = os.path.join(args.out, f"generate_log_{time.strftime('%Y%m%d_%H%M%S')}.json")
    with open(log_path, "w", encoding="utf-8") as f:
        json.dump(summary, f, indent=2)
    print(f"[generate] done; peak RAM {summary['process_peak_ram_gb']} GB; log {log_path}", flush=True)
    os._exit(0)  # skip slow interpreter teardown of the 8B encoder


if __name__ == "__main__":
    main()
