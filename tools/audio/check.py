"""The checks every v0.3.10 sound has to pass, and the picking (docs: 16-sound-pipeline.md, section 4). It listens to files only; nothing starts the game.

    JUDGE=cuda python tools/run.py --gpu -- E:/ComfyUI/venv/Scripts/python.exe tools/audio/check.py prove          each check against a file it has to refuse
    JUDGE=cuda python tools/run.py --gpu -- E:/ComfyUI/venv/Scripts/python.exe tools/audio/check.py pick [GROUP...] keep the first takes of each group that pass
    E:/ComfyUI/venv/Scripts/python.exe tools/audio/check.py final                          after place.py: every stored file once more, and against the whole bank for copies

Thrown out, because it let its bad file by: Audiobox's mark for a clean recording. It gave a burst with everything over 900 Hz taken off, or with hiss
added, the same mark as the burst itself. It refuses nothing; checks 1, 3 and 4 look for those faults instead. CLAP's
words are the ones that named real recordings best; for a kind where even they are right less than six times in ten they have no say.
The judges only refuse: on the owner's 197 votes neither told his yes from his no better than 0.65 (judge.py votes). The order is the recipe's: the plan's
own source first, a real recording before the model. Results: E:/Dirtside-data/v0310-sound/picked.json.
"""
import glob, json, os, re, subprocess, sys
import numpy as np
from scipy.signal import butter, resample_poly, sosfiltfilt
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from judge import Judge, ROOT, decode, quiet
import cut as C
SR = 48000; HERE_REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")).replace("\\", "/"); SHORT = ("rocket_fly", "aamissile_near", "aamissile_far", "chin_gun_turn")   # loops heard a few seconds at a time: 8 s will do

