"""Cut the v0.3.10 sounds out of their recordings, as tools/audio/takes_v0310.json says (docs: 16-sound-pipeline.md, section 5.2).

    python tools/audio/cut.py events NAME...     the bursts in a recording: when each begins, how long, how far over the quiet
    python tools/audio/cut.py make [GROUP...]    cut every candidate of these groups (all) into E:/Dirtside-data/v0310-sound/takes
    (check.py picks the ones that pass; place.py puts them into the repo)

A take is one recording, cut cleanly: hum under 30 Hz off, a steady hiss down by at most 8 dB, faded ends, one level for its whole group. At most one
layer, only where the recipe names it. Nothing here makes a sound of its own.
A source is written "G08-13@10.5": the tape's number (or the start of its name, or fs/NUMBER for Freesound, or model/NAME) and the seconds. By kind:
  shot  begins at the attack nearest that second        pass  its loudest moment is near that second
  span  from that second on (or "@a-b")                  loop  the steadiest stretch inside "@a-b", closed into a ring
After it, if needed: |st=-1.5 semitones (2 at most) |len=3 |lp=4000 |hp=200 |in=.5 |out=2 |at=.4 |+SOURCE@second:-8:1.5:1 one layer: dB under it, seconds in, seconds long
"""
import glob, json, os, sys
import numpy as np
from scipy.signal import butter, sosfiltfilt, sosfilt, resample_poly, stft, istft, lfilter
from scipy.ndimage import minimum_filter1d, uniform_filter1d
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from judge import ROOT, decode, quiet
SR = 48000; HERE = os.path.dirname(os.path.abspath(__file__)); RECIPE = HERE + "/takes_v0310.json"; TAKES = ROOT + "takes/"
LEVEL = dict(A=-12, B=-15, C=-20, D=-20, E=-22, F=-22)  # LUFS: the loudest 0.4 s, or for a loop the whole of it
PEAK = -1.5                                             # dB: true peak, a little under the check's -1 for what Ogg adds
MOST_LIMIT = 4.0                                        # dB: the most a take's peaks may be pressed to reach its level; past that its whole group is quieter

_files = None
def find(n):
    global _files
    if n.startswith("model/"): return ROOT + n + ".wav"
    if _files is None: _files = [f.replace("\\", "/") for f in glob.glob(ROOT + "ia/*/*.wav") + glob.glob(ROOT + "fs/*.ogg")]
    if n.startswith("fs/"): return ROOT + n + ".ogg"
    c = [f for f in _files if os.path.basename(f).startswith(n)] or [f for f in _files if n.lower() in os.path.basename(f).lower()]
    if not c: raise SystemExit("no recording called " + n)
    return min(c, key=len)
_mem = {}
def sound(n):
    f = find(n)
    if f not in _mem:
        if len(_mem) > 6: _mem.pop(next(iter(_mem)))
        x = decode(f).astype(np.float64)
        if n.startswith("model/"):      # the model ends most sounds early and fills up with near silence
            e, h = env(x, 20); d = db(e); x = x[:(int(np.where(d > d.max() - 45)[0][-1]) + 1) * h]
        _mem[f] = x
    return _mem[f], f

# ---- measuring
def db(x): return 20 * np.log10(np.maximum(x, 1e-9))
def env(x, ms=5):
    h = int(SR * ms / 1000); n = len(x) // h
    return np.sqrt((x[:n * h].reshape(n, h) ** 2).mean(1) + 1e-18), h
_k = [(np.array([1.53512485958697, -2.69169618940638, 1.19839281085285]), np.array([1, -1.69065929318241, 0.73248077421585])), (np.array([1., -2, 1]), np.array([1, -1.99004745483398, 0.99007225036621]))]
def kweight(x):
    for b, a in _k: x = lfilter(b, a, x)
    return x
