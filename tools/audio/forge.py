"""The sound forge (v0.1.2): a small layered sound-design engine for Dirtside's takes.

Why it exists: the Build 4-5 pipeline (make_takes.py) only cut, pitched, faded and stacked recordings, and judged level by
peak alone. The forge builds each take from layers the way a sound designer would:
  - a TRANSIENT (the first few milliseconds that say "what hit what"),
  - a BODY (the tone or texture that says "what it is"),
  - a TAIL (what rings or hisses on after),
  - a ROOM (the place: a field with the ground close under it, by convolution with a made impulse response),
  - a DISTANCE (far takes: air takes the highs, the room gets bigger, echoes come back off far ground).
Layers come from synthesis (oscillators with pitch curves, FM, noise colours, a swept resonant filter, struck-metal
modes, granular clouds) and from the CC0 recordings already on this PC (nothing is downloaded). Every take is varied by
its own seeded random numbers, so a group's takes differ but the same command makes the same files.

Level: each group is matched by LOUDNESS (ITU-R BS.1770 K-weighted, max momentary for one-shots, mean for loops) to an
existing game group that plays at the same level in data/audio.json, then held under -1 dBFS by a look-ahead limiter.
Files: mono, 48 kHz, 16-bit PCM WAV with triangular dither: the format every take in assets/audio already has.

Only numpy and scipy (both already installed) and ffmpeg (to read the recordings). Nothing is played aloud.
"""
import os
import struct
import subprocess
import zlib

import numpy as np
from scipy import signal
from scipy.ndimage import minimum_filter1d

R = 48000
CEILING_DB = -1.0

FREESOUND = "C:/Users/Comrade Worldpeace/Desktop/AI STUFF/Sounds/Freesound"
PACKS = "E:/Dirtside-data/audio"

_cache = {}


# ---- basics ------------------------------------------------------------------------------------------------------------

def n_of(seconds):
    return max(1, int(round(seconds * R)))


def t_of(n):
    return np.arange(n) / R


def db(x):
    return 10 ** (x / 20.0)


def rng_for(*keys):
    """Seeded random numbers for one take: the same group and take number always give the same numbers."""
    return np.random.default_rng(zlib.crc32("/".join(str(k) for k in keys).encode()))


def silence(seconds):
    return np.zeros(n_of(seconds))


def place(bed, x, at, gain_db=0.0):
    """Mix x into bed starting at `at` seconds (the bed grows if needed). Returns the bed."""
    i = n_of(at) if at > 0 else 0
    end = i + len(x)
    if end > len(bed):
        bed = np.concatenate([bed, np.zeros(end - len(bed))])
    bed[i:end] += x * db(gain_db)
    return bed


def mix(*parts):
    """Sum (signal, gain dB) pairs of any lengths, aligned at the start."""
    n = max(len(p[0]) for p in parts)
    out = np.zeros(n)
    for x, g in parts:
        out[:len(x)] += x * db(g)
    return out


def peak_norm(x, to_db=0.0):
    p = np.max(np.abs(x)) if len(x) else 0
    return x if p == 0 else x * (db(to_db) / p)


# ---- recordings (CC0, on this PC) --------------------------------------------------------------------------------------

def _path(key):
    """A Freesound id ("192146"), or a path under E:/Dirtside-data/audio ("raw_kenney_scifi/Audio/x.ogg")."""
    if key.isdigit():
        for root, _, files in os.walk(FREESOUND):
            for f in files:
                if f.startswith(key + "__"):
                    return os.path.join(root, f)
        raise FileNotFoundError(f"Freesound recording {key} is not in {FREESOUND}")
    return os.path.join(PACKS, key)


def recording(key):
    if key not in _cache:
        out = subprocess.run(["ffmpeg", "-v", "error", "-i", _path(key), "-ac", "1", "-ar", str(R), "-f", "f32le", "-"],
                             capture_output=True, check=True).stdout
        x = np.frombuffer(out, dtype=np.float32).astype(np.float64)
        _cache[key] = x - np.mean(x)
    return _cache[key]


def cut(key, start, length, fin=0.002, fout=0.02):
    x = recording(key)
    i = n_of(start)
    y = x[i:i + n_of(length)].copy()
    return fade(y, fin, fout)


