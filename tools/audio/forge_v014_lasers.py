"""v0.1.4's new laser takes, for the listening board only (track/v014-lasers).

python -P tools/audio/forge_v014_lasers.py [<repo>] [--only GROUP[,GROUP]] [--no-mass]

The research (E:/Dirtside-data/v014-prep/02-laser-sounds-research.md, Part B) in code:
  - THE CHIRP: a struck stiff wire carries its highs faster than its lows, so a hit on it arrives as a fall from high to
    low, steep at first and then lingering. Made here by an all-pass filter designed in the frequency domain: each
    frequency f arrives at tau(f) = t0 + K*(1/f - 1/f_hi), lows under f_lo rolled off, the whole fall D long. It is
    struck by the first milliseconds of a real metal impact (Kenney impactMetal, CC0), whitened so its own ringing
    pitches don't come out as late tone bursts, never by a tone. The level falls along the chirp (the lows arrive
    quieter), so each shot is loud at the top and fades as it falls, and mass fire doesn't pile up in the low mids.
  - A second wave mode (K*0.5), a reflection (a longer path, later and quieter, its low end cut so it fits the take),
    a beating copy (green) and the "broken brace" rattle (blue only: sparse clicks through the same filter).
  - THE BODY: a real gun report (Free Firearm Sound Library), pitched down, set by loudness a few LU under the chirp,
    saturated on its own layer only (red most). No whole-mix drive, no rising whines, no sub except a 50 ms one on the
    marksman's near takes.
  - Every take is checked (loudest within 25 ms of its start, a front edge, the chirp falling, not too like the takes
    before it) and drawn again from its next seed until it passes.
Every take is levelled like forge_v012 (loudness matched to the same game group, then the limiter), so old and new
compare fairly. Writes only under E:/Dirtside-data/audio/reels_v014_lasers (takes, reels, levels.tsv, mass-fire
previews): nothing goes into assets/audio, bank.json, CREDITS.md or data/audio.json until the owner picks.
Same command, same files (each take has its own fixed seeds). Nothing is played aloud, nothing downloaded.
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
BODY_LU = []  # the body's loudness against the chirp in the take being made (for levels.tsv)


# ==== the dispersion chirp ===================================================================================================

def disperse(D, f_hi, f_lo, t0=0.002, eq=0.0, tilt=True, rng=None, rough=0.35, K=None, fall_db=0.0, top=1.0):
    """The impulse response of a struck stiff wire: an all-pass whose group delay is tau(f) = t0 + K*(1/f - 1/f_hi)
    from the floor (0.7 f_lo) up to f_hi (held at t0 above it), so the highs come first and the pitch falls as
    f(t) = K/(t - t0 + K/f_hi): steep, then lingering. K is set so the whole fall, top to floor, takes D (or K is given,
    for a reflection: the same wire's slope over a longer path, whose low end is cut). The fall carries on a little past
    f_lo while a 6th-order roll takes the lows away (held flat at f_lo, the lows all arrived at once: a click).
    Level: a roll over f_hi*top and a tilt of -4.5 dB an octave over 4 kHz limit fatigue; eq blends in 0-0.4 of the
    sqrt|dtau/df| equaliser so the low end doesn't vanish; fall_db lowers each frequency by its arrival time (0 at the
    top, -fall_db at the floor), so the low end dies faster than the top. rough (with rng) adds small random
    group-delay segments (about 75, the "chirpy" range), each under a fraction of its own step, so takes differ but
    the fall stays monotonic."""
    floor = 0.7 * f_lo
    if K is None:
        K = D / (1 / floor - 1 / f_hi)
    L = K * (1 / floor - 1 / f_hi)  # the fall's real length (= D unless K was given)
    N = 1 << int(np.ceil(np.log2((t0 + L + 0.15) * R)))
    f = np.fft.rfftfreq(N, 1 / R)
    fc = np.clip(f, f_lo, f_hi)
    arrive = K * (1 / np.clip(f, floor, f_hi) - 1 / f_hi)
    tau = t0 + arrive
    if rng is not None and rough > 0:
        pts = np.geomspace(floor, f_hi, 76)
        steps = K * (1 / pts[:-1] - 1 / pts[1:])  # how much tau falls across each segment
        off = np.concatenate([[0.0], rng.uniform(-rough, rough, 74) * steps[1:] * 0.5, [0.0]])
        tau = tau + np.interp(np.log(np.maximum(f, 1.0)), np.log(pts), off, left=0.0, right=0.0)
    phi = -2 * np.pi * np.cumsum(tau) * (R / N)
    ff = np.maximum(f, 1e-3)
    mag = 1 / np.sqrt(1 + (f_lo / ff) ** 12)
    mag = mag / np.sqrt(1 + (ff / (f_hi * top)) ** 4)
    if tilt:
        mag = mag * np.where(ff > 4000, (ff / 4000) ** -0.75, 1.0)
    if eq > 0:
        mag = mag * (np.sqrt(f_lo * f_hi) / fc) ** eq
    if fall_db > 0:
        mag = mag * F.db(-fall_db * np.clip(arrive / L, 0, 1))
    h = np.fft.irfft(mag * np.exp(1j * phi), N)
    h = F.fade(h[:F.n_of(t0 + L + 0.02)], 0.0, 0.02)
    return h / (np.max(np.abs(h)) + 1e-12)


def reflection(exc, D, f_hi, f_lo, mult, room, rng, eq=0.1, top=0.6, fall_db=8):
    """A reflection: the same wire over a path mult times longer (K*mult, so its fall is mult times slower), its top
    softened. Its low end is cut where it would run past the take (room seconds), so its fall finishes inside it."""
    floor = 0.7 * f_lo
    Kr = mult * D / (1 / floor - 1 / f_hi)
    fh = f_hi * 0.8
    Lr = min(Kr * (1 / floor - 1 / fh), room)
    fl_r = 1 / (Lr / Kr + 1 / fh) / 0.7
    return ring(exc, disperse(Lr, fh, fl_r, eq=eq, rng=rng, K=Kr, top=top, fall_db=fall_db))


def strike(g, rng):
    """What hits the wire: the first 5-10 ms of a real metal impact (a random take and start), whitened (its spectrum
    flattened, keeping 15% of its colour and all of its phase) so its own ringing partials don't each come out of the
    filter as a tone burst at their arrival time (the first takes swelled in the middle), plus a little noise."""
    nb = F.n_of(rng.uniform(0.001, 0.003))
    burst = rng.standard_normal(nb) * np.hanning(nb + 2)[1:-1]
    x = F.event(use(g, V.METAL[rng.integers(len(V.METAL))]), 0, 0.016, pre=0.0005)
    i = F.n_of(rng.uniform(0.0, 0.003))
    x = x[i:i + F.n_of(rng.uniform(0.005, 0.010))]
    X = np.fft.rfft(x, 2048)
    x = np.fft.irfft(X * (np.abs(X) + 1e-9) ** -0.85, 2048)[:int(len(x) * 1.5)]
    x = F.filt(x, "highpass", 1200, 2)
    x = F.fade(lay(x), 0.0002, len(x) / R * 0.6)
    y = np.zeros(max(len(x), nb))
    y[:len(x)] += x
    y[:nb] += lay(burst) * F.db(-14)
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


def under(x, body, rel_lu):
    """Lay the body under the chirp by loudness (rel_lu LU against it), not by peak: a 40 ms report and a 150 ms chirp
    at the same peak sit 10-15 LU apart, so peak offsets buried the report."""
    BODY_LU.append(rel_lu)
    return F.mix((x, 0), (body, F.loudness(x) + rel_lu - F.loudness(body)))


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


def dip(x, hz, gain_db, q=0.8):
    """A peaking equaliser (RBJ): gain_db at hz, q wide."""
    A = 10 ** (gain_db / 40)
    w0 = 2 * np.pi * hz / R
    al = np.sin(w0) / (2 * q)
    c = np.cos(w0)
    return signal.lfilter([1 + al * A, -2 * c, 1 - al * A], [1 + al / A, -2 * c, 1 - al / A], x)


# ==== the five lasers ========================================================================================================

def laser_pistol(g, rng, sub=True):
    """Blue pistol: one clean short chirp, a light handgun report under it, the rattle."""
    D, fhi, flo = rng.uniform(0.07, 0.09), 9500 * rng.uniform(0.9, 1.1), 900 * rng.uniform(0.85, 1.15)
    h = disperse(D, fhi, flo, eq=0.15, rng=rng, fall_db=6)
    x = ring(strike(g, rng), h)
    x = under(x, report(g, rng, V.PISTOL_SHOTS, rng.uniform(0.035, 0.045), 250, -2, 1.3), -4)
    x = F.place(x, rattle(rng, h), rng.uniform(0.002, 0.005), -18)
    return x, 0.22


def laser_rifle(g, rng, sub=True):
    """Blue rifle: a longer clean chirp with its second mode, a reflection and the rattle, over a rifle report."""
    D, fhi, flo = rng.uniform(0.13, 0.17), 8500 * rng.uniform(0.9, 1.1), 450 * rng.uniform(0.85, 1.15)
    exc = strike(g, rng)
    h = disperse(D, fhi, flo, eq=0.1, rng=rng, fall_db=11)
    x = F.mix((ring(exc, h), 0), (ring(exc, disperse(D * 0.5, fhi, flo, eq=0.1, rng=rng, fall_db=11)), -10 + rng.uniform(-3, 3)))
    x = under(x, report(g, rng, V.NEAR_SHOTS, rng.uniform(0.05, 0.07), 180, -rng.uniform(3, 5), 1.6), -3)
    at = 0.0275 * rng.uniform(0.8, 1.2)
    x = F.place(x, reflection(exc, D, fhi, flo, rng.uniform(2.5, 3.0), 0.35 - at - 0.08, rng), at, -16)
    x = F.place(x, rattle(rng, h), rng.uniform(0.002, 0.005), -18)
    return x, 0.35


def laser_gun(g, rng, sub=True):
    """Red machine gun: a low, gritty chirp short enough to end before the next bolt (0.1 s at 10 a second); a rifle
    report saturated hard on its own layer; the old AM rip as grit. No rattle (that is blue's)."""
    D, fhi, flo = rng.uniform(0.05, 0.065), 5000 * rng.uniform(0.9, 1.1), 220 * rng.uniform(0.85, 1.15)
    h = disperse(D, fhi, flo, eq=0.1, rng=rng, fall_db=11)
    x = ring(strike(g, rng), h)
    x = under(x, report(g, rng, RIFLE_SHOTS, 0.04, 220, -7, rng.uniform(2.5, 3.0)), -5)
    T = 0.07
    rip = F.am(F.filt(F.noise(T, rng), "bandpass", (250, 2600), 2), rng.uniform(48, 62), 0.95, rng, 0.1)
    rip = rip * F.env_points(len(rip), [(0, -90), (0.002, 0), (0.035, -9), (T, -50)])
    x = F.place(x, lay(rip), rng.uniform(0.002, 0.005), -12)
    return x, 0.09


def laser_marksman(g, rng, sub=True):
    """Green marksman's: a long doubled chirp that beats, two reflections, a short sinking ring, a heavy report.
    No rattle (blue's) and no drive (red's)."""
    D, fhi, flo = rng.uniform(0.25, 0.32), 11000 * rng.uniform(0.9, 1.1), 300 * rng.uniform(0.85, 1.15)
    exc = strike(g, rng)
    h = disperse(D, fhi, flo, eq=0.1, rng=rng, fall_db=8)
    beat = 1 + rng.choice([-1, 1]) * rng.uniform(0.015, 0.025)
    x = F.mix((ring(exc, h), 0), (ring(exc, disperse(D * beat, fhi, flo, eq=0.1, rng=rng, fall_db=8)), -2),
              (ring(exc, disperse(D * 0.5, fhi, flo, eq=0.1, rng=rng, fall_db=8)), -11 + rng.uniform(-3, 3)))
    x = under(x, report(g, rng, HEAVY_SHOTS, rng.uniform(0.08, 0.10), 140, -5, 0), -3)
    for k, (dm, gdb) in enumerate(((rng.uniform(2.4, 2.8), -13), (rng.uniform(2.8, 3.2), -17))):
        at = (0.025 + 0.012 * k) * rng.uniform(0.8, 1.2)
        x = F.place(x, reflection(exc, D, fhi, flo, dm, 0.7 - at - 0.12, rng), at, gdb)
    f = rng.uniform(1350, 1750)
    rg = glide_modes(0.5, [f, f * 2.76, f * 5.40, f * 1.004], [0.45, 0.3, 0.18, 0.45], [1, 0.45, 0.25, 0.6], rng, 0.965)
    x = F.place(x, lay(rg), rng.uniform(0.003, 0.006), -14)
    if sub:
        x = F.mix((x, 0), (lay(V.thump(rng, 110, 45, 0.05)), -8))
    return x, 0.7


def laser_short(g, rng, sub=True):
    """Green short gun: a chopped burst from one strike, each pulse its own doubled micro-chirp, each sinking lower and
    2.5 dB quieter than the one before (pulses matched by energy first, so the steps are what is heard)."""
    count = int(rng.integers(3, 6))
    gap = rng.uniform(0.026, 0.036)
    T = count * gap + 0.08
    fhi, flo = 7000 * rng.uniform(0.9, 1.1), 700 * rng.uniform(0.85, 1.15)
    step = rng.uniform(0.05, 0.08)
    exc = strike(g, rng)
    x = np.zeros(F.n_of(T))
    for k in range(count):
        Dk = rng.uniform(0.025, 0.04)
        fl = flo * (1 - step) ** k
        p = F.mix((ring(exc, disperse(Dk, fhi, fl, eq=0.2, rng=rng, fall_db=6)), 0),
                  (ring(exc, disperse(Dk * (1 + rng.uniform(0.015, 0.03)), fhi, fl, eq=0.2, rng=rng, fall_db=6)), -2))
        keep = gap * 0.62 if k < count - 1 else T - k * gap  # gate_pulses' duty, as forge_v012 had it
        p = p * F.gate_pulses(len(p), [0.0], [keep], 0.0005, 0.008)
        p = p / (np.sqrt(np.mean(p[:F.n_of(keep)] ** 2)) + 1e-12) * 0.15
        x = F.place(x, p, k * gap, -2.5 * k)
    x = under(x, report(g, rng, V.NEAR_SHOTS[:3], 0.03, 200, -3, 1.5), -4)
    return x, T


# ==== bolt hits ==============================================================================================================

def bolt_hit_iron(g, rng, sub=True):
    """A bolt on iron: the clank (its lowest lows cut, it fires en masse), a short dispersive ping (a ricochet-like
    fall), sparks and a zap."""
    D, fhi, flo = rng.uniform(0.02, 0.04), 4000 * rng.uniform(0.9, 1.1), 800 * rng.uniform(0.85, 1.15)
    exc = strike(g, rng)
    ping = F.mix((ring(exc, disperse(D, fhi, flo, eq=0.2, rng=rng, fall_db=6)), 0),
                 (ring(exc, disperse(D * 0.5, fhi, flo, rng=rng, fall_db=6)), -9))
    clank = F.event(use(g, V.METAL[rng.integers(len(V.METAL))]), 0, 0.25)
    clank = F.filt(clank, "highpass", 200, 4)
    clank = clank * F.env_points(len(clank), [(0, 0), (0.25, -30)])  # dies away, no cut at its end
    T = 0.35
    n = F.n_of(T)
    sparks = F.filt(F.crackle(T, rng, F.curve(n, [(0, 2500), (0.5, 300), (1, 5)]), decay_ms=0.12), "highpass", 4000, 2)
    zap = F.svf(F.noise(0.08, rng), F.curve(F.n_of(0.08), [(0, 7000), (1, 2500)]), q=5) * F.env_exp(F.n_of(0.08), 0.0005, 0.08)
    x = F.mix((lay(clank), -6), (lay(sparks), -12), (lay(zap), -10))
    return F.place(x, lay(ping), rng.uniform(0.001, 0.004), -5), 0.4


def bolt_hit_flesh(g, rng, sub=True):
    """Today's flesh hit (forge_v012's recipe), trimmed for mass fire: 0.6 s to 0.35 s (Part B(4)); its sine thump's
    lowest part cut (100 Hz), so many hits at once don't pile up sub-bass."""
    return F.filt(V.bolt_hit_flesh(g, rng), "highpass", 100, 4), 0.35


def bolt_hit_ground(g, rng, sub=True):
    """Today's ground hit (forge_v012's recipe), trimmed for mass fire: 0.7 s to 0.35 s (Part B(4)); its sine thump's
    lowest part cut (100 Hz; it held up to 88% of a take's energy under 100 Hz), so many hits at once don't pile up."""
    return F.filt(V.bolt_hit_ground(g, rng), "highpass", 100, 4), 0.35


# ==== the table ==============================================================================================================
# group: (recipe, near takes, level ref, room (ir, wet dB), far (takes, metres, far ref, far cap s) or None, checks)
# checks: "fall" = loud at the top (and a front edge) and the chirp falling; "front" = loud at the top only. All of
# them: not too like an earlier take of the group.
ROOM_TIGHT = dict(t60=0.45, ground_ms=3.0, far_echoes=((0.22, -18),), bright=0.4, size=0.9)
ROOM_MARK = dict(t60=0.8, ground_ms=4.0, far_echoes=((0.3, -14),), bright=0.3, size=1.3)
TABLE = {
    "laser_pistol": (laser_pistol, 6, "shot_9mm_near", (ROOM_TIGHT, -16), (5, 200, "shot_9mm_far", 0.8), "fall"),
    "laser_rifle": (laser_rifle, 10, "shot_rifle_near", (ROOM_TIGHT, -15), (5, 260, "shot_rifle_far", 0.8), "fall"),
    "laser_gun": (laser_gun, 10, "shot_mg_auto", (ROOM_TIGHT, -18), (5, 300, "shot_mg_far", 0.45), "fall"),
    "laser_marksman": (laser_marksman, 6, "shot_3006_near", (ROOM_MARK, -14), (5, 350, "shot_3006_far", 0.9), "fall"),
    "laser_short": (laser_short, 6, "shot_762x39_near", (ROOM_TIGHT, -15), (5, 220, "shot_762x39_far", 0.5), "front"),
    "bolt_hit_iron": (bolt_hit_iron, 6, "hit_shell", (V.ROOM_SMALL, -16), None, "front"),
    "bolt_hit_flesh": (bolt_hit_flesh, 6, "hit_body_pick", (V.ROOM_SMALL, -20), None, "front"),
    "bolt_hit_ground": (bolt_hit_ground, 6, "debris_dirt", (V.ROOM_SMALL, -18), None, "front"),
}
# The most the limiter may take off a take's peak (dB) to reach its reference loudness: hits are short and spiky (a
# 0.35 s hit against today's 0.6-0.7 s ones on a 400 ms meter), so they may be squashed a little more.
SQUASH = {"bolt_hit_iron": 6.0, "bolt_hit_flesh": 6.0, "bolt_hit_ground": 6.0}
TRIES = 24
PEAK_BY = 0.025      # a take's loudest 5 ms must come within this of its start
CREST_LEAST = 13.0   # peak over loudness (dB): a front edge, so punch doesn't vary take to take
ALIKE_MOST = 0.6     # highest normalised cross-correlation with any earlier take of the group


def far_take(x, rng, metres, longest):
    """A far take (forge's distance(), scaled to a shorter length): air takes the highs, the ground the lowest lows,
    the front softens, the field rings, far ground sends echoes back inside the take; then the 400-800 Hz the
    lingering chirp ends pile into is dipped 6 dB, so mass fire doesn't turn to a low-mid bed."""
    lp = float(np.clip(9000 * (60 / max(metres, 60)) ** 0.7, 1400, 9000))
    s = longest / 1.0
    y = F.filt(F.filt(x, "lowpass", lp, 2), "highpass", 160, 2)
    y = F.room(y, rng, wet_db=-6, t60=min(1.2, longest * 1.3), ground_ms=1.0,
               far_echoes=((0.3 * s, -10), (0.7 * s, -14)), bright=0.1, size=2.5)
    y = dip(F.filt(y, "highpass", 120, 2), 600, -6, 0.7)
    return F.fade(y[:F.n_of(longest)], 0.0005, longest * 0.4)


def fair_level(xs, target, loop=False, squash_most=3.0):
    """Level takes alike: all to one loudness, each gain raised again by what the limiter took back (F.level alone left
    peaky takes up to 2 LU short, so a group's takes spread). The limiter may take at most squash_most dB off any peak:
    where target needs more (short, peaky hits measured on a 400 ms meter), the whole group goes to the loudest level
    every take reaches within that. Returns the takes and the loudness they got."""
    def at(x, g):
        y = F.limit(x * F.db(g))
        return y, F.loudness(y, loop)
    reach = target
    for x in xs:
        g = F.CEILING_DB + squash_most - F.peak_db(x)
        reach = min(reach, at(x, g)[1])
    out = []
    for x in xs:
        g = reach - F.loudness(x, loop)
        for _ in range(8):
            y, got = at(x, g)
            if abs(got - reach) < 0.05:
                break
            g += reach - got
        out.append(y)
    return out, reach


def env5(x):
    n = F.n_of(0.005)
    k = len(x) // n
    return np.sqrt((x[:k * n].reshape(k, n) ** 2).mean(1) + 1e-20)


def band_share(x, lo, hi):
    s = np.abs(np.fft.rfft(x)) ** 2
    f = np.fft.rfftfreq(len(x), 1 / R)
    return float(s[(f >= lo) & (f < hi)].sum() / (s.sum() + 1e-20))


def alike(a, b):
    c = signal.fftconvolve(a, b[::-1])
    return float(np.max(np.abs(c)) / np.sqrt((a * a).sum() * (b * b).sum() + 1e-20))


def take_facts(x, T):
    """Peak time (s from the start), crest (dB), centroid of the front 25 ms and of 35-70% of the take (Hz)."""
    e = env5(x)
    on = int(np.argmax(e > e.max() * 0.05))
    return ((int(np.argmax(e)) - on) * 0.005, F.peak_db(x) - F.loudness(x),
            V.centroid(x[:F.n_of(0.025)]), V.centroid(x[F.n_of(T * 0.35):F.n_of(T * 0.7)]))


def faults(x, T, checks, earlier):
    pk, crest, c_front, c_late = take_facts(x, T)
    out = []
    if pk > PEAK_BY:
        out.append(f"loudest at {pk * 1000:.0f} ms")
    if crest < CREST_LEAST:
        out.append(f"crest {crest:.1f} dB")
    if checks == "fall" and not c_front > 1.3 * c_late:
        out.append(f"no fall ({c_front:.0f} -> {c_late:.0f} Hz)")
    worst = max((alike(x, y) for y in earlier), default=0.0)
    if worst > ALIKE_MOST:
        out.append(f"alike {worst:.2f}")
    return out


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
    for group, (recipe, takes, ref, rm, far, checks) in TABLE.items():
        if only and group not in only:
            continue
        target = V.reference(repo, ref, False)
        near, far_takes, info, seeds, raws = [], [], [], [], []
        for k in range(takes):
            why = []
            for j in range(TRIES):
                seed = ("v014", group, k) if j == 0 else ("v014", group, k, j)
                BODY_LU.clear()
                x, T = recipe(group, F.rng_for(*seed))
                x = F.room(x, F.rng_for("room", group, k), wet_db=rm[1], **rm[0])
                raw = F.trim_tail(cap(F.filt(x, "highpass", 28, 2), T))
                bad = faults(raw, T, checks, raws)  # on the take before levelling: the limiter can't hide a late peak
                if not bad:
                    break
                why.append(f"try {j}: " + ", ".join(bad))
            else:
                raise SystemExit(f"{group} take {k}: no seed passed the checks\n  " + "\n  ".join(why))
            raws.append(raw)
            seeds.append(seed)
            pk, crest, cf, cl = take_facts(raw, T)
            info.append(dict(cap=T, tries=j + 1, peak_ms=pk * 1000, crest=crest, fall=f"{cf:.0f}>{cl:.0f}",
                             body=(BODY_LU[0] if BODY_LU else float("nan")), mid=band_share(raw, 300, 1000)))
        near, reach = fair_level(raws, target, squash_most=SQUASH.get(group, 3.0))
        if reach < target - 0.05:
            print(f"{group}: levelled to {reach:.1f} LUFS, {target - reach:.1f} LU under today's {ref} (more would "
                  f"squash a peak by over {SQUASH.get(group, 3.0):.0f} dB)", flush=True)
        if far:
            fn, metres, fref, flong = far
            ftarget = V.reference(repo, fref, False)
            for k in range(fn):
                dry, _ = recipe(group, F.rng_for(*seeds[k]), sub=False)  # the same take, without its sub
                x = far_take(dry, F.rng_for("far", group, k), metres * (1 + 0.15 * k), flong)
                far_takes.append(F.trim_tail(x))
            far_takes, _ = fair_level(far_takes, ftarget)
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
                i = (dict(cap=far[3], tries=1, peak_ms=float("nan"), crest=F.peak_db(x) - F.loudness(x), fall="",
                          body=float("nan"), mid=band_share(x, 300, 1000)) if is_far else info[k])
                rows.append((name, fn_, F.loudness(x), F.peak_db(x), len(x) / R, V.centroid(x), i))
                reel = np.concatenate([reel, x, np.zeros(F.n_of(0.5))])
            F.write_wav(os.path.join(OUT, name + ".wav"), F.limit(reel))
            sets[name] = group_takes
        tries = sum(i["tries"] - 1 for i in info)
        print(f"{group}: {len(near)} near ({tries} redrawn), {len(far_takes)} far, target {target:.1f} LUFS ({ref})", flush=True)
    return rows, sets


# ==== mass fire ==============================================================================================================
# How the game plays them (src/Dirtside/Audio/Spatial.cs, Mixer.cs, data/audio.json): -6 dB a doubling past the sound's
# reference distance, a low-pass that closes with distance, near crossfading to far between 35 and 140 m, at most 6
# voices of one laser (the quietest left gives way to a louder newcomer, else the newcomer doesn't play), and the same
# sound again within 0.12 s and within max(4 m, 8% of the distance) joins the voice already playing (louder, up to 6 dB).
# Fire timing from data/battle/weapons.json as BattleSim.Men.cs uses it.
WEAPON = {"laser_rifle": "rifle", "laser_gun": "gun", "laser_marksman": "marksman", "laser_short": "shortgun"}
SCENES = {"rifle": [("laser_rifle", 30)], "gun": [("laser_gun", 30)],
          "squad": [("laser_rifle", 20), ("laser_marksman", 4), ("laser_short", 6)]}
MASS_SECONDS, MASS_LUFS = 5.0, -18.0
NEAR_END, FAR_FULL, SPEED = 35.0, 140.0, 343.0


def far_weight(m):
    t = float(np.clip((m - NEAR_END) / (FAR_FULL - NEAR_END), 0, 1))
    return t * t * (3 - 2 * t)


def cutoff_hz(m):
    return float(np.clip(20000 * np.exp(-max(m - 15, 0) / 260), 700, 20000))


def scene_events(repo, name):
    """Who fires when and from where, which take (as a fraction), pitch and level jitter: fixed by the scene's seed, so
    the new and the current takes play the exact same battle."""
    guns = json.load(open(os.path.join(repo, "data/battle/weapons.json"), encoding="utf-8"))
    rng = F.rng_for("mass", name)
    shooters = []
    for w, c in SCENES[name]:
        shooters += [w] * c
    shooters = [shooters[i] for i in rng.permutation(len(shooters))]
    dist = np.sort(np.concatenate([rng.uniform(8, 25, 3), rng.uniform(60, 350, len(shooters) - 3)]))
    ang = rng.uniform(0, 2 * np.pi, len(shooters))
    pos = np.stack([dist * np.cos(ang), dist * np.sin(ang)], 1)
    ev = []
    for s, w in enumerate(shooters):
        wd = guns[WEAPON[w]]
        shots, burst, pause = wd["shots"], int(wd["burst"]), wd["pause"]
        t = rng.uniform(0, 1 / shots + pause)
        while t < MASS_SECONDS:
            for _ in range(burst):
                if t >= MASS_SECONDS:
                    break
                ev.append((t + dist[s] / SPEED, w, s, rng.random(), rng.uniform(-1, 1), rng.uniform(-2, 2)))
                t += 1 / shots
            t += ((1 / shots + pause) * rng.uniform(0.7, 1.5) * (0.7 if dist[s] < 30 else 1.2) - 1 / shots if burst == 1
                  else pause * rng.uniform(0.6, 1.6))
    ev.sort(key=lambda e: e[0])
    return ev, dist, pos


def current_sets(repo):
    """Today's game takes for each laser, by the names data/audio.json gives them."""
    data = json.load(open(os.path.join(repo, "data/audio.json"), encoding="utf-8"))
    sets = {}
    for w in WEAPON:
        e = data["sounds"][w]
        for tag, grp in (("", e["takes"]), ("_far", e.get("far"))):
            files = []
            k = 0
            while grp and os.path.exists(os.path.join(repo, "assets/audio", f"{grp}__{k}.wav")):
                fmt, b = F.read_wav(os.path.join(repo, "assets/audio", f"{grp}__{k}.wav"))
                files.append(np.frombuffer(b, dtype="<i2").astype(np.float64) / 32768.0)
                k += 1
            sets[w + tag] = files
    return sets


def mass(repo, ev, dist, pos, sets):
    defs = json.load(open(os.path.join(repo, "data/audio.json"), encoding="utf-8"))["sounds"]
    voices = []  # [start, end, weapon, shooter, gain, merged, near take, far take, pitch]
    dropped = merged = 0
    for t, w, s, u, semis, jit in ev:
        d = float(dist[s])
        gain = F.db(defs[w]["db"] + jit) * min(1.0, defs[w]["ref"] / d)
        reach = max(4.0, 0.08 * d)
        best = None
        for v in voices:
            if v[2] == w and t - v[0] <= 0.12 and v[1] > t and np.linalg.norm(pos[v[3]] - pos[s]) <= reach:
                if best is None or np.linalg.norm(pos[v[3]] - pos[s]) < np.linalg.norm(pos[best[3]] - pos[s]):
                    best = v
        if best is not None:
            was = min(6.0, 10 * np.log10(1 + best[5]))
            best[5] += 1
            best[4] *= F.db(min(6.0, 10 * np.log10(1 + best[5])) - was)
            merged += 1
            continue
        xn = sets[w][int(u * len(sets[w]))]
        xf = sets[w + "_far"][int(u * len(sets[w + "_far"]))]
        length = max(len(xn), len(xf)) / R
        live = [v for v in voices if v[2] == w and v[0] <= t < v[1]]
        if len(live) >= defs[w]["max"]:
            left = [v[4] * max(0.0, 1 - (t - v[0]) / (v[1] - v[0])) for v in live]
            i = int(np.argmin(left))
            if left[i] >= gain:
                dropped += 1
                continue
            live[i][1] = t
        voices.append([t, t + length, w, s, gain, 0, xn, xf, semis])
    out = np.zeros(F.n_of(MASS_SECONDS + 2.5))
    for start, end, w, s, gain, _, xn, xf, semis in voices:
        d = float(dist[s])
        fw = far_weight(d)
        x = np.zeros(max(len(xn), len(xf)))
        x[:len(xn)] += xn * (1 - fw)
        x[:len(xf)] += xf * fw
        x = F.pitch(x, semis)
        if cutoff_hz(d) < 19000:
            x = F.filt(x, "lowpass", cutoff_hz(d), 2)
        n = min(len(x), F.n_of(end - start))
        x = x[:n].copy()
        r = min(n, F.n_of(0.005))
        x[n - r:] *= np.linspace(1, 0, r)
        out = F.place(out, x, start, 20 * np.log10(gain))
    out = out[:F.n_of(MASS_SECONDS + 1.0)]
    out = F.fade(out, 0.0, 0.5)
    return out, F.loudness(out, loop=True), len(voices), merged, dropped


def render_mass(repo, new_sets):
    now_sets = current_sets(repo)
    rows = []
    for name in SCENES:
        ev, dist, pos = scene_events(repo, name)
        made = []
        for tag, sets in (("new", new_sets), ("now", now_sets)):
            if any(w not in sets or not sets[w] or not sets[w + "_far"] for w, _ in SCENES[name]):
                print(f"mass_{name}_{tag}: skipped (takes missing)", flush=True)
                continue
            made.append((tag,) + mass(repo, ev, dist, pos, sets))
        levelled, _ = fair_level([m[1] for m in made], MASS_LUFS, loop=True)
        for (tag, _, raw, played, merged, dropped), x in zip(made, levelled):
            fn = f"mass_{name}_{tag}.wav"
            F.write_wav(os.path.join(OUT, fn), x, F.rng_for("dither", fn))
            rows.append((fn, len(ev), played, merged, dropped, raw, F.loudness(x, loop=True), F.peak_db(x), V.centroid(x),
                         band_share(x, 0, 100), band_share(x, 300, 1000), band_share(x, 1000, 4000)))
            print(f"{fn}: {len(ev)} shots ({played} voices, {merged} joined, {dropped} not played), "
                  f"before levelling {raw:.1f} LUFS", flush=True)
    with open(os.path.join(OUT, "mass.tsv"), "w", newline="\n") as f:
        f.write("file\tshots\tvoices\tjoined\tnot_played\tloudness_before_lufs\tloudness_lufs\tpeak_db\tcentroid_hz"
                "\tshare_under_100hz\tshare_300_1k\tshare_1k_4k\n")
        for r in rows:
            f.write(f"{r[0]}\t{r[1]}\t{r[2]}\t{r[3]}\t{r[4]}\t{r[5]:.1f}\t{r[6]:.1f}\t{r[7]:.1f}\t{r[8]:.0f}"
                    f"\t{r[9]:.3f}\t{r[10]:.3f}\t{r[11]:.3f}\n")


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
    over = [f"{r[1]} {r[4]:.3f}s > {r[6]['cap']:.3f}s" for r in rows if r[4] > r[6]["cap"] + 0.001]
    if over:
        raise SystemExit("over their length cap: " + ", ".join(over))
    if not only:
        with open(os.path.join(OUT, "levels.tsv"), "w", newline="\n") as f:
            f.write("group\tfile\tloudness_lufs\tpeak_db\tseconds\tcentroid_hz\tcap_s\tpeak_at_ms\tcrest_db"
                    "\tcentroid_fall_hz\tbody_vs_chirp_lu\tshare_300_1k\ttries\n")
            for r in rows:
                i = r[6]
                f.write(f"{r[0]}\t{r[1]}\t{r[2]:.1f}\t{r[3]:.1f}\t{r[4]:.3f}\t{r[5]:.0f}\t{i['cap']:.2f}\t{i['peak_ms']:.0f}"
                        f"\t{i['crest']:.1f}\t{i['fall']}\t{i['body']:.0f}\t{i['mid']:.2f}\t{i['tries']}\n")
    for g, D, hi, lo in (("laser_pistol", 0.08, 9500, 900), ("laser_rifle", 0.15, 8500, 450), ("laser_gun", 0.057, 5000, 220),
                         ("laser_marksman", 0.285, 11000, 300), ("laser_short", 0.032, 7000, 700), ("bolt_hit_iron", 0.03, 4000, 800)):
        print(f"chirp {g}: strongest Hz at 10/30/60/90% of D = " + ", ".join(f"{v:.0f}" for v in chirp_fall(D, hi, lo)))
    if "--no-mass" not in sys.argv and not only:
        render_mass(repo, sets)
    print(f"{len(rows)} takes written to {OUT}, all mono 48 kHz 16-bit PCM", flush=True)


if __name__ == "__main__":
    main()
