"""The checks every v0.3.10 sound has to pass, and the picking (docs: 16-sound-pipeline.md, section 4). It listens to files only; nothing starts the game.

    JUDGE=cuda python tools/run.py --gpu -- E:/ComfyUI/venv/Scripts/python.exe tools/audio/check.py prove          each check against a file it has to refuse
    JUDGE=cuda python tools/run.py --gpu -- E:/ComfyUI/venv/Scripts/python.exe tools/audio/check.py pick [GROUP...] keep the first takes of each group that pass

The judges only refuse: on the owner's 197 votes neither told his yes from his no better than 0.65 (judge.py votes). The order is the recipe's: the plan's
own source first, a real recording before the model. Results: E:/Dirtside-data/v0310-sound/picked.json, and the finished files in .../done.
"""
import glob, json, os, re, subprocess, sys
import numpy as np
from scipy.signal import resample_poly
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from judge import Judge, ROOT, decode, quiet
import cut as C
SR = 48000; DONE = ROOT + "done/"; SHORT = ("rocket_fly", "aamissile_near", "aamissile_far", "chin_gun_turn")   # loops heard a few seconds at a time: 8 s will do

# What the judges may hear it as, and recordings of the real thing to measure against.
KINDS = {  # kind: (its words, near twins, recordings)
 "jet": ("a jet aircraft engine, a jet plane flying past", "a propeller aeroplane flying|a rocket engine burning|wind blowing", r"G08-|G09-|G10-0[1-4]|G10-1[0-2]|G11-2[456]|R03-01|R02-46"),
 "heli": ("a helicopter hovering, rotor blades", "a propeller aeroplane flying|a jet aircraft engine, a jet plane flying past|a lorry engine running", r"G36-|R03-02|R02-45|R03-07|AEROHeli"),
 "prop": ("a propeller aeroplane flying", "a helicopter hovering, rotor blades|a lorry engine running|a jet aircraft engine, a jet plane flying past", r"G05-|G06-|G07-|G04-|G36-08"),
 "sputter": ("an engine sputtering and misfiring", "a lorry engine running|a propeller aeroplane flying|a helicopter hovering, rotor blades|a machine gun firing", r"R16-5|G40-1|R04-13|G02-20|R02-40|R02-30|R02-25"),
 "heavygun": ("a machine gun firing", "a big explosion|a fireworks rocket launching|metal clanging and banging", r"R12-0[1456]|R12-1[0368]|R30-[234]|GUNAuto|R11-49|G33-27|GUNAntq_Gat"),
 "strikes": ("bullets hitting the ground", "a machine gun firing|a big explosion|stones and earth falling|metal clanging and banging", r"BLLT|GUNRif_Rifle (bullets|fire)|receiving|ricochet"),
 "blast": ("a big explosion", "a distant explosion, rumbling thunder|a machine gun firing|a fireworks rocket launching|a car crash, crunching metal", r"EXPLReal|R30-0|R28-38|R09-4[789]|R09-5[023]|R29-59|G33-(03|15|18|21|30)|R12-02"),
 "distant": ("a distant explosion, rumbling thunder", "a big explosion|wind blowing|steam hissing out of a pipe", r"G43-14|G33-32|GUNCano_(Dist|Bomb)|fs.209769|fs.320788|G46|R11-54|G33-28"),
 "fireburst": ("a burst of flame, a fire whoosh", "a fire burning and crackling|a big explosion|steam hissing out of a pipe|wind blowing|a distant explosion, rumbling thunder", r"FIREBrst|FIREGas|FIREWhsh|R28-08|fs.2449|fs.2605|R27-33|R09-72|Napalm|R30-15"),
 "fire": ("a fire burning and crackling", "a burst of flame, a fire whoosh|wind blowing|water running", r"R09-(5[489]|6[01356789]|7[0])|R27-25|R28-02|R30-09|R24-12|FIREBurn|fs.363092|Napalm bomb burn"),
 "hiss": ("steam hissing out of a pipe", "a burst of flame, a fire whoosh|wind blowing|a vacuum cleaner|radio static and clicks|rain falling|a fire burning and crackling|a fireworks rocket launching", r"R17-|R18-50|R19-(17|37|39|40)|R28-(07|35|37)|AIR(Brst|Hiss)|G39-2[34]|R30-1[036]|fs.477846|fs.234782|fs.182359"),
 "steamhit": ("steam hissing out of a pipe", "a big explosion|a burst of flame, a fire whoosh|a car crash, crunching metal|a distant explosion, rumbling thunder|a fireworks rocket launching|wind blowing", r"R20-34|R28-(07|35|37)|AIRBrst|R30-10|G39-15|G43-13"),
 "rocket": ("a fireworks rocket launching", "a rocket engine burning|a burst of flame, a fire whoosh|a big explosion|steam hissing out of a pipe|a jet aircraft engine, a jet plane flying past", r"AERORckt|FRWK|GUNArtl_Baz|G33-25|fs.8405|fs.8544|fs.528258|fs.494827|WHSH-FIRE|G43-1[35]|Flare gun"),
 "rocketpass": ("a rocket flying past", "a fireworks rocket launching|a jet aircraft engine, a jet plane flying past|a rocket engine burning|wind blowing|a propeller aeroplane flying|a falling bomb whistling", r"R19-(38|41)|Many fireworks|R18-04|GUNArtl_(Large|Shells)|R30-12|R09-84"),
 "whistle": ("a falling bomb whistling", "a rocket flying past|a big explosion|a jet aircraft engine, a jet plane flying past|wind blowing|a propeller aeroplane flying", r"G33-(07|08|12|14)|R12-27|R09-51|EXPLDsgn|GUNCano_8|R02-21"),
 "clank": ("metal clanging and banging", "a heavy metal door sliding|chains and a ratchet turning|a car crash, crunching metal|a hammer striking", r"R(04-50|08-55|09-22|15-0[57]|15-22|16-3[145]|26-14|27-3[79]|19-46)|METL(Impt|Crsh_Heavy)|G26-(02|08|10)|Moving large"),
 "crash": ("a car crash, crunching metal", "a big explosion|metal clanging and banging|stones and earth falling", r"DESTRCrsh|METLCrsh_(Car|Two|Large)|Car Crash|Car crash|R29-(28|32|34|02)|G26-1|R25-09|R16-01|Metal foley"),
 "thud": ("a heavy thud, something heavy dropped on the floor", "footsteps of boots|a hammer striking|a big explosion|digging in earth with a shovel|a heavy metal door sliding|metal clanging and banging", r"G24-|R28-5[56]|R26-06|R27-30|R10-(09|49)|R15-19|R19-19|fs.626405|R29-27"),
 "debris": ("stones and earth falling", "a car crash, crunching metal|a big explosion|digging in earth with a shovel|rain falling|a fire burning and crackling", r"G43-0[1-8]|fs.550342|DIRTMvmt|ROCKCrsh|R09-79|G26-0[46]|fs.5301"),
 "servo": ("an electric motor whirring", "a vacuum cleaner|a lorry engine running|a drill", r"fs.683806|R21-36|Electric garage|R18-20|R28-06|G40-0[3459]|R29-06|MACHAppl"),
 "wind": ("wind blowing", "steam hissing out of a pipe|rain falling|surf on a beach|a jet aircraft engine, a jet plane flying past", r"G5[56]-|WIND_|R22-1|R27-2[78]|R21-38|fs.240914"),
 "bigdoor": ("a heavy metal door sliding", "metal clanging and banging|a heavy thud, something heavy dropped on the floor|chains and a ratchet turning|an iron cart rolling on wheels", r"G31-(03|20|33|34|40|41|45)|R18-(08|37)|R27-47|R09-(05|06|17)|DOOR(Slid|Metl)|MACHElev|fs.637583"),
 "cloth": ("heavy cloth rustling and dragging", "a heavy thud, something heavy dropped on the floor|digging in earth with a shovel|wind blowing|footsteps of boots|an iron cart rolling on wheels", r"R24-18|R26-10|R18-(05|1[34]|34|35|33|47)|G39-19|R17-(15|17|26)|R21-42|R10-(12|52)|R12-59|R27-32"),
 "ratchet": ("chains and a ratchet turning", "metal clanging and banging|a hammer striking|a machine gun firing|a drill|an iron cart rolling on wheels|radio static and clicks", r"G27-0[1367]|R18-01|R22-39|CHAIN|R26-19|R16-33|fs.454148|GUNMech|R12-26|R27-4[13]|R28-36|BLLTShel"),
 "wheels": ("an iron cart rolling on wheels", "a lorry engine running|a train|a jet aircraft engine, a jet plane flying past|a heavy metal door sliding", r"R29-1[014678]|R20-2[67]|R18-28|R09-32|G09-08|R02-39|R16-21|R17-36"),
 "wet": ("wet squelching, bubbling slime", "water running|an insect buzzing|footsteps of boots|digging in earth with a shovel|a fire burning and crackling|steam hissing out of a pipe", r"fs.(453769|192146|272224|626405)|G39-(02|14|25)|R23-20|LIQMisc"),
 "dig": ("digging in earth with a shovel", "stones and earth falling|footsteps of boots|heavy cloth rustling and dragging|a heavy thud, something heavy dropped on the floor", r"R08-57|R17-56|R28-57|R29-01|fs.707535|R19-20|R09-55|R23-18|DIRT|R19-19"),
 "insect": ("an insect buzzing", "an electric motor whirring|a propeller aeroplane flying|a motor scooter", r"fs.(872856|435589|571077|761559|459476)|R01-(26|30|4[25689])|R27-36|R28-1[567]"),
 "fall": ("a propeller aeroplane diving", "a propeller aeroplane flying|an engine sputtering and misfiring|a helicopter hovering, rotor blades|a jet aircraft engine, a jet plane flying past|a rocket flying past", r"G02-(02|08|12|13|19|2[034])|G04-(02|12|16|17)|AEROProp|G01-(08|12|13)|R02-(27|40)"),
 "creak": ("old metal creaking and groaning", "metal clanging and banging|a heavy metal door sliding|an insect buzzing", r"Steel gird|CAR CRUSH|R16-(30|42)|G27-0[25]|Jail|R26-05|R28-03|R29-47|R18-46|fs.637583"),
 "radio": ("radio static and clicks", "steam hissing out of a pipe|a typewriter|an electric motor whirring|metal clanging and banging|rain falling|chains and a ratchet turning", r"fs.(47646|522164|524205|760245|766954)|COM|R18-(11|23)|R20-19"),
}
OTHERS = ["surf on a beach", "a drill", "a vacuum cleaner", "rain falling", "a piano playing", "a man speaking", "a dog barking", "a lorry engine running", "birds singing", "a crowd cheering", "a train",
          "church bells ringing", "a typewriter", "water running", "a horse trotting", "glass breaking"]

