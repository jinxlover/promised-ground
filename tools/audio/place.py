"""Put the picked v0.3.10 takes into the game: files, bank list, their rows in data/audio.json, and who made what (docs: 16-sound-pipeline.md, 5.2 step 7).

    python tools/audio/place.py [GROUP...]     (check.py pick first)
    python tools/audio/place.py rows            only the rows in data/audio.json, after changing a level in ROWS

Every group is levelled as one, stored (6 s and longer as Ogg, far ones at 24 kHz), and measured once more as stored. Run again after a change: it
replaces its own files, bank rows and credits, and touches nobody else's. Where each take came from: assets/audio/sources_v0310.json, for programs, and the
table in assets/CREDITS.md, for people.
"""
import json, os, re, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cut as C, check as K
from judge import ROOT, decode, quiet
REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")).replace("\\", "/"); OUT = REPO + "/assets/audio/"
HEAD = "## v0.3.10 sounds (aircraft, their loads, the strip, the Rocket bug, wrecks, the radio)"

# The game's rows. loud: how loud it is heard within "ref" metres, in LUFS (the 155 mm burst is about -19, a tank's engine -26, a rifle -29); the row's
# "db" is worked out from that and the file's own level. far: the group heard from far off.
A, B, G = dict(nearEnd=120, farFull=500), dict(nearEnd=60, farFull=350), dict(nearEnd=100, farFull=450)
ROWS = {
 "sparrow_engine": dict(takes="sparrow_near", far="sparrow_far", cat="aircraft", loud=-34, ref=90), "sparrow_idle": dict(cat="aircraft", loud=-33, ref=25), "sparrow_start": dict(cat="aircraft", loud=-33, ref=25, max=4),
 "sparrow_takeoff": dict(cat="aircraft", loud=-30, ref=60, max=4, **{"class": 1}), "sparrow_pass_low": dict(cat="aircraft", loud=-24, ref=90, max=2, **{"class": 1, "pass": True}),
 "sparrow_pass_high": dict(cat="aircraft", loud=-25, ref=90, max=2, **{"class": 1, "pass": True}), "sparrow_climb": dict(cat="aircraft", loud=-25, ref=90, max=4, **{"class": 1}),
 "sparrow_land": dict(cat="aircraft", loud=-29, ref=40, max=4), "sparrow_stop": dict(cat="aircraft", loud=-30, ref=25, max=4), "sparrow_hurt": dict(cat="aircraft", loud=-31, ref=40),
 "cannon_air": dict(takes="cannon_air_near", far="cannon_air_far", cat="weapons", loud=-23, ref=40, max=6, **G, **{"class": 1}), "cannon_strikes": dict(cat="debris", loud=-26, ref=15, max=6),
 "bomb_release": dict(cat="debris", loud=-36, ref=8, max=6, **{"class": 3}), "bomb_fall": dict(cat="weapons", loud=-28, ref=30, max=4), "bomb_burst": dict(takes="bomb_burst_near", far="bomb_burst_far", cat="explosions", loud=-21, ref=35, max=8, **A, **{"class": 1}),
 "bomblets": dict(takes="bomblets_near", far="bomblets_far", cat="explosions", loud=-21, ref=35, max=4, **A, **{"class": 1}), "fire_bomb": dict(takes="fire_bomb_near", far="fire_bomb_far", cat="explosions", loud=-21, ref=35, max=6, **A, **{"class": 1}),
 "fire_strip": dict(cat="fire", loud=-29, ref=15), "smoke_pop": dict(cat="explosions", loud=-28, ref=12, max=6), "clinker_drop": dict(cat="debris", loud=-27, ref=25, max=4), "smoke_run": dict(cat="fire", loud=-37, ref=10),
 "rocket_leave": dict(cat="weapons", loud=-25, ref=25, max=6, **{"class": 1}), "rocket_fly": dict(cat="weapons", loud=-29, ref=25, fadeOut=0.15), "rocket_burst": dict(takes="rocket_burst_near", far="rocket_burst_far", cat="explosions", loud=-21, ref=30, max=8, **A, **{"class": 1}),
 "big_bomb_thud": dict(cat="debris", loud=-27, ref=15, max=2, **{"class": 1}), "big_bomb": dict(takes="big_bomb_near", far="big_bomb_far", cat="explosions", loud=-16, ref=120, max=2, nearEnd=200, farFull=700, **{"class": 1}), "earth_rain": dict(cat="debris", loud=-32, ref=15, max=4, **{"class": 3}),
 "billygoat_engine": dict(takes="billygoat_near", far="billygoat_far", cat="aircraft", loud=-33, ref=45, **B), "billygoat_idle": dict(cat="aircraft", loud=-32, ref=20), "billygoat_start": dict(cat="aircraft", loud=-30, ref=25, max=4),
 "billygoat_pass": dict(cat="aircraft", loud=-25, ref=45, max=2, **{"class": 1, "pass": True}), "billygoat_stop": dict(cat="aircraft", loud=-31, ref=25, max=4), "chin_gun": dict(takes="chin_gun_near", far="chin_gun_far", cat="weapons", loud=-25, ref=40, max=6, **G, **{"class": 1}),
 "chin_gun_turn": dict(cat="vehicles", loud=-42, ref=5, fadeOut=0.1), "fan_wash": dict(cat="aircraft", loud=-36, ref=25),
 "lifter_engine": dict(takes="lifter_near", far="lifter_far", cat="aircraft", loud=-34, ref=55, **B), "lifter_start": dict(cat="aircraft", loud=-29, ref=30, max=4), "lifter_pass": dict(cat="aircraft", loud=-25, ref=55, max=2, **{"class": 1, "pass": True}), "lifter_stop": dict(cat="aircraft", loud=-30, ref=30, max=4),
 "lifter_touch": dict(cat="debris", loud=-32, ref=10, max=4), "lifter_ramp": dict(cat="debris", loud=-34, ref=8, max=4), "lifter_door": dict(cat="debris", loud=-36, ref=8, max=4), "rope_out": dict(cat="footsteps", loud=-38, ref=6, max=4, **{"class": 3}),
 "rope_slide": dict(cat="footsteps", loud=-40, ref=5, max=4, **{"class": 4}), "rope_land": dict(cat="footsteps", loud=-38, ref=5, max=6, **{"class": 4}), "cargo_set": dict(cat="footsteps", loud=-36, ref=6, max=4, **{"class": 3}),
 "hangar_winch": dict(cat="debris", loud=-35, ref=8, max=3, **{"class": 3}), "strip_lay": dict(cat="debris", loud=-31, ref=10, max=3, **{"class": 3}), "hangar_work": dict(cat="debris", loud=-40, ref=8), "load_bomb": dict(cat="debris", loud=-35, ref=8, max=3, **{"class": 3}),
 "load_belt": dict(cat="debris", loud=-37, ref=6, max=3, **{"class": 3}), "strip_roll": dict(cat="vehicles", loud=-33, ref=10),
 "aabug_idle": dict(cat="bugs", loud=-41, ref=8), "aabug_dig": dict(cat="bugs", loud=-33, ref=12, max=3), "aabug_rise": dict(cat="bugs", loud=-27, ref=25, max=3, cooldown=3, mustPlay=True, **{"class": 1}), "aabug_launch": dict(cat="bugs", loud=-21, ref=25, max=4, **{"class": 1}),
 "aamissile_fly": dict(takes="aamissile_near", far="aamissile_far", cat="weapons", loud=-28, ref=40, nearEnd=60, farFull=300, fadeOut=0.15), "aamissile_pass": dict(cat="weapons", loud=-24, ref=40, max=3, **{"class": 1, "pass": True}), "aamissile_spent": dict(cat="weapons", loud=-32, ref=20, max=3),
 "aabug_grow": dict(cat="bugs", loud=-36, ref=8, max=2, **{"class": 3}), "aabug_death": dict(cat="bugs", loud=-33, ref=10, max=3),
 "aa_burst": dict(takes="aa_burst_near", far="aa_burst_far", cat="explosions", loud=-19, ref=45, max=4, **A, **{"class": 1}), "craft_hit": dict(cat="debris", loud=-23, ref=30, max=4, **{"class": 1}), "craft_burn": dict(cat="fire", loud=-27, ref=30),
 "sparrow_fall": dict(cat="aircraft", loud=-23, ref=60, max=3, **{"class": 1}), "fans_fall": dict(cat="aircraft", loud=-23, ref=60, max=3, **{"class": 1}), "craft_crash": dict(takes="craft_crash_near", far="craft_crash_far", cat="explosions", loud=-18, ref=50, max=3, **A, **{"class": 1}),
 "wreck_burn": dict(cat="fire", loud=-30, ref=12), "wreck_settle": dict(cat="debris", loud=-38, ref=6, max=3, **{"class": 4}),
 "radio_open": dict(cat="ui", loud=-36, max=2, stepBack=True, cooldown=2, **{"class": 0}), "radio_close": dict(cat="ui", loud=-40, max=2, **{"class": 0}), "radio_bed": dict(cat="ui", loud=-48, max=1, **{"class": 0}), "radio_urgent": dict(cat="ui", loud=-34, max=2, stepBack=True, cooldown=2, **{"class": 0}),
 "radio_yes": dict(cat="ui", loud=-38, max=2, **{"class": 0}), "radio_no": dict(cat="ui", loud=-38, max=2, **{"class": 0}),
}
ORDER = ["takes", "far", "cat", "db", "nearEnd", "farFull", "ref", "pitch", "vol", "max", "class", "loop", "pass", "stepBack", "fadeOut", "cooldown", "mustPlay"]

