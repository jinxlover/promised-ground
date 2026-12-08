"""v0.1.4's new laser takes, for the listening board only (track/v014-lasers).

python -P tools/audio/forge_v014_lasers.py [<repo>] [--only GROUP[,GROUP]] [--no-mass]

The research (E:/Dirtside-data/v014-prep/02-laser-sounds-research.md, Part B) in code:
  - THE CHIRP: a struck stiff wire carries its highs faster than its lows, so a hit on it arrives as a fall from high to
    low, steep at first and then lingering. Made here by an all-pass filter designed in the frequency domain: each
    frequency f arrives at tau(f) = t0 + K*(1/f - 1/f_hi), lows under f_lo rolled off. It is struck by the first
    milliseconds of a real metal impact (Kenney impactMetal, CC0), never by a tone.
  - A second wave mode (K*0.5), a reflection (a longer path, later and quieter), a beating copy (green) and the
    "broken brace" rattle (sparse clicks through the same filter, so the rattle falls too).
  - THE BODY: a real gun report (Free Firearm Sound Library), longer than v0.1.2's crack, pitched down, saturated on its
    own layer only. No whole-mix drive, no rising whines, no sub except a 50 ms one on the marksman's near takes.
Every take is levelled like forge_v012 (loudness matched to the same game group, then the limiter), so old and new
compare fairly. Writes only under E:/Dirtside-data/audio/reels_v014_lasers (takes, reels, levels.tsv, mass-fire
previews): nothing goes into assets/audio, bank.json, CREDITS.md or data/audio.json until the owner picks.
Same command, same files (each take has its own fixed seed). Nothing is played aloud, nothing downloaded.
"""
import json
import os
import sys

import numpy as np
from scipy import signal

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import forge as F  # noqa: E402
import forge_v012 as V  # noqa: E402

R = F.R
OUT = "E:/Dirtside-data/audio/reels_v014_lasers"
lay, use = V.lay, V.use
HEAVY_SHOTS = [V.FIRE + p for p in ("Mosin Nagant/M_26P.wav", "Tikka/W_24P.wav")]
RIFLE_SHOTS = [V.FIRE + p for p in ("AR-15/D_24P.wav", "SKS/U_19P.wav")]


# ==== the dispersion chirp ===================================================================================================

def disperse(D, f_hi, f_lo, t0=0.002, eq=0.0, tilt=True, rng=None, rough=0.35):
    """The impulse response of a struck stiff wire: an all-pass whose group delay is tau(f) = t0 + K*(1/f - 1/f_hi)
    between f_lo and f_hi (held at t0 above, at t0+D below), so the highs come first and the pitch falls as
    f(t) = K/(t - t0 + K/f_hi): steep, then lingering. Lows under f_lo are rolled off (6th order) so they don't pile
    into a thump at the end; a gentle tilt (-3 dB an octave over 4 kHz) and a roll over f_hi limit fatigue. eq blends
    in 0-0.4 of the sqrt|dtau/df| equaliser so the low end doesn't vanish. rough (with rng) adds small random
    group-delay segments (about 75, the "chirpy" range), each under a fraction of its own step, so takes differ but
    the fall stays monotonic."""
    # The fall goes on a little past f_lo (to 0.7 f_lo) while the 6th-order roll takes the level away: held flat right
    # at f_lo, everything under it arrived at once and made a click at the chirp's end (seen in the first pictures).
    floor = 0.7 * f_lo
    N = 1 << int(np.ceil(np.log2((t0 + D * 1.5 + 0.15) * R)))
    f = np.fft.rfftfreq(N, 1 / R)
    K = D / (1 / f_lo - 1 / f_hi)
    fc = np.clip(f, f_lo, f_hi)
    tau = t0 + K * (1 / np.clip(f, floor, f_hi) - 1 / f_hi)
    if rng is not None and rough > 0:
        pts = np.geomspace(f_lo, f_hi, 76)
        steps = K * (1 / pts[:-1] - 1 / pts[1:])  # how much tau falls across each segment
        off = np.concatenate([[0.0], rng.uniform(-rough, rough, 74) * steps[1:] * 0.5, [0.0]])
        tau = tau + np.interp(np.log(np.maximum(f, 1.0)), np.log(pts), off, left=0.0, right=0.0)
    phi = -2 * np.pi * np.cumsum(tau) * (R / N)
    ff = np.maximum(f, 1e-3)
    mag = 1 / np.sqrt(1 + (f_lo / ff) ** 12)
    mag = mag / np.sqrt(1 + (ff / (f_hi * 1.5)) ** 4)
    if tilt:
        mag = mag * np.where(ff > 4000, (ff / 4000) ** -0.5, 1.0)
    if eq > 0:
        mag = mag * (np.sqrt(f_lo * f_hi) / fc) ** eq
    h = np.fft.irfft(mag * np.exp(1j * phi), N)
    h = F.fade(h[:F.n_of(t0 + K * (1 / floor - 1 / f_hi) + 0.02)], 0.0, 0.02)
    return h / (np.max(np.abs(h)) + 1e-12)