_refs = {}
def refs(j, kind):
    """Pictures of real recordings of this kind: name, CLAP, how cleanly recorded. At most 60."""
    if kind not in _refs:
        f = [p.replace("\\", "/") for p in sorted(glob.glob(ROOT + "ia/*/*.wav")) + sorted(glob.glob(ROOT + "fs/*.ogg"))]; pat = re.compile(KINDS[kind][2])
        f = [p for p in f if pat.search("fs." + os.path.basename(p) if "/fs/" in p else os.path.basename(p))]; f = [f[int(i)] for i in np.linspace(0, len(f) - 1, min(len(f), 60))]; out = []
        for p in f:
            x = decode(p); e, h = C.env(x, 100); e = C.uniform_filter1d(e ** 2, 40); a = max(0, int(np.argmax(e[20:] if len(e) > 60 else e)) + (20 if len(e) > 60 else 0) - 20) * h; y = x[a:a + 6 * SR]
            y = y * 10 ** ((-24 - C.lufs(y)) / 20); out.append((p[len(ROOT):], j.ear(y), j.clean(y)))
        _refs[kind] = out
    return _refs[kind]
def far_from(v, R): return 1 - float(np.mean(np.sort([v @ r for r in R])[-3:]))
def words_of(kind): w, tw, _ = KINDS[kind]; return w, tw.split("|")
def hear(j, v, kind):
    """Its place among twenty descriptions, and what beat it."""
    own, twins = words_of(kind); far = [w for w in OTHERS + ["a jet aircraft engine, a jet plane flying past", "a helicopter hovering, rotor blades", "a big explosion", "wind blowing", "metal clanging and banging"] if w != own and w not in twins]
    s = {w: float(v @ j.words("the sound of " + w)) for w in [own] + twins + far}; best = sorted(s, key=s.get, reverse=True); k = best.index(own); above = best[:k]
    return k + 1, above, k == 0 or all(w in twins for w in above)

