"""Fetch the CC0 recordings the v0.3.10 sounds are cut from (docs: 16-sound-pipeline.md). Nothing signs in anywhere.

    python tools/audio/fetch.py tapes      the USC film-school tapes on archive.org (Gold, Red, SSE), WAV only, checked against archive.org's own md5
    python tools/audio/fetch.py freesound  the previews of the Freesound recordings named in FREESOUND, each only if its own page says CC0 1.0

Everything goes under E:/Dirtside-data/v0310-sound, never into the repo. Run again to carry on: what is there and right is kept.
sources.json and sources_fs.json there list every file: item, licence, page address, date, md5.
"""
import concurrent.futures as cf, datetime, hashlib, json, os, re, sys, threading, urllib.parse, urllib.request
ROOT = "E:/Dirtside-data/v0310-sound/"
# Whole groups of tapes that hold what we need. Left out: music, voices, crowds, trains and the like.
TAPES = r"""GOLD_TAPE_(01_02|04|05_06|07|08_09|15|24|26|27|31|33|35|36|39|40|43|55_56)
Red_Library_(Air_Industry|Aircraft_|Animals_Misc|Cars_3|Carts|Communications|Crashes|Creaks|Doors|Explosions|Fights|Fire|Foley_Props|Footsteps_[1-4]|Guns_|Impacts|Machines|Metal|Nature_Wind|Tools|Trucks|Weapons_Misc)
SSE_Library_(AIR|AIRCRAFT|BULLETS|CHAINS|COMMUNICATIONS|DESTRUCTION|DIRT_SAND|DOORS|EXPLOSIONS|FIRE|FIREWORKS|FOOTSTEPS|GUNS|ICE|LIQUID_MUD|MACHINES|MECHANICAL|METAL|MOTORS|ROCKS|SWOOSHES|TOOLS|WIND)$""".split()
# Titles that name a film, a series or a studio: their mark can't be trusted, so they are never fetched.
FILM = re.compile(r"star trek|batmobile|sinbad|warner|bonanza|superman|comedy|cartoon|war of the worlds|2010|columbia|partridge|cherry street|fox|voices|scream|talk|movie|narrator|commands", re.I)
FREESOUND = """47646 162242 163119 168079 187734 239596 240914 434099 435589 454148 494827 522164 524205 528258 530163 534856 546806 560510 571077 581097 637583
683806 760245 766954 840511 854186 854476 872856
88461 171246 182359 192146 209769 234782 244926 260555 272224 320788 363092 453769 459476 477846 550342 626405 707535 761559""".split()  # the last line: recordings the owner kept on the board of 5 December
CC0 = "creativecommons.org/publicdomain/zero/1.0"
lock = threading.Lock()

def get(u, t=90): return urllib.request.urlopen(urllib.request.Request(u, headers={"User-Agent": "curl/8"}), timeout=t)
def load(name):
    try: return json.load(open(ROOT + name, encoding="utf8"))
    except OSError: return {}
def save(s, name):
    with lock:
        with open(ROOT + name + ".part", "w", encoding="utf8") as f: json.dump(s, f, indent=0, sort_keys=True)
        os.replace(ROOT + name + ".part", ROOT + name)

def tapes():
    have, jobs = load("sources.json"), []
    for name in sorted(os.listdir(ROOT + "ia_meta")):
        item = name[:-5]
        if not any(re.match(t, item) for t in TAPES): continue
        m = json.load(open(ROOT + "ia_meta/" + name, encoding="utf8"))
        if CC0 not in (m["metadata"].get("licenseurl") or ""): print("not marked CC0, left out:", item); continue
        for f in m["files"]:
            if f["name"].lower().endswith(".wav") and not FILM.search(f["name"]): jobs.append((item, f["name"], int(f["size"]), f["md5"]))
    print(len(jobs), "files,", round(sum(j[2] for j in jobs) / 1e9, 2), "GB", flush=True)
    def one(j):
        item, n, size, md5 = j
        base = os.path.basename(n).replace("?", "_"); path = ROOT + "ia/" + item + "/" + base; key = item + "/" + base
        def note():
            with lock: have[key] = dict(item=item, file=n, licence="CC0 1.0", page="https://archive.org/details/" + item, date=str(datetime.date.today()), md5=md5)
            return 0
        if os.path.exists(path) and os.path.getsize(path) == size and (key in have or hashlib.md5(open(path, "rb").read()).hexdigest() == md5): return 0 if key in have else note()
        os.makedirs(os.path.dirname(path), exist_ok=True)
        for k in range(4):
            try:
                b = get("https://archive.org/download/" + item + "/" + urllib.parse.quote(n), 180).read()
                if hashlib.md5(b).hexdigest() == md5: break
                why = "wrong md5"
            except Exception as e: why = str(e)
        else: print("FAILED", key, why, flush=True); return 1
        open(path, "wb").write(b)
        return note()
    with cf.ThreadPoolExecutor(8) as ex:
        bad = 0
        for i, r in enumerate(ex.map(one, jobs)):
            bad += r
            if i % 50 == 49: save(dict(have), "sources.json"); print(i + 1, "done", flush=True)
    save(have, "sources.json"); print("finished,", bad, "failed")

def freesound():
    have = load("sources_fs.json")
    for i in FREESOUND:
        path = ROOT + f"fs/{i}.ogg"; page = f"https://freesound.org/s/{i}/"
        if f"fs/{i}" in have and os.path.exists(path): continue
        try:
            r = get(page); h = r.read().decode("utf8", "replace"); real = r.geturl()
            if CC0 not in h: print(i, "its page doesn't say CC0: left out"); continue
            u = re.search(r'https://cdn\.freesound\.org/previews/[\w/]+-hq\.(?:ogg|mp3)', h)
            if not u: print(i, "no preview found"); continue
            open(path, "wb").write(get(u[0].replace(".mp3", ".ogg")).read())
            t = re.search(r"<title>([^<]+)", h)
            have[f"fs/{i}"] = dict(item="freesound", file=i, title=(t[1].strip() if t else ""), licence="CC0 1.0", page=real, date=str(datetime.date.today()), preview=True)
            print(i, t and t[1].strip(), real)
        except Exception as e: print(i, "failed:", e)
    save(have, "sources_fs.json")

if __name__ == "__main__": {"tapes": tapes, "freesound": freesound}[sys.argv[1]]()