def strike(g, rng, metal=True):
    """What hits the wire: the first 5-10 ms of a real metal impact (a random take and start), with a little noise
    so the whole range is struck; or, metal=False, a 1-3 ms noise burst."""
    nb = F.n_of(rng.uniform(0.001, 0.003))
    burst = rng.standard_normal(nb) * np.hanning(nb + 2)[1:-1]
    if not metal:
        return burst
    x = F.event(use(g, V.METAL[rng.integers(len(V.METAL))]), 0, 0.016, pre=0.0005)
    i = F.n_of(rng.uniform(0.0, 0.003))
    x = x[i:i + F.n_of(rng.uniform(0.005, 0.010))]
    # The impacts are strongest at 300-600 Hz; struck as they are, the chirp's slow low end came out louder than its
    # top (the marksman swelled at the end). Tilted up from 1.2 kHz, the chirp is loud at the top and fades as it falls.
    x = F.filt(x, "highpass", 1200, 2)
    x = F.fade(lay(x), 0.0002, len(x) / R * 0.6)
    y = np.zeros(max(len(x), nb))
    y[:len(x)] += x
    y[:nb] += lay(burst) * F.db(-8)
    return y


def ring(exc, h):
    return lay(signal.fftconvolve(exc, h))


def rattle(rng, h, T=None, rate=None):
    """The broken brace: sparse clicks over the first 80-150 ms, sent through the same chirp filter."""
    T = T or rng.uniform(0.08, 0.15)
    rate = rate or rng.uniform(60, 150)
    n = F.n_of(T)
    c = F.crackle(T, rng, rate, decay_ms=0.3) * F.env_points(n, [(0, 0), (T, -12)])
    return lay(signal.fftconvolve(c, h))


def report(g, rng, keys, length, hp, semis, drive_amt):
    """The weight: a real gun report (crack and boom, not just the crack), pitched down, saturated on its own."""
    key = use(g, keys[rng.integers(len(keys))])
    x = F.event(key, int(rng.integers(0, 5)), length + 0.01, pre=0.001)
    x = F.filt(x, "highpass", hp * rng.uniform(0.9, 1.1), 2)
    x = F.pitch(x, semis + rng.uniform(-0.6, 0.6))  # no two takes share a body exactly
    x = F.drive(lay(x), drive_amt)
    n = len(x)
    return lay(x * F.env_points(n, [(0, 0), (n / R * 0.5, -4), (n / R, -40)]))


def glide_modes(seconds, freqs, decays, amps, rng, glide=0.97, detune=0.01):
    """Struck resonances whose pitches sink a little as they ring (not a static chord)."""
    n = F.n_of(seconds)
    t = F.t_of(n)
    gl = F.curve(n, [(0, 1.0), (1, glide)])
    out = np.zeros(n)
    for fr, d, a in zip(freqs, decays, amps):
        fr *= 1 + rng.uniform(-detune, detune)
        if fr >= R * 0.45:
            continue
        ph = 2 * np.pi * np.cumsum(fr * gl) / R + rng.uniform(0, 2 * np.pi)
        out += a * np.exp(-6.91 * t / d) * np.sin(ph)
    return out


