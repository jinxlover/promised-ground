"""Try the public download as on a stranger's PC, hidden and silent.

    python tools/run.py --gpu --max 20 -- python tools/try_itch.py ZIP_OR_FOLDER WHERE [--trace] [--keep] -- --play-smoke "{out}" [more of the game's arguments]

Unpacks it below WHERE under a name with spaces and foreign letters, makes it read-only, and starts it with empty settings, cache and temp folders,
without .NET, the Vulkan SDK or anything else of this PC in PATH. {out} is a folder for pictures. --keep: what is unpacked there already stays.
With --trace every file it opens is written down (tools/trace_files.py) and sorted: its own folder, the empty folders, Windows, the graphics driver, and the rest.
Afterwards: was anything in its own folder changed, what did it write, and does anything it wrote name this PC or its user?
"""
import os, re, shutil, stat, subprocess, sys, zipfile
a = sys.argv[1:]; own, game = a[:a.index("--")], a[a.index("--") + 1:]; trace, keep = "--trace" in own, "--keep" in own; what, where = [os.path.abspath(x) for x in own if not x.startswith("--")]
home = os.path.join(where, "Žluťoučký kůň å 遊戯"); fresh = {n: os.path.join(where, "empty", n.lower()) for n in ("APPDATA", "LOCALAPPDATA", "TEMP")}; out = os.path.join(where, "out")

def free(d):
    for r, ds, fs in os.walk(d):
        for f in fs: os.chmod(os.path.join(r, f), stat.S_IWRITE)
def rm(d): free(d); shutil.rmtree(d, ignore_errors=True)
def listing(d): return {os.path.relpath(os.path.join(r, f), d): (os.path.getsize(os.path.join(r, f)), os.path.getmtime(os.path.join(r, f))) for r, _, fs in os.walk(d) for f in fs}

if not keep or not os.path.isdir(home):
    rm(home)
    if what.endswith(".zip"): zipfile.ZipFile(what).extractall(home)
    else: shutil.copytree(what, home)
rm(os.path.join(where, "empty")); rm(out); os.makedirs(out); [os.makedirs(d) for d in fresh.values()]
folder = next(os.path.join(r) for r, _, fs in os.walk(home) if "README.txt" in fs); exe = next(os.path.join(folder, f) for f in os.listdir(folder) if f.endswith(".exe"))
for r, _, fs in os.walk(folder): [os.chmod(os.path.join(r, f), stat.S_IREAD) for f in fs]
subprocess.run(["icacls", folder, "/deny", f"{os.environ['USERNAME']}:(WD,AD)"], stdout=subprocess.DEVNULL, check=True); before = listing(folder)
sys32 = os.path.join(os.environ["SystemRoot"], "System32"); env = {k: v for k, v in os.environ.items() if not re.match("DOTNET|VK_|VULKAN|DIRTSIDE|NUGET|MSBUILD|PYTHON", k, re.I)}
env.update(fresh, TMP=fresh["TEMP"], PATH=sys32 + ";" + os.environ["SystemRoot"]); cmd = [exe] + [x.replace("{out}", out) for x in game]; log = os.path.join(where, "files.txt")
if trace: cmd = [sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), "trace_files.py"), log, "--"] + cmd
try: code = subprocess.run(cmd, env=env, cwd=sys32, stdin=subprocess.DEVNULL).returncode
finally: subprocess.run(["icacls", folder, "/remove:d", os.environ["USERNAME"]], stdout=subprocess.DEVNULL)
print(f"try_itch.py: the game's exit code {code}"); after = listing(folder); print("Its own folder:", "untouched" if after == before else f"CHANGED {sorted(set(after.items()) ^ set(before.items()))[:10]}")
wrote = [os.path.join(r, f) for d in (*fresh.values(), out) for r, _, fs in os.walk(d) for f in fs]; print(f"It wrote {len(wrote)} files:"); seen = {}
for f in wrote: seen.setdefault(os.path.relpath(os.path.dirname(f), where), []).append(os.path.basename(f))
for d, fs in sorted(seen.items()): print(f"   {d}: {len(fs)} ({', '.join(fs[:4])}{', ...' if len(fs) > 4 else ''})")
names = [x for x in {os.environ["USERNAME"], os.environ["COMPUTERNAME"], "COMRAD~1", "Žluťoučký"}]; told = 0
for f in wrote:
    for n, b in ([(i.filename, z.read(i)) for z in [zipfile.ZipFile(f)] for i in z.infolist()] if f.endswith(".zip") else [("", open(f, "rb").read())]):
        for w in names:
            if any(w.lower().encode(c) in b.lower() for c in ("utf-8", "utf-16-le")): told += 1; print(f"NAMES {w}: {os.path.relpath(f, where)} {n}")
print("What it wrote names nobody." if not told else f"{told} times a name was found")
if trace:
    kinds = {"own folder": [], "empty folders": [], "Windows": [], "graphics driver": [], "devices": [], "ELSEWHERE": []}; long = lambda p: os.path.realpath(p).lower(); root = os.environ["SystemRoot"].lower()
    for line in open(log, encoding="utf-8"):
        w, n, p = line.rstrip("\n").split("\t", 2); q = long(p) if re.match("[A-Za-z]:", p) else p.lower()
        k = "own folder" if q.startswith(long(folder)) else "empty folders" if any(q.startswith(long(d)) for d in (*fresh.values(), out)) else "graphics driver" if re.search("nvidia|nvdxcache", q) else "Windows" if q.startswith((root, "\\systemroot", "\\knowndlls")) else "devices" if not re.match("[a-z]:", q) else "ELSEWHERE"; kinds[k].append((w, p))
    for k, v in kinds.items(): print(f"{k}: {len(v)} files opened, {sum(w == 'w' for w, _ in v)} for writing"); [print("   ", w, p) for w, p in v if k in ("ELSEWHERE", "devices") or w == "w" and k in ("own folder", "Windows", "graphics driver")]
sys.exit(code)
