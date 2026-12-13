"""Make the public download: a zip that a stranger unpacks anywhere and double-clicks.

    python tools/publish_itch.py          E:/Dirtside-data/itch/promised-ground-windows/ and promised-ground-windows-<v0.1>-<date>.zip beside it (Build 5: the version from Directory.Build.props)
    python tools/publish_itch.py --all    a folder with every asset in it, no zip: to see with tools/trace_files.py what a battle opens

Nothing is uploaded. The owner's own build (tools/publish_play.py) is never touched. No downloads: .NET's runtime pack must be on this PC already.
Without the official BRUTAL logo and NOTICE.txt in assets/brand the zip is marked NOT FOR RELEASE (BRUTAL License 2.2 and 2.3).
"""
import fnmatch, json, os, re, shutil, subprocess, sys, time, zipfile
from game_version import NUMBER, SHOWN  # Build 5: Directory.Build.props
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); GAME = os.path.join(HERE, "src", "Dirtside"); OUT = r"E:\Dirtside-data\itch"; NUGET = os.path.join(os.path.expanduser("~"), ".nuget", "packages")
NAME = re.search(r'const string Name = "([^"]+)"', open(os.path.join(GAME, "Homes.cs"), encoding="utf-8").read())[1]; SHORT = NAME.lower().replace(" ", "-") + "-windows"
# What the game never opens (traced on the 4 December download). Everything else in assets ships, so a new model isn't forgotten.
LEAVE = """
volumes/*
CREDITS.md
brand/README.md
""".split()
DATA = ["battle", "paint", "credits.txt", "bug_names.json", "online.json", "interface.json", "comments.json"]  # v0.2.1: the bugs' own words; v0.3: online play's numbers and the server address; v0.3.2 (contract): the interface's numbers and words (the play copy always had them: data/ whole); v0.3.10: what the soldiers say

def run(*a): subprocess.run(a, check=True)
def text(path, s): os.makedirs(os.path.dirname(path), exist_ok=True); open(path, "w", encoding="utf-8", newline="\r\n").write(s)
def copy(a, b): os.makedirs(os.path.dirname(b), exist_ok=True); shutil.copyfile(a, b)
def size(d): return sum(os.path.getsize(os.path.join(r, f)) for r, _, fs in os.walk(d) for f in fs)

def licences(to):
    """The licence of everything in the folder, as each package brings it. The same file from several packages goes in once."""
    have = set(); made = json.load(open(os.path.join(GAME, "obj", "project.assets.json"), encoding="utf-8"))
    def put(path, name):
        b = open(path, "rb").read()
        if b in have: return
        have.add(b); copy(path, os.path.join(to, name))
    for lib, what in sorted(made["libraries"].items()):
        if what["type"] != "package": continue
        d = os.path.join(NUGET, what["path"].replace("/", os.sep)); ours = lib.startswith("Ahwoo.")
        for f in what["files"]:
            if re.search("licen[sc]e|notice", f, re.I) and re.search(r"\.(txt|md)$", f, re.I): n = os.path.basename(f); put(os.path.join(d, f.replace("/", os.sep)), ("BRUTAL " + n if n in ("LICENSE.txt", "NOTICE.txt") else n) if ours else f"{lib.split('/')[0]} {n}")
    pack = runtime(); put(os.path.join(pack, "LICENSE.TXT"), ".NET LICENSE.txt"); put(os.path.join(pack, "THIRD-PARTY-NOTICES.TXT"), ".NET THIRD-PARTY-NOTICES.txt"); copy(os.path.join(HERE, "data", "credits.txt"), os.path.join(to, "CREDITS.txt"))

def runtime():
    have = subprocess.run(["dotnet", "msbuild", os.path.join(GAME, "Dirtside.csproj"), "-getProperty:BundledNETCoreAppPackageVersion"], capture_output=True, text=True, check=True).stdout.strip(); d = os.path.join(NUGET, "microsoft.netcore.app.runtime.win-x64", have)
    if not os.path.isdir(d): sys.exit(f"The package Microsoft.NETCore.App.Runtime.win-x64 {have} (.NET itself, about 30 MB, from nuget.org) is not on this PC. Ask before downloading it.")
    return d

def visual_c(game):
    """Microsoft's Visual C++ files, which jolt, shaderc, glfw and others need and not every PC has. From Visual Studio's own Redist folder: those may be given along with a program."""
    import glob
    found = sorted(glob.glob(r"C:\Program Files*\Microsoft Visual Studio\*\*\VC\Redist\MSVC\*\x64\Microsoft.VC*.CRT"), key=lambda d: [int(x) for x in re.search(r"MSVC\\([\d.]+)", d)[1].split(".")])
    if not found: sys.exit("Visual Studio's Redist folder with the Visual C++ files isn't on this PC, and the download must have them.")
    for n in ("msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll"): copy(os.path.join(found[-1], n), os.path.join(game, n))