def cap(x, T, fade_part=0.4):
    """Hold a take within its length: cut at T, the last part faded out."""
    n = F.n_of(T)
    y = x[:n].copy()
    m = min(len(y), F.n_of(T * fade_part))
    if m > 1:
        y[-m:] *= np.cos(np.linspace(0, np.pi / 2, m)) ** 2
    return y


# ==== the five lasers ========================================================================================================

def laser_pistol(g, rng, sub=True):
    """Blue pistol: one clean short chirp, a light handgun report under it, the rattle."""
    D, fhi, flo = rng.uniform(0.07, 0.09), 9500 * rng.uniform(0.9, 1.1), 900 * rng.uniform(0.85, 1.15)
    h = disperse(D, fhi, flo, eq=0.15, rng=rng)
    x = ring(strike(g, rng), h)
    body = report(g, rng, V.PISTOL_SHOTS, rng.uniform(0.035, 0.045), 250, -2, 1.3)
    x = F.mix((x, 0), (body, -6))
    x = F.place(x, rattle(rng, h), rng.uniform(0.002, 0.005), -18)
    return x, 0.22


def laser_rifle(g, rng, sub=True):
    """Blue rifle: a longer clean chirp with its second mode, a reflection and the rattle, over a rifle report."""
    D, fhi, flo = rng.uniform(0.13, 0.17), 8500 * rng.uniform(0.9, 1.1), 450 * rng.uniform(0.85, 1.15)
    exc = strike(g, rng)
    h = disperse(D, fhi, flo, eq=0.25, rng=rng)
    x = ring(exc, h)
    body = report(g, rng, V.NEAR_SHOTS, rng.uniform(0.05, 0.07), 180, -rng.uniform(3, 5), 1.6)
    x = F.mix((x, 0), (body, -5), (ring(exc, disperse(D * 0.5, fhi, flo, eq=0.2, rng=rng)), -10 + rng.uniform(-3, 3)))
    x = F.place(x, ring(exc, disperse(D * rng.uniform(2.5, 3.0), fhi * 0.8, flo, eq=0.3, rng=rng)),
                0.0275 * rng.uniform(0.8, 1.2), -14)
    x = F.place(x, rattle(rng, h), rng.uniform(0.002, 0.005), -18)
    return x, 0.35


def laser_gun(g, rng, sub=True):
    """Red machine gun: a low, gritty, short chirp; a heavy report saturated on its own; the old AM rip as grit."""
    D, fhi, flo = rng.uniform(0.08, 0.11), 5000 * rng.uniform(0.9, 1.1), 220 * rng.uniform(0.85, 1.15)
    h = disperse(D, fhi, flo, eq=0.35, rng=rng)
    x = ring(strike(g, rng), h)
    body = report(g, rng, RIFLE_SHOTS + HEAVY_SHOTS, 0.04, 160, -7, rng.uniform(2.5, 3.0))
    T = 0.11
    rip = F.am(F.filt(F.noise(T, rng), "bandpass", (250, 2600), 2), rng.uniform(48, 62), 0.95, rng, 0.1)
    rip = rip * F.env_points(len(rip), [(0, -90), (0.002, 0), (0.05, -9), (T, -50)])
    x = F.mix((x, 0), (body, -4))
    x = F.place(x, lay(rip), rng.uniform(0.002, 0.005), -12)
    x = F.place(x, rattle(rng, h, rate=rng.uniform(120, 200)), rng.uniform(0.002, 0.004), -16)
    return x, 0.13