def onsets(x, gap=0.08, rel_db=-24):
    """Start times (s) of separate events in a recording: the envelope crossing rel_db under its loudest point."""
    env = np.abs(signal.hilbert(x)) if len(x) < 4 * R * 60 else np.abs(x)
    env = signal.sosfilt(signal.butter(2, 40, fs=R, output="sos"), env)
    th = np.max(env) * db(rel_db)
    above = env > th
    starts, last = [], -1e9
    for i in np.flatnonzero(above[1:] & ~above[:-1]) + 1:
        if (i - last) / R > gap:
            starts.append(i / R)
        last = i
    return starts


def event(key, k, length, gap=0.08, pre=0.004):
    """The k-th separate event of a recording (wrapping round), `length` seconds long."""
    ons = onsets(recording(key), gap) or [0.0]
    return cut(key, max(0.0, ons[k % len(ons)] - pre), length)


# ---- generators --------------------------------------------------------------------------------------------------------

def curve(n, points, kind="exp"):
    """A value curve over n samples through (time fraction, value) points; 'exp' moves geometrically (for pitches)."""
    xs = np.array([p[0] for p in points]) * (n - 1)
    ys = np.array([p[1] for p in points], dtype=float)
    i = np.arange(n)
    if kind == "exp":
        return np.exp(np.interp(i, xs, np.log(np.maximum(ys, 1e-9))))
    return np.interp(i, xs, ys)


def osc(freq, shape="sine", phase=0.0):
    """An oscillator following a frequency array (Hz). Shapes: sine, saw, square, tri (band-limited by soft folding)."""
    ph = 2 * np.pi * np.cumsum(freq) / R + phase
    if shape == "sine":
        return np.sin(ph)
    if shape == "saw":  # a few harmonics, falling 1/k, kept under Nyquist
        out = np.zeros(len(freq))
        for k in range(1, 24):
            out += np.where(freq * k < R * 0.45, np.sin(k * ph) / k, 0.0)
        return out * 0.6
    if shape == "square":
        out = np.zeros(len(freq))
        for k in range(1, 24, 2):
            out += np.where(freq * k < R * 0.45, np.sin(k * ph) / k, 0.0)
        return out * 0.9
    if shape == "tri":
        out = np.zeros(len(freq))
        for j, k in enumerate(range(1, 16, 2)):
            out += np.where(freq * k < R * 0.45, (-1) ** j * np.sin(k * ph) / (k * k), 0.0)
        return out * 0.8
    raise ValueError(shape)


def fm(carrier, ratio, index):
    """Two-operator FM: a carrier frequency array, the modulator at carrier*ratio, an index array or number."""
    mod = np.sin(2 * np.pi * np.cumsum(carrier * ratio) / R)
    return np.sin(2 * np.pi * np.cumsum(carrier) / R + index * mod)


def noise(seconds, rng, colour="white"):
    n = n_of(seconds)
    w = rng.standard_normal(n)
    if colour == "white":
        return w * 0.3
    if colour == "pink":  # Paul Kellet's filter
        b = [0.049922035, -0.095993537, 0.050612699, -0.004408786]
        a = [1, -2.494956002, 2.017265875, -0.522189400]
        return signal.lfilter(b, a, w) * 3.0
    if colour == "brown":
        x = np.cumsum(w)
        x = signal.sosfilt(signal.butter(1, 20, "highpass", fs=R, output="sos"), x)
        return x / (np.max(np.abs(x)) + 1e-9) * 0.5
    raise ValueError(colour)


def crackle(seconds, rng, rate, sharp=True, decay_ms=0.6):
    """Sparse random clicks, `rate` an array or number of clicks per second: sparks, frying, grit."""
    n = n_of(seconds)
    rate = np.broadcast_to(np.asarray(rate, dtype=float), (n,))
    hits = rng.random(n) < rate / R
    x = np.zeros(n)
    x[hits] = rng.uniform(0.3, 1.0, hits.sum()) * rng.choice([-1, 1], hits.sum())
    k = np.exp(-np.arange(n_of(decay_ms / 1000 * 6)) / (decay_ms / 1000 * R))
    if sharp:
        k = k * np.sin(np.linspace(0, np.pi * 3, len(k)))
    return signal.fftconvolve(x, k)[:n]


def modes(seconds, freqs, decays, amps, rng=None, detune=0.0):
    """Struck resonances (metal, springs, wire): damped sines. decays are seconds to fall 60 dB."""
    n = n_of(seconds)
    t = t_of(n)
    out = np.zeros(n)
    for f, d, a in zip(freqs, decays, amps):
        if rng is not None and detune:
            f *= 1 + rng.uniform(-detune, detune)
        if f >= R * 0.45:
            continue
        ph = rng.uniform(0, 2 * np.pi) if rng is not None else 0.0
        out += a * np.exp(-6.91 * t / d) * np.sin(2 * np.pi * f * t + ph)
    return out


