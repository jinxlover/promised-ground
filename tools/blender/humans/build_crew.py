"""v0.3.10: what the flyers' and the hangar crew's bodies need after build_soldiers.py has made and painted them. Plain Python + numpy, a second.

    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --disable-autoexec --python tools/blender/humans/build_soldiers.py -- --models soldier_flyer --no-review --out WORK
    (the same for worker_hangar), then
    python tools/blender/humans/build_crew.py

worker_hangar   the labourer's own body file with his square in the accent on both halves ("machine"); the raw caps and the torn pieces as every man has them (build_gore.py). Run it again
                when worker.body.json gets a new clip: the crowd changes him from one body to the other in the middle of a clip, so the two lists must be the same.
soldier_flyer   the six clips of the crews' places and nothing else: he is never a body of the rules, only drawn in his seat (src/Dirtside/Crowd/CrowdCrews.cs). So no torn pieces either.
"""
import json, os
import build_gore as B

MODELS = B.MODELS
read = lambda n: json.load(open(os.path.join(MODELS, n + ".body.json"), encoding="utf-8"))


def write(n, d):
    with open(os.path.join(MODELS, n + ".body.json"), "w", encoding="utf-8", newline="\n") as f: json.dump(d, f, indent=1); f.write("\n")


if __name__ == "__main__":
    w = read("worker"); h = json.loads(json.dumps(w)); h["_"] = "Written by tools/blender/humans/build_crew.py from worker.body.json (v0.3.10): the labourer with the hangar's things on. The same clips in the same order."
    h["paint"]["zones"] = "machine"; write("worker_hangar", h)
    acts = {k: w["acts"][k] for k in ("Pilot", "GunSeat", "DoorGun", "DoorGunFire", "DoorGunLow", "DoorGunLowFire")}; acts["Idle"] = w["acts"]["Idle"]
    write("soldier_flyer", {"_": "Written by tools/blender/humans/build_crew.py (v0.3.10): pilot, gunner and door gunner, drawn in their places (CrowdCrews.cs). He plays the labourer's clips.", "height": 1.85, "radius": 0.4, "acts": acts,
                            "sockets": {"head": "Head"}, "looks": {"standard": {}}, "glow": [0, 0, 0], "paint": {"zones": "soldier", "bare": w["paint"]["bare"], "rim": w["paint"]["rim"]}})
    B.stumps(["worker_hangar"]); B.gore(["worker_hangar"])