# What the judges may hear it as, and recordings of the real thing to measure against.
KINDS = {  # kind: (its words, near twins, recordings)
 "jet": ("jet engine", "a propeller aeroplane flying|a rocket engine burning|strong wind", r"G08-|G09-|G10-0[1-4]|G10-1[0-2]|G11-2[456]|R03-01|R02-46"),
 "jetground": ("jet engine", "a vacuum cleaner|a rocket engine burning|a propeller aeroplane flying|a helicopter hovering, rotor blades", r"G08-2[67]|G09-(01|02|03|08|09|17|19|20|12|11)|G10-01|R02-(38|41|42)|fs.187734|fs.534856|MOTRTurb|SCIVeh_Jet|G10-04|G09-18"),
 "helistart": ("a helicopter hovering, rotor blades", "jet engine|a propeller aeroplane flying|a lorry engine running|a vacuum cleaner", r"G36-(01|02|03|04|05|06|1[5-8]|21)|R02-45|R03-07|AEROHeli_Helicopter in|MOTRComb_Large|G05-0[56]|G07-(04|15|17)"),
 "propstart": ("a propeller aeroplane flying", "jet engine|a helicopter hovering, rotor blades|a lorry engine running|a vacuum cleaner", r"G05-0[1568]|G06-(01|05|08|15|17)|G07-(01|03|04|07|14|15|17)|G36-(01|02|17|18)|G04-2[356]|R02-3[23]|R17-03"),
 "heli": ("a helicopter hovering, rotor blades", "a propeller aeroplane flying|jet engine|a lorry engine running", r"G36-|R03-02|R02-45|R03-07|AEROHeli"),
 "prop": ("a propeller aeroplane flying", "a helicopter hovering, rotor blades|a lorry engine running|jet engine", r"G05-|G06-|G07-|G04-|G36-08"),
 "sputter": ("engine sputtering", "a lorry engine running|a propeller aeroplane flying|a helicopter hovering, rotor blades|a machine gun firing", r"R16-5|G40-1|R04-13|G02-20|R02-40|R02-30|R02-25"),
 "heavygun": ("a machine gun firing", "a big explosion|rocket launch|metal clanging", r"R12-0[1456]|R12-1[0368]|R30-[234]|GUNAuto|R11-49|G33-27|GUNAntq_Gat"),
 "strikes": ("gunfire", "a machine gun firing|a big explosion|falling debris|metal clanging", r"BLLT|GUNRif_Rifle (bullets|fire)|receiving|ricochet"),
 "blast": ("a big explosion", "a distant explosion, rumbling thunder|a machine gun firing|rocket launch|a car crash, crunching metal", r"EXPLReal|R30-0|R28-38|R09-4[789]|R09-5[023]|R29-59|G33-(03|15|18|21|30)|R12-02"),
 "distant": ("a distant explosion, rumbling thunder", "a big explosion|strong wind|steam hissing out of a pipe", r"G43-14|G33-32|GUNCano_(Dist|Bomb)|fs.209769|fs.320788|G46|R11-54|G33-28"),
 "fireburst": ("whoosh of fire", "jet engine|a rocket engine burning|a fire burning and crackling|a big explosion|steam hissing out of a pipe|strong wind|a distant explosion, rumbling thunder", r"FIREBrst|FIREGas|FIREWhsh|R28-08|fs.2449|fs.2605|R27-33|R09-72|Napalm|R30-15"),
 "fire": ("a fire burning and crackling", "whoosh of fire|strong wind|water running", r"R09-(5[489]|6[01356789]|7[0])|R27-25|R28-02|R30-09|R24-12|FIREBurn|fs.363092|Napalm bomb burn"),
 "hiss": ("steam hissing out of a pipe", "whoosh of fire|strong wind|a vacuum cleaner|radio static and clicks|rain falling|a fire burning and crackling|rocket launch", r"R17-|R18-50|R19-(17|37|39|40)|R28-(07|35|37)|AIR(Brst|Hiss)|G39-2[34]|R30-1[036]|fs.477846|fs.234782|fs.182359"),
 "steamhit": ("steam blast", "steam hissing out of a pipe|a big explosion|whoosh of fire|a car crash, crunching metal|a distant explosion, rumbling thunder|rocket launch|strong wind", r"R20-34|R28-(07|35|37)|AIRBrst|R30-10|G39-15|G43-13"),
 "rocket": ("rocket launch", "a rocket engine burning|whoosh of fire|a big explosion|steam hissing out of a pipe|jet engine", r"AERORckt|FRWK|GUNArtl_Baz|G33-25|fs.8405|fs.8544|fs.528258|fs.494827|WHSH-FIRE|G43-1[35]|Flare gun"),
 "rocketburn": ("a rocket engine burning", "jet engine|strong wind|whoosh of fire|rocket launch|steam hissing out of a pipe|a distant explosion, rumbling thunder", r"AERORckt_(V2|Titan|Atlas|Multiple)|G43-1[35]|fs.494827|fs.8544|R30-1[36]|FIREBrst|R28-37|G33-25"),
 "turbine": ("jet engine", "a vacuum cleaner|a helicopter hovering, rotor blades|a propeller aeroplane flying|a lorry engine running|electric motor", r"G08-2[67]|G09-(01|02|03|08|17|19)|G10-01|R02-(38|42|45)|MOTR(Turb|Comb_Large)|G36-0[123456]|G36-1[78]|R03-07|G07-0[47]|G05-0[56]|G06-15|R21-36|R29-07"),
 "slap": ("a whip crack", "a heavy thud, something heavy dropped on the floor|heavy cloth rustling and dragging|footsteps of boots|metal clanging|a hammer striking|a typewriter", r"R24-18|R26-10|G39-19|R21-43|R24-10|WHIP|R15-(12|15|16|17|21)|R17-50"),
 "work": ("a hammer striking", "metal clanging|chains and a ratchet turning|a machine gun firing|a drill|a car crash, crunching metal|digging in earth with a shovel|a typewriter", r"R15-07|R09-22|MACHCnst|R28-41|R26-21|G40-08|MACHInd|TOOL|R26-19|METLImpt_(Black|Misc)|METLCrsh_Moving|R27-3[79]|R28-57"),
 "missile": ("insects", "a rocket engine burning|steam hissing out of a pipe|electric motor|rocket launch|whoosh of fire|jet engine|a motor scooter|a drill", r"fs.(872856|435589|571077)|R01-30|R27-36|R19-(17|3[789]|4[01])|R30-1[36]|AIRHiss|fs.494827|FIRESizz|FRWKRec_Wh"),
 "rocketpass": ("a rocket flying past", "rocket launch|jet engine|a rocket engine burning|strong wind|a propeller aeroplane flying|a falling bomb whistling", r"R19-(38|41)|Many fireworks|R18-04|GUNArtl_(Large|Shells)|R30-12|R09-84"),
 "whistle": ("a falling bomb whistling", "a rocket flying past|a big explosion|jet engine|strong wind|a propeller aeroplane flying", r"G33-(07|08|12|14)|R12-27|R09-51|EXPLDsgn|GUNCano_8|R02-21"),
 "clank": ("metal clanging", "a heavy metal door sliding|chains and a ratchet turning|a car crash, crunching metal|a hammer striking", r"R(04-50|08-55|09-22|15-0[57]|15-22|16-3[145]|26-14|27-3[79]|19-46)|METL(Impt|Crsh_Heavy)|G26-(02|08|10)|Moving large"),
 "crash": ("a car crash, crunching metal", "a big explosion|metal clanging|falling debris", r"DESTRCrsh|METLCrsh_(Car|Two|Large)|Car Crash|Car crash|R29-(28|32|34|02)|G26-1|R25-09|R16-01|Metal foley"),
 "thud": ("a heavy thud, something heavy dropped on the floor", "footsteps of boots|a hammer striking|a big explosion|digging in earth with a shovel|a heavy metal door sliding|metal clanging", r"G24-|R28-5[56]|R26-06|R27-30|R10-(09|49)|R15-19|R19-19|fs.626405|R29-27"),
 "debris": ("falling debris", "a car crash, crunching metal|a big explosion|digging in earth with a shovel|rain falling|a fire burning and crackling", r"G43-0[1-8]|fs.550342|DIRTMvmt|ROCKCrsh|R09-79|G26-0[46]|fs.5301"),
 "servo": ("electric motor", "a vacuum cleaner|a lorry engine running|a drill", r"fs.683806|R21-36|Electric garage|R18-20|R28-06|G40-0[3459]|R29-06|MACHAppl"),
 "wind": ("strong wind", "steam hissing out of a pipe|rain falling|surf on a beach|jet engine", r"G5[56]-|WIND_|R22-1|R27-2[78]|R21-38|fs.240914"),
 "bigdoor": ("a heavy metal door sliding", "metal clanging|a heavy thud, something heavy dropped on the floor|chains and a ratchet turning|rolling cart", r"G31-(03|20|33|34|40|41|45)|R18-(08|37)|R27-47|R09-(05|06|17)|DOOR(Slid|Metl)|MACHElev|fs.637583"),
 "cloth": ("heavy cloth rustling and dragging", "a heavy thud, something heavy dropped on the floor|digging in earth with a shovel|strong wind|footsteps of boots|rolling cart", r"R24-18|R26-10|R18-(05|1[34]|34|35|33|47)|G39-19|R17-(15|17|26)|R21-42|R10-(12|52)|R12-59|R27-32"),
 "ratchet": ("chains and a ratchet turning", "metal clanging|a hammer striking|a machine gun firing|a drill|rolling cart|radio static and clicks", r"G27-0[1367]|R18-01|R22-39|CHAIN|R26-19|R16-33|fs.454148|GUNMech|R12-26|R27-4[13]|R28-36|BLLTShel"),
 "wheels": ("rolling cart", "a lorry engine running|a train|jet engine|a heavy metal door sliding", r"R29-1[014678]|R20-2[67]|R18-28|R09-32|G09-08|R02-39|R16-21|R17-36"),
 "wet": ("squelching", "water running|insects|footsteps of boots|digging in earth with a shovel|a fire burning and crackling|steam hissing out of a pipe", r"fs.(453769|192146|272224|626405)|G39-(02|14|25)|R23-20|LIQMisc"),
 "dig": ("digging in earth with a shovel", "falling debris|footsteps of boots|heavy cloth rustling and dragging|a heavy thud, something heavy dropped on the floor", r"R08-57|R17-56|R28-57|R29-01|fs.707535|R19-20|R09-55|R23-18|DIRT|R19-19"),
 "insect": ("insects", "electric motor|a propeller aeroplane flying|a motor scooter", r"fs.(872856|435589|571077|761559|459476)|R01-(26|30|4[25689])|R27-36|R28-1[567]"),
 "fall": ("a propeller aeroplane diving", "a propeller aeroplane flying|engine sputtering|a helicopter hovering, rotor blades|jet engine|a rocket flying past", r"G02-(02|08|12|13|19|2[034])|G04-(02|12|16|17)|AEROProp|G01-(08|12|13)|R02-(27|40)"),
 "creak": ("old metal creaking and groaning", "metal clanging|a heavy metal door sliding|insects", r"Steel gird|CAR CRUSH|R16-(30|42)|G27-0[25]|Jail|R26-05|R28-03|R29-47|R18-46|fs.637583"),
 "radio": ("radio static and clicks", "steam hissing out of a pipe|a typewriter|electric motor|metal clanging|rain falling|chains and a ratchet turning", r"fs.(47646|522164|524205|760245|766954)|COM|R18-(11|23)|R20-19"),
}
OTHERS = ["surf on a beach", "a drill", "a vacuum cleaner", "rain falling", "a piano playing", "a man speaking", "a dog barking", "a lorry engine running", "birds singing", "a crowd cheering", "a train",
          "church bells ringing", "a typewriter", "water running", "a horse trotting", "glass breaking"]