def laser_marksman(g, rng, sub=True):
    """Green marksman's: a long doubled chirp that beats, two reflections, a short sinking ring, a heavy report."""
    D, fhi, flo = rng.uniform(0.25, 0.32), 11000 * rng.uniform(0.9, 1.1), 300 * rng.uniform(0.85, 1.15)
    exc = strike(g, rng)
    h = disperse(D, fhi, flo, eq=0.1, rng=rng)  # little low lift: the first look swelled at the end
    beat = 1 + rng.choice([-1, 1]) * rng.uniform(0.015, 0.025)
    x = F.mix((ring(exc, h), 0), (ring(exc, disperse(D * beat, fhi, flo, eq=0.1, rng=rng)), -2))
    body = report(g, rng, HEAVY_SHOTS, rng.uniform(0.08, 0.10), 140, -5, 1.6)
    x = F.mix((x, 0), (body, -4), (ring(exc, disperse(D * 0.5, fhi, flo, eq=0.2, rng=rng)), -11 + rng.uniform(-3, 3)))
    for k, (dm, gdb) in enumerate(((rng.uniform(2.4, 2.8), -13), (rng.uniform(2.8, 3.2), -17))):
        x = F.place(x, ring(exc, disperse(D * dm, fhi * 0.75, flo, eq=0.1, rng=rng)),
                    (0.025 + 0.012 * k) * rng.uniform(0.8, 1.2), gdb)
    f = rng.uniform(1350, 1750)
    rg = glide_modes(0.5, [f, f * 2.76, f * 5.40, f * 1.004], [0.45, 0.3, 0.18, 0.45], [1, 0.45, 0.25, 0.6], rng, 0.965)
    x = F.place(x, lay(rg), rng.uniform(0.003, 0.006), -14)
    x = F.place(x, rattle(rng, h), rng.uniform(0.002, 0.005), -19)
    if sub:
        x = F.mix((x, 0), (lay(V.thump(rng, 110, 45, 0.05)), -8))
    return x, 0.7


def laser_short(g, rng, sub=True):
    """Green short gun: a chopped burst, each pulse its own doubled micro-chirp, each sinking a little lower."""
    count = int(rng.integers(3, 6))
    gap = rng.uniform(0.026, 0.036)
    T = count * gap + 0.08
    fhi, flo = 7000 * rng.uniform(0.9, 1.1), 700 * rng.uniform(0.85, 1.15)
    step = rng.uniform(0.05, 0.08)
    x = np.zeros(F.n_of(T))
    for k in range(count):
        Dk = rng.uniform(0.025, 0.04)
        fl = flo * (1 - step) ** k
        exc = strike(g, rng)
        p = F.mix((ring(exc, disperse(Dk, fhi, fl, eq=0.2, rng=rng)), 0),
                  (ring(exc, disperse(Dk * (1 + rng.uniform(0.015, 0.03)), fhi, fl, eq=0.2, rng=rng)), -2))
        keep = gap * 0.85 if k < count - 1 else T - k * gap
        p = p * F.gate_pulses(len(p), [0.0], [keep], 0.0005, 0.008)
        x = F.place(x, lay(p), k * gap, -2.5 * k)
    body = report(g, rng, V.NEAR_SHOTS[:3], 0.03, 200, -3, 1.5)
    x = F.mix((x, 0), (body, -5))
    return x, T


# ==== the bolt on iron =======================================================================================================

def bolt_hit_iron(g, rng, sub=True):
    """A bolt on iron: the clank, a short dispersive ping (a ricochet-like fall), sparks and a zap."""
    D, fhi, flo = rng.uniform(0.02, 0.04), 4000 * rng.uniform(0.9, 1.1), 800 * rng.uniform(0.85, 1.15)
    exc = strike(g, rng)
    ping = F.mix((ring(exc, disperse(D, fhi, flo, eq=0.2, rng=rng)), 0),
                 (ring(exc, disperse(D * 0.5, fhi, flo, rng=rng)), -9))
    clank = F.event(use(g, V.METAL[rng.integers(len(V.METAL))]), 0, 0.25)
    clank = clank * F.env_points(len(clank), [(0, 0), (0.25, -30)])  # dies away, no cut at its end
    T = 0.35
    n = F.n_of(T)
    sparks = F.filt(F.crackle(T, rng, F.curve(n, [(0, 2500), (0.5, 300), (1, 5)]), decay_ms=0.12), "highpass", 4000, 2)
    zap = F.svf(F.noise(0.08, rng), F.curve(F.n_of(0.08), [(0, 7000), (1, 2500)]), q=5) * F.env_exp(F.n_of(0.08), 0.0005, 0.08)
    x = F.mix((lay(clank), -6), (lay(sparks), -12), (lay(zap), -10))
    return F.place(x, lay(ping), rng.uniform(0.001, 0.004), 0), 0.4