def grains(src, seconds, rng, density, length=(0.02, 0.08), semis=(0.0, 0.0), gain_db=(-12, 0)):
    """A granular cloud from a recording: `density` grains a second (number or curve), each a windowed piece."""
    n = n_of(seconds)
    out = np.zeros(n + n_of(length[1]) + 1)
    dens = np.broadcast_to(np.asarray(density, dtype=float), (n,))
    i = 0
    while i < n:
        d = max(dens[i], 0.1)
        i += max(1, int(rng.exponential(R / d)))
        if i >= n:
            break
        L = n_of(rng.uniform(*length))
        s = rng.integers(0, max(1, len(src) - L * 2))
        g = src[s:s + L * 2]
        st = rng.uniform(*semis)
        if st:
            g = signal.resample(g, max(8, int(len(g) / 2 ** (st / 12))))
        g = g[:L]
        g = g * np.hanning(len(g)) * db(rng.uniform(*gain_db))
        out[i:i + len(g)] += g
    return out[:n]


# ---- shaping -----------------------------------------------------------------------------------------------------------

def env_exp(n, attack, decay60):
    """Linear attack (s), then exponential fall reaching -60 dB at decay60 (s)."""
    t = t_of(n)
    a = np.clip(t / max(attack, 1e-5), 0, 1)
    return a * np.exp(-6.91 * np.maximum(t - attack, 0) / max(decay60, 1e-4))


def env_points(n, points):
    """A level curve through (seconds, dB) points; -inf-ish below -90."""
    xs = np.array([p[0] for p in points]) * R
    ys = np.array([p[1] for p in points], dtype=float)
    return db(np.interp(np.arange(n), xs, ys))


def shape(x, e):
    return x[:len(e)] * e[:len(x)]


def fade(x, fin=0.002, fout=0.02):
    x = x.copy()
    a, b = min(len(x), n_of(fin)), min(len(x), n_of(fout))
    if a > 1:
        x[:a] *= np.linspace(0, 1, a)
    if b > 1:
        x[-b:] *= np.linspace(1, 0, b) ** 2
    return x


def filt(x, kind, hz, order=2):
    """Butterworth: lowpass, highpass (hz a number) or bandpass/bandstop (hz a pair)."""
    hz = np.clip(hz, 10, R * 0.49)
    sos = signal.butter(order, hz, kind, fs=R, output="sos")
    return signal.sosfilt(sos, x)


def svf(x, cutoff, q=0.7, mode="band"):
    """A resonant state-variable filter whose cutoff (Hz, number or array) moves: sweeps, wahs, whistles.
    Topology-preserving transform form, stable at any speed of sweep."""
    n = len(x)
    fc = np.clip(np.broadcast_to(np.asarray(cutoff, dtype=float), (n,)), 20, R * 0.45)
    g = np.tan(np.pi * fc / R)
    k = 1.0 / q
    a1 = 1 / (1 + g * (g + k))
    a2 = g * a1
    a3 = g * a2
    ic1 = ic2 = 0.0
    lo = np.empty(n)
    bp = np.empty(n)
    hi = np.empty(n)
    for i in range(n):
        v3 = x[i] - ic2
        v1 = a1[i] * ic1 + a2[i] * v3
        v2 = ic2 + a2[i] * ic1 + a3[i] * v3
        ic1 = 2 * v1 - ic1
        ic2 = 2 * v2 - ic2
        lo[i] = v2
        bp[i] = v1
        hi[i] = x[i] - k * v1 - v2
    return {"low": lo, "band": bp, "high": hi, "peak": lo - hi}[mode]


def drive(x, amount):
    """Saturation (tanh), level kept: glues layers and gives a hard edge."""
    if amount <= 0:
        return x
    p = np.max(np.abs(x)) + 1e-12
    return np.tanh(x / p * amount) / np.tanh(amount) * p


def pitch(x, semis):
    """Tape-style pitch change (length changes with it)."""
    if abs(semis) < 1e-6:
        return x
    return signal.resample(x, max(8, int(len(x) / 2 ** (semis / 12))))


def am(x, hz, depth, rng=None, wobble=0.0):
    t = t_of(len(x))
    ph = rng.uniform(0, 2 * np.pi) if rng is not None else 0
    f = hz * (1 + wobble * np.sin(2 * np.pi * 0.7 * t + ph))
    mod = 1 - depth * (0.5 + 0.5 * np.sin(2 * np.pi * np.cumsum(f) / R + ph))
    return x * mod