_refs = {}
def refs(j, kind, clean=False):
    """Pictures of real recordings of this kind: name, CLAP. At most 60."""
    if kind not in _refs:
        f = [p.replace("\\", "/") for p in sorted(glob.glob(ROOT + "ia/*/*.wav")) + sorted(glob.glob(ROOT + "fs/*.ogg"))]; pat = re.compile(KINDS[kind][2])
        f = [p for p in f if pat.search("fs." + os.path.basename(p) if "/fs/" in p else os.path.basename(p))]; f = [f[int(i)] for i in np.linspace(0, len(f) - 1, min(len(f), 60))]; out = []
        for p in f:
            at = "r" + os.path.basename(p)
            if at in j.said and not clean:
                if not any(float(j.said[at] @ r[1]) > .96 for r in out): out.append((p[len(ROOT):], j.said[at], None))
                continue
            x = decode(p); e, h = C.env(x, 100); e = C.uniform_filter1d(e ** 2, 40); a = max(0, int(np.argmax(e[20:] if len(e) > 60 else e)) + (20 if len(e) > 60 else 0) - 20) * h; y = x[a:a + 6 * SR]
            y = y * 10 ** ((-24 - C.lufs(y)) / 20)
            j._keep(at, lambda: j.ear(y))
            if any(float(j.ear(y) @ r[1]) > .96 for r in out): continue    # the tapes hold many a recording twice: one of each, or they seem closer together than they are
            out.append((p[len(ROOT):], j.ear(y), y if clean else None))
        _refs[kind] = out
    return _refs[kind]
