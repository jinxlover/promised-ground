"""Route 2: generate the prompts.json clips with Unreal 5.9's Kimodo plugin through the editor's MCP server, and
export each as FBX with root motion. Needs an editor already running on a project copy (see README.md).

    python run_route2.py --log <project>\\Saved\\Logs\\<name>.log [--clip rifle_run ...]

Per clip: setup_clip.py builds a level sequence + Generated Animation section (same prompt, seed, 100 steps and
guidance 2/2 as route 1, plus the plugin's post-processing); the generator's QualityMode is set to Override with
ObjectToolset (its enum is not exposed to Python); the Sequencer toolbar "Generate" button is clicked through
SlateInspector (no scripting call starts generation); the editor log is watched for this request's
"Generation complete"; export_clip.py writes E:\\WinterLine-data\\motion\\fbx\\unreal\\<clip>.fbx.
"""

import argparse
import json
import os
import re
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import mcp_client  # noqa: E402

OBJ = "EditorToolset.ObjectToolset"
SLATE = "SlateInspectorToolset.SlateInspectorToolset"


def find_generate_button(c):
    err, text = c.tool(SLATE, f"{SLATE}.Windows", {"action": "list"})
    windows = json.loads(json.loads(text)["returnValue"])
    main = next(w for w in windows if w["regular"])
    c.tool(SLATE, f"{SLATE}.Observe", {"ref": main["ref"]})
    time.sleep(1.5)
    err, text = c.tool(SLATE, f"{SLATE}.Snapshot", {"ref": main["ref"], "maxDepth": 60})
    tree = json.loads(text)["returnValue"]
    m = re.search(r'button "Generate" \[pos=[^\]]*\] \[ref=(\w+)\]', tree)
    return m.group(1) if m else None


def wait_for_log(log_path, start_size, timeout_s):
    deadline = time.time() + timeout_s
    while time.time() < deadline:
        with open(log_path, encoding="utf-8", errors="replace") as f:
            f.seek(start_size)
            new = f.read()
        if "[Kimodo] Generation complete." in new and "Animation generation results" in new:
            return True, new
        for bad in ("error_message", "Traceback", "Generation failed", "HF_TOKEN_MISSING"):
            if bad in new:
                return False, new
        time.sleep(3)
    return False, "timeout"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--prompts", default=os.path.join(HERE, "..", "prompts.json"))
    ap.add_argument("--log", required=True)
    ap.add_argument("--clip", action="append")
    ap.add_argument("--out", default="E:/WinterLine-data/motion/fbx/unreal")
    ap.add_argument("--timeout", type=int, default=900)
    args = ap.parse_args()
    spec = json.load(open(args.prompts, encoding="utf-8"))
    s = spec["settings"]
    c = mcp_client.Client()
    summary = []
    for clip, cfg in spec["clips"].items():
        if args.clip and clip not in args.clip:
            continue
        att = cfg["attempts"][cfg["chosen"]]
        frames = int(round(cfg["seconds"] * spec["fps"]))
        conf = {"clip": clip, "prompt": att["prompt"], "seed": att["seed"], "frames": frames,
                "steps": s["diffusion_steps"], "cfg_text": s["cfg_text_weight"],
                "cfg_constraint": s["cfg_constraint_weight"], "contact": s["foot_contact_threshold"],
                "root_margin": s["root_margin"]}
        err, text = c.python(mcp_client.script_with_config(os.path.join(HERE, "setup_clip.py"), conf))
        if err:
            raise SystemExit(f"{clip}: setup failed: {text}")
        out = json.loads(text)["returnValue"]
        seq_path = re.search(r"SEQPATH=(\S+)", out).group(1)
        pg_path = re.search(r"PGPATH=(\S+)", out).group(1)
        for values in ({"QualityMode": "Override"},
                       {"DiffusionSteps": conf["steps"], "bPostProcessing": True, "bEnableCfg": True,
                        "CfgTextWeight": conf["cfg_text"], "CfgConstraintWeight": conf["cfg_constraint"],
                        "RootMargin": conf["root_margin"], "FootContactThreshold": conf["contact"]}):
            err, text = c.tool(OBJ, f"{OBJ}.SetProperties", {"instance": {"refPath": pg_path},
                                                             "values": json.dumps(values)})
            if err or "true" not in text:
                raise SystemExit(f"{clip}: SetProperties failed: {text}")
        ref = find_generate_button(c)
        if not ref:
            raise SystemExit(f"{clip}: Generate button not found")
        t0 = time.time()
        ok = False
        for attempt in range(2):  # HOW_TO: a first click sometimes does nothing
            start = os.path.getsize(args.log)
            c.tool(SLATE, f"{SLATE}.Click", {"ref": ref})
            ok, new = wait_for_log(args.log, start, 60 if attempt == 0 else args.timeout)
            if ok or "Launched worker" in new or "[Kimodo] Description" in new:
                if not ok:
                    ok, new2 = wait_for_log(args.log, start, args.timeout)
                break
        gen_s = time.time() - t0
        if not ok:
            raise SystemExit(f"{clip}: generation did not complete")
        err, text = c.python(mcp_client.script_with_config(os.path.join(HERE, "export_clip.py"),
                                                           {"clip": clip, "seq": seq_path, "out": args.out,
                                                            "frames": frames}))
        summary.append({"clip": clip, "sequence": seq_path, "generate_wall_seconds": round(gen_s, 1),
                        "export": json.loads(text).get("returnValue", text) if not err else text})
        print(json.dumps(summary[-1]), flush=True)
    print(json.dumps(summary, indent=1))


if __name__ == "__main__":
    main()