def main():
    whole = "--all" in sys.argv; runtime(); brand = os.path.join(HERE, "assets", "brand"); fit = all(os.path.isfile(os.path.join(brand, n)) for n in ("brutal_logo.png", "NOTICE.txt")); mark = "" if fit else " NOT FOR RELEASE"
    os.makedirs(OUT, exist_ok=True); new = os.path.join(OUT, SHORT + ("-all" if whole else "") + " (being made)"); shutil.rmtree(new, ignore_errors=True); game = os.path.join(new, NAME); packed = os.path.join(new, "packed"); t = time.time()
    # An ordinary build first: it packs the volumes and compiles the shaders, and checks that they come back the same.
    run("dotnet", "build", os.path.join(GAME, "Dirtside.csproj"), "-c", "Release", "-v", "q", "-nologo", "-clp:ErrorsOnly"); run(os.path.join(GAME, "bin", "Release", "net10.0", "Dirtside.exe"), "--pack", packed)
    run("dotnet", "publish", os.path.join(GAME, "Dirtside.csproj"), "-c", "Release", "-r", "win-x64", "--self-contained", f"-p:PublicName={NAME}", "-o", game, "-v", "q", "-nologo", "-clp:ErrorsOnly")
    shutil.rmtree(os.path.join(game, "shaders"), ignore_errors=True); shutil.copytree(os.path.join(GAME, "shaders"), os.path.join(game, "shaders")); shutil.move(os.path.join(packed, "compiled"), os.path.join(game, "shaders", "compiled"))
    for r, _, fs in os.walk(os.path.join(HERE, "assets")):
        for f in fs:
            p = os.path.join(r, f); rel = os.path.relpath(p, os.path.join(HERE, "assets")).replace(os.sep, "/")
            if not any(fnmatch.fnmatch(rel, x) for x in (LEAVE[:1] if whole else LEAVE)): copy(p, os.path.join(game, "assets", rel))
    shutil.move(os.path.join(packed, "volumes"), os.path.join(game, "assets", "volumes")); shutil.rmtree(packed)
    for n in os.listdir(os.path.join(HERE, "data")) if whole else DATA: a, b = os.path.join(HERE, "data", n), os.path.join(game, "data", n); shutil.copytree(a, b) if os.path.isdir(a) else copy(a, b)
    for r, _, fs in os.walk(game):
        for f in fs:
            if f.endswith((".pdb", ".xml")) or f == "createdump.exe": os.remove(os.path.join(r, f))
    made = subprocess.run(["git", "-C", HERE, "log", "-1", "--format=%h"], capture_output=True, text=True, check=True).stdout.strip(); changed = subprocess.run(["git", "-C", HERE, "status", "--porcelain", "-uno"], capture_output=True, text=True, check=True).stdout.strip()
    day = time.strftime("%Y-%m-%d"); text(os.path.join(game, "version.txt"), f"{NAME} {SHOWN} ({NUMBER})\n{time.strftime('%Y-%m-%d %H:%M')}, {made}{' with changes' if changed else ''}{mark}\n"); licences(os.path.join(game, "LICENSES"))
    text(os.path.join(game, "README.txt"), open(os.path.join(HERE, "tools", "itch_readme.txt"), encoding="utf-8").read().replace("{NAME}", NAME).replace("{DAY}", day)); fit and copy(os.path.join(brand, "NOTICE.txt"), os.path.join(game, "NOTICE.txt"))
    visual_c(game); needs(game); check(game); now = os.path.join(OUT, SHORT + ("-all" if whole else "") + mark); shutil.rmtree(now, ignore_errors=True)
    if os.path.exists(now): sys.exit(f"{now} is in use, so the new one waits in {new}")
    os.rename(new, now); game = os.path.join(now, NAME); n = sum(len(f) for _, _, f in os.walk(game)); print(f"{now}: {n} files, {size(game) / 1e6:.0f} MB")
    if whole: return
    z = os.path.join(OUT, f"{SHORT}-{SHOWN}-{day}{mark}.zip"); part = z + ".part"
    with zipfile.ZipFile(part, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as f:
        for r, _, fs in os.walk(game):
            for x in sorted(fs): p = os.path.join(r, x); f.write(p, os.path.relpath(p, now))
    os.replace(part, z); print(f"{z}: {os.path.getsize(z) / 1e6:.0f} MB. Made in {time.time() - t:.0f} s")
    # The owner (5 December 2026): the zip is what goes to the Desktop; no unpacked copy stays on E:. --keep keeps it (tools/try_itch.py needs the zip only).
    if "--keep" not in sys.argv: shutil.rmtree(now); print(f"{now}: removed, only the zip stays")

def needs(game):
    """Every file the game opens (tools/release_needs.txt), every shader compiled, every volume the battle packs: one missing stops the packing."""
    import glob
    gone = []
    from release_needs import lines  # tools/release_needs.txt (v0.1.2: the tracks' lists folded in)
    for l in lines():
        if not glob.glob(os.path.join(game, l.replace("/", os.sep))): gone.append(l)
    sources = [f for f in os.listdir(os.path.join(GAME, "shaders")) if f.endswith((".vert", ".frag", ".comp"))]; made = glob.glob(os.path.join(game, "shaders", "compiled", "*.spv"))
    if len(made) < len(sources): gone.append(f"shaders/compiled: {len(made)} compiled of {len(sources)} shaders")
    for n in sources:
        if not os.path.isfile(os.path.join(game, "shaders", n)): gone.append("shaders/" + n)
    for n in DATA:
        if not os.path.exists(os.path.join(game, "data", n)): gone.append("data/" + n)
    if not os.path.isfile(os.path.join(game, NAME + ".exe")): gone.append(NAME + ".exe")
    if gone: sys.exit("The game would miss these, so nothing was packed:\n  " + "\n  ".join(gone))
    print(f"needs: all {len(lines())} files the game opens are there, and {len(made)} compiled shaders")

def check(game):
    """Nothing that names this PC or its owner, and nothing that isn't meant to be there."""
    who = [w for w in {os.environ.get("USERNAME", ""), os.environ.get("COMPUTERNAME", ""), "Dirtside-data", "WinterLine"} if len(w) > 3]; bad = []
    for r, _, fs in os.walk(game):
        for x in fs:
            p = os.path.join(r, x); b = open(p, "rb").read()
            for w in who:
                if w.encode() in b or w.encode("utf-16-le") in b: bad.append(f"{os.path.relpath(p, game)} says {w!r}")
            if x.lower().endswith((".pdb", ".py", ".blend", ".log")): bad.append(os.path.relpath(p, game))
    for b in bad: print("LOOK:", b)
main()
