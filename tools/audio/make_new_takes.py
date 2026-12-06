"""Makes the new Build 5 sound takes for the owner's listening board (art/b5-sound; nothing here is approved).

python -P tools/audio/make_new_takes.py [<repo>]

Layers real CC0 recordings the owner kept on the board (Desktop/AI STUFF/Sounds/Freesound, LICENSES.csv): no synthetic
tones, no generation. Writes:
  - <repo>/assets/audio/<group>__<n>.wav  mono 48 kHz 16-bit (one-shots -1 dBFS peak, loops -18 dBFS RMS)
  - their entries in <repo>/assets/audio/bank.json, and the sounds that play them leave data/audio.json "waiting"
  - the Build 5 new-takes table in <repo>/assets/CREDITS.md
  - one audition reel per group in E:/Dirtside-data/audio/reels (never played)
Groups (data/audio.json names): bug_grow (bugGrow and built_theirs), sower_ripple, sower_howl, sower_far, plough_work, plough_bite,
plough_dump, heave_rumble. Same input, same files (fixed seeds). The owner votes each take ("new_N" = <group>__N.wav);
tools/audio/apply_votes.py then drops the "no" ones.
"""
import csv
import glob
import json
import math
import os
import re
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_takes as M  # noqa: E402

FS = "C:/Users/Comrade Worldpeace/Desktop/AI STUFF/Sounds/Freesound"
R = M.R
NEW_SOUNDS = {"bug_grow": ["built_theirs", "bugGrow"], "sower_ripple": ["sowerRipple"], "sower_howl": ["sowerHowl"], "sower_far": ["sowerFar"],
              "plough_work": ["ploughWork"], "plough_bite": ["ploughBite"], "plough_dump": ["ploughDump"], "heave_rumble": ["heaveRumble"]}
PATHS = {}
for p in glob.glob(FS + "/*/*"):
    m = re.match(r"(\d+)__", os.path.basename(p))
    if m:
        PATHS[m.group(1)] = p
LIC = {r["freesound id"]: r for r in csv.DictReader(open(FS + "/LICENSES.csv", encoding="utf-8"))}


def fs(i, start=0.0, length=None):
    return M.raw(PATHS[i], start, length)


def speed(t, s):
    """Tape speed: 0.7 is 30 % slower (and lower)."""
    return M.pitch(t, 12 * math.log2(s))


def swell(t, power=1.5, floor=0.05):
    n = len(t.x)
    t.x = t.x * (floor + (1 - floor) * (np.arange(n) / n) ** power)
    return t


def silence(seconds):
    return M.Take(np.zeros(int(seconds * R)))


def event(i, k, length, gap=0.12):
    """The k-th separate event of a recording (wrapping), `length` seconds."""
    x = M.load(PATHS[i])
    ons = M.onsets(x, gap) or [0.0]
    o = ons[k % len(ons)]
    return fs(i, max(0.0, o - 0.01), length)


# ---- bugs growing a building: a slow wet growth -------------------------------------------------------------------

def bug_grow(v):
    g = np.random.default_rng(500 + v)
    slow = (0.8, 0.7, 0.6)[v]  # 20, 30, 40 % slower
    T = 3.6
    t = silence(T + 1)
    # The wet bed: the viscous fall and the gob splash, slowed and dulled, overlapping and rising.
    for k in range(9):
        src = ("315931", "453769")[k % 2]
        w = speed(fs(src), slow * g.uniform(0.85, 1.05))
        M.filt(w, "lowpass", g.uniform(1200, 2400), 2)
        M.fade(w, 0.06, 0.15)
        at = k / 9 * (T - 0.8) + g.uniform(0, 0.2)
        t.mix(w, at, -10 + 10 * (k / 8) + g.uniform(-2, 1))
    # Small crunches inside: bone and shell, pitched down, quiet.
    for k in range(7):
        src = ("192146", "272224")[k % 2]
        c = event(src, int(g.integers(0, 4)), g.uniform(0.12, 0.3))
        M.pitch(c, g.uniform(-7, -3))
        M.filt(c, "lowpass", 3500, 2)
        M.fade(c, 0.003, 0.05)
        t.mix(c, g.uniform(0.5, T - 0.7), g.uniform(-20, -12))
    swell(t, 1.4, 0.08)
    # The soft settle at the end: the heavy wet impact, slow and dull.
    s = speed(fs("626405"), slow * 0.8)
    M.filt(s, "lowpass", 900, 2)
    t.mix(s, T - 0.75, -13)
    M.trim(t, T + 0.6)
    return M.fade(t, 0.15, 0.4)


