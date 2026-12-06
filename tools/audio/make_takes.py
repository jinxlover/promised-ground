"""Cuts, pitches, fades and layers the approved downloads into the game's sound takes.

python -P tools/audio/make_takes.py E:/Dirtside-data/audio <repo>

Reads the raw downloads (E:/Dirtside-data/audio/raw_*: the Free Firearm Sound Library, Kenney Interface Sounds,
Kenney Sci-fi Sounds, 80 CC0 creature SFX; every one CC0) through ffmpeg, never runs anything from them, and writes:
  - <repo>/assets/audio/<group>__<n>.wav   mono 48 kHz 16-bit takes (one-shots -1 dBFS peak, loops -18 dBFS RMS)
  - <repo>/assets/audio/bank.json          its entries for these groups replaced (other groups kept as they are)
  - <audio>/reels/<group>.wav              one audition reel per group: every take, half a second apart (never played)
  - <audio>/made.tsv                       group, take, the raw files it came from (for assets/CREDITS.md)
Same input, same files (a fixed seed). Agents can't listen: picks are by name, length, loudness and spectrum.
Run after `Dirtside --build-sounds` (which rewrites the whole bank), never before.
"""
import json
import os
import subprocess
import sys

import numpy as np
from scipy import signal

R = 48000
rng = np.random.default_rng(20261205)
ROOT = REPO = ""
MADE = []          # (group, take index, sources)
_cache = {}

FIRE = "raw_firearms/Prepared SFX Library/"
GUNS = {  # gun: (near file, far file) -- the quieter file of each pair is the further microphone
    "1917": ("1917/B_16P.wav", "1917/B_24P.wav"), "ak": ("AK-47/C_36P.wav", "AK-47/C_31P.wav"),
    "ak_auto": ("AK-47/C_27P.wav", "AK-47/C_28P.wav"), "ak_auto2": ("AK-47/C_34P.wav", "AK-47/C_31P.wav"),
    "arisaka": ("Arisaka/E_18P.wav", "Arisaka/E_25P.wav"), "mosin": ("Mosin Nagant/M_26P.wav", "Mosin Nagant/M_21P.wav"),
    "sks": ("SKS/U_19P.wav", "SKS/U_14P.wav"), "tikka": ("Tikka/W_24P.wav", "Tikka/W_29P.wav"),
    "savage": ("Savage 10 .300 Blackout/T_17P.wav", "Savage 10 .300 Blackout/T_27P.wav"),
    "marlin": ("Marlin 336/I_17P.wav", "Marlin 336/I_22P.wav"), "m1894": ("Model 1894/L_17P.wav", "Model 1894/L_23P.wav"),
    "mossberg": ("Mossberg/N_26P.wav", "Mossberg/N_30P.wav"), "nova": ("Nova/O_17P.wav", "Nova/O_21P.wav"),
    "model12": ("Model 12/K_17P.wav", "Model 12/K_22P.wav"), "ppsh": ("PPSh/P_18P.wav", "PPSh/P_30P.wav"),
}
SCI = "raw_kenney_scifi/Audio/"
UI = "raw_kenney_ui/Audio/"
CR = "raw_creatures/"


# ---- reading and basic sound work -------------------------------------------------------------------------------

def load(rel):
    if rel not in _cache:
        p = os.path.join(ROOT, rel)
        out = subprocess.run(["ffmpeg", "-v", "error", "-i", p, "-ac", "1", "-ar", str(R), "-f", "f32le", "-"],
                             capture_output=True, check=True).stdout
        _cache[rel] = np.frombuffer(out, dtype=np.float32).astype(np.float64)
    return _cache[rel]


def name_of(rel):
    if rel.startswith(FIRE):
        return "Free Firearm Sound Library: " + rel[len(FIRE):]
    if rel.startswith(SCI):
        return "Kenney Sci-fi Sounds: " + rel[len(SCI):]
    if rel.startswith(UI):
        return "Kenney Interface Sounds: " + rel[len(UI):]
    if rel.startswith(CR):
        return "80 CC0 creature SFX: " + rel[len(CR):]
    return rel


class Take:
    """A sound being made, and the raw files it came from."""

    def __init__(self, x=None, src=()):
        self.x = np.zeros(1) if x is None else np.asarray(x, dtype=np.float64)
        self.src = set(src)

    def mix(self, other, at=0.0, db=0.0):
        a = int(at * R)
        n = max(len(self.x), a + len(other.x))
        y = np.zeros(n)
        y[: len(self.x)] += self.x
        y[a: a + len(other.x)] += other.x * 10 ** (db / 20)
        self.x = y
        self.src |= other.src
        return self


def raw(rel, start=0.0, length=None):
    x = load(rel)
    a = int(start * R)
    b = len(x) if length is None else min(len(x), a + int(length * R))
    return Take(x[a:b].copy(), [rel])


def pitch(t, semis):
    """Tape-speed pitch: lower is longer, as a bigger thing sounds."""
    if abs(semis) < 1e-6:
        return t
    f = 2 ** (semis / 12)
    n = max(2, int(len(t.x) / f))
    t.x = np.interp(np.arange(n) * f, np.arange(len(t.x)), t.x)
    return t