def far_from(v, R): return 1 - float(np.mean(np.sort([v @ r for r in R])[-3:]))
def words_of(kind): w, tw, _ = KINDS[kind]; return w, tw.split("|")
def hear(j, v, kind):
    """Its place among twenty descriptions, and what beat it."""
    own, twins = words_of(kind); far = [w for w in OTHERS + ["jet engine", "a helicopter hovering, rotor blades", "a big explosion", "strong wind", "metal clanging"] if w != own and w not in twins]
    s = {w: float(v @ j.words("the sound of " + w)) for w in [own] + twins + far}; best = sorted(s, key=s.get, reverse=True); k = best.index(own); above = best[:k]
    return k + 1, [w for w in above if w not in twins], k == 0 or all(w in twins for w in above)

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
    if g.get("hear") != "wet":          # a breath may come and go; an engine or a fire may not
        w = C.uniform_filter1d(e ** 2, 3)[1:-1] if len(e) > 6 else e ** 2; r = float(10 * np.log10(w.max() / w.min())); 
        if r > 7: out.append(f"swells and sinks by {r:.0f} dB")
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
# Copies. A take is cut into half-second pieces and each is slid over the whole of the other, so a later start, a longer cut or a place deep inside a loop hides nothing.
LOW, PIECE = 8000, 4000; SPEEDS = [s / 2 for s in range(-6, 7) if s]
def thin(x, st=0):
    """At 8 kHz, twice: its upper part, where no two recordings agree by chance, and the whole, where a worn or wavering copy still agrees. st: at another tape speed, semitones."""
    x = resample_poly(np.asarray(x, np.float64), 1, 6)
    if st: x = np.interp(np.arange(0, len(x) - 1, 2 ** (st / 12)), np.arange(len(x)), x)
    x = np.pad(x, (0, max(0, PIECE - len(x)))); band = lambda a: sosfiltfilt(butter(3, [a, 3600], "band", fs=LOW, output="sos"), x); return np.stack([np.diff(band(250), prepend=0), band(60)]).astype(np.float32)
