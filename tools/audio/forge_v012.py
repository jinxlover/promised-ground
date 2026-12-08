"""v0.1.2's new takes, every group from one command (art/v012-sound).

python -P tools/audio/forge_v012.py [<repo>] [--only GROUP[,GROUP]]

Builds each take with the forge (tools/audio/forge.py: transient, body, tail, room, distance; loudness matched to an
existing game group) and writes:
  - <repo>/assets/audio/<bank group>__<n>.wav   mono 48 kHz 16-bit PCM, the game's format
  - their entries in <repo>/assets/audio/bank.json (any older entries of the same groups are replaced)
  - the v0.1.2 table in <repo>/assets/CREDITS.md (what each take is made of, with every recording's source)
  - E:/Dirtside-data/audio/reels_v012/<group>.wav: every take of a group one after another (never played)
  - E:/Dirtside-data/audio/reels_v012/levels.tsv: each take's loudness, peak, length and brightness
Same command, same files (each take has its own fixed seed). Only recordings already on this PC are used.
"""
import json
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import forge as F  # noqa: E402

FIRE = "raw_firearms/Prepared SFX Library/"
NEAR_SHOTS = [FIRE + p for p in ("AR-15/D_24P.wav", "SKS/U_19P.wav", "Tikka/W_24P.wav", "Mosin Nagant/M_26P.wav",
                                 "Arisaka/E_18P.wav", "Marlin 336/I_17P.wav")]
PISTOL_SHOTS = [FIRE + p for p in ("1911/A_34P.wav", "Walther PPQ/X_31P.wav")]
METAL = ["raw_kenney_scifi/Audio/impactMetal_00%d.ogg" % i for i in range(5)]
USED = {}  # group -> set of recording keys


def use(group, key):
    USED.setdefault(group, set()).add(key)
    return key


def lay(x):
    """A layer at full scale, so the dB numbers in a recipe mean what they say."""
    return F.peak_norm(x)


def snap(g, rng, keys=None, hp=2200, length=0.012):
    """The crack of air at the very front: the first milliseconds of a real near shot, high-passed (no powder boom)."""
    key = use(g, keys[rng.integers(len(keys))] if keys else NEAR_SHOTS[rng.integers(len(NEAR_SHOTS))])
    x = F.event(key, int(rng.integers(0, 3)), length + 0.01, pre=0.001)
    x = F.filt(x, "highpass", hp * rng.uniform(0.85, 1.15), 4)
    return F.fade(x, 0.0002, length * 0.7)


def thump(rng, f0=110, f1=45, length=0.09):
    n = F.n_of(length)
    return F.osc(F.curve(n, [(0, f0 * rng.uniform(0.9, 1.1)), (1, f1)])) * F.env_exp(n, 0.0008, length)


def steady(key, seconds):
    """The steadiest loud stretch of a recording (for engine and track loops)."""
    x = F.recording(key)
    hop = F.n_of(0.1)
    rms = np.sqrt(np.convolve(x * x, np.ones(hop) / hop, mode="valid")[::hop] + 1e-12)
    w = int(seconds * 10)
    best, at = -1e9, 0
    for i in range(0, max(1, len(rms) - w)):
        seg = 20 * np.log10(rms[i:i + w])
        score = np.mean(seg) - 2.0 * np.std(seg)
        if score > best:
            best, at = score, i
    return x[at * hop: at * hop + F.n_of(seconds)].copy()


# ==== lasers ==============================================================================================================

def laser_rifle(g, rng):
    """Blue: a hard short snap with a rising whine."""
    n = F.n_of(0.30)
    f0 = rng.uniform(900, 1150)
    f1 = f0 * rng.uniform(2.7, 3.3)
    fr = F.curve(n, [(0, f0), (0.3, f1 * 0.8), (1, f1)])
    body = F.fm(fr, 0.5, F.curve(n, [(0, 5), (1, 0.4)], "lin")) * F.env_points(n, [(0, -90), (0.0015, 0), (0.025, -5), (0.1, -22), (0.3, -70)])
    zn = F.noise(0.18, rng)
    zap = F.svf(zn, F.curve(len(zn), [(0, 1800), (1, 7500)]), q=6) * F.env_points(len(zn), [(0, -90), (0.001, 0), (0.04, -10), (0.18, -60)])
    wn = F.n_of(0.42)
    wf = F.curve(wn, [(0, rng.uniform(2000, 2400)), (1, rng.uniform(5200, 6000))])
    whine = (F.osc(wf) + 0.25 * F.osc(wf * 2.003)) * F.env_points(wn, [(0, -90), (0.05, -8), (0.25, -12), (0.42, -70)])
    x = F.mix((lay(snap(g, rng)), 0), (lay(body), -5), (lay(zap), -8), (lay(thump(rng)), -7))
    x = F.place(x, lay(whine), 0.035, -19)
    x = F.drive(x, 1.6)
    return x