def origin(S, made, f):
    """One recording: what it is called, where it is, its licence."""
    if f.startswith("model/"):
        m = made[f[6:-4]]; o = dict(title="made with Stable Audio 3 Medium", words=m["words"], seed=m["seed"], steps=m["steps"], licence="Stability AI Community License: the maker of a sound owns it", page="https://huggingface.co/stabilityai/stable-audio-3-medium")
        if m["started_from"]: o["started_from"] = origin(S, made, C.find(C.parse(m["started_from"])[0])[len(ROOT):]); o["change"] = m["change"]
        return o
    e = S[f[3:]] if f.startswith("ia/") else S[f[:-4]]; import html
    t = e.get("title"); return dict(title=html.unescape(re.sub(r"^Freesound - ", "", t)) if t else os.path.splitext(os.path.basename(e["file"]))[0], licence=e["licence"], page=e["page"], date=e["date"], **({"preview": True} if e.get("preview") else {}))

def main(only):
    P = json.load(open(ROOT + "picked.json", encoding="utf8")); R = C.read_recipe(); S = {**json.load(open(ROOT + "sources.json", encoding="utf8")), **json.load(open(ROOT + "sources_fs.json", encoding="utf8"))}
    try: made = json.load(open(ROOT + "model/made.json", encoding="utf8"))
    except OSError: made = {}
    J = OUT + "sources_v0310.json"
    try: src = json.load(open(J, encoding="utf8"))
    except OSError: src = {}
    for name in only or R:
        g = R[name]; loop = g["kind"] == "loop"; kept = [t for t in P[name]["takes"] if t.get("kept")]
        for f in os.listdir(OUT):
            if re.match(re.escape(name) + r"__\d+\.(wav|ogg)$", f): os.remove(OUT + f)
        src.pop(name, None)
        if not kept: print(name, "has nothing: silent"); continue
        raw = [decode(f"{C.TAKES}{name}/{t['i']:02d}.wav").astype(np.float64) for t in kept]; want = C.level(raw, g); rows = []
        for k, (t, y) in enumerate(zip(kept, raw)):
            y, _p = C.loud(y, want, loop)
            path, z = K.store(y, f"{OUT}{name}__{k}", g); z = z[:len(y)]; bad = [w for w in (K.c_clean(z, g, raw[k]), K.c_loud(z, g, want)) if w]
            if bad: print("  !", name, k, bad)
            spec = t["spec"]; o = [origin(S, made, f) for f in t["file"].split(" + ")]; _, a, b, op = (None, 0, None, {}) if g["kind"] == "many" else C.parse(spec)
            if "layer" in op: o.append(dict(origin(S, made, C.find(C.parse(op["layer"][0])[0])[len(ROOT):]), layer_db=op["layer"][1]))
            rows.append(dict(file=os.path.basename(path), seconds=round(len(z) / C.SR, 2), loudness=round(want, 1), cut_at=t["at"], cut_as=spec, loop=loop, from_=o))
        src[name] = rows; print(f"{name}: {len(rows)} takes at {want:.1f} LUFS", flush=True)
    src = {k: src[k] for k in R if k in src}; json.dump(src, open(J, "w", encoding="utf8", newline="\n"), indent=0, ensure_ascii=False)
    # the bank's list, in the way it is already written
    bp = OUT + "bank.json"; text = open(bp, encoding="utf8").read(); bank = [e for e in json.loads(text) if e["Group"] not in R]
    for name, rows in src.items():
        for r in rows:
            o = r["from_"]; m = any(x["title"].startswith("made with") for x in o)
            says = (f"{len(o)} bursts laid one after another: " if R[name]["kind"] == "many" else "") + "; ".join((f"{x['title']} ({x['licence']})" if not x["title"].startswith("made with") else "made with Stable Audio 3 Medium" + (f", from {x['started_from']['title']} (CC0 1.0)" if "started_from" in x else "")) for x in (o[:3] if R[name]["kind"] == "many" else o)) + (" and others, all CC0 1.0" if R[name]["kind"] == "many" else "")
            bank.append(dict(Group=name, File=r["file"], Source=says, Recorded=not m, Loop=r["loop"], Seconds=r["seconds"]))
    one = text.lstrip().startswith("[{"); open(bp, "w", encoding="utf8", newline="\n").write(json.dumps(bank, ensure_ascii=False) if one else json.dumps(bank, indent=2, ensure_ascii=False) + ("\n" if text.endswith("\n") else ""))
    rows_json(src, R); credits(src, R)
    size = sum(os.path.getsize(OUT + r["file"]) for v in src.values() for r in v); print(f"{len(src)} sounds, {sum(len(v) for v in src.values())} takes, {size / 1e6:.1f} MB, {sum(r['seconds'] for v in src.values() for r in v) / 60:.1f} minutes")