# ---- the Sower: one rocket leaving the rail, the howl in flight, a ripple heard from far ---------------------------

def sower_ripple(v):
    g = np.random.default_rng(600 + v)
    t = silence(2.0)
    # The thump of ignition: the start of the cannon shot, low-passed (a quiet recording: lifted).
    th = fs("486026", 0.15, 0.35)
    M.pitch(th, g.uniform(-4, -2))
    M.filt(th, "lowpass", 900, 2)
    M.fade(th, 0.002, 0.15)
    t.mix(th, 0.0, 14)
    # The roar going away: a fire whoosh, quicker and brighter.
    w = event("244926", v, 0.9, 0.3)
    M.pitch(w, g.uniform(0.0, 1.5))
    M.filt(w, "highpass", 250, 2)
    M.fade(w, 0.004, 0.3)
    t.mix(w, 0.02, 0)
    # The hiss tearing off: gas escaping, fast decay.
    h = fs("477846", 0.65, 0.9)
    M.pitch(h, g.uniform(2, 5))
    M.filt(h, "highpass", 1500, 2)
    M.decay(h, 0.7)
    t.mix(h, 0.03, -14)
    # Its body: the second whoosh, lower.
    b = fs("260555", 0.0, 1.6)
    M.pitch(b, g.uniform(-4, -2))
    M.decay(b, 1.5)
    t.mix(b, 0.04, 0)
    M.filt(t, "lowpass", 7000, 2)
    return M.fade(t, 0.002, 0.35)


def sower_howl(v):
    """A loop: the howl of rockets passing over (the hook raises it with the rockets' approach)."""
    g = np.random.default_rng(700 + v)
    L = 3.0
    t = silence(L + 1.2)
    # The roar: steam escaping at full pressure, lowered (its steady middle).
    st = fs("182359", 8.0 + 1.0 * v, L + 1.2)
    M.pitch(st, (-3, -5, -7)[v])
    M.filt(st, "bandpass", [300, 5000], 2)
    t.mix(st, 0, 0)
    # The shriek: the mortar's whistle, tiled and wavering.
    wh = fs("241840", 0.05, 1.1)
    M.pitch(wh, (-2, -4, -6)[v])
    M.tile(wh, L + 1.2)
    M.filt(wh, "highpass", 500, 2)
    t.mix(wh, 0, -7)
    # Fire tearing through the air.
    f = fs("244926", 0.2, 3.4)
    M.pitch(f, g.uniform(-2, 0))
    M.tile(f, L + 1.2)
    t.mix(f, 0, -6)
    M.am(t, (6.5, 8.0, 5.0)[v], 0.28)
    M.am(t, 0.7, 0.2, v)
    return M.loopify(t, L, 0.6)


def sower_far(v, ripple):
    """The whole ripple, sixteen rockets in four seconds, heard far off: a dull rolling roar."""
    g = np.random.default_rng(800 + v)
    t = silence(6.5)
    for k in range(16):
        r = M.Take(ripple[(k + v) % len(ripple)].x.copy())
        M.pitch(r, g.uniform(-3, -1))
        t.mix(r, max(0.0, k * 0.25 + g.uniform(-0.04, 0.04)), g.uniform(-4, 0))
    t = M.far(t, 1000, -9, 0.3, 1.6)
    M.filt(t, "highpass", 40, 2)
    return M.fade(t, 0.01, 0.6)


# ---- the Plough: the engine working the arm, the bite of the scoop, the spoil dumped --------------------------------