def laser_gun(g, rng):
    """Red: a deep ripping stream (each take one bolt of the stream; the gun's rate makes the rip)."""
    n = F.n_of(0.22)
    fr = F.curve(n, [(0, rng.uniform(150, 180)), (1, rng.uniform(58, 72))])
    body = F.osc(fr, "saw") + 0.6 * F.osc(fr * 0.5, "square")
    body = F.svf(body, F.curve(n, [(0, 4200), (1, 450)]), q=2.2, mode="low")
    body = body * F.env_points(n, [(0, -90), (0.002, 0), (0.06, -6), (0.22, -60)])
    rn = F.noise(0.2, rng)
    rip = F.am(F.filt(rn, "bandpass", (250, 2600), 2), rng.uniform(48, 62), 0.95, rng, 0.1)
    rip = rip * F.env_points(len(rip), [(0, -90), (0.002, 0), (0.08, -9), (0.2, -60)])
    x = F.mix((lay(body), 0), (lay(rip), -5), (lay(snap(g, rng, hp=1500, length=0.008)), -5), (lay(thump(rng, 90, 38, 0.12)), -4))
    return F.drive(x, 3.2)


def laser_marksman(g, rng):
    """Green: a long sharp crack that rings."""
    f = rng.uniform(1350, 1750)
    ring = F.modes(1.8, [f, f * 2.76, f * 5.40, f * 8.93, f * 1.004, f * 0.5],
                   [1.6, 1.0, 0.55, 0.3, 1.6, 0.8], [1, 0.45, 0.28, 0.12, 0.6, 0.25], rng, 0.01)
    n = F.n_of(0.07)
    chirp = F.fm(F.curve(n, [(0, 700), (1, 2600)]), 1.5, 3) * F.env_exp(n, 0.0005, 0.07)
    wn = F.n_of(0.8)
    whistle = F.osc(F.curve(wn, [(0, rng.uniform(4300, 4800)), (1, 2600)])) * F.env_points(wn, [(0, -90), (0.01, -6), (0.8, -70)])
    roll = F.filt(F.noise(1.1, rng, "brown"), "lowpass", 600, 2)
    roll = F.am(roll, rng.uniform(5, 9), 0.6, rng, 0.4) * F.env_points(len(roll), [(0, -90), (0.03, 0), (1.1, -60)])
    x = F.mix((lay(snap(g, rng, hp=1800, length=0.016)), 0), (lay(chirp), -6), (lay(ring), -9), (lay(thump(rng, 120, 40, 0.11)), -5),
              (lay(whistle), -24), (lay(roll), -14))
    return F.drive(x, 1.3)


def laser_short(g, rng):
    """Green short gun: a chopped burst."""
    count = int(rng.integers(3, 6))
    gap = rng.uniform(0.026, 0.036)
    T = count * gap + 0.12
    n = F.n_of(T)
    fr = np.zeros(n)
    for k in range(count):
        i = F.n_of(k * gap)
        m = min(n - i, F.n_of(gap))
        fr[i:i + m] = F.curve(m, [(0, rng.uniform(520, 640)), (1, rng.uniform(1300, 1700))])
    fr[fr == 0] = 900
    body = F.fm(fr, 0.75, 2.5)
    zap = F.filt(F.noise(T, rng), "bandpass", (900, 6000), 2)
    gate = F.gate_pulses(n, [k * gap for k in range(count)], [gap * 0.62] * count, 0.0008, 0.006)
    falls = F.env_points(n, [(0, 0), (T, -14)])
    x = F.mix((lay(body * gate * falls), -2), (lay(zap * gate * falls), -6), (lay(snap(g, rng, hp=1600, length=0.01)), 0),
              (lay(thump(rng, 95, 40, 0.14)), -3))
    return F.drive(x, 2.2)


def laser_pistol(g, rng):
    """Blue pistol: a light snap with a short climb."""
    n = F.n_of(0.16)
    fr = F.curve(n, [(0, rng.uniform(1300, 1600)), (1, rng.uniform(3600, 4200))])
    body = F.fm(fr, 0.5, F.curve(n, [(0, 3), (1, 0.3)], "lin")) * F.env_points(n, [(0, -90), (0.001, 0), (0.05, -14), (0.16, -70)])
    wn = F.n_of(0.22)
    whine = F.osc(F.curve(wn, [(0, 3000), (1, 6200)])) * F.env_points(wn, [(0, -90), (0.03, -6), (0.22, -70)])
    x = F.mix((lay(snap(g, rng, PISTOL_SHOTS + NEAR_SHOTS[:2], hp=2600, length=0.009)), 0), (lay(body), -6),
              (lay(thump(rng, 140, 60, 0.06)), -9))
    x = F.place(x, lay(whine), 0.02, -22)
    return F.drive(x, 1.4)


# ==== bolts =================================================================================================================

def bolt_hit_flesh(g, rng):
    """A bolt into a body: a wet hit and a sizzle that dies."""
    wet = F.event(use(g, ["626405", "453769", "207142"][rng.integers(3)]), int(rng.integers(0, 4)), 0.16)
    wet = F.filt(wet, "lowpass", 3200, 2)
    T = 0.6
    n = F.n_of(T)
    fry = F.crackle(T, rng, F.curve(n, [(0, 4000), (0.4, 900), (1, 60)]), decay_ms=0.25)
    fry = F.filt(fry, "highpass", 2000, 2)
    hiss = F.filt(F.noise(T, rng), "bandpass", (2800, 10000), 2) * F.env_points(n, [(0, -90), (0.005, 0), (0.15, -8), (T, -60)])
    steam = F.cut(use(g, "234782"), rng.uniform(0.2, 1.0), 0.45, 0.004, 0.25)
    steam = F.filt(steam, "highpass", 1800, 2) * F.env_points(F.n_of(0.45), [(0, 0), (0.45, -40)])
    x = F.mix((lay(wet), 0), (lay(fry * F.env_points(n, [(0, 0), (T, -30)])), -13), (lay(hiss), -17), (lay(steam), -18),
              (lay(thump(rng, 85, 45, 0.07)), -8))
    return x