def rows_json(src, R):
    """data/audio.json: our rows, one a line, at the end of "sounds"; nothing else in the file is touched."""
    p = REPO + "/data/audio.json"; t = open(p, encoding="utf8", newline="").read(); nl = "\r\n" if "\r\n" in t else "\n"; D = json.loads(t); lines = []
    for n, r in ROWS.items():
        r = dict(r); near = r.setdefault("takes", n)
        if near not in src: continue
        if r.get("far") and r["far"] not in src: del r["far"]
        r["db"] = round(2 * (r.pop("loud") - src[near][0]["loudness"] - D["categories"][r["cat"]]["db"])) / 2; r["db"] = int(r["db"]) if r["db"] == int(r["db"]) else r["db"]
        if R[near]["kind"] == "loop": r["loop"] = True
        else: r.setdefault("pitch", 0.2 if r["cat"] == "ui" else 0.5); r.setdefault("vol", 0.5 if r["cat"] == "ui" else 1.0); r.setdefault("class", 2)
        lines.append("    " + json.dumps(n) + ": " + json.dumps({k: r[k] for k in ORDER if k in r}))
    t = re.sub(r"(?m)^    \"(?:" + "|".join(ROWS) + r")\": \{.*\},?\r?\n", "", t); t = re.sub(r",(\r?\n  \},\r?\n  \"scene\")", r"\1", t)   # ours, each on one line, out
    end = re.compile(r"\r?\n  \}").search(t, t.index('"sounds"')); t = t[:end.start()] + "," + nl + ("," + nl).join(lines) + t[end.start():]
    say = " v0.3.10: the rows from sparrow_engine to radio_no are written by tools/audio/place.py (aircraft, what they drop, the strip, the Rocket bug and its missile, wrecks, the radio); each is silent until the game asks for it."
    if "tools/audio/place.py" not in t[:t.index('"master"')]: k = t.index('",', t.index('"_"') + 6); t = t[:k] + say + t[k:]
    json.loads(t); open(p, "w", encoding="utf8", newline="").write(t)

