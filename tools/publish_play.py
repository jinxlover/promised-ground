"""Make the build the owner plays.

    python tools/publish_play.py [FOLDER]

Publishes Release to Promised Ground/play/Dirtside in the user's own folder, with its data and assets (since v0.3.11: before, it stood on a USB hard disk, which made every start slow). The build that stands there is deleted once the new one is made (the owner keeps no previous builds for now). It is made beside first, so a failed publish leaves the old build alone. Needs the .NET 10 runtime, which is on this PC.
FOLDER: somewhere else than that, to try a build before the owner gets it.
    python tools/publish_play.py --check GAME    only checks a made copy (GAME: the folder with Dirtside.exe) against tools/release_needs.txt

v0.1.1b (the missing fire): the copy is checked against tools/release_needs.txt, as tools/publish_itch.py does, before it replaces the owner's build.
A file listed there and missing from the copy (git-ignored ones like assets/volumes/blaze.wlvol most of all) stops the publish, and the owner's build stays as it was.
"""
import glob, os, re, shutil, subprocess, sys, time
from game_version import NUMBER, SHOWN  # Build 5: Directory.Build.props
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); OUT = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 and sys.argv[1] != "--check" else os.path.join(os.path.expanduser("~"), "Promised Ground", "play")
PACKED = r"E:\Dirtside-data\cache\volumes-packed"
NOW, OLD, NEW = (os.path.join(OUT, n) for n in ("Dirtside", "Dirtside (previous)", "Dirtside (being made)"))

def missing(game):
    """The lines of tools/release_needs.txt with no file in the game folder (a line with * needs at least one), as tools/publish_itch.py needs() reads them."""
    gone = []
    from release_needs import lines  # tools/release_needs.txt (v0.1.2: the tracks' lists folded in)
    for l in lines():
        if l.startswith(("assets/volumes/dynamic/", "shaders/compiled/")): continue  # made only by publish_itch.py's packing run; a play build makes them itself (Render/DynamicFx.cs cache, ShaderC at startup)
        if l and not l.startswith("#") and not glob.glob(os.path.join(game, l.replace("/", os.sep))): gone.append(l)
    if not os.path.isfile(os.path.join(game, "Dirtside.exe")): gone.append("Dirtside.exe")
    return gone

def main():
    os.makedirs(OUT, exist_ok=True); shutil.rmtree(NEW, ignore_errors=True)
    subprocess.run(["dotnet", "publish", os.path.join(HERE, "src", "Dirtside", "Dirtside.csproj"), "-c", "Release", "-o", NEW, "-v", "q", "-nologo", "-clp:ErrorsOnly"], check=True)
    # Shaders that were deleted from the source could linger in a build folder: take them as they stand.
    shutil.rmtree(os.path.join(NEW, "shaders")); shutil.copytree(os.path.join(HERE, "src", "Dirtside", "shaders"), os.path.join(NEW, "shaders"))
    # v0.3.11 (load): the smoke's volumes packed, as the public download has them: 33 MB instead of 1.6 GB, which a cold start read from the hard disk. Packed once, and again when one changes.
    subprocess.run(["dotnet", "build", os.path.join(HERE, "src", "Dirtside", "Dirtside.csproj"), "-c", "Release", "-v", "q", "-nologo", "-clp:ErrorsOnly"], check=True)
    subprocess.run([os.path.join(HERE, "src", "Dirtside", "bin", "Release", "net10.0", "Dirtside.exe"), "--pack-volumes", PACKED], check=True)
    for folder, leave in (("data", ("old",)), ("assets", ("volumes",))): shutil.copytree(os.path.join(HERE, folder), os.path.join(NEW, folder), ignore=shutil.ignore_patterns(*leave, "__pycache__"))
    os.makedirs(os.path.join(NEW, "assets", "volumes")); [shutil.copy2(v, os.path.join(NEW, "assets", "volumes")) for v in glob.glob(os.path.join(PACKED, "*.wlvol"))]
    made = subprocess.run(["git", "-C", HERE, "log", "-1", "--format=%h %s"], capture_output=True, text=True, check=True).stdout.strip()
    name = re.search(r'const string Name = "([^"]+)"', open(os.path.join(HERE, "src", "Dirtside", "Homes.cs"), encoding="utf-8").read())[1]
    with open(os.path.join(NEW, "version.txt"), "w", encoding="utf-8") as f: f.write(f"{name} {SHOWN} ({NUMBER})\n{time.strftime('%Y-%m-%d %H:%M')}\n{made}\n")
    if gone := missing(NEW):
        shutil.rmtree(NEW, ignore_errors=True)
        sys.exit("The game would miss these, so nothing was published (the build that stands there is untouched):\n  " + "\n  ".join(gone))
    try:
        # The owner (5 December 2026): no copies of previous builds until they say so; disk space.
        if os.path.exists(NOW): os.rename(NOW, OLD + " ~"); shutil.rmtree(OLD + " ~")
        shutil.rmtree(OLD, ignore_errors=True)
    except OSError as e: sys.exit(f"The old build is in use (is the game open?), so the new one waits in {NEW}: {e}")
    os.rename(NEW, NOW); print(f"{NOW}: {made}")

if len(sys.argv) > 2 and sys.argv[1] == "--check":
    if gone := missing(os.path.abspath(sys.argv[2])): sys.exit("Missing:\n  " + "\n  ".join(gone))
    print("All files the game opens are there.")
else: main()