def bolt_hit_iron(g, rng):
    """A bolt on iron: a struck ping and sparks."""
    f = rng.uniform(2100, 3100)
    ping = F.modes(0.7, [f, f * 1.59, f * 2.14, f * 2.65, f * 3.6], [0.55, 0.38, 0.27, 0.2, 0.12], [1, 0.6, 0.45, 0.3, 0.2], rng, 0.02)
    clank = F.event(use(g, METAL[rng.integers(len(METAL))]), 0, 0.25)
    T = 0.4
    n = F.n_of(T)
    sparks = F.filt(F.crackle(T, rng, F.curve(n, [(0, 2500), (0.5, 300), (1, 5)]), decay_ms=0.12), "highpass", 4000, 2)
    zap = F.svf(F.noise(0.08, rng), F.curve(F.n_of(0.08), [(0, 7000), (1, 2500)]), q=5) * F.env_exp(F.n_of(0.08), 0.0005, 0.08)
    return F.mix((lay(clank), -3), (lay(ping), -6), (lay(sparks), -12), (lay(zap), -10))


def bolt_hit_ground(g, rng):
    """A bolt into the ground: a thud of dirt and a hiss that sinks."""
    dirt = F.event(use(g, ["707535", "707536"][rng.integers(2)]), int(rng.integers(0, 8)), 0.2)
    dirt = F.filt(dirt, "lowpass", 4000, 2)
    grit = F.grains(F.recording(use(g, "271130")), 0.3, rng, F.curve(F.n_of(0.3), [(0, 120), (1, 5)]), (0.01, 0.04))
    T = 0.7
    n = F.n_of(T)
    hiss = F.svf(F.noise(T, rng), F.curve(n, [(0, 4800), (1, 1200)]), q=1.2) * F.env_points(n, [(0, -90), (0.004, 0), (0.2, -9), (T, -60)])
    x = F.mix((lay(dirt), 0), (lay(grit), -12), (lay(hiss), -15), (lay(thump(rng, 75, 40, 0.1)), -4))
    return x


def bolt_pass(g, rng):
    """A bolt passing close: a whip that drops as it goes by."""
    T = rng.uniform(0.16, 0.22)
    n = F.n_of(T)
    mid = rng.uniform(0.38, 0.48)
    bell = F.env_points(n, [(0, -40), (T * mid, 0), (T * (mid + 0.08), -4), (T, -60)])
    whoosh = F.svf(F.noise(T, rng, "pink"), F.curve(n, [(0, 6500), (mid, 4200), (1, 1100)]), q=3) * bell
    f0 = rng.uniform(2600, 3200)
    tone = F.osc(F.curve(n, [(0, f0), (mid, f0 * 0.92), (min(1, mid + 0.12), f0 * 0.55), (1, f0 * 0.5)])) * bell
    crack = snap(g, rng, hp=3000, length=0.006)
    x = F.mix((lay(whoosh), -2), (lay(tone), -12))
    return F.place(x, lay(crack), T * mid, -6)


# ==== cartridges ============================================================================================================

def cartridge_out(g, rng):
    """The spent cartridge thrown out: a latch, an ejecting clack and a puff of vented heat."""
    latch = F.modes(0.06, np.array([3200, 5100, 7400]) * rng.uniform(0.9, 1.1), [0.04, 0.03, 0.02], [1, 0.6, 0.4], rng)
    slide = F.filt(F.noise(0.04, rng), "bandpass", (1000, 4000), 2) * F.env_points(F.n_of(0.04), [(0, -20), (0.03, 0), (0.04, -40)])
    clack = F.modes(0.12, np.array([650, 1450, 2300, 3900]) * rng.uniform(0.9, 1.1), [0.07, 0.05, 0.04, 0.03], [1, 0.7, 0.5, 0.3], rng)
    vent = F.cut(use(g, "477846"), rng.uniform(0.1, 0.5), 0.3, 0.004, 0.2)
    vent = F.filt(vent, "highpass", 1500, 2) * F.env_points(F.n_of(0.3), [(0, 0), (0.3, -30)])
    x = lay(latch) * F.db(-4)
    x = F.place(x, lay(slide), 0.008, -14)
    x = F.place(x, lay(clack), rng.uniform(0.035, 0.05), 0)
    return F.place(x, lay(vent), 0.06, -16)


def cartridge_in(g, rng):
    """A fresh cartridge seated: a clack, the lock, and a charging hum that climbs."""
    seat = F.modes(0.09, np.array([780, 1700, 2900]) * rng.uniform(0.9, 1.1), [0.06, 0.04, 0.03], [1, 0.6, 0.4], rng)
    lock = F.modes(0.12, np.array([420, 980, 1800, 4300]) * rng.uniform(0.92, 1.08), [0.08, 0.06, 0.04, 0.02], [1, 0.6, 0.4, 0.3], rng)
    hn = F.n_of(0.5)
    hf = F.curve(hn, [(0, rng.uniform(160, 200)), (1, rng.uniform(680, 760))])
    hum = (F.osc(hf, "tri") + 0.3 * F.osc(hf * 2) + 0.15 * F.osc(hf * 3)) * F.env_points(hn, [(0, -40), (0.4, -4), (0.46, 0), (0.5, -60)])
    tick = F.modes(0.04, [5200, 7800], [0.02, 0.015], [1, 0.5], rng)
    x = lay(seat) * F.db(-2)
    x = F.place(x, lay(lock), rng.uniform(0.05, 0.07), 0)
    x = F.place(x, lay(hum), 0.11, -15)
    return F.place(x, lay(tick), 0.6, -16)