# ==== the table ==============================================================================================================
# group: (recipe, near takes, level ref, room (ir, wet dB), far (takes, metres, far ref) or None)
ROOM_TIGHT = dict(t60=0.45, ground_ms=3.0, far_echoes=((0.22, -18),), bright=0.4, size=0.9)
ROOM_MARK = dict(t60=0.8, ground_ms=4.0, far_echoes=((0.3, -14),), bright=0.3, size=1.3)
TABLE = {
    "laser_pistol": (laser_pistol, 6, "shot_9mm_near", (ROOM_TIGHT, -16), (5, 200, "shot_9mm_far")),
    "laser_rifle": (laser_rifle, 10, "shot_rifle_near", (ROOM_TIGHT, -15), (5, 260, "shot_rifle_far")),
    "laser_gun": (laser_gun, 10, "shot_mg_auto", (ROOM_TIGHT, -18), (5, 300, "shot_mg_far")),
    "laser_marksman": (laser_marksman, 6, "shot_3006_near", (ROOM_MARK, -14), (5, 350, "shot_3006_far")),
    "laser_short": (laser_short, 6, "shot_762x39_near", (ROOM_TIGHT, -15), (5, 220, "shot_762x39_far")),
    "bolt_hit_iron": (bolt_hit_iron, 6, "hit_shell", (V.ROOM_SMALL, -16), None),
}
FAR_LONGEST = 1.0


def chirp_fall(D, fhi, flo):
    """The chirp's strongest frequency at 10%, 30%, 60% and 90% of its length (to check it falls, steep then slow)."""
    h = disperse(D, fhi, flo, eq=0.0, tilt=False)
    f, t, S = signal.spectrogram(h, R, nperseg=256, noverlap=224)
    out = []
    for frac in (0.1, 0.3, 0.6, 0.9):
        i = int(np.argmin(np.abs(t - (0.002 + D * frac))))
        out.append(float(f[np.argmax(S[:, i])]))
    return out


def render(repo, only=None):
    os.makedirs(OUT, exist_ok=True)
    rows, sets = [], {}
    for group, (recipe, takes, ref, rm, far) in TABLE.items():
        if only and group not in only:
            continue
        target = V.reference(repo, ref, False)
        near, far_takes, caps = [], [], []
        for k in range(takes):
            x, T = recipe(group, F.rng_for("v014", group, k))
            x = F.room(x, F.rng_for("room", group, k), wet_db=rm[1], **rm[0])
            x = F.trim_tail(cap(F.filt(x, "highpass", 28, 2), T))
            near.append(F.level(x, target))
            caps.append(T)
        if far:
            fn, metres, fref = far
            ftarget = V.reference(repo, fref, False)
            for k in range(fn):
                dry, _ = recipe(group, F.rng_for("v014", group, k), sub=False)  # the same take, without its sub
                x = F.distance(dry, F.rng_for("far", group, k), metres * (1 + 0.15 * k), longest=FAR_LONGEST)
                far_takes.append(F.level(F.trim_tail(x), ftarget))
        for is_far, group_takes in ((False, near), (True, far_takes)):
            if not group_takes:
                continue
            name = group + ("_far" if is_far else "")
            d = os.path.join(OUT, name)
            os.makedirs(d, exist_ok=True)
            reel = np.zeros(0)
            for k, x in enumerate(group_takes):
                fn_ = f"{name}__{k}.wav"
                F.write_wav(os.path.join(d, fn_), x, F.rng_for("dither", name, k))
                rows.append((name, fn_, F.loudness(x), F.peak_db(x), len(x) / R, V.centroid(x),
                             (FAR_LONGEST if is_far else caps[k])))
                reel = np.concatenate([reel, x, np.zeros(F.n_of(0.5))])
            F.write_wav(os.path.join(OUT, name + ".wav"), F.limit(reel))
            sets[name] = group_takes
        print(f"{group}: {len(near)} near, {len(far_takes)} far, target {target:.1f} LUFS ({ref})", flush=True)
    return rows, sets