class Waves:
    """Sounds laid ready to be compared against, by name."""
    def __init__(self, j): self.T = j.torch; self.dev = j.dev; self.by = {}
    def add(self, name, t):
        T = self.T; m = 2 ** int(np.ceil(np.log2(t.shape[1] + PIECE))); c = np.concatenate([np.zeros((2, 1)), np.cumsum(t.astype(np.float64) ** 2, 1)], 1); e = np.sqrt(np.maximum(c[:, PIECE:] - c[:, :-PIECE], 0)); E = np.full((2, m), np.inf, np.float32)
        E[:, :e.shape[1]] = np.maximum(e, e.max(1, keepdims=True) * .1 + 1e-9); b = self.by.setdefault(m, ([], [], [])); b[0].append(name); b[1].append(T.fft.rfft(T.from_numpy(t).to(self.dev), m)); b[2].append(T.from_numpy(E).to(self.dev))
    def copies(self, t, leave=(), bands=2):
        """Every sound here that holds a piece of this one: [(name, how well the waves agree, seconds into this one, seconds into that one)], the surest first."""
        T = self.T; out = []; at = np.arange(0, t.shape[1] - PIECE + 1, PIECE // 2); p = np.stack([t[:, i:i + PIECE] for i in at], 1); e = np.sqrt((p ** 2).sum(2)); on = e[1] > e[1].max() * .1; at = at[on] / LOW; p = T.from_numpy(p[:, on] / np.maximum(e[:, on, None], 1e-9)).to(self.dev)
        for m, (names, Y, E) in self.by.items():
            F = T.conj(T.fft.rfft(p, m)); k = max(1, 2 ** 26 // (len(at) * m))
            for i in range(0, len(names), k):
                y, e = T.stack(Y[i:i + k]), T.stack(E[i:i + k]); r = [[q.cpu().numpy() for q in (T.fft.irfft(y[:, b, None] * F[b][None], m).abs() / e[:, b, None]).max(2)] for b in range(bands)]
                for q, n in enumerate(names[i:i + k]):
                    if n in leave: continue
                    v, w = r[0][0][q], r[0][1][q] / LOW; b = int(v.argmax())
                    if v[b] > .75: out.append((n, float(v[b]), float(at[b]), float(w[b]))); continue
                    if bands < 2: continue
                    v, w = r[1][0][q], r[1][1][q] / LOW; z = np.where(v > .3)[0]      # many pieces that all lie equally far along: one recording, however worn (a steady engine agrees with another all over the place, not in one)
                    if not len(z): continue
                    g = max((z[np.abs(w[z] - at[z] - w[c] + at[c]) < .03] for c in z), key=len); b = int(g[v[g].argmax()])
                    if v[b] > .5 and (len(g) >= max(5, len(z) / 6) or len(g) >= 3 and len(g) >= len(at) / 2): out.append((n, float(v[b]), float(at[b]), float(w[b])))
        return sorted(out, key=lambda c: -c[1])
def told(c): return f"a copy of {c[0]} ({c[1]:.2f} at {c[2]:.1f} s, there at {c[3]:.1f} s)"
def stretch(spec, at, seconds):
    """Which seconds of its tape a take holds; None for one made of many."""
    if "@" not in spec or spec.startswith("model/"): return None
    _, a, b, o = C.parse(spec); return at, at + min(seconds, (b - a) if b and b - a < seconds else seconds, o.get("len", seconds)) * 2 ** (o.get("st", 0) / 12)
def c_tape(own, others):
    """own: (tape, its stretch). Two takes may come from one tape, never from the same seconds of it."""
    for n, tape, r in others:
        if tape == own[0] and r and own[1] and min(r[1], own[1][1]) - max(r[0], own[1][0]) > .05: return f"the same seconds of {os.path.basename(tape)} as {n}"
    return None
def old_bank(new):
    """The bank's other sounds: name and waves."""
    import concurrent.futures as cf
    A = HERE_REPO + "/assets/audio/"; f = [e["File"] for e in json.load(open(A + "bank.json", encoding="utf8")) if e["Group"] not in new]
    with cf.ThreadPoolExecutor(6) as ex: return list(zip(f, ex.map(lambda n: thin(decode(A + n)), f)))
def c_words(j, v, kind):
    k, above, ok = hear(j, v, kind); return None if ok else f"heard as {above[0]}"
# Kinds that truly sound alike or share recordings: one may stand nearer to the other without being wrong.
ALIKE = """turbine jet jetground heli helistart prop propstart servo hiss wind|rocketburn jet jetground rocket rocketpass fireburst hiss steamhit wind fall distant missile prop|slap cloth thud strikes crash clank dig|work clank ratchet crash strikes dig sputter heavygun bigdoor slap|missile insect hiss rocket rocketpass servo jetground
fireburst jet rocketburn|radio hiss wind jetground turbine missile|fall helistart propstart turbine|ratchet crash sputter hiss|jet jetground rocket rocketpass fall wind distant|jetground heli helistart prop propstart servo wind hiss|heli helistart prop propstart sputter fall|prop propstart sputter fall helistart
helistart propstart sputter|propstart sputter wheels|sputter heavygun wheels|heavygun strikes blast ratchet|strikes blast debris clank crash|blast distant fireburst crash steamhit debris thud rocket|distant steamhit fireburst wind rocket thud
fireburst fire hiss steamhit rocket rocketpass wind|fire hiss wind debris cloth|hiss steamhit wind rocket cloth radio|steamhit rocket crash|rocket rocketpass whistle|rocketpass whistle fall insect|clank crash bigdoor ratchet thud dig
crash debris bigdoor thud|thud dig cloth bigdoor wet debris|debris dig cloth wheels|servo insect wheels ratchet|bigdoor wheels creak ratchet cloth|cloth dig wet ratchet wheels|ratchet wheels creak radio wet dig|wet dig insect creak radio|insect radio creak""".replace("\n", "|").split("|")
def alike(a, b): return any((r := l.split())[0] == a and b in r or r[0] == b and a in r for l in ALIKE)
WEAK = "whistle debris servo wet dig creak work missile rocketburn".split()      # these know their own less than four times in ten: they can't claim another's
_lim = {}
def limits(j, kind):
    """From the real ones themselves: how often the words name one rightly, and how often check 8 lets one by."""
    if kind not in _lim:
        R = refs(j, kind); _lim[kind] = (float(np.mean([hear(j, r[1], kind)[2] for r in R])), float(np.mean([c_real(j, r[1], kind, {os.path.basename(r[0])}) is None for r in R])))
    return _lim[kind]
def c_real(j, v, kind, own):
    """Nearer to recordings of its own kind than to any that it has no business sounding like."""
    D = {k: [r[1] for r in refs(j, k) if os.path.basename(r[0]) not in own] for k in KINDS if k == kind or not (alike(k, kind) or k in WEAK)}; d = {k: far_from(v, R) for k, R in D.items() if len(R) >= 5 or k == kind}
    if len(D[kind]) < 5: return None
    k = min(d, key=d.get); return None if k == kind or d[k] > d[kind] - .02 else f"nearer to {k} ({d[k]:.2f}) than to {kind} ({d[kind]:.2f})"
def c_record(q, j, kind): _refs.pop(kind, None); m = float(np.median([j.clean(r[2])[3] for r in refs(j, kind, True)])); _refs.pop(kind); return None if q[3] >= m - .5 else f"recorded at {q[3]:.1f}, real ones {m:.1f}"

def floor_of(file):
    """The tape's hiss where it is quietest, after the same cleaning its takes had."""
    x = C.hp(decode(file).astype(np.float64), 30); e, h = C.env(x, 50); d = C.db(e); run = d[d > -88]
    if len(run) <= 20: return None
    q = np.percentile(run, 4); m = C.uniform_filter1d(np.where(d > -88, d, 0), 8); i = int(np.argmin(np.abs(m - q))); z = x[max(0, i - 4) * h:(i + 4) * h]; return float(min(q, C.db(np.sqrt((C.dehiss(z, x, sure=True) ** 2).mean()))))
def store(y, path, g):
    """As it goes into the game: 24 kHz for a far one; 6 s and longer as Ogg. Gives back what the game will hear."""
    rate = 24000 if g.get("far") else SR; ring = len(y) / SR >= 5.995 and g["kind"] == "loop"; z = np.concatenate([y[-SR // 10:], y, y[:SR // 10]]) if ring else y; z = resample_poly(z, 1, 2) if rate != SR else z; z = np.clip(np.round(z * 32767), -32768, 32767).astype("<i2"); os.makedirs(os.path.dirname(path), exist_ok=True)
    ogg = len(y) / SR >= 5.995; path += ".ogg" if ogg else ".wav"; pad = rate // 10 if ring else 0      # Ogg spoils a file's two ends: a loop carries a tenth of a second of its other end at each, and the game trims it off (SoundBank.LoopPad)
    if ogg: subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", str(rate), "-ac", "1", "-i", "-", "-map_metadata", "-1", "-fflags", "+bitexact", "-c:a", "libvorbis", "-q:a", "4" if rate == SR else "5", path], input=z.tobytes(), check=True)
    else:
        import wave
        with wave.open(path, "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate); w.writeframes(z.tobytes())
    x = decode(path).astype(np.float64); k = pad * SR // rate
    if k: w = np.linspace(0, 1, k); pre = x[:k]; x = x[k:len(x) - k]; x[-k:] = x[-k:] * (1 - w) + pre * w      # and its last tenth glides into what was stored before its start, so the join is whole
    return path, x

def pick(names):
    """Picks for these groups (all), in the recipe's order. What the other groups kept and every older sound in the bank still count against copies."""
    j = Judge(); R = C.read_recipe(); out = ROOT + "picked.json"; trust = {}
    try: P = json.load(open(out, encoding="utf8"))
    except OSError: P = {}
    waves = Waves(j); tapes = []
    for n, t in old_bank(R): waves.add(n, t)
    def keep(n, g, t): waves.add(n, g); tapes.append((n, t["file"], stretch(t["spec"], t["at"], t["seconds"])))
    for name in P:
        if name in R and name not in (names or R):
            for k, t in enumerate(t for t in P[name]["takes"] if t.get("kept")): keep(f"{name}/{t['i']:02d}", thin(decode(next(f for f in [t["path"]] + glob.glob(f"{HERE_REPO}/assets/audio/{name}__{k}.*") if os.path.exists(f)))), t)      # as tried, or as already placed
    for name in names or R:
        g = R[name]; cand = json.load(open(f"{C.TAKES}{name}/cut.json")); kind = g["hear"]; kept, notes = [], []; sure, fair = limits(j, kind); trust[kind] = (round(sure, 2), round(fair, 2))
        for c in cand:
            raw = decode(f"{C.TAKES}{name}/{c['i']:02d}.wav").astype(np.float64); want = C.level([raw], g); y, pressed = C.loud(raw, want, g["kind"] == "loop"); made = c["spec"].startswith("model/")
            path, z = store(y, f"{ROOT}tried/{name}/{c['i']:02d}", g); z = z[:len(y)]; v = j.ear(z); own = {os.path.basename(f) for f in c["file"].split(" + ")}; fl = None if made or " + " in c["file"] else floor_of(ROOT + c["file"])
            if fl is not None: fl += want - C.lufs(decode(ROOT + c["file"])[int(c["at"] * SR):int((c["at"] + c["seconds"]) * SR)].astype(np.float64))
            bad = {"clean": c_clean(z, g, raw), "loud": c_loud(z, g, want), "noise": c_noise(z, g, fl), "reach": c_reach(z, g), "loop": c_loop(z, g, name), "tone": c_tone(z, g),
                   "words": c_words(j, v, kind) if sure >= .6 else None, "real": c_real(j, v, kind, own) if fair >= .6 else None}
            bad = {k: w for k, w in bad.items() if w}; n = dict(i=c["i"], spec=c["spec"], file=c["file"], at=c["at"], seconds=round(len(z) / SR, 2), level=round(want, 1), pressed=round(pressed, 1), path=path, distance=round(far_from(v, [r[1] for r in refs(j, kind) if os.path.basename(r[0]) not in own]), 3), bad=bad)
            notes.append(n); n["_"] = (z, v)
        # the recipe's order; a run of tries by the model among themselves: nearest to the real recordings first
        order, k = [], 0
        while k < len(notes):
            m = k
            while m < len(notes) and notes[m]["spec"].startswith("model/"): m += 1
            order += sorted(notes[k:m], key=lambda n: n["distance"]) if m > k and not g.get("as_written") else notes[k:m] or [notes[k]]; k = max(m, k + 1)
        for n in order:
            z, v = n.pop("_")
            if n["bad"] or len(kept) >= g["takes"]: continue
            t = thin(z); w = [c_tape((n["file"], stretch(n["spec"], n["at"], n["seconds"])), tapes)] + [told(c) for c in waves.copies(t)[:2]] + [f"too like {m} ({float(v @ o):.3f})" for m, o in kept if float(v @ o) > .985]; w = [q for q in w if q]
            if not w and not n["spec"].startswith("model/") and len(z) < 6 * SR: w = [f"{told(c)}, {s:+} semitones" for s in SPEEDS for c in waves.copies(thin(z, s), bands=1)[:1]]
            if w: n["bad"]["copy"] = "; ".join(w)
            else: kept.append((f"{name}/{n['i']:02d}", v)); n["kept"] = True; keep(kept[-1][0], t, n)
        P[name] = dict(need=g["takes"], have=len(kept), takes=notes); json.dump(P, open(out, "w", encoding="utf8"), indent=1); j.save()
        print(f"{name}: {len(kept)} of {g['takes']}" + "".join(f"\n    {n['i']:02d} {n['spec'][:46]}: " + "; ".join(f"{k}: {w}" for k, w in n["bad"].items()) for n in notes if n["bad"]), flush=True)
    print("on real recordings of each kind: how often the words are right, and how often the likeness check lets one by (under 0.6 it has no say):", trust)

def prove():
    """Each check has to refuse the file made to fail it, and let a good one by."""
    A = HERE_REPO + "/assets/audio/"; j = Judge(); rows = []; G = lambda k, **o: dict(kind=k, seconds=1, level="A", **o); say = lambda n, bad, good: rows.append((n, bad, good)) or print(("ok  " if bad and not good else "FAULT ") + f"{n}: the bad one: {bad}; the good one: {good}", flush=True)
    cutof = lambda n, i=0: decode(f"{C.TAKES}{n}/{i:02d}.wav").astype(np.float64); lev = lambda y, l=-20, loop=False: C.press(y * 10 ** ((l - C.lufs(y, loop)) / 20))[0]
    b = lev(cutof("bomb_burst_near")); clipped = np.clip(b * 12, -.8, .8); say("clean: clipped", c_clean(clipped * .8, G("shot")), c_clean(b, G("shot")))
    say("clean: late and cut off", c_clean(np.concatenate([np.zeros(2400), b[:40000]]), G("shot")), c_clean(b, G("shot")))
    say("loudness", c_loud(b * 1.4, G("shot"), -20), c_loud(b, G("shot"), -20))
    hiss = b + np.random.default_rng(1).normal(0, .02, len(b)); say("noise", c_noise(hiss, G("shot"), C.db(.02)), c_noise(b, G("shot"), -75))
    old = decode(A + "exp_81_body__0.wav").astype(np.float64); say("small speakers: our old 81 mm body", c_reach(C.lp(old, 120, 4), G("shot")), c_reach(b, G("shot")))
    lp = lev(cutof("sparrow_near"), -20, True); say("loop: ours of 4 s", c_loop(decode(A + "tank_engine_pick__0.wav").astype(np.float64), G("loop")), c_loop(lp, G("loop")))
    say("loop: five turns of 4 s", c_loop(np.tile(lp[:4 * SR], 5), G("loop")), c_loop(lp, G("loop")))
    sw = lp * np.linspace(.5, 1, len(lp)); say("loop: louder at its end", c_loop(sw, G("loop")), c_loop(lp, G("loop")))
    wh = lp + .06 * np.sin(2 * np.pi * 3000 * np.arange(len(lp)) / SR); say("whine", c_tone(wh, G("loop")), c_tone(lp, G("loop")))
    t = [decode(f"{A}body_thud_pick__{i}.wav").astype(np.float64) for i in range(5)]
    def copy(x, y, speeds=(0,)): W = Waves(j); W.add("it", thin(y)); return "; ".join(told(c) for s in speeds for c in W.copies(thin(x, s), bands=1 if s else 2)) or None
    tape = lambda n, a, l: decode(C.find(n), ss=a, t=l).astype(np.float64)
    say("copies: the five body_thud_pick", copy(t[0], t[1], SPEEDS), copy(b, cutof("bomb_burst_near", 1), SPEEDS)); say("copies: at another tape speed", copy(resample_poly(b, 1260, 1189), b, SPEEDS), copy(b, cutof("bomb_burst_near", 2), SPEEDS))
    say("copies: one dive on two tapes, half a second apart", copy(tape("G04-16", 15.8, 5.7), tape("G04-17", 2.5, 5.5)), copy(tape("G04-16", 15.8, 5.7), tape("G04-12", 3, 6.5)))
    say("copies: a short cut deep inside a long one", copy(tape("G27-01", 11.75, 2.5), tape("G27-01", 7.7, 7)), copy(tape("G27-01", 11.75, 2.5), tape("R22-39", 1.1, 7)))
    say("copies: the same seconds of a tape", c_tape(("x", (11.75, 14.3)), [("another", "x", (7.7, 14.7))]), c_tape(("x", (11.75, 14.3)), [("another", "x", (7.7, 11.75)), ("a third", "y", (7.7, 14.7))]))
    lorry = decode(C.find("R20-30"), ss=5, t=9).astype(np.float64); p = cutof("sparrow_pass_low"); say("words: a lorry named jet", c_words(j, j.ear(lev(lorry)), "jet"), c_words(j, j.ear(lev(p)), "jet"))
    say("words: a rifle being loaded named explosion", c_words(j, j.ear(lev(decode(glob.glob(ROOT + "ia/SSE_Library_GUNS/GUNMech_Loading a*")[0], t=6).astype(np.float64))), "blast"), c_words(j, j.ear(b), "blast"))
    say("real: a lorry among jets", c_real(j, j.ear(lev(lorry)), "jet", set()), c_real(j, j.ear(lev(p)), "jet", {"G09-14_F-86 Fast Fly By.wav"}))
    print("(thrown out, refuses nothing: Audiobox)", end=" ")
    rough = C.lp(b, 900) + np.random.default_rng(2).normal(0, .03, len(b)); say("recording: muffled and hissing", c_record(j.clean(rough), j, "blast"), c_record(j.clean(b), j, "blast")); j.save()
    print(sum(1 for r in rows if r[1] and not r[2]), "of", len(rows) - 1, "checks in use caught their bad file and let the good one by")

def final():
    """Every placed file once more, as the game will hear it, and no copy of any other sound in the bank."""
    j = Judge(); R = C.read_recipe(); A = HERE_REPO + "/assets/audio/"; B = json.load(open(A + "bank.json", encoding="utf8")); bad = 0; mine = []; all_ = []
    for e in B:
        x = decode(A + e["File"]).astype(np.float64); g = R.get(e["Group"])
        if g and g["kind"] == "loop" and e["File"].endswith(".ogg"): k = SR // 10; w = np.linspace(0, 1, k); pre = x[:k]; x = x[k:-k].copy(); x[-k:] = x[-k:] * (1 - w) + pre * w
        v = j.ear(x); all_.append((e["File"], x, v, bool(g)))
        if not g: continue
        lv = [C.lufs(y, g["kind"] == "loop") for n, y, _, _ in all_ if n.startswith(e["Group"] + "__")]; w = [c_clean(x, g), c_reach(x, g), c_loop(x, g, e["Group"]), c_tone(x, g), f"{max(lv) - min(lv):.1f} dB apart in its group" if max(lv) - min(lv) > 1 else None, None if abs(len(x) / SR - e["Seconds"]) < .02 else "its length is wrong in the list"]
        w = [q for q in w if q]; bad += bool(w)
        if w: print(e["File"], "; ".join(w), flush=True)
    src = json.load(open(A + "sources_v0310.json", encoding="utf8")); rows = [(r["file"], r["from_"][0]["page"] + " " + r["from_"][0]["title"], stretch(r["cut_as"], r["cut_at"], r["seconds"])) for v in src.values() for r in v]
    for i, r in enumerate(rows):
        w = c_tape(r[1:], rows[:i])
        if w: print("copies:", r[0], w, flush=True); bad += 1
    W = Waves(j); T = {n: thin(x) for n, x, _, _ in all_}; seen = set(); [W.add(n, t) for n, t in T.items()]
    for n, x, _, own in all_:
        if not own: continue
        got = W.copies(T[n], (n,)) + ([c for s in SPEEDS for c in W.copies(thin(x, s), (n,), 1)] if len(x) < 6 * SR else [])
        for c in got:
            if frozenset((n, c[0])) not in seen: seen.add(frozenset((n, c[0]))); bad += 1; print("copies:", n, told(c), flush=True)
    j.save(); print(sum(1 for a in all_ if a[3]), "new files looked at,", bad, "with a fault")

if __name__ == "__main__":
    quiet()
    if sys.argv[1:2] == ["prove"]: prove()
    elif sys.argv[1:2] == ["pick"]: pick(sys.argv[2:])
    elif sys.argv[1:2] == ["final"]: final()
    else: sys.exit(__doc__)