def sleeve_cool(g, rng):
    """The barrel sleeve cooling: small hisses and the ticks of shrinking metal."""
    T = rng.uniform(1.2, 1.6)
    n = F.n_of(T)
    hiss = F.filt(F.noise(T, rng), "bandpass", (3000, 11000), 2)
    hiss = F.am(hiss, rng.uniform(2, 4), 0.7, rng, 0.5) * F.env_points(n, [(0, -90), (0.02, 0), (T, -40)])
    x = lay(hiss) * F.db(-12)
    for _ in range(int(rng.integers(5, 9))):
        f = rng.uniform(3500, 7000)
        t = F.modes(0.03, [f, f * 1.7], [0.015, 0.01], [1, 0.4], rng)
        x = F.place(x, lay(t), rng.uniform(0.02, T * 0.9) ** 1.3 / T ** 0.3, rng.uniform(-8, 0))
    return x


# ==== kill moves (serious) ==================================================================================================

def kill_tear(g, rng):
    """Tearing: flesh and cloth giving way under a bug's grip, wet and heavy."""
    T = rng.uniform(0.7, 0.95)
    n = F.n_of(T)
    rate = F.curve(n, [(0, 300), (0.25, 1800), (0.7, 4200), (0.85, 900), (1, 30)])
    rip = F.crackle(T, rng, rate, sharp=False, decay_ms=0.5)
    rip = F.filt(rip, "bandpass", (300, 3200), 2)
    rip = F.am(rip, rng.uniform(18, 30), 0.6, rng, 0.5) * F.env_points(n, [(0, -30), (T * 0.3, -4), (T * 0.75, 0), (T, -50)])
    squelch = F.pitch(F.event(use(g, "207142"), int(rng.integers(0, 6)), 0.45), -rng.uniform(2, 4))
    slime = F.pitch(F.cut(use(g, "188384"), rng.uniform(0, 0.6), 0.6, 0.01, 0.2), -rng.uniform(1, 3))
    weight = F.filt(F.event(use(g, "626405"), int(rng.integers(0, 3)), 0.4), "lowpass", 700, 2)
    sinew = F.modes(0.25, np.array([170, 410, 760]) * rng.uniform(0.85, 1.15), [0.12, 0.08, 0.05], [1, 0.5, 0.3], rng)
    x = lay(rip) * F.db(-3)
    x = F.place(x, lay(squelch), 0.02, -5)
    x = F.place(x, lay(slime), T * 0.25, -9)
    x = F.place(x, lay(weight), 0.0, -4)
    x = F.place(x, lay(sinew), T * rng.uniform(0.72, 0.82), -13)
    return F.filt(x, "lowpass", 7000, 2)


def kill_crunch(g, rng):
    """Crunching: bone and armour giving way, low and final."""
    bone = F.pitch(F.event(use(g, "192146"), int(rng.integers(0, 6)), 0.35), -rng.uniform(2, 5))
    shell = F.filt(F.pitch(F.event(use(g, "272224"), int(rng.integers(0, 6)), 0.3), -rng.uniform(5, 8)), "lowpass", 3500, 2)
    wet = F.filt(F.event(use(g, "626405"), int(rng.integers(0, 3)), 0.35), "lowpass", 1200, 2)
    second = F.pitch(F.event(use(g, "192146"), int(rng.integers(3, 9)), 0.25), -rng.uniform(3, 6))
    x = lay(bone)
    x = F.place(x, lay(shell), 0.004, -6)
    x = F.place(x, lay(wet), 0.0, -4)
    x = F.place(x, lay(thump(rng, 70, 32, 0.18)), 0.0, -5)
    x = F.place(x, lay(second), rng.uniform(0.11, 0.2), -8)
    return F.drive(x, 1.2)


# ==== vehicles ==============================================================================================================

ENGINES = [("165199", 1750, 8), ("405086", 2050, 8), ("406885", 1600, 6)]  # recording, rpm, cylinders