def gate_pulses(n, starts, lengths, attack=0.002, release=0.01):
    """A chopper: 1 inside each pulse (seconds), 0 between, with short ramps."""
    g = np.zeros(n)
    for s, L in zip(starts, lengths):
        e = env_points(n_of(L + release), [(0, -90), (attack, 0), (L, 0), (L + release, -90)])
        i = n_of(s)
        j = min(n, i + len(e))
        if i < n:
            g[i:j] = np.maximum(g[i:j], e[:j - i])
    return g


# ---- places: room, distance ---------------------------------------------------------------------------------------------

def impulse(rng, t60=0.9, ground_ms=4.0, far_echoes=(), bright=0.5, size=1.0):
    """An open-field impulse response: the direct sound, the ground bounce, sparse early reflections, far echoes off
    rises (seconds, dB), then a diffuse tail whose highs die faster than its lows."""
    L = n_of(t60 * 1.3 + (max([e[0] for e in far_echoes]) if far_echoes else 0) + 0.1)
    h = np.zeros(L)
    h[0] = 1.0
    g = n_of(ground_ms / 1000)
    h[g] += -0.35  # the ground bounce, phase-flipped
    for _ in range(int(6 * size)):
        i = n_of(rng.uniform(0.008, 0.06) * size)
        if i < L:
            h[i] += rng.uniform(-0.25, 0.25)
    t = t_of(L)
    tail = np.zeros(L)
    w = rng.standard_normal(L)
    bands = [(None, 400, t60 * 0.8), (400, 2500, t60), (2500, None, t60 * (0.35 + 0.4 * bright))]
    for lo, hi, d in bands:
        if lo is None:
            b = filt(w, "lowpass", hi, 2)
        elif hi is None:
            b = filt(w, "highpass", lo, 2)
        else:
            b = filt(w, "bandpass", (lo, hi), 2)
        tail += b * np.exp(-6.91 * t / d)
    onset = env_points(L, [(0, -40), (0.012 * size, -12), (0.03 * size, 0), (L / R, 0)])
    h += tail * onset * 0.06
    for at, gdb in far_echoes:
        i = n_of(at)
        if i < L - 200:
            blur = filt(rng.standard_normal(n_of(0.12)), "lowpass", 800, 4) * np.hanning(n_of(0.12))  # far ground smears and dulls
            h[i:i + len(blur)] += blur[:L - i] * db(gdb) * 0.12
    return h


def room(x, rng, wet_db=-14, **ir):
    """Put a dry layer in the field: the direct sound and ground bounce at full level, the rest of the made impulse
    response (normalised to the dry sound's energy) wet_db under it."""
    h = impulse(rng, **ir)
    e = n_of(0.006)
    early, late = h[:e].copy(), h.copy()
    late[:e] = 0
    late /= np.sqrt(np.sum(late ** 2)) + 1e-12
    y = signal.fftconvolve(x, early)
    wet = filt(signal.fftconvolve(x, late), "highpass", 150, 2) * db(wet_db)  # open ground holds few lows
    out = np.zeros(max(len(y), len(wet)))
    out[:len(y)] += y
    out[:len(wet)] += wet
    return out


def distance(x, rng, metres=250, t60=1.2, echoes=((0.3, -10), (0.7, -14), (1.2, -18)), longest=1.6):
    """A far take: air takes the highs (more with distance), the ground soaks the lowest lows, the hard front softens,
    the field rings longer and far ground sends echoes back."""
    lp = float(np.clip(9000 * (60 / max(metres, 60)) ** 0.7, 1400, 9000))
    y = filt(x, "lowpass", lp, 2)
    y = filt(y, "highpass", 160, 2)
    y = room(y, rng, wet_db=-6, t60=t60, ground_ms=1.0, far_echoes=echoes, bright=0.1, size=2.5)
    y = filt(y, "highpass", 120, 2)
    return fade(y[:n_of(longest)], 0.0005, 0.4)


# ---- loops ---------------------------------------------------------------------------------------------------------------

def loopify(x, seconds, xfade=0.5):
    """A seamless loop `seconds` long: the material past the end is crossfaded (equal power) into the start."""
    L, X = n_of(seconds), n_of(xfade)
    if len(x) < L + X:
        raise ValueError("loopify: not enough material")
    out = x[:L].copy()
    a = np.sin(np.linspace(0, np.pi / 2, X))
    out[:X] = x[:X] * a + x[L:L + X] * np.cos(np.linspace(0, np.pi / 2, X))
    return out


