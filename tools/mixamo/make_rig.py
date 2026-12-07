"""B11 step 1, all of it in order: the 39-joint skeleton, its weights, every human model and clip moved onto it.

    python tools/mixamo/make_rig.py

Starts from the human models and clips as they were at v0.1.1 (9e64e3f, the old 29-joint skeleton): it takes them from git, so it can be
run again and gives the same result (it puts back step 1's clips: run it before any Mixamo clip is converted, or redo those). CPU only (Blender -b for the weights, dotnet for the thrown
falls). Steps: base body dump -> skeleton.json -> heat weights -> reskin every human .glb -> convert every human clip
-> rebake the thrown falls (tools/thrownbake). Work files go to E:/Dirtside-data/work/mixamo.
"""
import os, subprocess, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
WORK = r"E:/Dirtside-data/work/mixamo"
BLENDER = r"E:/Blender/4.2/blender.exe"
OLD = "9e64e3f"   # v0.1.1: the last commit on the 29-joint skeleton
MODELS = ["soldier_skinned", "soldier_skinned_b", "soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant", "worker", "soldier_rifle.fp",
          "soldier_rifle.legs", "soldier_de_at_gunner", "soldier_de_greatcoat", "soldier_de_parka", "soldier_us_jacket", "soldier_us_overcoat"]


def run(*cmd):
    print(">", " ".join(cmd), flush=True); subprocess.run(cmd, cwd=ROOT, check=True)


def main():
    os.makedirs(WORK, exist_ok=True)
    old_glb = os.path.join(WORK, "old_soldier_skinned.glb")
    open(old_glb, "wb").write(subprocess.run(["git", "show", f"{OLD}:assets/models/soldier_skinned.glb"], cwd=ROOT, capture_output=True, check=True).stdout)
    run("git", "checkout", OLD, "--", "assets/anim/*.wlanim", ":(exclude)assets/anim/bug_*", *[f"assets/models/{m}.glb" for m in MODELS])   # human clips and models only
    blender = [BLENDER, "-b", "--factory-startup", "--disable-autoexec", "--python", "tools/blender/humans/heat_weights.py", "--"]
    run(*blender, os.path.join(WORK, "base.npz"), "--dump")
    run(sys.executable, "tools/mixamo/skeleton.py", old_glb, os.path.join(WORK, "base.npz"))
    run(*blender, os.path.join(WORK, "heat.npz"))
    run(sys.executable, "tools/mixamo/reskin.py", os.path.join(WORK, "heat.npz"), *[f"assets/models/{m}.glb" for m in MODELS])
    run(sys.executable, "tools/mixamo/convert_old_clips.py", old_glb, "assets/anim")
    run("dotnet", "run", "--project", "tools/thrownbake")


if __name__ == "__main__":
    main()