def vehicle_engine(g, rng, k):
    """A diesel under load: the recording's growl, under it a made engine (firing pulses through the exhaust)."""
    L, X = 4.0, 0.6
    rec, rpm, cyl = ENGINES[k % len(ENGINES)]
    real = steady(use(g, rec), L + X + 0.2)[:F.n_of(L + X)]
    real = F.filt(real, "highpass", 35, 2)
    fire_hz = rpm / 60 * cyl / 2
    n = F.n_of(L + X)
    # firing pulses with a little unevenness, each an exhaust pop
    period = F.R / fire_hz
    pulses = np.zeros(n)
    i, j = 0.0, 0
    while int(i) < n:
        pulses[int(i)] = 1.0 * (0.85 if j % cyl in (1, cyl // 2 + 1) else 1.0) * rng.uniform(0.9, 1.1)
        i += period * rng.uniform(0.985, 1.015)
        j += 1
    pop = F.env_exp(F.n_of(0.006), 0.0002, 0.006) * rng.standard_normal(F.n_of(0.006))
    eng = signal_conv(pulses, pop)[:n]
    eng = F.filt(eng, "bandpass", (fire_hz * 0.45, fire_hz * 6), 2)
    eng = F.svf(eng, fire_hz * 2.1, q=1.6, mode="band") + 0.7 * eng
    intake = F.filt(F.noise(L + X, rng, "pink"), "bandpass", (600, 2500), 2)
    turbo = F.osc(np.full(n, rng.uniform(2800, 3600))) * 0.05
    load = F.am(np.ones(n), rng.uniform(3, 5), 0.25, rng, 0.2)
    made = F.drive(lay(eng) + lay(intake) * F.db(-18) + turbo * F.db(-6), 2.0) * load
    x = F.mix((lay(real), -1), (lay(made), -10))
    return F.loopify(x, L, X)


def signal_conv(a, b):
    from scipy import signal as S
    return S.fftconvolve(a, b)


TRACKS = ["329800", "88422"]


def vehicle_tracks(g, rng, k):
    """Tracks: the links clattering over the wheels, a squeal that comes and goes, the ground rumbling."""
    L, X = 4.0, 0.6
    T = L + X
    n = F.n_of(T)
    real = F.filt(steady(use(g, TRACKS[k % len(TRACKS)]), T + 0.1)[:n], "highpass", 40, 2)
    rate = rng.uniform(9, 13)
    clat = np.zeros(n)
    t = 0.0
    while t < T:
        f = rng.uniform(0.85, 1.15)
        c = F.modes(0.08, np.array([300, 820, 1900, 3400]) * f, [0.06, 0.04, 0.03, 0.015], [1, 0.7, 0.5, 0.25], rng)
        c[:F.n_of(0.002)] += rng.standard_normal(F.n_of(0.002)) * 0.6
        clat = F.place(clat, c * rng.uniform(0.5, 1.0), t)[:n]
        t += 1 / rate * rng.uniform(0.8, 1.2)
    sq = F.svf(F.noise(T, rng), rng.uniform(2200, 3300) * (1 + 0.04 * np.sin(2 * np.pi * 0.3 * F.t_of(n))), q=25)
    sq = sq * np.clip(F.am(np.ones(n), rng.uniform(0.25, 0.45), 1.0, rng, 0.3) - 0.35, 0, None) / 0.65
    rumble = F.filt(F.noise(T, rng, "brown"), "lowpass", 140, 2)
    x = F.mix((lay(real), 0), (lay(clat), -8), (lay(sq), -20), (lay(rumble), -8))
    return F.loopify(x, L, X)


def vehicle_springs(g, rng):
    """Springs knocking: the leaf pack hitting its stop, a creak, the hull's weight."""
    f = rng.uniform(0.85, 1.15)
    knock = F.modes(0.45, np.array([95, 240, 560, 1300, 2600]) * f, [0.3, 0.2, 0.12, 0.06, 0.03], [1, 0.7, 0.5, 0.3, 0.15], rng)
    clank = F.filt(F.event(use(g, "171246"), int(rng.integers(0, 4)), 0.3), "lowpass", 2500, 2)
    T = rng.uniform(0.22, 0.32)
    n = F.n_of(T)
    creak = F.crackle(T, rng, F.curve(n, [(0, 25), (0.5, 60), (1, 30)]), sharp=False, decay_ms=1.5)
    creak = F.svf(creak, rng.uniform(600, 1100), q=5)
    x = lay(knock)
    x = F.place(x, lay(clank), 0.002, -6)
    x = F.place(x, lay(thump(rng, 60, 35, 0.15)), 0.0, -3)
    return F.place(x, lay(creak), rng.uniform(0.06, 0.12), -16)


# ==== defences, bugs ========================================================================================================

def wire_cut(g, rng):
    """Wire cut: the blades bite, the strand snaps and twangs, the barbs drag back."""
    blades = F.modes(0.05, np.array([4200, 6800, 9100]) * rng.uniform(0.9, 1.1), [0.025, 0.02, 0.015], [1, 0.7, 0.4], rng)
    bite = F.filt(F.event(use(g, "272224"), int(rng.integers(0, 5)), 0.05), "highpass", 2000, 2)
    T = 0.7
    n = F.n_of(T)
    f0 = rng.uniform(280, 420)
    fr = F.curve(n, [(0, f0 * 1.06), (0.15, f0), (1, f0 * 0.97)])
    twang = sum(F.osc(fr * h) / h * np.exp(-6.91 * F.t_of(n) / (0.6 / h ** 0.5)) for h in range(1, 7))
    twang = F.am(twang, rng.uniform(5, 8), 0.3, rng)
    drag = F.filt(F.noise(0.3, rng), "bandpass", (2000, 6000), 2)
    drag = drag * F.crackle(0.3, rng, 400, sharp=False, decay_ms=3) * F.env_points(F.n_of(0.3), [(0, -30), (0.05, 0), (0.3, -40)])
    x = lay(blades) * F.db(-2)
    x = F.place(x, lay(bite), 0.0, -4)
    x = F.place(x, lay(twang), 0.006, -9)
    return F.place(x, lay(drag), rng.uniform(0.08, 0.14), -14)


def spotlight_on(g, rng):
    """A spotlight switched on: the breaker's clunk, the arc striking, the lamp's hum settling."""
    f = rng.uniform(0.9, 1.1)
    clunk = F.modes(0.3, np.array([110, 260, 640, 1500, 3100]) * f, [0.2, 0.15, 0.1, 0.05, 0.03], [1, 0.8, 0.5, 0.3, 0.2], rng)
    click = snap(g, rng, METAL, hp=1500, length=0.01)
    T = 1.4
    n = F.n_of(T)
    strike = F.filt(F.crackle(0.25, rng, F.curve(F.n_of(0.25), [(0, 6000), (1, 200)]), decay_ms=0.2), "bandpass", (1500, 9000), 2)
    mains = rng.choice([50.0, 60.0])
    buzz = F.osc(np.full(n, mains * 2), "saw") * F.env_points(n, [(0, -90), (0.04, -2), (0.12, 0), (0.5, -8), (T * 0.8, -10), (T, -60)])
    buzz = F.filt(buzz, "bandpass", (90, 2500), 2)
    sizzle = F.filt(F.noise(T, rng), "bandpass", (3500, 9000), 2) * F.env_points(n, [(0, -90), (0.05, 0), (0.4, -14), (T, -60)])
    x = lay(clunk)
    x = F.place(x, lay(click), 0.0, -4)
    x = F.place(x, lay(strike), 0.06, -12)
    x = F.place(x, lay(buzz), 0.07, -14)
    return F.place(x, lay(sizzle), 0.07, -22)


def tunnel_burrow(g, rng):
    """The Tunnel bug burrowing: earth ground away and thrown back, mandibles working, stones falling, a deep rumble."""
    T = rng.uniform(2.8, 3.6)
    n = F.n_of(T)
    swell = F.env_points(n, [(0, -30), (0.5, -4), (T * 0.6, 0), (T * 0.85, -3), (T, -50)])
    rumble = F.filt(F.noise(T, rng, "brown"), "lowpass", 130, 2)
    rumble = F.am(rumble, rng.uniform(1.2, 2.2), 0.5, rng, 0.4)
    dens = F.curve(n, [(0, 8), (0.3, 40), (0.8, 60), (1, 6)], "lin")
    dirt = F.grains(F.recording(use(g, ["707535", "707536"][rng.integers(2)])), T, rng, dens, (0.05, 0.16), (-5, -2))
    gravel = F.grains(F.recording(use(g, "271130")), T, rng, dens * 0.6, (0.03, 0.12), (-4, -1))
    chew = F.grains(F.recording(use(g, "415867")), T, rng, 25, (0.04, 0.1), (-7, -4))
    stones = F.grains(F.recording(use(g, "550342")), T, rng, 4, (0.08, 0.2), (-3, 0))
    clicks = np.zeros(n)
    t = 0.2
    while t < T - 0.2:
        c = F.modes(0.05, np.array([900, 2100, 3300]) * rng.uniform(0.85, 1.15), [0.03, 0.02, 0.012], [1, 0.5, 0.3], rng)
        clicks = F.place(clicks, c, t)[:n]
        t += rng.uniform(0.09, 0.22)
    x = F.mix((lay(rumble), 0), (lay(dirt), -4), (lay(gravel), -9), (lay(chew), -11), (lay(stones), -12), (lay(clicks), -18))
    return F.filt(x * swell[:len(x)], "lowpass", 5000, 2)


# ==== the table ==============================================================================================================
# sound name: (recipe, takes, reference group it is levelled against, LU against it, room, far: (takes, metres) or None,
#              what the take is)
ROOM_GUN = dict(t60=0.9, ground_ms=3.0, far_echoes=((0.28, -16),), bright=0.4, size=1.0)
ROOM_SMALL = dict(t60=0.5, ground_ms=2.0, bright=0.5, size=0.6)
ROOM_BIG = dict(t60=1.5, ground_ms=4.0, far_echoes=((0.35, -12), (0.8, -16)), bright=0.3, size=1.4)
TABLE = {
    "laser_rifle": (laser_rifle, 6, "shot_rifle_near", 0, (ROOM_GUN, -15), (3, 260, "shot_rifle_far"), "laser rifle, blue"),
    "laser_gun": (laser_gun, 6, "shot_mg_auto", 0, (ROOM_GUN, -16), (3, 300, "shot_mg_far"), "laser machine gun, red"),
    "laser_marksman": (laser_marksman, 5, "shot_3006_near", 0, (ROOM_BIG, -12), (3, 350, "shot_3006_far"), "marksman's laser, green"),
    "laser_short": (laser_short, 5, "shot_762x39_near", 0, (ROOM_GUN, -15), (3, 220, "shot_762x39_far"), "laser short gun, green"),
    "laser_pistol": (laser_pistol, 5, "shot_9mm_near", 0, (ROOM_GUN, -16), (3, 200, "shot_9mm_far"), "laser pistol, blue"),
    "bolt_hit_flesh": (bolt_hit_flesh, 6, "hit_body_pick", 0, (ROOM_SMALL, -20), None, "bolt hitting flesh"),
    "bolt_hit_iron": (bolt_hit_iron, 6, "hit_shell", 0, (ROOM_SMALL, -16), None, "bolt hitting iron"),
    "bolt_hit_ground": (bolt_hit_ground, 6, "debris_dirt", 0, (ROOM_SMALL, -18), None, "bolt hitting the ground"),
    "bolt_pass": (bolt_pass, 5, "hit_body_pick", -2, (ROOM_SMALL, -22), None, "bolt passing close"),
    "cartridge_out": (cartridge_out, 5, "kit_fall", 0, (ROOM_SMALL, -22), None, "spent cartridge thrown out"),
    "cartridge_in": (cartridge_in, 5, "kit_fall", 0, (ROOM_SMALL, -22), None, "fresh cartridge seated"),
    "sleeve_cool": (sleeve_cool, 4, "kit_fall", -6, (ROOM_SMALL, -24), None, "barrel sleeve cooling"),
    "kill_tear": (kill_tear, 6, "hit_body_pick", 0, (ROOM_SMALL, -20), None, "kill move, tearing"),
    "kill_crunch": (kill_crunch, 6, "body_thud_pick", 0, (ROOM_SMALL, -20), None, "kill move, crunching"),
    "vehicle_engine": (vehicle_engine, 3, "tank_engine_pick", 0, None, None, "engine under load (loop)"),
    "vehicle_tracks": (vehicle_tracks, 3, "tracks", 0, None, None, "tracks (loop)"),
    "vehicle_springs": (vehicle_springs, 6, "kit_fall", 0, (ROOM_SMALL, -20), None, "springs knocking"),
    "wire_cut": (wire_cut, 5, "kit_fall", 0, (ROOM_SMALL, -20), None, "wire cut"),
    "spotlight_on": (spotlight_on, 4, "debris_metal", -2, (ROOM_GUN, -20), None, "spotlight switching on"),
    "tunnel_burrow": (tunnel_burrow, 4, "heave", 0, (ROOM_BIG, -16), None, "Tunnel bug burrowing"),
}
LOOPS = {"vehicle_engine", "vehicle_tracks"}
# The sounds C0 did not lay out (B16 4.1 names them): data/audio.json entries are added for them here.
NEW_SOUNDS = {
    "bolt_pass": {"takes": "bolt_pass_pick", "cat": "debris", "db": -16, "ref": 4, "max": 6, "class": 4},
    "sleeve_cool": {"takes": "sleeve_cool_pick", "cat": "footsteps", "db": -26, "ref": 3, "max": 4, "class": 4},
}
REELS = "E:/Dirtside-data/audio/reels_v012"
LICENCES = "C:/Users/Comrade Worldpeace/Desktop/AI STUFF/Sounds/Freesound/LICENSES.csv"


def bank_group(sound, far=False):
    return f"{sound}_far_pick" if far else f"{sound}_pick"


def reference(repo, group, loop):
    """The median loudness of an existing game group's takes."""
    bank = json.load(open(os.path.join(repo, "assets/audio/bank.json")))
    files = [e["File"] for e in bank if e["Group"] == group]
    if not files:
        raise SystemExit(f"reference group {group} is not in the bank")
    vals = []
    for f in files:
        fmt, data = F.read_wav(os.path.join(repo, "assets/audio", f))
        x = np.frombuffer(data, dtype="<i2").astype(np.float64) / 32768.0
        vals.append(F.loudness(x, loop))
    return float(np.median(vals))


def centroid(x):
    s = np.abs(np.fft.rfft(x[:F.n_of(2.0)]))
    f = np.fft.rfftfreq(min(len(x), F.n_of(2.0)), 1 / F.R)
    return float((s * f).sum() / (s.sum() + 1e-12))


def source_text(sound):
    keys = sorted(USED.get(sound, ()))
    lic = {}
    if os.path.exists(LICENCES):
        import csv
        for r in csv.DictReader(open(LICENCES, encoding="utf-8")):
            lic[r["freesound id"]] = r
    parts = []
    for k in keys:
        if k.isdigit() and k in lic:
            parts.append(f'Freesound {k} "{lic[k]["title"]}" by {lic[k]["author"]} ({lic[k]["licence"]}, {lic[k]["url"]})')
        elif k.startswith("raw_firearms"):
            parts.append("Free Firearm Sound Library: " + k.split("Library/")[1] + " (first milliseconds, high-passed)")
        elif k.startswith("raw_kenney_scifi"):
            parts.append("Kenney Sci-fi Sounds: " + os.path.basename(k) + " (CC0)")
        else:
            parts.append(k)
    made = "synthesis and processing by tools/audio/forge_v012.py"
    return made + ("; layered with " + "; ".join(parts) if parts else " only")


def render(repo, only=None):
    out_dir = os.path.join(repo, "assets/audio")
    os.makedirs(REELS, exist_ok=True)
    entries, rows = [], []
    for sound, (recipe, takes, ref, lu, rm, far, what) in TABLE.items():
        if only and sound not in only:
            continue
        loop = sound in LOOPS
        target = reference(repo, ref, loop) + lu
        near_takes, far_takes, dry_takes = [], [], []
        for k in range(takes):
            rng = F.rng_for("v012", sound, k)
            x = recipe(sound, rng, k) if loop else recipe(sound, rng)
            dry_takes.append(x)
            if rm is not None:
                x = F.room(x, F.rng_for("room", sound, k), wet_db=rm[1], **rm[0])
            if not loop:
                x = F.trim_tail(F.filt(x, "highpass", 28, 2))
            near_takes.append(F.level(x, target, loop))
        if far:
            fn, metres, fref = far
            ftarget = reference(repo, fref, False)
            for k in range(fn):
                x = F.distance(dry_takes[k], F.rng_for("far", sound, k), metres * (1 + 0.15 * k))
                far_takes.append(F.level(F.trim_tail(x), ftarget, False))
        for is_far, group_takes in ((False, near_takes), (True, far_takes)):
            if not group_takes:
                continue
            group = bank_group(sound, is_far)
            reel = np.zeros(0)
            for k, x in enumerate(group_takes):
                name = f"{group}__{k}.wav"
                F.write_wav(os.path.join(out_dir, name), x, F.rng_for("dither", group, k))
                entries.append({"Group": group, "File": name,
                                "Source": f"{what}{', far' if is_far else ''}: " + source_text(sound),
                                "Recorded": bool(USED.get(sound)), "Loop": loop, "Seconds": round(len(x) / F.R, 4)})
                rows.append((group, name, F.loudness(x, loop), F.peak_db(x), len(x) / F.R, centroid(x)))
                reel = np.concatenate([reel, x, np.zeros(F.n_of(0.6))]) if not loop else np.concatenate([reel, np.tile(x, 2), np.zeros(F.n_of(0.6))])
            F.write_wav(os.path.join(REELS, group + ".wav"), F.limit(reel))
        print(f"{sound}: {len(near_takes)} near, {len(far_takes)} far, target {target:.1f} LUFS ({ref})", flush=True)
    return entries, rows


def write_bank(repo, entries):
    p = os.path.join(repo, "assets/audio/bank.json")
    bank = json.load(open(p))
    groups = {e["Group"] for e in entries}
    bank = [e for e in bank if e["Group"] not in groups] + entries
    json.dump(bank, open(p, "w", newline="\n"), indent=2)


def write_audio_json(repo):
    """The groups leave "waiting" (this branch is only merged with the owner's yes), the lasers get far takes,
    and bolt_pass and sleeve_cool get their entries. The file is edited as text so its layout stays."""
    p = os.path.join(repo, "data/audio.json")
    text = open(p, encoding="utf-8").read()
    data = json.loads(text)
    lines = text.split("\n")
    out = []
    for line in lines:
        s = line.strip()
        if s.startswith('"waiting":'):
            left = [w for w in data["waiting"] if w not in TABLE]
            line = line[:line.index('"waiting"')] + '"waiting": ' + json.dumps(left) + ","
        for sound, (_, _, _, _, _, far, _) in TABLE.items():
            if far and s.startswith(f'"{sound}": {{"takes": "{bank_group(sound)}"') and '"far"' not in s:
                line = line.replace(f'"takes": "{bank_group(sound)}"', f'"takes": "{bank_group(sound)}", "far": "{bank_group(sound, True)}"')
        out.append(line)
        if s.startswith('"tunnel_burrow": {"takes"'):
            for name, d in NEW_SOUNDS.items():
                if f'"{name}":' not in text:
                    ind = line[:len(line) - len(line.lstrip())]
                    out[-1] = out[-1] if out[-1].rstrip().endswith(",") else out[-1] + ","
                    out.append(ind + f'"{name}": ' + json.dumps(d) + ",")
    new = "\n".join(out)
    json.loads(new)  # still JSON
    open(p, "w", encoding="utf-8", newline="\n").write(new)


def write_credits(repo, entries):
    p = os.path.join(repo, "assets/CREDITS.md")
    text = open(p, encoding="utf-8").read()
    mark = "\n## v0.1.2 new takes (the forge)\n"
    if mark in text:
        text = text[:text.index(mark)]
    lines = [mark, "Made by `tools/audio/forge_v012.py` with the forge (`tools/audio/forge.py`): synthesis layers (transient, body, "
             "tail), a made open-field room, far takes by distance, loudness matched to an existing game group. Recordings "
             "layered in are CC0 ones already on this PC (named per file). Nothing generated by a paid service, nothing downloaded.\n",
             "| File | What | Made from |", "|---|---|---|"]
    for e in entries:
        what, src = e["Source"].split(": ", 1)
        lines.append(f"| {e['File']} | {what} | {src} |")
    open(p, "w", encoding="utf-8", newline="\n").write(text.rstrip("\n") + "\n" + "\n".join(lines) + "\n")


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    only = None
    if "--only" in sys.argv:
        only = set(sys.argv[sys.argv.index("--only") + 1].split(","))
        args = [a for a in args if a != sys.argv[sys.argv.index("--only") + 1]]
    repo = os.path.abspath(args[0] if args else os.path.join(os.path.dirname(__file__), "..", ".."))
    entries, rows = render(repo, only)
    bad = [e["File"] for e in entries if F.check_format(os.path.join(repo, "assets/audio", e["File"]))]
    if bad:
        raise SystemExit("not in the game's format: " + ", ".join(bad))
    if only is None:
        write_bank(repo, entries)
        write_audio_json(repo)
        write_credits(repo, entries)
    with open(os.path.join(REELS, "levels.tsv"), "w", newline="\n") as f:
        f.write("group\tfile\tloudness_lufs\tpeak_db\tseconds\tcentroid_hz\n")
        for r in rows:
            f.write(f"{r[0]}\t{r[1]}\t{r[2]:.1f}\t{r[3]:.1f}\t{r[4]:.2f}\t{r[5]:.0f}\n")
    print(f"{len(entries)} takes written, all mono 48 kHz 16-bit PCM", flush=True)


if __name__ == "__main__":
    main()