def plough_work(v):
    L = 6.0
    if v == 0:  # the excavator working, its busiest stretch
        t = fs("68471", 36.0, L + 1.5)
    elif v == 1:  # the bulldozer's diesel pulling, the excavator's hydraulics under it
        t = fs("165199", 30.0, L + 1.5)
        M.pitch(t, 1.5)
        h = fs("68471", 70.0, L + 1.5)
        t.mix(h, 0, -6)
    else:  # tracked machine and the excavator's metal at work
        t = fs("88422", 12.0, L + 1.5)
        h = fs("68471", 52.0, L + 1.5)
        t.mix(h, 0, -4)
    M.filt(t, "highpass", 35, 2)
    return M.loopify(t, L, 1.0)


def plough_bite(v):
    g = np.random.default_rng(900 + v)
    t = silence(1.8)
    # The teeth meet the ground: a metal clank, low and quiet.
    c = fs("171246")
    M.pitch(c, g.uniform(-9, -6))
    M.decay(c, 0.4)
    M.filt(c, "lowpass", 3000, 2)
    t.mix(c, 0.0, -16)
    # The bucket cutting in: the shovel, an octave down (a heavy scrape).
    s = event("707535", 2 * v + 1, 0.65)
    M.pitch(s, -12)
    M.fade(s, 0.004, 0.2)
    t.mix(s, 0.01, 0)
    # Stones grinding in the bucket.
    st = fs("550342", 10.4 + 1.3 * v, 0.9)
    M.filt(st, "lowpass", 2500, 2)
    M.fade(st, 0.05, 0.3)
    t.mix(st, 0.15, -9)
    M.filt(t, "lowpass", 6000, 2)
    return M.fade(t, 0.002, 0.3)


def plough_dump(v):
    g = np.random.default_rng(1000 + v)
    t = silence(3.2)
    # The heavy mass of earth landing: the wet impact, very low and dull.
    th = fs("626405")
    M.pitch(th, g.uniform(-11, -8))
    M.filt(th, "lowpass", 450, 2)
    t.mix(th, 0.05, -2)
    # The earth sliding off: the shovel's dirt, an octave down, dulled.
    s = event("707535", 2 * v, 0.7)
    M.pitch(s, -12)
    M.filt(s, "lowpass", 900, 2)
    t.mix(s, 0.0, -5)
    # Stones and clods running down the heap.
    st = fs("550342", (20.5, 22.5, 24.5)[v], 2.3)
    M.filt(st, "lowpass", 4000, 2)
    M.fade(st, 0.1, 0.6)
    t.mix(st, 0.2, -4)
    # The bucket knocked empty, quiet, at the end.
    k = fs("171246")
    M.pitch(k, g.uniform(-6, -3))
    t.mix(k, 2.1 + g.uniform(0, 0.3), -15)
    return M.fade(t, 0.004, 0.5)


# ---- the tunnel heave: the ground rising and rolling over a big tunnel ----------------------------------------------

def heave_rumble(v):
    """A loop: a deep rumble that breathes, earth cracking and roots snapping in it, wet earth shifting."""
    g = np.random.default_rng(1100 + v)
    L = 8.0
    t = silence(L + 1.5)
    # The rumble: far explosions' rolling tails, half speed and low-passed, overlapping.
    for k, (src, st) in enumerate([("320788", 30.0), ("320788", 42.0), ("320788", 21.0), ("209769", 3.4)][v: v + 3]):
        r = fs(src, st, 6.5)
        M.pitch(r, -12)
        M.filt(r, "lowpass", 260, 2)
        M.fade(r, 0.8, 1.5)
        t.mix(r, k * 3.2 % (L + 1.5 - 1), 0)
    # Earth cracking: stone grains, sparse.
    t.mix(M.scatter([PATHS["550342"]], L + 1.5, 22, (-22, -9), lp=2400, density=None, grain=(0.05, 0.22), semis=(-6, 0)), 0, -3)
    # Roots and rock snapping: bone and shell crunches, low.
    t.mix(M.scatter([PATHS["192146"], PATHS["272224"]], L + 1.5, 7, (-24, -12), lp=2000, grain=(0.08, 0.2), semis=(-10, -5)), 0, -2)
    # Wet earth shifting underneath.
    t.mix(M.scatter([PATHS["453769"], PATHS["315931"]], L + 1.5, 5, (-22, -14), lp=600, semis=(-11, -8)), 0, 0)
    M.am(t, (0.25, 0.35, 0.3)[v], 0.35, g.uniform(0, 6.28))
    M.filt(t, "highpass", 25, 2)
    return M.loopify(t, L, 1.2)