def glide(t, from_semis, to_semis):
    """Pitch sliding from one value to another over the take (a shell's fall, a siren's rise)."""
    n = len(t.x)
    rate = 2 ** (np.linspace(from_semis, to_semis, n) / 12)
    pos = np.cumsum(rate)
    pos = pos[pos < n - 1]
    t.x = np.interp(pos, np.arange(n), t.x)
    return t


def filt(t, kind, hz, order=4):
    sos = signal.butter(order, hz, btype=kind, fs=R, output="sos")
    t.x = signal.sosfilt(sos, t.x)
    return t


def gain(t, db):
    t.x = t.x * 10 ** (db / 20)
    return t


def fade(t, fin=0.003, fout=0.05):
    n = len(t.x)
    a = min(n // 3, int(fin * R))
    b = min(n // 3, int(fout * R))
    if a > 0:
        t.x[:a] *= np.linspace(0, 1, a)
    if b > 0:
        t.x[n - b:] *= np.linspace(1, 0, b) ** 2
    return t


def decay(t, seconds):
    """An exponential fade over the whole take: about -60 dB at `seconds`."""
    k = np.exp(-6.9 * np.arange(len(t.x)) / (seconds * R))
    t.x = t.x * k
    return t


def trim(t, seconds):
    t.x = t.x[: int(seconds * R)]
    return t


def pad(t, seconds):
    t.x = np.concatenate([t.x, np.zeros(int(seconds * R))])
    return t


def tail(t, seconds, db=-12, lp=1800, seed_off=0):
    """A rolling tail (the land answering a big gun): the take smeared through decaying noise, low-passed."""
    n = int(seconds * R)
    g = np.random.default_rng(len(t.x) + seed_off)
    ir = g.standard_normal(n) * np.exp(-6.9 * np.arange(n) / n)
    ir[: int(0.02 * R)] = 0
    wet = signal.fftconvolve(t.x, ir)[: len(t.x) + n]
    wet /= max(np.abs(wet).max(), 1e-9)
    wet *= np.abs(t.x).max() * 10 ** (db / 20)
    dry = np.concatenate([t.x, np.zeros(len(wet) - len(t.x))])
    t.x = dry + signal.sosfilt(signal.butter(2, lp, "lowpass", fs=R, output="sos"), wet)
    return t


def far(t, lp=1600, echo_db=-10, delay=0.22, tail_s=1.2):
    """Heard from far off: dull, and a late echo from the land."""
    filt(t, "lowpass", lp, 2)
    t = Take(t.x, t.src)
    e = Take(t.x.copy())
    filt(e, "lowpass", lp * 0.6, 2)
    t.mix(e, delay, echo_db)
    tail(t, tail_s, -14, lp * 0.7)
    return t


def onsets(x, gap=0.12):
    hop = int(R * 0.005)
    n = len(x) // hop
    env = np.sqrt(np.mean(x[: n * hop].reshape(n, hop) ** 2, axis=1)) + 1e-7
    peak = env.max()
    hits, last = [], -1e9
    for i in range(6, n):
        if env[i] > peak * 0.12 and env[i] > env[i - 6] * 8 and (i * hop - last) > gap * R:
            hits.append(i * hop / R)
            last = i * hop
    return hits


def shots(rel, length, pre=0.004, gap=0.12):
    """Every separate shot in a recording, cut `length` seconds long."""
    x = load(rel)
    out = []
    for s in onsets(x, gap):
        a = max(0.0, s - pre - 0.015)
        t = raw(rel, a, length + 0.015)
        # Start exactly at the shot: skip quiet lead-in up to the first sample above 5 % of the take's peak.
        k = int(np.argmax(np.abs(t.x) > 0.05 * np.abs(t.x).max()))
        t.x = t.x[max(0, k - int(pre * R)):]
        out.append(t)
    return out


def scatter(sources, seconds, count, db_range=(-18, 0), lp=None, density=None, grain=None, semis=(0, 0)):
    """Many short pieces at random times (clods falling, chitter in a crowd, crackle)."""
    t = Take(np.zeros(int(seconds * R)))
    for i in range(count):
        src = sources[int(rng.integers(len(sources)))]
        if grain:
            g = raw(src)
            ln = rng.uniform(*grain)
            st = rng.uniform(0, max(0.0, len(g.x) / R - ln))
            g = raw(src, st, ln)
        else:
            g = raw(src)
        pitch(g, rng.uniform(*semis))
        fade(g, 0.002, min(0.02, len(g.x) / R / 3))
        if lp:
            filt(g, "lowpass", lp, 2)
        u = rng.random()
        at = (u ** density if density else u) * seconds
        t.mix(g, at, rng.uniform(*db_range))
    t.x = t.x[: int(seconds * R)]
    return t


def loopify(t, seconds, xfade=1.0):
    """A loop that never clicks: the end is crossfaded into the start."""
    n = int(seconds * R)
    m = int(xfade * R)
    x = t.x
    if len(x) < n + m:
        x = np.concatenate([x, np.zeros(n + m - len(x))])
    body = x[:n].copy()
    w = np.linspace(0, 1, m)
    body[:m] = body[:m] * w + x[n: n + m] * (1 - w)
    t.x = body
    return t


def tile(t, seconds):
    """A short recording repeated, with crossfades, to `seconds` (for loops from short sources)."""
    x = t.x
    m = min(int(0.25 * R), len(x) // 4)
    out = x.copy()
    while len(out) < seconds * R + R:
        w = np.linspace(0, 1, m)
        joint = out[-m:] * (1 - w) + x[:m] * w
        out = np.concatenate([out[:-m], joint, x[m:]])
    t.x = out
    return t


def am(t, hz, depth, phase=0.0):
    """Slow swelling: the swarm breathing, gusts."""
    k = 1 - depth * (0.5 + 0.5 * np.sin(2 * np.pi * hz * np.arange(len(t.x)) / R + phase))
    t.x = t.x * k
    return t


# ---- writing ----------------------------------------------------------------------------------------------------

BANK = {}       # group -> list of (file, seconds, loop, sources)


def put(group, takes, loop=False):
    files = []
    for i, t in enumerate(takes):
        x = t.x - np.mean(t.x) if loop else t.x
        if loop:
            # -18 dBFS RMS with the peak at most -1 dBFS: soften the few loud peaks and level again, a few times.
            ceiling = 10 ** (-1.2 / 20)
            for _ in range(8):
                x = x / max(np.sqrt(np.mean(x ** 2)), 1e-9) * 10 ** (-18 / 20)
                if np.abs(x).max() <= ceiling:
                    break
                x = ceiling * np.tanh(x / ceiling)
            x = np.clip(x, -ceiling, ceiling)
        else:
            if np.abs(x).max() < 1e-3:
                print("  WARNING: %s take %d is nearly silent before normalising" % (group, i))
            x = x / max(np.abs(x).max(), 1e-9) * 10 ** (-1 / 20)
            x = cut_tail(x)
        f = "%s__%d.wav" % (group, i)
        write_wav(os.path.join(REPO, "assets", "audio", f), x)
        files.append((f, len(x) / R, loop, sorted(t.src)))
        MADE.append((group, i, sorted(t.src)))
    BANK[group] = files
    reel = []
    for f, _, _, _ in files:
        reel.append(read_back(os.path.join(REPO, "assets", "audio", f)))
        reel.append(np.zeros(R // 2))
    os.makedirs(os.path.join(ROOT, "reels"), exist_ok=True)
    write_wav(os.path.join(ROOT, "reels", group + ".wav"), np.concatenate(reel))
    print("%-18s %2d takes  %s" % (group, len(files), ", ".join("%.2fs" % s for _, s, _, _ in files)))


def cut_tail(x, floor_db=-60):
    """A one-shot ends where it has died away (60 dB under its peak), with a short fade: no seconds of silence held as a voice."""
    hop = int(0.01 * R)
    n = len(x) // hop
    if n < 3:
        return x
    env = np.sqrt(np.mean(x[: n * hop].reshape(n, hop) ** 2, axis=1))
    loud = np.nonzero(env > np.abs(x).max() * 10 ** (floor_db / 20))[0]
    end = min(len(x), (loud[-1] + 2) * hop) if len(loud) else len(x)
    x = x[:end].copy()
    m = min(len(x) // 4, int(0.03 * R))
    if m > 0:
        x[-m:] *= np.linspace(1, 0, m)
    return x


def write_wav(path, x):
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2").tobytes()
    head = b"RIFF" + (36 + len(pcm)).to_bytes(4, "little") + b"WAVEfmt " + (16).to_bytes(4, "little")
    head += (1).to_bytes(2, "little") + (1).to_bytes(2, "little") + R.to_bytes(4, "little") + (R * 2).to_bytes(4, "little")
    head += (2).to_bytes(2, "little") + (16).to_bytes(2, "little") + b"data" + len(pcm).to_bytes(4, "little")
    with open(path, "wb") as f:
        f.write(head + pcm)


def read_back(path):
    b = open(path, "rb").read()
    return np.frombuffer(b[44:], dtype="<i2").astype(np.float64) / 32767


def write_bank():
    path = os.path.join(REPO, "assets", "audio", "bank.json")
    old = json.load(open(path, encoding="utf-8"))
    keep = [e for e in old if e["Group"] not in BANK]
    for e in old:  # files of rebuilt groups that are no longer listed are removed
        if e["Group"] in BANK and e["File"] not in {f for f, _, _, _ in BANK[e["Group"]]}:
            p = os.path.join(REPO, "assets", "audio", e["File"])
            if os.path.exists(p):
                os.remove(p)
    for g, files in BANK.items():
        for f, s, loop, src in files:
            keep.append({"Group": g, "File": f, "Source": "; ".join(name_of(r) for r in src) + " (cut, pitched and layered by tools/audio/make_takes.py)",
                         "Recorded": True, "Loop": loop, "Seconds": round(s, 4)})
    json.dump(keep, open(path, "w", encoding="utf-8", newline="\n"), indent=2)
    with open(os.path.join(ROOT, "made.tsv"), "w", encoding="utf-8") as f:
        for g, i, src in MADE:
            f.write("%s\t%d\t%s\n" % (g, i, " | ".join(name_of(r) for r in src)))


# ---- the groups -------------------------------------------------------------------------------------------------

def gun_takes(names, length, near=True, semis=0.0, each=2, lp=None, hp=None):
    out = []
    for nm in names:
        cut = shots(FIRE + GUNS[nm][0 if near else 1], length)
        for t in cut[:each]:
            pitch(t, semis + rng.uniform(-0.5, 0.5))
            if hp:
                filt(t, "highpass", hp, 2)
            if lp:
                filt(t, "lowpass", lp, 2)
            out.append(fade(trim(t, length), 0.001, length * 0.4))
    return out


def guns():
    rifles = ["mosin", "arisaka", "1917", "sks", "tikka", "savage", "marlin", "m1894"]
    put("shot_rifle_near", gun_takes(rifles, 0.9, semis=-0.5, each=1))
    put("shot_rifle_far", [far(t, 2200, -12, 0.18, 0.9) for t in gun_takes(["mosin", "1917", "sks", "tikka", "arisaka"], 1.0, near=False, each=1)])
    mg = gun_takes(["ak_auto", "ak_auto2"], 0.26, semis=-3.0, each=4, hp=60) + gun_takes(["ak"], 0.26, semis=-4.0, each=2)
    put("shot_mg_auto", mg[:8])
    put("shot_mg_far", [far(t, 1800, -12, 0.15, 0.6) for t in gun_takes(["ak_auto", "ak"], 0.35, near=False, semis=-3, each=2)])

    def cannon(src, semis, body_db, length, clang=None):
        t = shots(FIRE + GUNS[src][0], 0.8)[int(rng.integers(2))]
        pitch(t, semis)
        b = raw(SCI + "lowFrequency_explosion_00%d.ogg" % rng.integers(2))
        pitch(b, rng.uniform(-3, 0))
        t.mix(b, 0.0, body_db)
        if clang:
            c = raw(SCI + "impactMetal_00%d.ogg" % rng.integers(5))
            pitch(c, clang)
            t.mix(c, 0.01, -10)
        tail(t, length, -10, 900)
        return fade(t, 0.001, 0.6)

    put("gun_howitzer_near", [cannon(g, -15 + rng.uniform(-1, 1), -4, 3.0) for g in ["savage", "1917", "mosin", "tikka"]])
    put("gun_howitzer_far", [far(cannon(g, -16, -4, 3.5), 500, -8, 0.4, 2.5) for g in ["1917", "savage", "mosin"]])
    put("gun_mortar", [cannon(g, -9 + rng.uniform(-1, 1), -14, 1.2, clang=6) for g in ["mossberg", "nova", "model12", "mossberg"]])
    put("gun_mortar_far", [far(cannon(g, -10, -14, 1.5), 900, -10, 0.3, 1.5) for g in ["nova", "model12"]])
    put("tank_cannon", [cannon(g, -11 + rng.uniform(-1, 1), -6, 2.2, clang=-2) for g in ["savage", "tikka", "1917", "arisaka"]])
    put("tank_cannon_far", [far(cannon(g, -12, -6, 2.5), 700, -8, 0.35, 2.0) for g in ["savage", "1917"]])

    def launch(i):
        t = shots(FIRE + GUNS[["mossberg", "nova", "model12"][i % 3]][0], 0.5)[i % 2]
        pitch(t, -7 + rng.uniform(-1, 1))
        w = raw(SCI + "thrusterFire_00%d.ogg" % (i % 5), rng.uniform(0, 2), 1.4)
        filt(w, "lowpass", 5000, 2)
        fade(w, 0.02, 0.9)
        t.mix(w, 0.02, -6)
        return fade(t, 0.001, 0.5)

    put("launch_rocket", [launch(i) for i in range(5)])
    burns = []
    for i in range(2):
        t = raw(SCI + "thrusterFire_00%d.ogg" % (i * 2 + 1))
        filt(t, "lowpass", 6000, 2)
        burns.append(loopify(t, 4.0, 0.8))
    put("rocket_burn", burns, loop=True)

    def incoming(i):
        t = raw(SCI + "thrusterFire_00%d.ogg" % (i % 5), 0.5, 3.5)
        filt(t, "bandpass", [500, 4000], 2)
        glide(t, 4 + rng.uniform(-1, 1), -6)
        trim(t, 1.7)
        n = len(t.x)
        t.x *= np.linspace(0.05, 1, n) ** 2.5
        return fade(t, 0.05, 0.02)

    put("shell_incoming", [incoming(i) for i in range(4)])


def blasts():
    crunches = [SCI + "explosionCrunch_00%d.ogg" % i for i in range(5)]
    lows = [SCI + "lowFrequency_explosion_000.ogg", SCI + "lowFrequency_explosion_001.ogg"]

    def crack(i):
        g = ["mossberg", "nova", "model12", "savage", "1917", "tikka"][i]
        t = shots(FIRE + GUNS[g][0], 0.12)[0]
        pitch(t, -5 + rng.uniform(-1, 1))
        c = raw(crunches[i % 5], 0, 0.35)
        pitch(c, -4)
        t.mix(c, 0.0, -6)
        return fade(t, 0.001, 0.2)

    put("exp_crack", [crack(i) for i in range(6)])

    def body(i, semis, length):
        t = raw(lows[i % 2])
        pitch(t, semis + rng.uniform(-1.5, 1.5))
        c = raw(crunches[(i + 2) % 5])
        pitch(c, semis - 5)
        filt(c, "lowpass", 2500, 2)
        t.mix(c, 0.01, -5)
        tail(t, length, -9, 700, i)
        return fade(t, 0.002, length * 0.5)

    put("exp_155_body", [body(i, -3, 4.0) for i in range(4)])
    put("exp_81_body", [body(i + 1, 0, 2.5) for i in range(4)])
    put("exp_155_far", [far(body(i, -4, 4.5), 420, -6, 0.5, 3.0) for i in range(3)])
    put("exp_81_far", [far(body(i, -1, 3.0), 600, -8, 0.4, 2.0) for i in range(3)])

    clods = [CR + "eat_0%d.ogg" % i for i in range(1, 5)] + [CR + "spit_0%d.ogg" % i for i in range(1, 4)] + \
            [UI + "drop_00%d.ogg" % i for i in range(1, 5)] + [UI + "scratch_00%d.ogg" % i for i in range(1, 6)] + [SCI + "slime_001.ogg"]

    def dirt(i):
        t = scatter(clods, 2.6, 70, (-30, -6), lp=2200, density=1.8, grain=(0.03, 0.12), semis=(-14, -6))
        return fade(t, 0.01, 0.8)

    put("debris_dirt", [dirt(i) for i in range(4)])

    def grenade(i):
        t = crack(i % 6)
        b = raw(lows[i % 2], 0, 1.2)
        pitch(b, 3)
        t.mix(b, 0.0, -3)
        t.mix(scatter(clods, 1.0, 20, (-30, -10), lp=2500, density=1.6, grain=(0.03, 0.08), semis=(-10, -4)), 0.05, -6)
        tail(t, 1.0, -14, 1200, i)
        return fade(t, 0.001, 0.4)

    put("exp_grenade", [grenade(i) for i in range(4)])
    put("exp_grenade_far", [far(grenade(i), 900, -8, 0.3, 1.5) for i in range(2)])

    def thud(i):
        t = raw(lows[i % 2], 0, 0.5)
        pitch(t, 5 + rng.uniform(-2, 2))
        filt(t, "lowpass", 400, 2)
        e = raw(CR + "eat_0%d.ogg" % (1 + i % 4), 0, 0.2)
        pitch(e, -8)
        t.mix(e, 0.0, -8)
        return fade(t, 0.001, 0.2)

    put("body_thud", [thud(i) for i in range(5)])

    def collapse(i):
        t = body(i, -2, 2.5)
        hits = [SCI + "impactMetal_00%d.ogg" % k for k in range(5)]
        t.mix(scatter(hits, 2.5, 14, (-24, -8), semis=(-6, 2), density=1.4), 0.1, -4)
        t.mix(dirt(i), 0.2, -4)
        return fade(t, 0.002, 0.8)

    put("collapse", [collapse(i) for i in range(3)])


def bugs():
    chit = [CR + f for f in ["bug_01.ogg", "bug_02.ogg", "bug_03.ogg", "bug_04.ogg", "alien_01.ogg", "alien_04.ogg", "alien_05.ogg",
                             "alien_06.ogg", "misc_06.ogg", "misc_07.ogg", "eat_03.ogg", "monster_05.ogg"]]

    def chitter(i):
        t = raw(chit[i % len(chit)])
        pitch(t, -rng.uniform(3, 7))
        filt(t, "highpass", 180, 2)
        trim(t, min(len(t.x) / R, rng.uniform(0.3, 0.6)))
        return fade(t, 0.003, 0.08)

    put("bug_chitter", [chitter(i) for i in range(12)])

    def death(i):
        t = raw(CR + "hurt_0%d.ogg" % (1 + i % 5))
        pitch(t, -5 - rng.uniform(0, 3))
        filt(t, "lowpass", 3500, 2)
        e = raw(CR + "eat_0%d.ogg" % (1 + i % 4), 0, 0.25)
        pitch(e, -9)
        t.mix(e, 0.02, -2)
        b = raw(CR + "breath.ogg")
        pitch(b, -7)
        filt(b, "lowpass", 1500, 2)
        t.mix(b, 0.25, -10)
        return fade(t, 0.002, 0.25)

    deaths = [death(i) for i in range(7)]
    put("bug_death", deaths)

    def mass(i):
        t = Take(np.zeros(int(2.5 * R)))
        for k in range(14):
            d = death(int(rng.integers(7)))
            pitch(d, rng.uniform(-2, 2))
            t.mix(d, rng.uniform(0, 1.4) ** 1.5, rng.uniform(-14, -3))
        tail(t, 1.2, -16, 900, i)
        return fade(t, 0.003, 0.8)

    put("bug_death_mass", [mass(i) for i in range(2)])

    def bed(i):
        t = scatter(chit, 14.0, 220, (-34, -14), lp=3500, grain=(0.05, 0.25), semis=(-9, -3))
        s = raw(SCI + "slime_001.ogg")
        tile(s, 15)
        pitch(s, -7)
        filt(s, "lowpass", 1500, 2)
        t.mix(s, 0.0, -10)
        r = raw(SCI + "spaceEngineLow_00%d.ogg" % (i % 5))
        tile(r, 15)
        pitch(r, -12)
        filt(r, "lowpass", 220, 2)
        t.mix(r, 0.0, -8)
        am(t, 0.3, 0.45, i)  # breathing in time
        return loopify(t, 12.0, 1.5)

    put("bug_swarm_bed", [bed(i) for i in range(2)], loop=True)

    def link(i):
        t = raw(SCI + "forceField_00%d.ogg" % (i % 5))
        tile(t, 13)
        pitch(t, -24)
        filt(t, "lowpass", 260, 4)
        r = raw(SCI + "spaceEngineLow_00%d.ogg" % ((i + 2) % 5))
        tile(r, 13)
        pitch(r, -10)
        filt(r, "lowpass", 160, 4)
        t.mix(r, 0, -6)
        am(t, 0.12, 0.3, i)
        return loopify(t, 10.0, 2.0)

    put("link_tone", [link(i) for i in range(2)], loop=True)

    def spray(i):
        t = raw(CR + "spit_0%d.ogg" % (1 + i % 3))
        pitch(t, -3 - rng.uniform(0, 3))
        s = raw(SCI + "slime_000.ogg")
        pitch(s, -2)
        t.mix(s, 0.05, -4)
        return fade(t, 0.003, 0.15)

    put("glue_spray", [spray(i) for i in range(5)])

    def splash(i):
        t = raw(SCI + "slime_001.ogg", rng.uniform(0, 3.5), 0.7)
        pitch(t, -4)
        e = raw(CR + "burble_0%d.ogg" % (1 + i % 2))
        pitch(e, -7)
        t.mix(e, 0.0, -3)
        f = raw(CR + "eat_0%d.ogg" % (1 + i % 4), 0, 0.2)
        pitch(f, -6)
        t.mix(f, 0.0, -2)
        return fade(t, 0.003, 0.3)

    put("glue_splash", [splash(i) for i in range(5)])

    def whoomp(i):
        t = raw(SCI + "thrusterFire_00%d.ogg" % (i % 5), rng.uniform(0, 3), 1.2)
        filt(t, "lowpass", 3000, 2)
        n = len(t.x)
        t.x *= np.minimum(1, np.arange(n) / (0.06 * R)) * np.exp(-3 * np.arange(n) / n)
        b = raw(SCI + "lowFrequency_explosion_001.ogg", 0, 0.8)
        pitch(b, 2)
        t.mix(b, 0.0, -6)
        return fade(t, 0.005, 0.4)

    put("fuel_whoomp", [whoomp(i) for i in range(4)])

    def heave(i):
        t = raw(CR + ["monster_04.ogg", "monster_07.ogg", "weird_04.ogg", "weird_05.ogg"][i % 4])
        pitch(t, -10 - rng.uniform(0, 3))
        filt(t, "lowpass", 900, 2)
        s = raw(SCI + "slime_001.ogg", rng.uniform(0, 3), 1.2)
        pitch(s, -8)
        t.mix(s, 0.1, -4)
        t.mix(raw(SCI + "lowFrequency_explosion_000.ogg", 0, 1.5), 0.0, -6)
        tail(t, 1.2, -14, 600, i)
        return fade(t, 0.05, 0.6)

    put("heave", [heave(i) for i in range(4)])

    soil = [SCI + "slime_001.ogg"] + [UI + "scratch_00%d.ogg" % i for i in range(1, 6)] + [CR + "eat_0%d.ogg" % i for i in range(1, 5)]

    def pour(i):
        t = scatter(soil, 2.0, 60, (-28, -8), lp=1600, grain=(0.04, 0.15), semis=(-14, -8))
        am(t, 0.6, 0.5, i)
        return fade(t, 0.15, 0.6)

    put("soil_pour", [pour(i) for i in range(4)])

    def shell(i):
        t = raw(SCI + "explosionCrunch_00%d.ogg" % (i % 5), rng.uniform(0, 0.2), 0.14)
        filt(t, "highpass", 900, 2)
        g = raw(UI + "glass_00%d.ogg" % (1 + i % 6))
        pitch(g, -12)
        t.mix(g, 0.0, -6)
        return fade(trim(t, 0.35), 0.001, 0.06)

    put("hit_shell", [shell(i) for i in range(6)])


def humans():
    def flesh(i):
        t = raw(CR + "eat_0%d.ogg" % (1 + i % 4), 0, 0.2)
        pitch(t, -3 - rng.uniform(0, 3))
        b = raw(SCI + "lowFrequency_explosion_001.ogg", 0, 0.25)
        pitch(b, 6)
        filt(b, "lowpass", 300, 2)
        t.mix(b, 0.0, -6)
        return fade(t, 0.001, 0.08)

    put("hit_flesh", [flesh(i) for i in range(6)])

    def kit(i):
        t = raw(SCI + "impactMetal_00%d.ogg" % (i % 5))
        pitch(t, 5 + rng.uniform(-1, 1))
        filt(t, "highpass", 200, 2)
        d = raw(UI + "drop_00%d.ogg" % (1 + i % 4))
        pitch(d, -10)
        t.mix(d, 0.03, -4)
        t.mix(flesh(i), 0.0, -3)
        return fade(t, 0.002, 0.2)

    put("kit_fall", [kit(i) for i in range(5)])

    def clank(i):
        hits = [SCI + "impactMetal_00%d.ogg" % k for k in range(5)]
        t = Take(np.zeros(int(1.4 * R)))
        for k in range(3):
            h = raw(hits[int(rng.integers(5))])
            pitch(h, rng.uniform(2, 7))
            t.mix(h, k * rng.uniform(0.2, 0.35), rng.uniform(-6, 0))
        return fade(t, 0.001, 0.3)

    put("build_clank", [clank(i) for i in range(5)])

    def digging(i):
        t = raw(UI + "scratch_00%d.ogg" % (1 + i % 5))
        pitch(t, -6 - rng.uniform(0, 3))
        filt(t, "lowpass", 3000, 2)
        d = raw(CR + "eat_0%d.ogg" % (1 + i % 4), 0, 0.15)
        pitch(d, -12)
        t.mix(d, 0.05, -4)
        t.mix(scatter([UI + "drop_00%d.ogg" % k for k in range(1, 5)], 0.5, 6, (-26, -14), lp=2000, semis=(-14, -8)), 0.25, 0)
        return fade(t, 0.002, 0.15)

    put("dig", [digging(i) for i in range(6)])

    def thump(i):
        t = raw(SCI + "lowFrequency_explosion_001.ogg", 0, 0.7)
        pitch(t, rng.uniform(-1, 1))
        m = raw(SCI + "impactMetal_001.ogg")
        pitch(m, -5)
        t.mix(m, 0.0, -4)
        tail(t, 0.6, -14, 500, i)
        return fade(t, 0.001, 0.3)

    put("thump", [thump(i) for i in range(4)])


def machines():
    def engine(files, semis, lp, seconds=6.0):
        t = Take(np.zeros(1))
        for f, s, db in files:
            r = raw(SCI + f)
            tile(r, seconds + 2)
            pitch(r, semis + s)
            t.mix(r, 0.0, db)
        filt(t, "lowpass", lp, 2)
        return loopify(t, seconds, 1.0)

    put("truck_idle", [engine([("spaceEngineSmall_00%d.ogg" % k, -5, 0), ("engineCircular_002.ogg", -12, -8)], 0, 2200) for k in (0, 2)], loop=True)
    put("plough_run", [engine([("spaceEngineLow_00%d.ogg" % k, 0, 0), ("engineCircular_000.ogg", -7, -6)], 0, 2500) for k in (1, 3)], loop=True)
    put("tank_engine", [engine([("spaceEngineLow_00%d.ogg" % k, -3, 0), ("engineCircular_001.ogg", -10, -5), ("spaceEngine_003.ogg", -5, -10)], 0, 1800) for k in (0, 4)], loop=True)
    put("belt_run", [engine([("engineCircular_00%d.ogg" % k, -7, 0)], 0, 1500) for k in (3, 4)], loop=True)
    put("furnace_roar", [engine([("thrusterFire_00%d.ogg" % k, -5, 0), ("spaceEngineLow_002.ogg", -8, -8)], 0, 900) for k in (0, 2)], loop=True)

    def hiss(k):
        t = engine([("thrusterFire_00%d.ogg" % k, 0, 0), ("spaceEngineSmall_003.ogg", -8, -10)], 0, 9000)
        return filt(t, "highpass", 1500, 2)

    put("boiler_hiss", [hiss(k) for k in (1, 4)], loop=True)
    put("steam_engine", [engine([("engineCircular_000.ogg", -14 + s, 0), ("thrusterFire_00%d.ogg" % k, -6, -12)], 0, 2000) for k, s in ((3, 0), (1, -1))], loop=True)
    put("pump_run", [engine([("spaceEngineSmall_00%d.ogg" % k, -3, 0), ("engineCircular_002.ogg", -9, -10)], 0, 1600) for k in (1, 4)], loop=True)

    def fire(i):
        t = raw(SCI + "thrusterFire_00%d.ogg" % (i * 2))
        tile(t, 10)
        pitch(t, -9)
        filt(t, "lowpass", 1200, 2)
        grains = [FIRE + GUNS[g][1] for g in ("mosin", "sks", "tikka")]
        c = scatter(grains, 8.0, 90, (-34, -16), lp=6000, grain=(0.004, 0.015), semis=(-2, 4))
        filt(c, "highpass", 1200, 2)
        t.mix(c, 0.0, 2)
        am(t, 0.2, 0.25, i)
        return loopify(t, 6.0, 1.0)

    put("fire_burn", [fire(i) for i in range(2)], loop=True)

    def wind(i):
        t = raw(SCI + "thrusterFire_00%d.ogg" % (i + 1))
        tile(t, 22)
        pitch(t, -14)
        filt(t, "bandpass", [80, 700], 2)
        am(t, 0.07, 0.7, i * 2)
        am(t, 0.19, 0.3, i)
        return loopify(t, 16.0, 3.0)

    put("wind_field", [wind(i) for i in range(2)], loop=True)

    def war(i):
        t = Take(np.zeros(int(22 * R)))
        fars = [far(x, 1200, -10, 0.2, 1.0) for x in gun_takes(["mosin", "ak_auto", "1917"], 0.5, near=False, each=2)]
        for k in range(36):
            s = fars[int(rng.integers(len(fars)))]
            t.mix(Take(s.x.copy(), s.src), rng.uniform(0, 20), rng.uniform(-22, -8))
        lows = [SCI + "lowFrequency_explosion_000.ogg", SCI + "lowFrequency_explosion_001.ogg"]
        for k in range(7):
            b = raw(lows[k % 2])
            pitch(b, rng.uniform(-6, -2))
            t.mix(far(b, 350, -6, 0.5, 3.0), rng.uniform(0, 19), rng.uniform(-10, -2))
        filt(t, "lowpass", 1100, 2)
        return loopify(t, 20.0, 2.0)

    put("war_far", [war(i) for i in range(2)], loop=True)

    def siren(i):
        t = raw(SCI + "forceField_00%d.ogg" % (i % 5))
        tile(t, 5)
        trim(t, 4.5)
        glide(t, -7, 5)
        am(t, 0.5, 0.2)
        return fade(t, 0.3, 1.0)

    put("siren", [siren(i) for i in range(2)])

    def horn(i):
        t = raw(SCI + "forceField_00%d.ogg" % ((i + 2) % 5))
        tile(t, 2)
        trim(t, 1.4)
        pitch(t, -7)
        b = raw(UI + "bong_001.ogg")
        pitch(b, -12)
        t.mix(b, 0.0, -4)
        return fade(t, 0.02, 0.4)

    put("horn", [horn(i) for i in range(2)])


def interface():
    put("ui_click", [fade(raw(UI + f), 0.001, 0.02) for f in ["click_001.ogg", "click_004.ogg", "select_001.ogg", "select_002.ogg", "select_007.ogg", "select_008.ogg"]])

    def order(i):
        t = raw(UI + ["switch_002.ogg", "switch_004.ogg", "toggle_001.ogg", "toggle_003.ogg", "switch_006.ogg", "toggle_002.ogg"][i])
        r = raw(SCI + "computerNoise_00%d.ogg" % (i % 4), rng.uniform(0, 4), 0.12)
        filt(r, "bandpass", [600, 3200], 2)
        fade(r, 0.005, 0.05)
        t.mix(r, 0.0, -10)
        return fade(t, 0.001, 0.05)

    put("ui_order", [order(i) for i in range(6)])
    put("ui_done", [fade(raw(UI + "confirmation_00%d.ogg" % i), 0.001, 0.1) for i in range(1, 5)])


def clouds():
    """Smoke shells and the bugs' gas landing (Smoke and Gas happenings): a muffled pop and a hiss; the gas low and patient."""
    def smoke(i):
        g = ["nova", "mossberg", "model12", "nova"][i]
        t = raw(FIRE + GUNS[g][1])
        k = int(np.argmax(np.abs(t.x) > 0.05 * np.abs(t.x).max()))
        t.x = t.x[k:k + int(0.6 * R)]
        pitch(t, -9 - rng.uniform(0, 3))
        filt(t, "lowpass", 700, 2)
        decay(t, 0.5)
        h = raw(SCI + "thrusterFire_00%d.ogg" % (i % 5), rng.uniform(0, 2), 1.6)
        filt(h, "highpass", 1200, 2)
        n = len(h.x)
        h.x *= np.minimum(1, np.arange(n) / (0.08 * R)) * np.exp(-2.5 * np.arange(n) / n)
        t.mix(h, 0.04, -8)
        return fade(t, 0.002, 0.4)

    put("smoke_burst", [smoke(i) for i in range(4)])

    def gas(i):
        h = raw(SCI + "thrusterFire_00%d.ogg" % ((i + 2) % 5))
        tile(h, 4)
        trim(h, 3.5)
        pitch(h, -5 - rng.uniform(0, 2))
        filt(h, "bandpass", [250, 2200], 2)
        b = raw(CR + "breath.ogg")
        pitch(b, -8 - i)
        filt(b, "lowpass", 1200, 2)
        h.mix(b, 0.2, -4)
        n = len(h.x)
        h.x *= np.minimum(1, np.arange(n) / (0.6 * R))
        return fade(h, 0.01, 1.5)

    put("bug_gas", [gas(i) for i in range(3)])


def main():
    global ROOT, REPO
    ROOT, REPO = sys.argv[1], sys.argv[2]
    guns()
    blasts()
    bugs()
    humans()
    machines()
    interface()
    clouds()
    write_bank()
    print("%d groups, %d takes" % (len(BANK), sum(len(v) for v in BANK.values())))


if __name__ == "__main__":
    main()
