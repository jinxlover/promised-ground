"""Make the build the owner plays.

    python tools/publish_play.py [FOLDER]

Publishes Release to E:/Dirtside-data/play/Dirtside with its data and assets. The build that stands there is deleted once the new one is made (the owner keeps no previous builds for now). It is made beside first, so a failed publish leaves the old build alone. Needs the .NET 10 runtime, which is on this PC.
FOLDER: somewhere else than E:/Dirtside-data/play, to try a build before the owner gets it.
"""
import os, re, shutil, subprocess, sys, time
from game_version import NUMBER, SHOWN  # Build 5: Directory.Build.props
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); OUT = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else r"E:\Dirtside-data\play"
NOW, OLD, NEW = (os.path.join(OUT, n) for n in ("Dirtside", "Dirtside (previous)", "Dirtside (being made)"))

def main():
    os.makedirs(OUT, exist_ok=True); shutil.rmtree(NEW, ignore_errors=True)
    subprocess.run(["dotnet", "publish", os.path.join(HERE, "src", "Dirtside", "Dirtside.csproj"), "-c", "Release", "-o", NEW, "-v", "q", "-nologo", "-clp:ErrorsOnly"], check=True)
    # Shaders that were deleted from the source could linger in a build folder: take them as they stand.
    shutil.rmtree(os.path.join(NEW, "shaders")); shutil.copytree(os.path.join(HERE, "src", "Dirtside", "shaders"), os.path.join(NEW, "shaders"))
    for folder, leave in (("data", ("old",)), ("assets", ())): shutil.copytree(os.path.join(HERE, folder), os.path.join(NEW, folder), ignore=shutil.ignore_patterns(*leave, "__pycache__"))
    made = subprocess.run(["git", "-C", HERE, "log", "-1", "--format=%h %s"], capture_output=True, text=True, check=True).stdout.strip()
    name = re.search(r'const string Name = "([^"]+)"', open(os.path.join(HERE, "src", "Dirtside", "Homes.cs"), encoding="utf-8").read())[1]
    with open(os.path.join(NEW, "version.txt"), "w", encoding="utf-8") as f: f.write(f"{name} {SHOWN} ({NUMBER})\n{time.strftime('%Y-%m-%d %H:%M')}\n{made}\n")
    try:
        # The owner (5 December 2026): no copies of previous builds until they say so; disk space.
        if os.path.exists(NOW): os.rename(NOW, OLD + " ~"); shutil.rmtree(OLD + " ~")
        shutil.rmtree(OLD, ignore_errors=True)
    except OSError as e: sys.exit(f"The old build is in use (is the game open?), so the new one waits in {NEW}: {e}")
    os.rename(NEW, NOW); print(f"{NOW}: {made}")
main()