def credits(src, R):
    p = REPO + "/assets/CREDITS.md"; t = open(p, encoding="utf8", newline="").read(); nl = "\r\n" if "\r\n" in t else "\n"; out = [HEAD, "", "Cut by tools/audio/cut.py from tools/audio/takes_v0310.json. Film-studio tapes: the USC School of Cinematic Arts' Gold, Red and Sunset Editorial libraries, digitised from tapes provided by Craig Smith of USC, marked CC0 1.0 on archive.org. Freesound: CC0 1.0 on each one's own page (its free preview was used). Model: made on our own PC with Stable Audio 3 Medium (Stability AI Community License); not CC0. The same list for programs, with the seconds each was cut at and the words given to the model: assets/audio/sources_v0310.json.", "", "| File | Sound | From | Licence | Where |", "|---|---|---|---|---|"]
    for n, rows in src.items():
        for r in rows:
            o = r["from_"]; far = [x["started_from"] for x in o if "started_from" in x]; o = o + far; c = lambda f: "; ".join(dict.fromkeys(f(x) for x in o)).replace("|", "/")
            out.append(f"| {r['file']} | {n.replace('_', ' ')} | {c(lambda x: x['title'])} | {c(lambda x: 'Stability AI Community License' if x['title'].startswith('made with') else x['licence'])} | {c(lambda x: x['page'])} |")
    block = nl.join(out) + nl; i = t.find(HEAD)
    if i >= 0: j = t.find(nl + "## ", i + 5); t = t[:i] + block + (t[j:] if j >= 0 else "")
    else: t = t.rstrip() + nl + nl + block
    open(p, "w", encoding="utf8", newline="").write(t)

if __name__ == "__main__":
    quiet()
    if sys.argv[1:] == ["rows"]: rows_json(json.load(open(OUT + "sources_v0310.json", encoding="utf8")), C.read_recipe())      # only the levels in data/audio.json
    else: main(sys.argv[1:])