# ---- loudness (ITU-R BS.1770, K-weighting at 48 kHz) --------------------------------------------------------------------

_K1 = ([1.53512485958697, -2.69169618940638, 1.19839281085285], [1.0, -1.69065929318241, 0.73248077421585])
_K2 = ([1.0, -2.0, 1.0], [1.0, -1.99004745483398, 0.99007225036621])


def _kpow(x):
    y = signal.lfilter(*_K1, x)
    y = signal.lfilter(*_K2, y)
    w, hop = n_of(0.4), n_of(0.1)
    y = np.concatenate([y, np.zeros(w)])
    sq = y * y
    c = np.concatenate([[0], np.cumsum(sq)])
    starts = np.arange(0, max(1, len(y) - w), hop)
    return (c[starts + w] - c[starts]) / w


def loudness(x, loop=False):
    """Max momentary loudness (LUFS) for a one-shot; the mean over the whole loop for a loop."""
    p = _kpow(x)
    v = np.mean(p) if loop else np.max(p)
    return -0.691 + 10 * np.log10(v + 1e-20)


def peak_db(x):
    return 20 * np.log10(np.max(np.abs(x)) + 1e-20)


def limit(x, ceiling_db=CEILING_DB, look=0.002):
    """Look-ahead limiter: the gain each sample needs, held over the look-ahead window and smoothed, never over."""
    c = db(ceiling_db)
    need = np.minimum(1.0, c / (np.abs(x) + 1e-12))
    L = max(3, n_of(look))
    g = minimum_filter1d(need, size=2 * L + 1, mode="nearest")
    k = np.ones(L) / L
    g = np.convolve(g, k, mode="same")
    y = x * g
    return np.clip(y, -c, c)


def level(x, target_lufs, loop=False):
    """Match loudness to target, then hold the peak under the ceiling (the limiter may take a little back)."""
    y = x * db(target_lufs - loudness(x, loop))
    return limit(y)


def trim_tail(x, floor_db=-66, keep=0.02):
    """Cut the silent end of a one-shot (and fade the last bit)."""
    e = np.abs(x)
    th = np.max(e) * db(floor_db)
    idx = np.flatnonzero(e > th)
    end = min(len(x), (idx[-1] if len(idx) else len(x)) + n_of(keep))
    return fade(x[:end], 0.0005, min(0.05, end / R / 4))


# ---- files ---------------------------------------------------------------------------------------------------------------

def write_wav(path, x, rng=None):
    """Mono 48 kHz 16-bit PCM with triangular dither (the game's format)."""
    rng = rng or np.random.default_rng(0)
    d = (rng.random(len(x)) - rng.random(len(x))) / 32768.0
    q = np.clip(np.round((x + d) * 32767), -32768, 32767).astype("<i2")
    data = q.tobytes()
    with open(path, "wb") as f:
        f.write(b"RIFF" + struct.pack("<I", 36 + len(data)) + b"WAVE")
        f.write(b"fmt " + struct.pack("<IHHIIHH", 16, 1, 1, R, R * 2, 2, 16))
        f.write(b"data" + struct.pack("<I", len(data)) + data)


def read_wav(path):
    b = open(path, "rb").read()
    if b[:4] != b"RIFF" or b[8:12] != b"WAVE":
        raise ValueError(f"{path}: not a RIFF/WAVE file")
    i, fmt, data = 12, None, None
    while i + 8 <= len(b):
        cid, size = b[i:i + 4], struct.unpack("<I", b[i + 4:i + 8])[0]
        if cid == b"fmt ":
            fmt = struct.unpack("<HHIIHH", b[i + 8:i + 24])
        elif cid == b"data":
            data = b[i + 8:i + 8 + size]
        i += 8 + size + (size & 1)
    return fmt, data


def check_format(path):
    """The game's format: PCM (1), mono, 48000 Hz, 16-bit, some samples. Returns a reason, or None when it is right."""
    try:
        fmt, data = read_wav(path)
    except (OSError, ValueError, struct.error) as e:
        return str(e)
    if fmt is None or data is None:
        return "no fmt or data chunk"
    tag, ch, rate, _, _, bits = fmt
    if (tag, ch, rate, bits) != (1, 1, R, 16):
        return f"format {tag}, {ch} channels, {rate} Hz, {bits}-bit (wanted PCM, mono, 48000 Hz, 16-bit)"
    if len(data) < 2 * 64:
        return "too short"
    return None