# ==== mass fire ==============================================================================================================
# weapon: (seconds between shots inside a burst, burst length, pause between bursts)
FIRE_RATE = {"laser_rifle": (1.0, 1, 0.0), "laser_gun": (0.1, 8, 2.0), "laser_marksman": (3.0, 1, 0.0),
             "laser_short": (1.2, 1, 0.0), "laser_pistol": (1.1, 1, 0.0)}
SCENES = {"rifle": [("laser_rifle", 30)], "gun": [("laser_gun", 30)],
          "squad": [("laser_rifle", 20), ("laser_marksman", 4), ("laser_short", 6)]}
MASS_SECONDS, MASS_LUFS = 5.0, -18.0


def scene_events(name):
    """Who fires when, how far away, which take (as a fraction), pitch and level: fixed by the scene's seed, so the
    new and the current takes play the exact same battle."""
    rng = F.rng_for("mass", name)
    shooters = []
    for w, c in SCENES[name]:
        shooters += [w] * c
    shooters = [shooters[i] for i in rng.permutation(len(shooters))]
    dist = np.sort(np.concatenate([rng.uniform(8, 25, 3), rng.uniform(60, 350, len(shooters) - 3)]))
    n_near = int(rng.integers(2, 4))
    ev = []
    for s, w in enumerate(shooters):
        every, burst, pause = FIRE_RATE[w]
        t = rng.uniform(0, every * burst + pause)
        while t < MASS_SECONDS:
            for _ in range(burst):
                if t >= MASS_SECONDS:
                    break
                near = s < n_near
                g = (-float(np.clip(20 * np.log10(dist[s] / 10), 0, 8)) if near
                     else -float(np.clip(10 * np.log10(dist[s] / 60), 0, 10)))
                ev.append((t, w, near, rng.random(), rng.uniform(-1, 1), g + rng.uniform(-2, 2)))
                t += every * rng.uniform(0.95, 1.05)
            t += pause * rng.uniform(0.85, 1.15) + (0 if burst > 1 else every * rng.uniform(-0.25, 0.25))
    return ev


def current_sets(repo):
    """Today's game takes for each laser, by the names data/audio.json gives them."""
    data = json.load(open(os.path.join(repo, "data/audio.json"), encoding="utf-8"))

    def find(d, key):
        if isinstance(d, dict):
            if key in d and isinstance(d[key], dict) and "takes" in d[key]:
                return d[key]
            for v in d.values():
                r = find(v, key)
                if r:
                    return r
        return None
    sets = {}
    for w in FIRE_RATE:
        e = find(data, w)
        for tag, grp in (("", e["takes"]), ("_far", e.get("far"))):
            files = []
            k = 0
            while grp and os.path.exists(os.path.join(repo, "assets/audio", f"{grp}__{k}.wav")):
                fmt, b = F.read_wav(os.path.join(repo, "assets/audio", f"{grp}__{k}.wav"))
                files.append(np.frombuffer(b, dtype="<i2").astype(np.float64) / 32768.0)
                k += 1
            sets[w + tag] = files
    return sets