# ---- one check each: None when it passes, else why not
def c_clean(y, g, raw=None, rate=SR):
    p = C.peak(y); out = []
    if p > -1.0: out.append(f"true peak {p:.1f} dB")
    z = raw if raw is not None else y; top = np.abs(z).max(); hit = np.abs(z) >= top * .9995
    if len(z) > 3 and (hit[2:] & hit[1:-1] & hit[:-2]).any(): out.append("flat tops (clipped)")
    if abs(y.mean()) > .002: out.append("off centre")
    if g["kind"] != "loop":
        e, h = C.env(y, 5); d = C.db(e)
        if g["kind"] in ("shot", "many") and d[:2].max() < d.max() - 40: out.append("late start")
        if C.db(np.sqrt((y[-240:] ** 2).mean())) > -60: out.append(f"ends at {C.db(np.sqrt((y[-240:] ** 2).mean())):.0f} dB")
    return "; ".join(out) or None
def c_loud(y, g, want): v = C.lufs(y, g["kind"] == "loop"); return None if abs(v - want) <= 1 else f"{v:.1f} where the group is {want:.1f}"
def c_noise(y, g, floor):
    if g["kind"] not in ("shot",) or floor is None: return None
    e, _ = C.env(y, 50); v = float(C.db(e.max()) - floor); return None if v >= 30 else f"only {v:.0f} dB over its hiss"
