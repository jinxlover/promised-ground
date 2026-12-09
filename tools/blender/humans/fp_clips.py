"""v0.1.5 (v015-fp): first-person clips made from a man's own clips (plain Python + numpy, a second).

His reload, seen from his own eye, threw the weapon up and to the left across the view and opened his left hand flat in the air (the fingers of the clip, made for
a mitten at forty metres, read as sticks a hand's length from the eye). <body>_fp_reload is his reload with every joint held part of the way back towards the aim
clip's first frame (the pose the held view lines the weapon up by), so the weapon dips and turns in the hands instead of leaving them, and the left hand's fingers
stay closed as they are round the fore-end (fp_grip.py made them there), as round a fresh cell. build_fp.py points the first-person Reload at it.

    python tools/blender/humans/fp_clips.py
"""
import os, struct
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
ANIM = os.path.join(ROOT, "assets", "anim")
BODIES = ("soldier_rifle", "soldier_gunner", "soldier_sergeant", "soldier_flame")  # the clip bodies of every man whose hands hold a weapon in first person (fp_grip.GRIPS; the launcher plays the rifleman's)
KEEP = 0.3  # (round 12: 0.45 still turned the barrel 25 degrees, up and to the left) how much of the reload's own motion is kept (0: the aim's first frame throughout, 1: his reload as it is)
CLOSED = tuple(f"LeftHand{f}{k}" for f in ("Thumb", "Index", "Middle") for k in (1, 2))


def read(path):
    data = open(path, "rb").read(); assert data[:4] == b"WLAN"; _, J, N, fps, flags = struct.unpack_from("<IIIfI", data, 4); at, names = 24, []
    for _ in range(J):
        n = data[at]; at += 1; names.append(data[at:at + n].decode()); at += n + 4
    return data[:at], names, np.frombuffer(data, "<f4", offset=at).reshape(N, 3 + 4 * J).copy()


def slerp(a, b, t):
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b); d = float(np.dot(a, b))
    if d < 0: b, d = -b, -d
    if d > 0.9995: q = a + (b - a) * t; return q / np.linalg.norm(q)
    th = np.arccos(d); return (np.sin((1 - t) * th) * a + np.sin(t * th) * b) / np.sin(th)


def make(body):
    head, names, rel = read(os.path.join(ANIM, f"{body}_reload.wlanim")); _, an, aim = read(os.path.join(ANIM, f"{body}_aim.wlanim"))
    ref = {n: aim[0, 3 + 4 * an.index(n):7 + 4 * an.index(n)] for n in names if n in an}; out = rel.copy(); N = len(rel)
    for t in range(N):
        # In at the start and out at the end, so it begins and ends on the aim pose (the held view eases in and out of a reload).
        ease = min(1.0, t / (0.15 * N), (N - 1 - t) / (0.15 * N)); keep = KEEP * (ease * ease * (3 - 2 * ease))
        for k, n in enumerate(names):
            if n not in ref: continue
            q = rel[t, 3 + 4 * k:7 + 4 * k]; out[t, 3 + 4 * k:7 + 4 * k] = ref[n] if n in CLOSED else slerp(ref[n], q, keep)
        out[t, :3] = aim[0, :3] + (rel[t, :3] - aim[0, :3]) * keep
    path = os.path.join(ANIM, f"{body}_fp_reload.wlanim"); open(path, "wb").write(head + out.astype("<f4").tobytes()); print("wrote", path, N, "frames")


if __name__ == "__main__":
    for b in BODIES: make(b)