def mass(name, ev, sets):
    out = np.zeros(F.n_of(MASS_SECONDS + 1.2))
    for t, w, near, u, semis, gdb in ev:
        pool = sets[w if near else w + "_far"]
        x = F.pitch(pool[int(u * len(pool))], semis)
        out = F.place(out, x, t, gdb)
    out = out[:F.n_of(MASS_SECONDS + 1.0)]
    out = F.fade(out, 0.0, 0.5)
    raw = F.loudness(out, loop=True)
    return F.limit(out * F.db(MASS_LUFS - raw)), raw


def low_share(x, hz=100):
    """The share of a sound's energy under hz (sub-bass pile-up check)."""
    s = np.abs(np.fft.rfft(x)) ** 2
    f = np.fft.rfftfreq(len(x), 1 / R)
    return float(s[f < hz].sum() / (s.sum() + 1e-20))


def render_mass(repo, new_sets):
    now_sets = current_sets(repo)
    rows = []
    for name in SCENES:
        ev = scene_events(name)
        for tag, sets in (("new", new_sets), ("now", now_sets)):
            if any(w not in sets or not sets[w] or not sets[w + "_far"] for w, _ in SCENES[name]):
                print(f"mass_{name}_{tag}: skipped (takes missing)", flush=True)
                continue
            x, raw = mass(name, ev, sets)
            fn = f"mass_{name}_{tag}.wav"
            F.write_wav(os.path.join(OUT, fn), x, F.rng_for("dither", fn))
            rows.append((fn, len(ev), raw, F.loudness(x, loop=True), F.peak_db(x), V.centroid(x), low_share(x)))
            print(f"{fn}: {len(ev)} shots, before levelling {raw:.1f} LUFS", flush=True)
    with open(os.path.join(OUT, "mass.tsv"), "w", newline="\n") as f:
        f.write("file\tshots\tloudness_before_lufs\tloudness_lufs\tpeak_db\tcentroid_hz\tenergy_under_100hz\n")
        for r in rows:
            f.write(f"{r[0]}\t{r[1]}\t{r[2]:.1f}\t{r[3]:.1f}\t{r[4]:.1f}\t{r[5]:.0f}\t{r[6]:.3f}\n")


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    only = None
    if "--only" in sys.argv:
        only = set(sys.argv[sys.argv.index("--only") + 1].split(","))
        args = [a for a in args if a != sys.argv[sys.argv.index("--only") + 1]]
    repo = os.path.abspath(args[0] if args else os.path.join(os.path.dirname(__file__), "..", ".."))
    rows, sets = render(repo, only)
    bad = [r[1] for r in rows if F.check_format(os.path.join(OUT, r[0], r[1]))]
    if bad:
        raise SystemExit("not in the game's format: " + ", ".join(bad))
    over = [f"{r[1]} {r[4]:.3f}s > {r[6]:.3f}s" for r in rows if r[4] > r[6] + 0.001]
    if over:
        raise SystemExit("over their length cap: " + ", ".join(over))
    with open(os.path.join(OUT, "levels.tsv"), "w", newline="\n") as f:
        f.write("group\tfile\tloudness_lufs\tpeak_db\tseconds\tcentroid_hz\tcap_s\n")
        for r in rows:
            f.write(f"{r[0]}\t{r[1]}\t{r[2]:.1f}\t{r[3]:.1f}\t{r[4]:.3f}\t{r[5]:.0f}\t{r[6]:.2f}\n")
    for g, D, hi, lo in (("laser_pistol", 0.08, 9500, 900), ("laser_rifle", 0.15, 8500, 450), ("laser_gun", 0.095, 5000, 220),
                         ("laser_marksman", 0.285, 11000, 300), ("laser_short", 0.032, 7000, 700), ("bolt_hit_iron", 0.03, 4000, 800)):
        print(f"chirp {g}: strongest Hz at 10/30/60/90% of D = " + ", ".join(f"{v:.0f}" for v in chirp_fall(D, hi, lo)))
    if "--no-mass" not in sys.argv and not only:
        render_mass(repo, sets)
    print(f"{len(rows)} takes written to {OUT}, all mono 48 kHz 16-bit PCM", flush=True)


if __name__ == "__main__":
    main()