# ---- writing ------------------------------------------------------------------------------------------------------

def main():
    repo = sys.argv[1] if len(sys.argv) > 1 else os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    M.ROOT, M.REPO = "E:/Dirtside-data/audio", repo
    M.rng = np.random.default_rng(20261206)
    ripple = [sower_ripple(v) for v in range(4)]
    M.put("bug_grow", [bug_grow(v) for v in range(3)])
    M.put("sower_ripple", ripple)
    M.put("sower_howl", [sower_howl(v) for v in range(3)], loop=True)
    M.put("sower_far", [sower_far(v, ripple) for v in range(3)])
    M.put("plough_work", [plough_work(v) for v in range(3)], loop=True)
    M.put("plough_bite", [plough_bite(v) for v in range(3)])
    M.put("plough_dump", [plough_dump(v) for v in range(3)])
    M.put("heave_rumble", [heave_rumble(v) for v in range(3)], loop=True)

    audio_dir = os.path.join(repo, "assets", "audio")
    bank = [e for e in json.load(open(os.path.join(audio_dir, "bank.json"), encoding="utf-8")) if e["Group"] not in M.BANK]
    rows = []
    for g, files in M.BANK.items():
        for f, s, loop, src in files:
            ids = sorted({re.match(r"(\d+)__", os.path.basename(p)).group(1) for p in src}, key=int)
            text = "; ".join(f"Freesound {i} \"{LIC[i]['title']}\" by {LIC[i]['author']} ({LIC[i]['licence']})" for i in ids)
            bank.append({"Group": g, "File": f, "Source": text + " (layered by tools/audio/make_new_takes.py; waits for the owner's yes)",
                         "Recorded": True, "Loop": loop, "Seconds": round(s, 4)})
            rows.append((f, loop, text, ", ".join(LIC[i]["url"] for i in ids), os.path.getsize(os.path.join(audio_dir, f)) // 1024))
    json.dump(bank, open(os.path.join(audio_dir, "bank.json"), "w", encoding="utf-8", newline="\n"), indent=2)

    # The sounds that play these groups no longer wait.
    apath = os.path.join(repo, "data", "audio.json")
    text = open(apath, encoding="utf-8").read()
    m = re.search(r'\n  "waiting": \[([^\]]*)\],\n', text)
    if m:
        done = {n for g in M.BANK for n in NEW_SOUNDS[g]}
        left = [n for n in re.findall(r'"([^"]+)"', m.group(1)) if n not in done]
        text = text[: m.start() + 1] + '  "waiting": [%s],\n' % ", ".join('"%s"' % n for n in left) + text[m.end():]
        open(apath, "w", encoding="utf-8", newline="\n").write(text)
        json.loads(text)

    BEGIN, END = "<!-- make_new_takes.py begin -->", "<!-- make_new_takes.py end -->"
    out = [BEGIN, "## Sound, Build 5: new takes for the owner's listening board (`tools/audio/make_new_takes.py`; not approved yet)",
           "Layered from real CC0 recordings the owner kept on the board (no synthetic tones, no generation). Each take waits for the",
           "owner's yes; `tools/audio/apply_votes.py` drops the ones he says no to.", "",
           "| File | Kind | Made from | Source | Size |", "|---|---|---|---|---|"]
    out += [f"| {f} | recording, layered{' and looped' if loop else ''} | {src} | {url} | {kb} KB |" for f, loop, src, url, kb in rows]
    out.append(END)
    cpath = os.path.join(repo, "assets", "CREDITS.md")
    c = open(cpath, encoding="utf-8").read()
    blk = "\n".join(out)
    if BEGIN in c:
        c = c[: c.index(BEGIN)] + blk + c[c.index(END) + len(END):]
    else:
        i = c.index("<!-- apply_votes.py begin -->")
        c = c[:i] + blk + "\n\n" + c[i:]
    open(cpath, "w", encoding="utf-8", newline="\n").write(c)
    print("%d groups, %d takes" % (len(M.BANK), sum(len(v) for v in M.BANK.values())))


if __name__ == "__main__":
    main()