def lufs(x, loop=False):
    """Broadcast loudness: the loudest 0.4 s, or for a loop the whole."""
    p = kweight(np.concatenate([x, x[:SR // 2]]) if loop else np.pad(x, (0, max(0, int(.4 * SR) - len(x))))) ** 2; w = int(.4 * SR); s = np.concatenate([[0], np.cumsum(p)])
    m = (s[w::480] - s[:-w:480][:len(s[w::480])]) / w
    if loop:
        m = m[len(m) // 50:]; m = m[m > 1e-7]; m = m[m > m.mean() / 10] if len(m) else m; return -0.691 + 10 * np.log10(m.mean() + 1e-12)
    return -0.691 + 10 * np.log10(m.max() + 1e-12)
def peak(x): return float(db(np.abs(resample_poly(x, 4, 1)).max()))

# ---- shaping
def hp(x, f, n=2): return sosfiltfilt(butter(n, f, "high", fs=SR, output="sos"), x)
def lp(x, f, n=3): return sosfiltfilt(butter(n, f, "low", fs=SR, output="sos"), x)
def fade(x, a, b, curve=2.0):
    x = x.copy(); a = min(int(a * SR), len(x)); b = min(int(b * SR), len(x))
    if a: x[:a] *= np.sin(np.linspace(0, np.pi / 2, a)) ** 2
    if b: x[-b:] *= np.cos(np.linspace(0, np.pi / 2, b)) ** curve
    return x
def dehiss(x, whole, most=8.0, sure=False):
    """A steady hiss down by at most 8 dB. Its print is taken where the tape is quietest (but running)."""
    e, h = env(whole, 50); e = db(e); run = e[e > -85]
    if len(run) < 10: return x
    q = np.percentile(run, 4); at = np.where((e > -85) & (e <= q + 1.5))[0]
    if not sure and (q > db(np.sqrt((x ** 2).mean())) - 12 or q < -80): return x      # no quiet to learn it from, or nothing to take away
    N = 2048; noise = np.mean([np.abs(np.fft.rfft(whole[i * h:i * h + N] * np.hanning(N))) ** 2 for i in at[:200] if i * h + N <= len(whole)], axis=0)
    n = len(x); f, t, S = stft(np.pad(x, (N, N)), window="hann", nperseg=N, noverlap=N * 3 // 4); S2 = np.abs(S * np.hanning(N).sum()) ** 2
    S2 = uniform_filter1d(uniform_filter1d(S2, 5, axis=0), 3, axis=1); g = np.sqrt(np.clip(1 - 1.6 * noise[:, None] / (S2 + 1e-20), 10 ** (-most / 10), 1))
    _, y = istft(S * g, window="hann", nperseg=N, noverlap=N * 3 // 4); return y[N:N + n]
def press(x, ceiling=PEAK):
    """The peaks leaned on gently: nothing over the ceiling, 1.5 ms ahead, 60 ms to let go. Gives back how much at most."""
    up = np.abs(resample_poly(x, 4, 1)); up = up[:len(x) * 4].reshape(-1, 4).max(1); top = 10 ** (ceiling / 20) * .985
    need = np.minimum(1, top / np.maximum(up, 1e-9)); a = int(.0015 * SR); g = minimum_filter1d(need, 2 * a + 1); k = np.exp(-1 / (.06 * SR))
    if g.min() >= 1: return x, 0.0
    L = -np.log(g); out = np.empty_like(L); s = 0.0
    for i, v in enumerate(L): s = v if v > s else s * k; out[i] = s
    g = np.exp(-uniform_filter1d(out, a)); g = np.minimum(g, minimum_filter1d(need, 3) ** 1.0); return x * g, float(-db(g.min()))

# ---- the four ways to cut
def onset(x, t):
    """The sample where the attack nearest t begins."""
    a = max(0, int((t - .35) * SR)); b = min(len(x), int((t + .6) * SR)); e, h = env(x[a:b], 2); d = db(e); d = np.maximum(d, d.max() - 60)
    rise = np.array([d[i:i + 12].max() - np.median(d[max(0, i - 25):i + 1]) for i in range(len(d))]); near = np.exp(-(((np.arange(len(d)) * h + a) / SR - t) / .35) ** 2)
    i = int(np.argmax(rise * near)); top = d[i:i + 40].max(); floor = np.median(d[max(0, i - 40):i + 1])
    while i < len(d) - 1 and d[i] < max(floor + 4, top - 32): i += 1
    return max(0, a + i * h - int(.003 * SR))
def ring(x, L, xf):
    """The steadiest stretch of L seconds, its end laid over its start so that it goes round unheard."""
    n, w = int(L * SR), int(xf * SR); e, h = env(x, 100); d = db(e); m = (n + w) // h
    if len(d) < m: raise SystemExit(f"too short for a loop: {len(x) / SR:.1f} s for {L} + {xf}")
    best = min(range(0, len(d) - m + 1, 2), key=lambda i: d[i:i + m].std() + abs(d[i:i + 15].mean() - d[i + m - 15:i + m].mean()))
    s0 = best * h; y = x[s0:s0 + n + w]; tail = y[n:n + w]; look = int(.05 * SR); p = y[:w]; best = (-9, 0)   # slide the join up to 50 ms either way to where the waves agree most
    for k in range(-look, look, 8):
        if s0 + k < 0 or s0 + n + k + w > len(x): continue
        q = x[s0 + n + k:s0 + n + k + w][::4]; c = float(np.dot(q, p[::4]) / np.sqrt(np.dot(q, q) * np.dot(p[::4], p[::4]) + 1e-12)); best = max(best, (c, k))
    c, k = best; n += k; tail = x[s0 + n:s0 + n + w]; r = max(0, c); u = np.linspace(0, 1, w)
    up, dn = np.sin(u * np.pi / 2), np.cos(u * np.pi / 2); g = 1 / np.sqrt(up ** 2 + dn ** 2 + 2 * r * up * dn)   # even power, whether the two agree or not
    y = x[s0:s0 + n].copy(); y[:w] = (y[:w] * up + tail * dn) * g; return y, s0 / SR
def steady(x, most=4.0):
    """A loop's slow wandering in level (over 3 s) evened out by at most this many dB."""
    e, h = env(x, 50); d = db(e); m = uniform_filter1d(d, 60, mode="wrap"); g = np.clip(m.mean() - m, -most, most); g = np.interp(np.arange(len(x)), np.arange(len(g)) * h + h / 2, g, period=len(g) * h); return x * 10 ** (g / 20)

def parse(s):
    p = s.split("|"); src, _, at = p[0].partition("@"); o = {}
    for q in p[1:]:
        if q.startswith("+"):
            a = q[1:].split(":"); o["layer"] = (a[0], float(a[1]), float(a[2]) if len(a) > 2 else 0.0, float(a[3]) if len(a) > 3 else 2.5)
        else: k, v = q.split("="); o[k] = float(v)
    a, _, b = at.partition("-"); return src, float(a or 0), float(b) if b else None, o
def shift(x, st):
    if not st: return x
    if abs(st) > 2: raise SystemExit("no more than 2 semitones")
    r = 2 ** (st / 12); t = np.arange(0, len(x) - 2, r); i = t.astype(int); f = t - i; y = x if r < 1 else lp(x, 22000 / r); return y[i] * (1 - f) + y[i + 1] * f

def many(g, seed):
    """Many small bursts as they fall along a strip: each hit a different recording, thickest in the middle, none of them made up."""
    R = np.random.default_rng(seed); pool = [g["pool"][i] for i in R.permutation(len(g["pool"]))]; n = g["hits"]; y = np.zeros(int(g["seconds"] * SR)); used = []
    t = np.sort(np.linspace(0, 1, n) + R.normal(0, .35 / n, n)); t = (t - t[0]) * g["over"] / (t[-1] - t[0])
    for k in range(n):
        src, a, _, _ = parse(pool[k % len(pool)]); x, f = sound(src); i = onset(x, a); z = hp(x[i:i + int(g["each"] * SR)], 35); z = fade(z, .002, g["each"] * .6); z *= 10 ** ((-24 - lufs(z) + R.normal(0, 2.0)) / 20)
        p = int(t[k] * SR); z = z[:len(y) - p]; y[p:p + len(z)] += z; used.append(f[len(ROOT):])
    y = fade(y, 0, .5); y[-48:] = 0; return y, ROOT + " + ".join(sorted(set(used))), 0.0

def cut(g, s):
    """One candidate: mono floats at 48 kHz, not yet levelled. With what it was cut from."""
    if g["kind"] == "many": return many(g, int(s))
    src, a, b, o = parse(s); x, f = sound(src); L = o.get("len", g["seconds"]); kind = g["kind"]; made = src.startswith("model/"); clean = lambda y: hp(y if made else dehiss(y, x), o.get("hp", 30))
    if kind == "loop":
        y, at = ring(hp(x[int(a * SR):int(b * SR) if b else None], o.get("hp", 30)), L, o.get("xf", 1.5)); at += a; y = steady(y, o.get("even", 4))
    elif kind == "shot":
        i = onset(x, a); at = i / SR; y = clean(x[i:i + int(L * SR * 2 ** (o.get("st", 0) / 12))]); y = fade(y, .002, o.get("out", .4 * len(y) / SR))
    elif kind == "pass":
        e, h = env(x, 20); d = uniform_filter1d(e ** 2, 20); lo, hi = max(0, int((a - 2.5) * SR / h)), int((a + 2.5) * SR / h); p = (lo + int(np.argmax(d[lo:hi]))) * h + h // 2
        i = int(p - o.get("at", .42) * L * SR); at = max(0, i) / SR; y = clean(x[max(0, i):i + int(L * SR)]); y = fade(y, o.get("in", .16 * L), o.get("out", .36 * L))
    else:
        L = b - a if b else L; L = min(L, len(x) / SR - a) if made else L; at = a; y = clean(x[int(a * SR):int((a + L * 2 ** (o.get("st", 0) / 12)) * SR)]); y = fade(y, o.get("in", .05), o.get("out", .25 * L))
    y = shift(y, o.get("st", 0))
    if "lp" in o: y = lp(y, o["lp"])
    if "pad" in o: y = np.pad(y, (0, max(0, int(o["pad"] * SR) - len(y))))
    if "layer" in o:
        n, dbs, t, long = o["layer"]; ls, lt, _, _ = parse(n); lx, _ = sound(ls); i = onset(lx, lt); k = int(t * SR); z = hp(lx[i:i + int(long * SR)], 60)[:len(y) - k]; z = fade(z, .002, .35); z *= 10 ** ((lufs(y) + dbs - lufs(z)) / 20); y[k:k + len(z)] += z
    if kind != "loop": y = fade(y, 0, min(.02, len(y) / SR / 4)); y[-48:] = 0
    return y - (0 if kind != "loop" else y.mean()), f, round(at, 2)

def loud(y, want, loop=False):
    """The take at this loudness, its peaks leaned on where they must be; and by how much at most."""
    for _ in range(4):
        y = y * 10 ** ((want - lufs(y, loop)) / 20); y, p = press(y)
        if abs(lufs(y, loop) - want) < .3: break
    return y, p
def level(ys, g):
    """The whole group to one loudness: its level group's, or as near as its sharpest take can go without pressing it flat."""
    loop = g["kind"] == "loop"; want = g.get("lufs", LEVEL[g["level"]])
    for y in ys:
        while want > -34:
            z, p = loud(y, want, loop)
            if p <= MOST_LIMIT and abs(lufs(z, loop) - want) < .5: break
            want -= .5
    return float(want)

def read_recipe(): return {k: v for k, v in json.load(open(RECIPE, encoding="utf8")).items() if k[0] != "_"}
def save(path, y):
    import wave
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(np.clip(np.round(y * 32767), -32768, 32767).astype("<i2").tobytes())

def make(names):
    R = read_recipe()
    for name in names or R:
        g = R[name]; out = []
        for i, s in enumerate(g["from"]):
            try: y, f, at = cut(g, s)
            except SystemExit as e: print(f"{name} {s}: {e}"); continue
            if not len(y): print(name, s, "empty"); continue
            y *= 10 ** ((-24 - lufs(y, g["kind"] == "loop")) / 20); out.append(dict(i=i, spec=s, file=f[len(ROOT):], at=at, seconds=round(len(y) / SR, 2), reach=round(level([y], g), 1))); save(f"{TAKES}{name}/{i:02d}.wav", y * .5 if np.abs(y).max() > 1 else y)
        json.dump(out, open(f"{TAKES}{name}/cut.json", "w"), indent=0); print(name, len(out), "cut; they can reach", [o["reach"] for o in out], flush=True)

def events(names):
    for n in names:
        x, f = sound(n); e, h = env(hp(x, 60), 10); d = db(e); d = np.maximum(d, -90); q = np.percentile(d[d > -85], 8); out = []; i = 0
        while i < len(d) - 5:
            base = np.median(d[max(0, i - 20):i + 1])
            if d[i:i + 4].max() > base + 9 and d[i:i + 8].max() > max(q + 12, d.max() - 35):
                p = i + int(np.argmax(d[i:i + 25])); j = p; low = d[p]
                while j < len(d) - 1 and d[j] > max(q + 5, d[p] - 40) and not (j > p + 15 and d[j:j + 4].max() > np.median(d[max(p, j - 12):j + 1]) + 9): j += 1
                out.append(f"{i * h / SR:.2f}({(j - i) * h / SR:.1f}s,{d[p] - base:.0f})"); i = max(j, i + 8)
            else: i += 1
        print(os.path.basename(f), f"[{len(x) / SR:.0f}s]:", " ".join(out))

if __name__ == "__main__":
    quiet()
    if sys.argv[1:2] == ["events"]: events(sys.argv[2:])
    elif sys.argv[1:2] == ["make"]: make(sys.argv[2:])
    else: sys.exit(__doc__)