def c_reach(y, g):
    if g.get("far"): return None
    v = float(C.db(np.sqrt((C.hp(y, 180, 6) ** 2).mean())) - C.db(np.sqrt((y ** 2).mean()))); return None if v >= -12 else f"loses {-v:.0f} dB on small speakers"
def feats(y, hop=.1):
    """How its sound moves: 24 bands, ten times a second, each against its own average."""
    n = int(hop * SR); w = np.hanning(2 * n); k = len(y) // n; y = np.concatenate([y, y[:2 * n]]); S = np.abs(np.fft.rfft(np.stack([y[i * n:i * n + 2 * n] * w for i in range(k)]), axis=1)) ** 2
    ed = np.geomspace(60, 12000, 25) / (SR / 2 / (S.shape[1] - 1)); F = np.stack([S[:, int(a):max(int(a) + 1, int(b))].mean(1) for a, b in zip(ed[:-1], ed[1:])], 1); return 10 * np.log10(F + 1e-12)
def c_loop(y, g, name=""):
    if g["kind"] != "loop": return None
    L = len(y) / SR; out = []; least = 8 if name in SHORT else 20
    if L < least - .1: out.append(f"{L:.1f} s long, needs {least}")
    n = SR; v = abs(C.lufs(np.tile(y[-n:], 2)) - C.lufs(np.tile(y[:n], 2))); e, h = C.env(y, 1000); typical = np.percentile(np.abs(np.diff(C.db(e))), 95) if len(e) > 4 else 0
    if v > max(1, min(typical, 3)): out.append(f"jumps {v:.1f} dB at the join")
    F = feats(np.roll(y, len(y) // 2 // 4800 * 4800), .05); flux = np.abs(np.diff(F, axis=0)).mean(1); at = len(y) // 2 // 4800 * 4800 // 2400; m = flux[max(0, at - 2):at + 2].max(); lim = np.percentile(flux, 99)
    if m > lim * 1.15: out.append("its join can be heard")
    sam = np.roll(y, 2400)[:4800]; d2 = np.abs(np.diff(sam, 2)); 
    if d2[2390:2410].max() > 1.5 * np.percentile(np.abs(np.diff(y, 2)), 99.99): out.append("clicks at the join")
    F = feats(y); F = F - C.uniform_filter1d(F, 31, axis=0, mode="wrap"); F /= F.std(0) + 1e-6; N = len(F)
    r = [float((F * np.roll(F, k, 0)).mean()) for k in range(20, N // 2)]
    if r and max(r) > .6: out.append(f"repeats itself every {(20 + int(np.argmax(r))) / 10:.1f} s")
    return "; ".join(out) or None
def c_tone(y, g):
    if g["kind"] != "loop": return None
    n = 8192; w = np.hanning(n); k = len(y) // n; S = 10 * np.log10((np.abs(np.fft.rfft(y[:k * n].reshape(k, n) * w, axis=1)) ** 2) + 1e-12); long = max(1, int(10 * SR / n)); A = C.uniform_filter1d(10 ** (S / 10), min(long, k), axis=0)[k // 2] ; A = 10 * np.log10(A)
    around = C.uniform_filter1d(A, 61); f = np.arange(len(A)) * SR / n; i = (f > 900) & (f < 10000); over = (A - around)[i]; near = A[i] > A.max() - 22
    v = np.where(near, over, 0); return None if v.max() < 15 else f"a whine at {f[i][int(np.argmax(v))]:.0f} Hz stands {v.max():.0f} dB out"
def same(a, b):
    """How alike two takes are as waves, whatever the delay: 1 is a copy. Also at a little other tape speed."""
    n = 24000; A = resample_poly(a, 1, 6)[:n * 2]; best = 0
    for s in (1, 2 ** (1 / 12), 2 ** (-1 / 12), 2 ** (2 / 12), 2 ** (-2 / 12), 2 ** (3 / 12), 2 ** (-3 / 12), 2 ** (4 / 12), 2 ** (-4 / 12)):
        B = resample_poly(b, 1, 6)[:n * 2]; B = np.interp(np.arange(0, len(B) - 1, s), np.arange(len(B)), B); m = 2 ** int(np.ceil(np.log2(len(A) + len(B))))
        c = np.fft.irfft(np.fft.rfft(A, m) * np.conj(np.fft.rfft(B, m))); best = max(best, float(np.abs(c).max() / np.sqrt((A ** 2).sum() * (B ** 2).sum() + 1e-12)))
    return best
def c_variety(y, v, others):
    for n, oy, ov in others:
        s = same(y, oy)
        if s > .75: return f"a copy of {n} ({s:.2f})"
        if v is not None and float(v @ ov) > .985 and s > .3: return f"too like {n} ({float(v @ ov):.3f})"
    return None
def c_words(j, v, kind):
    k, above, ok = hear(j, v, kind); return None if ok else f"heard as {above[0]}"
def limits(j, kind):
    """From the real ones themselves: how far apart nine in ten of them are, and how cleanly they are recorded."""
    R = refs(j, kind); V = [r[1] for r in R]; d = [far_from(V[i], V[:i] + V[i + 1:]) for i in range(len(V))]; return float(np.percentile(d, 90)), float(np.median([r[2][3] for r in R])), float(np.mean([hear(j, v, kind)[2] for v in V]))
def c_real(j, v, kind, own):
    R = [r[1] for r in refs(j, kind) if os.path.basename(r[0]) not in own]; lim = limits(j, kind)[0]
    if len(R) < 5: return None
    d = far_from(v, R); return None if d <= lim else f"{d:.2f} from real ones, which are within {lim:.2f}"
def c_record(q, j, kind): m = limits(j, kind)[1]; return None if q[3] >= m - .5 else f"recorded at {q[3]:.1f}, real ones {m:.1f}"

def floor_of(file):
    x = decode(file); e, h = C.env(x, 50); d = C.db(e); run = d[d > -88]; return float(np.percentile(run, 4)) if len(run) > 20 else None
def store(y, path, g):
    """As it goes into the game: 24 kHz for a far one; 6 s and longer as Ogg. Gives back what the game will hear."""
    rate = 24000 if g.get("far") else SR; z = resample_poly(y, 1, 2) if rate != SR else y; z = np.clip(np.round(z * 32767), -32768, 32767).astype("<i2"); os.makedirs(os.path.dirname(path), exist_ok=True)
    ogg = len(y) / SR >= 5.995; path += ".ogg" if ogg else ".wav"
    if ogg: subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", str(rate), "-ac", "1", "-i", "-", "-map_metadata", "-1", "-fflags", "+bitexact", "-c:a", "libvorbis", "-q:a", "4" if rate == SR else "5", path], input=z.tobytes(), check=True)
    else:
        import wave
        with wave.open(path, "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate); w.writeframes(z.tobytes())
    return path, decode(path).astype(np.float64)

def pick(names):
    j = Judge(); R = C.read_recipe(); out = ROOT + "picked.json"; trust = {}
    try: P = json.load(open(out, encoding="utf8"))
    except OSError: P = {}
    across = []
    for name in names or R:
        g = R[name]; cand = json.load(open(f"{C.TAKES}{name}/cut.json")); kind = g["hear"]; kept, notes = [], []; lim, med, sure = limits(j, kind); trust[kind] = round(sure, 2)
        for c in cand:
            raw = decode(f"{C.TAKES}{name}/{c['i']:02d}.wav").astype(np.float64); want = c["reach"]; y = raw * 10 ** ((want - C.lufs(raw, g["kind"] == "loop")) / 20); y, pressed = C.press(y); made = c["spec"].startswith("model/")
            w = c_loud(y, g, want)
            if w: y = y * 10 ** ((want - C.lufs(y, g["kind"] == "loop")) / 20); y, _ = C.press(y)
            path, z = store(y, f"{ROOT}tried/{name}/{c['i']:02d}", g); z = z[:len(y)]; v = j.ear(z); q = j.clean(z); own = {os.path.basename(f) for f in c["file"].split(" + ")}; fl = None if made or " + " in c["file"] else floor_of(ROOT + c["file"])
            if fl is not None: fl += want - C.lufs(decode(ROOT + c["file"])[int(c["at"] * SR):int((c["at"] + c["seconds"]) * SR)].astype(np.float64))
            bad = {"clean": c_clean(z, g, raw), "loud": c_loud(z, g, want), "noise": c_noise(z, g, fl), "reach": c_reach(z, g), "loop": c_loop(z, g, name), "tone": c_tone(z, g),
                   "copy": c_variety(z, v, kept) or c_variety(z, None, across), "words": c_words(j, v, kind) if sure >= .6 else None, "real": c_real(j, v, kind, own), "recording": c_record(q, j, kind)}
            bad = {k: w for k, w in bad.items() if w}; n = dict(i=c["i"], spec=c["spec"], file=c["file"], at=c["at"], seconds=round(len(z) / SR, 2), level=round(want, 1), pressed=round(pressed, 1), path=path, quality=round(float(q[3]), 1), distance=round(far_from(v, [r[1] for r in refs(j, kind) if os.path.basename(r[0]) not in own]), 3), limit=round(lim, 3), bad=bad)
            notes.append(n)
            if not bad and len(kept) < g["takes"]: kept.append((f"{name}/{c['i']:02d}", z, v)); n["kept"] = True
        across += kept; P[name] = dict(need=g["takes"], have=len(kept), takes=notes); json.dump(P, open(out, "w", encoding="utf8"), indent=1); j.save()
        print(f"{name}: {len(kept)} of {g['takes']}" + "".join(f"\n    {n['i']:02d} {n['spec'][:46]}: " + "; ".join(f"{k}: {w}" for k, w in n["bad"].items()) for n in notes if n["bad"]), flush=True)
    print("how often the judge's words are right on real recordings of each kind (under 0.6 it has no say):", trust)

def prove():
    """Each check has to refuse the file made to fail it, and let a good one by."""
    j = Judge(); rows = []; G = lambda k, **o: dict(kind=k, seconds=1, level="A", **o); say = lambda n, bad, good: rows.append((n, bad, good)) or print(("ok  " if bad and not good else "FAULT ") + f"{n}: the bad one: {bad}; the good one: {good}", flush=True)
    cutof = lambda n, i=0: decode(f"{C.TAKES}{n}/{i:02d}.wav").astype(np.float64); lev = lambda y, l=-20, loop=False: C.press(y * 10 ** ((l - C.lufs(y, loop)) / 20))[0]
    b = lev(cutof("bomb_burst_near")); clipped = np.clip(b * 12, -.8, .8); say("clean: clipped", c_clean(clipped * .8, G("shot")), c_clean(b, G("shot")))
    say("clean: late and cut off", c_clean(np.concatenate([np.zeros(2400), b[:40000]]), G("shot")), c_clean(b, G("shot")))
    say("loudness", c_loud(b * 1.4, G("shot"), -20), c_loud(b, G("shot"), -20))
    hiss = b + np.random.default_rng(1).normal(0, .02, len(b)); say("noise", c_noise(hiss, G("shot"), C.db(.02)), c_noise(b, G("shot"), -75))
    old = decode("E:/Dirtside-data/wt/v0310-sound/assets/audio/exp_81_body__0.wav").astype(np.float64); say("small speakers: our old 81 mm body", c_reach(C.lp(old, 120, 4), G("shot")), c_reach(b, G("shot")))
    lp = lev(cutof("sparrow_near"), -20, True); say("loop: ours of 4 s", c_loop(decode("E:/Dirtside-data/wt/v0310-sound/assets/audio/tank_engine_pick__0.wav").astype(np.float64), G("loop")), c_loop(lp, G("loop")))
    say("loop: five turns of 4 s", c_loop(np.tile(lp[:4 * SR], 5), G("loop")), c_loop(lp, G("loop")))
    sw = lp * np.linspace(.5, 1, len(lp)); say("loop: louder at its end", c_loop(sw, G("loop")), c_loop(lp, G("loop")))
    wh = lp + .06 * np.sin(2 * np.pi * 3000 * np.arange(len(lp)) / SR); say("whine", c_tone(wh, G("loop")), c_tone(lp, G("loop")))
    A = "E:/Dirtside-data/wt/v0310-sound/assets/audio/"; t = [decode(f"{A}body_thud_pick__{i}.wav").astype(np.float64) for i in range(5)]; tv = [j.ear(x) for x in t]
    say("copies: the five body_thud_pick", c_variety(t[1], tv[1], [("take 0", t[0], tv[0])]), c_variety(b, j.ear(b), [("another burst", cutof("bomb_burst_near", 1), j.ear(cutof("bomb_burst_near", 1)))]))
    r2 = resample_poly(b, 106, 100); say("copies: at another tape speed", c_variety(r2, None, [("itself", b, None)]), c_variety(b, None, [("another", cutof("bomb_burst_near", 2), None)]))
    lorry = decode(C.find("R20-30"), ss=5, t=9).astype(np.float64); p = cutof("sparrow_pass_low"); say("words: a lorry named jet", c_words(j, j.ear(lev(lorry)), "jet"), c_words(j, j.ear(lev(p)), "jet"))
    say("words: a rifle being loaded named explosion", c_words(j, j.ear(lev(decode(glob.glob(ROOT + "ia/SSE_Library_GUNS/GUNMech_Loading a*")[0], t=6).astype(np.float64))), "blast"), c_words(j, j.ear(b), "blast"))
    say("real: a lorry among jets", c_real(j, j.ear(lev(lorry)), "jet", set()), c_real(j, j.ear(lev(p)), "jet", {"G09-14_F-86 Fast Fly By.wav"}))
    rough = C.lp(b, 900) + np.random.default_rng(2).normal(0, .03, len(b)); say("recording: muffled and hissing", c_record(j.clean(rough), j, "blast"), c_record(j.clean(b), j, "blast")); j.save()
    print(sum(1 for r in rows if r[1] and not r[2]), "of", len(rows), "checks caught their bad file and let the good one by")

if __name__ == "__main__":
    quiet()
    if sys.argv[1:2] == ["prove"]: prove()
    elif sys.argv[1:2] == ["pick"]: pick(sys.argv[2:])
    else: sys.exit(__doc__)
