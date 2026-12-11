"""The planet look sheet (Build 5, item 32, plan AC section 6): four renders made in Blender from the game's own land.

  A  the wild: ash plain meeting a fungal valley, a spire grove, far smoke columns, the ember sky (a low, film-like tilt of the game camera so the sky shows)
  B  the front: our zigzag trench in grey and char ground, a spoil bank and foxholes in dug tephra, craters, fungal no-man's-land, soldiers and a bug crowd
  C  our base: ship and works stand-ins on dead ash, the burned landing ring with cooled (dark) cracks, fungus beyond the bare ring
  D  close, first-person height: fungus with spores, a spire, a soldier, a red blood pool beside a purple metallic bug-juice pool

Every colour is read from a planet.json "look" block (the art branch's palette by default), so the sheet shows what the data says.
The land comes from `Dirtside.Tool heights` (the game's own heights, ground kinds, water, wet, bare, woods and trees for a seed).

Run it with plain Python from the repo (it builds the land, then runs Blender once per render on the CPU, then lays out the sheet):
    python tools/run.py --max 20 -- python tools/blender/build_looksheet.py [--samples 24] [--width 1280] [--shots ABCDI] [--look PLANET.json] [--round N]
Blender part (called by the above):  blender -b --factory-startup --python tools/blender/build_looksheet.py -- --shot B ...
Outputs in E:/Dirtside-data/build5-prep/look-renders: A_wild.png, B_front.png, C_base.png, D_close.png, inset_ash.png, inset_fungus.png,
look_sheet_rN.png (round N, the next free number: never overwrites an earlier round; the four with insets beside 60_approved_wide.jpg and ring_open.webp). Not approved: only the owner approves.
"""
import json
import math
import os
import struct
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
OUT = "E:/Dirtside-data/build5-prep/look-renders"
ART_LOOK = "E:/Dirtside-data/wt/b5-look-sheet-art/data/battle/planet.json"
BLENDER = "E:/Blender/4.2/blender.exe"
# Where each square of land stands and how fine it is: (--at, across m, step m)
MAN = "soldier_rifle"  # v0.3.7: the old posed soldier statues (WinterLine leftovers) are deleted; the rifleman stands in, in his rest pose
LAND = {"A": ("wild", 6000, 10), "B": ("front", 320, 0.5), "C": ("ship", 480, 1), "D": ("wild", 100, 0.25), "I": ("ship", 20, 0.5)}
NAMES = {"A": "A_wild", "B": "B_front", "C": "C_base", "D": "D_close", "I": "inset"}


def args_after(argv, key, default=None):
    return argv[argv.index(key) + 1] if key in argv else default


# =====================================================================================================================================
# The driver (plain Python): land, renders, sheet
# =====================================================================================================================================
def drive(argv):
    look = args_after(argv, "--look", ART_LOOK if os.path.exists(ART_LOOK) else os.path.join(REPO, "data", "battle", "planet.json"))
    shots = args_after(argv, "--shots", "ABCDI")
    seed = args_after(argv, "--seed", "1")
    samples = args_after(argv, "--samples", "24")
    width = args_after(argv, "--width", "1280")
    os.makedirs(os.path.join(OUT, "land"), exist_ok=True)
    round_ = int(args_after(argv, "--round") or next_round())
    if os.path.exists(os.path.join(OUT, f"look_sheet_r{round_}.png")):
        sys.exit(f"look_sheet_r{round_}.png is an earlier round: never overwritten (pick another --round)")
    tool = None
    for root, _, files in os.walk(os.path.join(REPO, "src", "Dirtside.Tool", "bin")):
        if "Dirtside.Tool.dll" in files:
            tool = os.path.join(root, "Dirtside.Tool.dll")
    if tool is None:
        sys.exit("build src/Dirtside.Tool first (dotnet build src/Dirtside.Tool)")
    for s in shots:
        at, across, step = LAND[s]
        land = os.path.join(OUT, "land", NAMES[s])
        subprocess.run(["dotnet", tool, "heights", "--seed", seed, "--size", "small", "--at", at, "--across", str(across), "--step", str(step), "--out", land], check=True)
        cmd = [BLENDER, "-b", "--factory-startup", "--python", os.path.abspath(__file__), "--", "--shot", s, "--land", land, "--look", look, "--samples", samples, "--width", width]
        print("render", s, flush=True)
        subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL if "--quiet" in argv else None)
    sheet(look, round_)


def next_round():
    """The first round number whose sheet is not there yet: a new round never overwrites an earlier one (OWNER_LOOP.md)."""
    r = 1
    while os.path.exists(os.path.join(OUT, f"look_sheet_r{r}.png")):
        r += 1
    return r


def sheet(look, round_=None):
    r = int(round_) if round_ else next_round()
    path = os.path.join(OUT, f"look_sheet_r{r}.png")
    from PIL import Image, ImageDraw, ImageFont
    def font(size):
        for f in ("C:/Windows/Fonts/segoeui.ttf", "C:/Windows/Fonts/arial.ttf"):
            if os.path.exists(f):
                return ImageFont.truetype(f, size)
        return ImageFont.load_default()
    W = 1280
    def fit(path, w):
        im = Image.open(path).convert("RGB")
        return im.resize((w, round(im.height * w / im.width)), Image.LANCZOS)
    refs = [(os.path.join(REPO, "art", "concept", "60_approved_wide.jpg"), "The battle shot you loved (Build 3, a direction, not a rule)"),
            ("E:/Dirtside-data/build5-prep/shots/ring_open.webp", "Today: Build 4 (reads as an Earth prairie)")]
    renders = [("A_wild.png", "A. The wild: ash plain, fungal valley, spire grove, smoke columns, ember sky"),
               ("B_front.png", "B. The front: trench, spoil bank and foxholes in tephra, craters, fungal no-man's-land"),
               ("C_base.png", "C. Our base: ship and works on dead ash, burned landing ring (cracks cooled, no glow)"),
               ("D_close.png", "D. First-person height: fungus, spores, a spire, a soldier; blood (red) beside bug juice (purple)")]
    insets = [os.path.join(OUT, f) for f in ("inset_ash.png", "inset_fungus.png")]
    tiles = []
    for path, label in refs + [(os.path.join(OUT, f), l) for f, l in renders]:
        if not os.path.exists(path):
            continue
        im = fit(path, W)
        if os.path.basename(path) in [r[0] for r in renders]:
            x = W - 8
            for ins in insets[::-1]:
                if os.path.exists(ins):
                    i = Image.open(ins).convert("RGB")
                    x -= i.width
                    im.paste(i, (x, im.height - i.height - 8))
                    ImageDraw.Draw(im).rectangle([x, im.height - i.height - 8, x + i.width - 1, im.height - 9], outline=(230, 230, 230))
                    x -= 6
        tiles.append((im, label))
    pad, head = 24, 44
    cols = 2
    rows = (len(tiles) + 1) // 2
    cell_h = max(t[0].height for t in tiles) + head
    out = Image.new("RGB", (cols * W + (cols + 1) * pad, 110 + rows * (cell_h + pad)), (24, 22, 22))
    d = ImageDraw.Draw(out)
    d.text((pad, 22), f"Dirtside planet look sheet, round {r} (item 32). Made in Blender from the game's own land; colours from planet.json look. NOT APPROVED.", fill=(235, 230, 225), font=font(26))
    d.text((pad, 62), "Insets (bottom right of each render): a soldier and a bug at about 60 pixels, on ash and on fungus.", fill=(190, 185, 180), font=font(20))
    for k, (im, label) in enumerate(tiles):
        x = pad + (k % cols) * (W + pad)
        y = 110 + (k // cols) * (cell_h + pad)
        d.text((x, y + 6), label, fill=(235, 230, 225), font=font(22))
        out.paste(im, (x, y + head))
    out.save(path)
    print("sheet", path)


# =====================================================================================================================================
# Blender
# =====================================================================================================================================
def blender_main(argv):
    import bpy
    import numpy as np
    from mathutils import Vector, Euler

    shot = args_after(argv, "--shot", "B")
    land_path = args_after(argv, "--land")
    look = json.load(open(args_after(argv, "--look"), encoding="utf-8"))["look"]
    samples = int(args_after(argv, "--samples", "24"))
    width = int(args_after(argv, "--width", "1280"))
    rng = np.random.default_rng(7 + ord(shot))
    S = 0.3  # the game's radiance scale to Blender's (sun 15.5 -> strength about 4.6)

    def col(key, a=1.0):
        c = look[key]
        return (c[0], c[1], c[2], a)

    scn = bpy.context.scene
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)

    # ------------------------------------------------------------------ the land from Dirtside.Tool heights
    meta = json.load(open(land_path + ".json"))
    n, step = meta["n"], meta["step"]
    raw = open(land_path + ".bin", "rb").read()
    assert raw[:8] == b"DSLAND1\0", "not a Dirtside.Tool heights file"
    h = np.frombuffer(raw, dtype=np.float32, count=n * n, offset=64).reshape(n, n).astype(np.float64)
    layers = np.frombuffer(raw, dtype=np.uint8, offset=64 + 4 * n * n).reshape(6, n, n).astype(np.float64) / 255.0
    kind = (layers[0] * 255 + 0.5).astype(int)
    water, wet, bare, road, wood = layers[1], layers[2], layers[3], layers[4], layers[5]
    half = (n - 1) * step / 2
    gx = np.linspace(-half, half, n)
    X, Z = np.meshgrid(gx, gx)  # game x along columns, game z along rows
    base = float(np.median(h))
    H = h - base

    def noise(scale, octaves=3, seed=0):
        """Smooth value noise over the square, 0..1, features about `scale` metres."""
        g = np.random.default_rng(seed)
        total, amp, norm = np.zeros((n, n)), 1.0, 0.0
        for o in range(octaves):
            s = scale / (2 ** o)
            m = max(2, int(2 * half / s) + 2)
            grid = g.random((m + 1, m + 1))
            u = (X + half) / (2 * half) * m
            v = (Z + half) / (2 * half) * m
            i, j = np.clip(u.astype(int), 0, m - 1), np.clip(v.astype(int), 0, m - 1)
            fu, fv = u - i, v - j
            fu, fv = fu * fu * (3 - 2 * fu), fv * fv * (3 - 2 * fv)
            a = grid[j, i] * (1 - fu) + grid[j, i + 1] * fu
            b = grid[j + 1, i] * (1 - fu) + grid[j + 1, i + 1] * fu
            total += (a * (1 - fv) + b * fv) * amp
            norm += amp
            amp *= 0.5
        return total / norm

    def smooth(a, b, x):
        t = np.clip((x - a) / (b - a), 0, 1)
        return t * t * (3 - 2 * t)

    gy, gxx = np.gradient(h, step)
    slope = np.sqrt(gxx ** 2 + gy ** 2)
    ship = np.array(meta["ship"])
    hive = np.array(meta["hive"])
    from_start = np.minimum(np.hypot(X - ship[0], Z - ship[1]), np.hypot(X - hive[0], Z - hive[1]))

    # Living ground (the bugs' world): wet valleys, river banks and woods; about half the planet. Ash on dry plains, basalt on steep and high ground.
    living = np.clip(wet * 1.6 + wood * 1.4 + (noise(260, 3, 11) - 0.5) * 0.9 + smooth(30, 3, np.abs(H - H.min())) * 0.3 - 0.25, 0, 1)
    living = smooth(0.35, 0.65, living) * (1 - smooth(0.35, 0.7, slope))
    basalt = smooth(0.3, 0.75, slope) + smooth(0.6, 0.9, noise(400, 2, 12)) * 0.6 * (1 - living)
    basalt = np.clip(basalt, 0, 1)
    trodden = np.zeros((n, n)); dug = np.zeros((n, n)); burnt = np.zeros((n, n)); flesh = np.zeros((n, n))
    road_m = smooth(0.2, 0.6, road)
    trodden = np.maximum(trodden, road_m)
    # Glow cracks: only in remote volcanic districts, never within 1.5 km of a start (nor inside influence, which lies inside that), never on living ground.
    glow_ok = smooth(1500, 1900, from_start) * smooth(0.62, 0.72, noise(900, 2, 13)) * (1 - living) * (1 - smooth(0.3, 0.6, water))

    cracked = np.zeros((n, n))  # cooled cracks (dark, never glowing): the landing ring
    things = []  # (kind, x, z, yaw, scale, extra)

    def ground_at(x, z):
        i = int(round((x + half) / step)); j = int(round((z + half) / step))
        return H[np.clip(j, 0, n - 1), np.clip(i, 0, n - 1)]

    def dist_to_polyline(pts):
        best = np.full((n, n), 1e9); side = np.zeros((n, n)); along = np.zeros((n, n)); acc = 0.0
        for (ax, az), (bx, bz) in zip(pts[:-1], pts[1:]):
            dx, dz = bx - ax, bz - az; L2 = dx * dx + dz * dz
            t = np.clip(((X - ax) * dx + (Z - az) * dz) / L2, 0, 1)
            px, pz = ax + t * dx, az + t * dz
            d = np.hypot(X - px, Z - pz)
            m = d < best
            best = np.where(m, d, best)
            side = np.where(m, np.sign((X - ax) * dz - (Z - az) * dx), side)
            along = np.where(m, acc + t * math.sqrt(L2), along)
            acc += math.sqrt(L2)
        return best, side, along

    # Which way is the enemy, in the square's own frame (B, C)
    to_hive = hive / (np.linalg.norm(hive) + 1e-9)
    across_dir = np.array([-to_hive[1], to_hive[0]])

    if shot == "B":
        # Our zigzag trench across the middle, facing the Hive. Behind it (ship side) the ground is trodden dead ash; in front, fungus, torn by craters.
        pts = []
        for k in range(-14, 15):
            off = across_dir * k * 11.0 + to_hive * (5.0 if k % 2 else -5.0)
            pts.append((off[0], off[1]))
        d, side, along = dist_to_polyline(pts)
        ahead = (X * to_hive[0] + Z * to_hive[1])
        cut = smooth(1.0, 0.55, d)
        H -= cut * 1.9
        dug = np.maximum(dug, smooth(1.6, 0.8, d))
        # spoil bank: dumped at the back, toward base (a bank, low cover), pale dug tephra
        back = d - 2.6
        bank = np.exp(-(back ** 2) / 1.6) * (ahead < 0) * 1.0
        H += bank * 0.95
        dug = np.maximum(dug, smooth(0.25, 0.6, bank))
        # parapet lip in front
        lip = np.exp(-((d - 1.6) ** 2) / 0.35) * (ahead > 0)
        H += lip * 0.35
        trodden = np.maximum(trodden, smooth(-2, -8, ahead) * smooth(-70, -40, ahead) * (0.6 + 0.4 * noise(20, 2, 21)))
        trodden = np.maximum(trodden, smooth(-2, -70, ahead) * 0.85)
        # no-man's-land: fungal, from 15 m out
        nml = smooth(8, 25, ahead)
        living = np.maximum(living * (1 - smooth(2, -10, ahead)), nml * smooth(0.25, 0.5, noise(35, 3, 22) * 0.6 + 0.55))
        # craters (shelling), in fungus and nearer the trench
        for c in range(34):
            r = rng.uniform(1.6, 4.8)
            a = rng.uniform(-150, 150)
            f = rng.uniform(6, 110)
            cx, cz = across_dir * a + to_hive * f
            win = (np.abs(X - cx) < 4 * r) & (np.abs(Z - cz) < 4 * r)
            ang = np.arctan2(Z - cz, X - cx); ph = rng.uniform(0, 6, 3)
            q = np.hypot(X - cx, Z - cz) / (r * (1 + 0.16 * np.sin(ang * 3 + ph[0]) + 0.09 * np.sin(ang * 5 + ph[1]) + 0.05 * np.sin(ang * 9 + ph[2])))
            q = np.where(win, q, 99.0)
            H += -0.55 * r * np.clip(1 - q * q, 0, 1) ** 1.3 + 0.16 * r * np.exp(-((q - 1.05) ** 2) / 0.05)
            burnt = np.maximum(burnt, smooth(1.5, 0.6, q) * (0.6 + 0.4 * noise(4, 2, 30 + c)))
            burnt = np.maximum(burnt, smooth(3.2, 1.2, q) * smooth(0.45, 0.7, noise(3, 2, 60 + c)) * 0.8)  # scorch flung out in ragged fans
            flesh = np.maximum(flesh, np.exp(-((q - 1.15) ** 2) / 0.04) * (living > 0.3))
            dug = np.maximum(dug, np.exp(-((q - 1.1) ** 2) / 0.08) * 0.6)
        # foxholes: a squad dug in ahead-left of the trench, each pit with its ring of tephra spoil
        for k in range(6):
            fx, fz = across_dir * (-44 + k * 4.2) + to_hive * (14 + (k % 2) * 1.5)
            q = np.hypot(X - fx, Z - fz)
            H += -0.95 * np.clip(1 - (q / 0.75) ** 2, 0, 1) + 0.35 * np.exp(-((q - 1.15) ** 2) / 0.12)
            dug = np.maximum(dug, smooth(1.9, 0.9, q))
            trodden = np.maximum(trodden, smooth(4, 1.5, q) * 0.7)
            things.append((MAN, fx, fz, math.atan2(to_hive[0], to_hive[1]), 1.0, 0.35))
        # men in the trench, facing the Hive
        for k in range(len(pts) - 1):
            (ax, az), (bx, bz) = pts[k], pts[k + 1]
            for t in (0.25, 0.75):
                x, z = ax + (bx - ax) * t, az + (bz - az) * t
                if abs(x * across_dir[0] + z * across_dir[1]) < 75:
                    things.append((MAN, x, z, math.atan2(to_hive[0], to_hive[1]) + rng.normal(0, 0.2), 1.0, 0.9))
        for k in range(10):  # a few behind, walking up
            x, z = across_dir * rng.uniform(-40, 40) + to_hive * rng.uniform(-30, -8)
            things.append((MAN, x, z, math.atan2(to_hive[0], to_hive[1]) + rng.normal(0, 0.3), 1.0, 0.0))
        # the bug crowd, coming in over the fungus
        kinds = ["bug_biter", "bug_biter", "bug_hurrier", "bug_porter", "bug_beadle", "bug_shoveller"]
        for k in range(230):
            a = rng.normal(15, 38)
            f = 62 + abs(rng.normal(0, 26)) + abs(a) * 0.25
            x, z = across_dir * a + to_hive * f
            things.append((kinds[rng.integers(len(kinds))], x, z, math.atan2(-to_hive[0], -to_hive[1]) + rng.normal(0, 0.35), rng.uniform(0.9, 1.15), 0.0))
        # smoke: two burning places among the bugs
        smokes = [(across_dir * 30 + to_hive * 85, 0.9), (across_dir * -55 + to_hive * 120, 0.7)]
    elif shot == "C":
        # Our base: dead ash pad, the burned landing ring round the ship, works on flat pads, fungus beyond the bare ring
        r = np.hypot(X, Z)
        pad = smooth(190, 150, r)
        H = H * (1 - smooth(120, 40, r)) + (H[n // 2, n // 2]) * smooth(120, 40, r)
        trodden = np.maximum(trodden, pad * (0.75 + 0.25 * noise(30, 2, 41)))
        ring = smooth(70, 48, r) * (0.75 + 0.25 * noise(12, 3, 42))
        burnt = np.maximum(burnt, ring)
        living = living * smooth(170, 240, r)
        living = np.maximum(living, smooth(220, 260, r) * smooth(0.3, 0.55, noise(60, 3, 43)))
        # cooled cracks in the ring: dark lines (the owner: no glow within 1.5 km of a start)
        glow_ok[:] = 0
        cracked = smooth(75, 40, r) * smooth(12, 25, r)
        for k in range(4):
            a = k * math.pi / 2 + 0.6
            x, z = math.cos(a) * 95, math.sin(a) * 95
            things.append(("works", x, z, a + math.pi / 2, 1.0, 0.0))
        things.append(("ship", 0, 0, 0.3, 1.0, 0.0))
        for k in range(5):
            a = rng.uniform(0, 2 * math.pi); rr = rng.uniform(60, 130)
            things.append(("truck", math.cos(a) * rr, math.sin(a) * rr, rng.uniform(0, 6.3), 1.0, 0.0))
        for k in range(26):
            a = rng.uniform(0, 2 * math.pi); rr = rng.uniform(25, 140)
            things.append(("worker", math.cos(a) * rr, math.sin(a) * rr, rng.uniform(0, 6.3), 1.0, 0.0))
        # a trench line round the base at 150 m (the base line), with its spoil inward
        pts = [(math.cos(a) * 150, math.sin(a) * 150) for a in np.linspace(0, 2 * math.pi, 41)]
        d, side, along = dist_to_polyline(pts)
        H -= smooth(1.0, 0.55, d) * 1.9
        dug = np.maximum(dug, smooth(1.5, 0.8, d))
        bank = np.exp(-((r - 147.4) ** 2) / 1.4)
        H += bank * 0.9; dug = np.maximum(dug, smooth(0.25, 0.6, bank))
        smokes = [(np.array([-140.0, 90.0]), 0.5)]
    elif shot == "D":
        # Close: trodden ash strip where men came through, fungus on both sides; blood and bug juice side by side
        near = np.hypot(X - 1.0, Z - 4.0)
        water = water * smooth(20, 30, near)
        H = np.where(near < 25, np.maximum(H, H[n // 2, n // 2] - 0.2), H)
        living = np.clip(np.maximum(living, 0.75) * (1 - smooth(4, 1.5, np.abs(X - 1.0)) * 0.9), 0, 1)
        trodden = np.maximum(trodden, smooth(4, 1.5, np.abs(X - 1.0)))
        living *= smooth(1.0, 2.5, np.hypot(X - 3.2, Z - 6.5))
        H = H * 0.6
        things.append((MAN, 0.6, 9.0, math.pi * 0.95, 1.0, 0.0))
        things.append(("bug_biter", 4.5, 13.0, math.pi * 1.4, 1.0, 0.0))
        smokes = [(np.array([-300.0, 1200.0]), 1.6), (np.array([500.0, 1600.0]), 1.4)]
    elif shot == "I":
        smokes = []
    else:  # A: the wild
        # one remote volcanic district in view: cracked rock with thin dull-red lines (more than 1.5 km from any start)
        glow_ok = np.maximum(glow_ok, smooth(650, 200, np.hypot(X + 350, Z - 700)) * smooth(1500, 1900, from_start) * (1 - living) * (1 - smooth(0.3, 0.6, water)))
        basalt = np.maximum(basalt, smooth(750, 250, np.hypot(X + 350, Z - 700)) * 0.8 * (1 - living))
        living = living * smooth(250, 650, np.hypot(X + 350, Z - 700))
        smokes = [(np.array([-420.0, 900.0]), 3.0), (np.array([700.0, 2200.0]), 4.0), (np.array([-1500.0, 2600.0]), 4.5)]

    living = np.clip(living - burnt - dug - trodden * 0.9, 0, 1)
    basalt = np.clip(basalt - living - dug - trodden, 0, 1)
    wet_water = smooth(0.4, 0.6, water)

    # ------------------------------------------------------------------ mesh (game x -> Blender x, game z -> Blender -y, up -> z)
    verts = np.zeros((n * n, 3))
    verts[:, 0] = X.ravel(); verts[:, 1] = -Z.ravel(); verts[:, 2] = H.ravel()
    ii = np.arange(n * n).reshape(n, n)
    quads = np.stack([ii[:-1, :-1], ii[:-1, 1:], ii[1:, 1:], ii[1:, :-1]], -1).reshape(-1, 4)
    mesh = bpy.data.meshes.new("land")
    mesh.vertices.add(n * n)
    mesh.vertices.foreach_set("co", verts.astype(np.float32).ravel())
    mesh.loops.add(quads.size)
    mesh.loops.foreach_set("vertex_index", quads.astype(np.int32).ravel())
    mesh.polygons.add(len(quads))
    mesh.polygons.foreach_set("loop_start", (np.arange(len(quads)) * 4).astype(np.int32))
    mesh.polygons.foreach_set("loop_total", np.full(len(quads), 4, np.int32))
    mesh.update(calc_edges=True)
    mesh.polygons.foreach_set("use_smooth", np.ones(len(quads), bool))
    for name, a in (("living", living), ("basalt", basalt), ("trodden", trodden), ("dug", dug), ("burnt", burnt), ("flesh", flesh), ("water", wet_water), ("glow", glow_ok), ("cracked", np.maximum(cracked, glow_ok)), ("wet", wet), ("road", road_m)):
        at = mesh.attributes.new(name, "FLOAT", "POINT")
        at.data.foreach_set("value", np.clip(a, 0, 1).astype(np.float32).ravel())
    land = bpy.data.objects.new("land", mesh)
    scn.collection.objects.link(land)
    land.data.materials.append(ground_material(look, S))
    sk = bpy.data.meshes.new("skirt")
    R = 60000.0
    sk.from_pydata([(-R, -R, float(H.min()) - 0.5), (R, -R, float(H.min()) - 0.5), (R, R, float(H.min()) - 0.5), (-R, R, float(H.min()) - 0.5)], [], [(0, 1, 2, 3)])
    sk.materials.append(land.data.materials[0])
    skirt = bpy.data.objects.new("skirt", sk); scn.collection.objects.link(skirt)

    # ------------------------------------------------------------------ world, sun, render
    world_setup(scn, look, S, shot)
    sun_d = look["sunToward"]
    el = math.radians(look["sunElevation"])
    to_sun = Vector((sun_d[0], -sun_d[1], 0)).normalized() * math.cos(el) + Vector((0, 0, math.sin(el)))
    sl = bpy.data.lights.new("sun", "SUN")
    sc = look["sun"]; m = max(sc)
    sl.color = (sc[0] / m, sc[1] / m, sc[2] / m); sl.energy = m * S; sl.angle = math.radians(1.2)
    sun = bpy.data.objects.new("sun", sl); scn.collection.objects.link(sun)
    sun.rotation_euler = (-to_sun).to_track_quat("-Z", "Y").to_euler()

    # ------------------------------------------------------------------ dressing: fungus clumps, spires, men, bugs, buildings, smoke
    lib = Library(bpy, look, S, rng)
    lw = living.ravel()
    hx, hz, hh = X.ravel(), Z.ravel(), H.ravel()
    dense = {"A": 0.0, "B": 0.5, "C": 0.4, "D": 22.0, "I": 4.0}[shot]
    cells = (2 * half) ** 2
    count = int(min(cells * dense * 0.05, 160000))
    wgt = lw ** 2 * smooth(0.45, 0.75, noise({'A': 300, 'B': 25, 'C': 30, 'D': 6, 'I': 4}[shot], 3, 77)).ravel() + 1e-12
    idx = rng.choice(n * n, size=count, p=wgt / wgt.sum()) if lw.sum() > 0 and count > 0 else np.array([], int)
    jit = rng.uniform(-0.5, 0.5, (len(idx), 2)) * step
    fsc = {"A": (3.0, 8.0), "B": (0.4, 1.3), "C": (0.4, 1.4), "D": (0.3, 1.2), "I": (0.4, 1.0)}[shot]
    lib.scatter("fungus", hx[idx] + jit[:, 0], hz[idx] + jit[:, 1], hh[idx], rng.uniform(0, 6.28, len(idx)), rng.uniform(*fsc, len(idx)), lib.fungus())
    if shot in ("A", "D"):
        tr = np.array(meta["trees"]) if meta["trees"] else np.zeros((0, 5))
        if len(tr):
            if shot == "A":
                keep = rng.random(len(tr)) < 0.08
                tr = tr[keep]
            hs = np.array([ground_at(x, z) for x, z in tr[:, :2]])
            lib.scatter("spires", tr[:, 0], tr[:, 1], hs - 0.5, tr[:, 3], tr[:, 2] * (1.3 if shot == "A" else 0.8), lib.spires())
        if shot == "D":
            lib.scatter("spire_near", np.array([-7.0, 9.0]), np.array([16.0, 30.0]), np.array([ground_at(-7, 16) - 0.3, ground_at(9, 30) - 0.3]), np.array([0.4, 2.0]), np.array([0.75, 1.0]), lib.spires())
    by = {}
    for t in things:
        by.setdefault(t[0], []).append(t)
    for k, ts in by.items():
        a = np.array([[t[1], t[2], t[3], t[4], t[5]] for t in ts])
        hs = np.array([ground_at(x, z) for x, z in a[:, :2]])
        if k in ("ship", "works"):
            for x, z, yaw, s, _ in a:
                lib.building(k, x, z, ground_at(x, z), yaw)
            continue
        lib.scatter(k, a[:, 0], a[:, 1], hs, a[:, 2], a[:, 3], [lib.model(k)], sink=a[:, 4])
    for (sx, sz), s in smokes:
        lib.smoke(sx, sz, ground_at(sx, sz) if abs(sx) < half and abs(sz) < half else 0, s, fire=shot == "B")
    if shot == "D":
        lib.pool("blood_pool", 1.4, 4.6, ground_at(1.4, 4.6), 0.75, look["blood"], metal=0.0, rough=0.06)
        lib.pool("juice_pool", 3.6, 4.9, ground_at(3.6, 4.9), 0.75, look["juice"], metal=look["juiceMetal"], rough=0.07, film=True)
        lib.spores(1.5, 9, 0.2, 9, 8, 3.5, 700)

    camera(bpy, scn, shot, half, ground_at, to_hive, across_dir, width)
    render_settings(bpy, scn, look, S, samples, shot)
    if shot == "I":
        insets(bpy, scn, lib, look, S, ground_at)
        return
    scn.render.filepath = os.path.join(OUT, NAMES[shot] + ".png")
    bpy.ops.render.render(write_still=True)
    print("wrote", scn.render.filepath)


def to_bl(x, z, y=0.0):
    from mathutils import Vector
    return Vector((x, -z, y))


def hexlin(hx):
    c = [int(hx[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c]


def node(nt, kind, loc=(0, 0), **kw):
    n_ = nt.nodes.new(kind)
    n_.location = loc
    for k, v in kw.items():
        setattr(n_, k, v)
    return n_


def ground_material(look, S):
    import bpy
    m = bpy.data.materials.new("ground")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    L = nt.links
    out = node(nt, "ShaderNodeOutputMaterial", (1400, 0))
    bsdf = node(nt, "ShaderNodeBsdfPrincipled", (1100, 0))
    L.new(bsdf.outputs[0], out.inputs[0])
    tc = node(nt, "ShaderNodeTexCoord", (-1400, 0))

    def attr(name, y):
        a = node(nt, "ShaderNodeAttribute", (-1100, y), attribute_name=name)
        return a.outputs["Fac"]

    def noise_tex(scale, y, detail=6.0):
        t = node(nt, "ShaderNodeTexNoise", (-1100, y))
        t.inputs["Scale"].default_value = scale
        t.inputs["Detail"].default_value = detail
        L.new(tc.outputs["Object"], t.inputs["Vector"])
        return t.outputs["Fac"]

    def rgb(key, y):
        c = node(nt, "ShaderNodeRGB", (-800, y))
        v = look[key]
        c.outputs[0].default_value = (v[0], v[1], v[2], 1)
        return c.outputs[0]

    def mix(fac, a, b, y, x=-400):
        mx = node(nt, "ShaderNodeMix", (x, y), data_type="RGBA")
        L.new(fac, mx.inputs["Factor"])
        L.new(a, mx.inputs[6]); L.new(b, mx.inputs[7])
        return mx.outputs[2]

    def mixf(fac, a, b, y, x=-400):
        mx = node(nt, "ShaderNodeMix", (x, y), data_type="FLOAT")
        L.new(fac, mx.inputs["Factor"])
        if isinstance(a, float):
            mx.inputs[2].default_value = a
        else:
            L.new(a, mx.inputs[2])
        if isinstance(b, float):
            mx.inputs[3].default_value = b
        else:
            L.new(b, mx.inputs[3])
        return mx.outputs[0]

    def ramp(fac, a, b, y):
        r = node(nt, "ShaderNodeMapRange", (-900, y))
        L.new(fac, r.inputs["Value"]); r.inputs["From Min"].default_value = a; r.inputs["From Max"].default_value = b
        return r.outputs[0]

    n1 = noise_tex(0.08, 600)
    n2 = noise_tex(0.9, 400)
    n3 = noise_tex(6.0, 200, 3.0)
    # wild ash with pale drifts
    ash = mix(ramp(n1, 0.45, 0.7, 800), rgb("wildAsh", 800), rgb("ashDrift", 700), 800)
    ash = mix(ramp(n3, 0.3, 0.75, 650), ash, rgb("ashDrift", 600), 650, -250)
    # basalt
    c = mix(attr("basalt", 500), ash, rgb("basalt", 500), 500, -100)
    # living fungal ground: mat, fleshy patches (duller and browner than blood), pale caps speckled
    nbig = noise_tex(0.03, 350, 4.0)
    fung = mix(ramp(nbig, 0.42, 0.62, 330), rgb("fungusMat", 330), rgb("fungusCap", 320), 330, -600)
    fung = mix(ramp(n2, 0.58, 0.76, 300), fung, rgb("fungusFlesh", 250), 300)
    fung = mix(ramp(n3, 0.62, 0.8, 200), fung, rgb("fungusCap", 150), 200, -250)
    c = mix(attr("living", 100), c, fung, 100, 50)
    c = mix(attr("flesh", 0), c, rgb("fungusFlesh", 0), 0, 200)
    # human ground: trodden dead ash-grey, dug tephra, burnt char
    c = mix(attr("trodden", -100), c, rgb("trodden", -100), -100, 350)
    c = mix(attr("dug", -200), c, rgb("tephra", -200), -200, 500)
    c = mix(attr("burnt", -300), c, rgb("char", -300), -300, 650)
    # black-glass water
    wat = attr("water", -400)
    c = mix(wat, c, rgb("water", -400), -400, 800)
    L.new(c, bsdf.inputs["Base Color"])
    rough = mixf(attr("living", -500), 0.92, 0.8, -500, 650)
    rough = mixf(attr("basalt", -560), rough, 0.55, -560, 800)
    rough = mixf(wat, rough, 0.02, -600, 950)
    L.new(rough, bsdf.inputs["Roughness"])
    bsdf.inputs["IOR"].default_value = 1.5
    # bump: lumpy fungus, gritty ash, calm water
    bump = node(nt, "ShaderNodeBump", (900, -300))
    bump.inputs["Strength"].default_value = 0.35
    bump.inputs["Distance"].default_value = 0.15
    hgt = mixf(attr("living", -700), n3, n2, -700, 650)
    hgt = mixf(wat, hgt, 0.5, -760, 800)
    L.new(hgt, bump.inputs["Height"])
    L.new(bump.outputs[0], bsdf.inputs["Normal"])
    # glow cracks: thin lines, dull deep red, sparse, only where the land allows
    vor = node(nt, "ShaderNodeTexVoronoi", (-1100, -900), feature="DISTANCE_TO_EDGE")
    vor.inputs["Scale"].default_value = 0.025  # cells about 40 m: crack lines a metre or two wide, seen from far off
    L.new(tc.outputs["Object"], vor.inputs["Vector"])
    line = node(nt, "ShaderNodeMapRange", (-800, -900))
    L.new(vor.outputs["Distance"], line.inputs["Value"])
    line.inputs["From Min"].default_value = 0.0; line.inputs["From Max"].default_value = 0.03
    line.inputs["To Min"].default_value = 1.0; line.inputs["To Max"].default_value = 0.0
    g = node(nt, "ShaderNodeMath", (-500, -900), operation="MULTIPLY")
    L.new(line.outputs[0], g.inputs[0]); L.new(attr("glow", -1000), g.inputs[1])
    g2 = node(nt, "ShaderNodeMath", (-300, -900), operation="MULTIPLY")
    L.new(g.outputs[0], g2.inputs[0]); L.new(ramp(n2, 0.5, 0.65, -1100), g2.inputs[1])
    # the same lines, dark (cooled cracks, and the rock beside a glowing one)
    dk = node(nt, "ShaderNodeMath", (-300, -1200), operation="MULTIPLY")
    L.new(line.outputs[0], dk.inputs[0]); L.new(attr("cracked", -1250), dk.inputs[1])
    dkc = node(nt, "ShaderNodeMix", (1000, -1200), data_type="RGBA")
    L.new(dk.outputs[0], dkc.inputs["Factor"]); L.new(c, dkc.inputs[6]); dkc.inputs[7].default_value = (0.012, 0.011, 0.012, 1)
    L.new(dkc.outputs[2], bsdf.inputs["Base Color"])
    L.new(rgb("glowCrack", -1000), bsdf.inputs["Emission Color"])
    gs = node(nt, "ShaderNodeMath", (-100, -900), operation="MULTIPLY")
    L.new(g2.outputs[0], gs.inputs[0]); gs.inputs[1].default_value = S * 5.0
    L.new(gs.outputs[0], bsdf.inputs["Emission Strength"])
    return m


def world_setup(scn, look, S, shot):
    import bpy
    w = bpy.data.worlds.new("ember")
    scn.world = w
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    L = nt.links
    out = node(nt, "ShaderNodeOutputWorld", (1200, 0))
    tc = node(nt, "ShaderNodeTexCoord", (-1200, 0))
    sep = node(nt, "ShaderNodeSeparateXYZ", (-1000, 0))
    L.new(tc.outputs["Generated"], sep.inputs[0])
    up = node(nt, "ShaderNodeMath", (-800, 0), operation="MAXIMUM")
    L.new(sep.outputs["Z"], up.inputs[0]); up.inputs[1].default_value = 0
    # 1 - exp(-up * 3.4): horizon to zenith, as lighting.glsl skyRadiance
    e1 = node(nt, "ShaderNodeMath", (-600, 0), operation="MULTIPLY"); L.new(up.outputs[0], e1.inputs[0]); e1.inputs[1].default_value = -3.4
    e2 = node(nt, "ShaderNodeMath", (-450, 0), operation="EXPONENT"); L.new(e1.outputs[0], e2.inputs[0])
    e3 = node(nt, "ShaderNodeMath", (-300, 0), operation="SUBTRACT"); e3.inputs[0].default_value = 1; L.new(e2.outputs[0], e3.inputs[1])
    hz = node(nt, "ShaderNodeRGB", (-300, 300)); v = look["horizon"]; hz.outputs[0].default_value = (v[0] * S, v[1] * S, v[2] * S, 1)
    zn = node(nt, "ShaderNodeRGB", (-300, 200)); v = look["zenith"]; zn.outputs[0].default_value = (v[0] * S, v[1] * S, v[2] * S, 1)
    mx = node(nt, "ShaderNodeMix", (-100, 100), data_type="RGBA")
    L.new(e3.outputs[0], mx.inputs["Factor"]); L.new(hz.outputs[0], mx.inputs[6]); L.new(zn.outputs[0], mx.inputs[7])
    # far smoke columns painted on the sky (no geometry), rising from the horizon, leaning with the wind
    ang = node(nt, "ShaderNodeMath", (-800, -300), operation="ARCTAN2"); L.new(sep.outputs["Y"], ang.inputs[0]); L.new(sep.outputs["X"], ang.inputs[1])
    comb = node(nt, "ShaderNodeCombineXYZ", (-600, -300)); L.new(ang.outputs[0], comb.inputs["X"]); L.new(sep.outputs["Z"], comb.inputs["Y"])
    lean = node(nt, "ShaderNodeVectorMath", (-450, -300), operation="MULTIPLY"); L.new(comb.outputs[0], lean.inputs[0]); lean.inputs[1].default_value = (9.0, 2.2, 1.0)
    nz = node(nt, "ShaderNodeTexNoise", (-250, -300)); nz.noise_dimensions = "2D"; nz.inputs["Scale"].default_value = 1.4; nz.inputs["Detail"].default_value = 8
    L.new(lean.outputs[0], nz.inputs["Vector"])
    band = node(nt, "ShaderNodeMapRange", (-50, -300)); L.new(nz.outputs["Fac"], band.inputs["Value"]); band.inputs["From Min"].default_value = 0.6; band.inputs["From Max"].default_value = 0.72
    low = node(nt, "ShaderNodeMapRange", (-50, -500)); L.new(sep.outputs["Z"], low.inputs["Value"]); low.inputs["From Min"].default_value = 0.32; low.inputs["From Max"].default_value = 0.0
    sm = node(nt, "ShaderNodeMath", (150, -400), operation="MULTIPLY"); L.new(band.outputs[0], sm.inputs[0]); L.new(low.outputs[0], sm.inputs[1])
    sm2 = node(nt, "ShaderNodeMath", (300, -400), operation="MULTIPLY"); L.new(sm.outputs[0], sm2.inputs[0]); sm2.inputs[1].default_value = 0.8
    dark = node(nt, "ShaderNodeMix", (450, 100), data_type="RGBA")
    L.new(sm2.outputs[0], dark.inputs["Factor"]); L.new(mx.outputs[2], dark.inputs[6]); dark.inputs[7].default_value = (look["horizon"][0] * S * 0.22, look["horizon"][1] * S * 0.18, look["horizon"][2] * S * 0.18, 1)
    # the sun's glow (skyGlow: glow, halo, sharpness)
    sun_d = look["sunToward"]; el = math.radians(look["sunElevation"])
    tv = (sun_d[0] * math.cos(el), -sun_d[1] * math.cos(el), math.sin(el))
    dot = node(nt, "ShaderNodeVectorMath", (-600, 500), operation="DOT_PRODUCT"); L.new(tc.outputs["Generated"], dot.inputs[0]); dot.inputs[1].default_value = tv
    cl = node(nt, "ShaderNodeMath", (-450, 500), operation="MAXIMUM"); L.new(dot.outputs["Value"], cl.inputs[0]); cl.inputs[1].default_value = 0
    pw = node(nt, "ShaderNodeMath", (-300, 500), operation="POWER"); L.new(cl.outputs[0], pw.inputs[0]); pw.inputs[1].default_value = look["skyGlow"][2]
    p4 = node(nt, "ShaderNodeMath", (-300, 600), operation="POWER"); L.new(cl.outputs[0], p4.inputs[0]); p4.inputs[1].default_value = 4
    a1 = node(nt, "ShaderNodeMath", (-150, 550), operation="MULTIPLY_ADD"); L.new(p4.outputs[0], a1.inputs[0]); a1.inputs[1].default_value = look["skyGlow"][0]
    a2 = node(nt, "ShaderNodeMath", (0, 550), operation="MULTIPLY"); L.new(pw.outputs[0], a2.inputs[0]); a2.inputs[1].default_value = look["skyGlow"][1]
    L.new(a2.outputs[0], a1.inputs[2])
    sc = look["sun"]
    sg = node(nt, "ShaderNodeVectorMath", (200, 550), operation="SCALE"); sg.inputs[0].default_value = (sc[0] * S, sc[1] * S, sc[2] * S); L.new(a1.outputs[0], sg.inputs["Scale"])
    add = node(nt, "ShaderNodeVectorMath", (650, 200), operation="ADD"); L.new(dark.outputs[2], add.inputs[0]); L.new(sg.outputs[0], add.inputs[1])
    # what is seen is the sky picture; what lights things is mostly the sky fill (look "sky")
    lp = node(nt, "ShaderNodeLightPath", (650, 500))
    fill = node(nt, "ShaderNodeRGB", (650, -200)); v = look["sky"]; fill.outputs[0].default_value = (v[0] * S * 0.35, v[1] * S * 0.35, v[2] * S * 0.35, 1)
    sel = node(nt, "ShaderNodeMix", (850, 200), data_type="RGBA"); L.new(lp.outputs["Is Camera Ray"], sel.inputs["Factor"]); L.new(fill.outputs[0], sel.inputs[6]); L.new(add.outputs[0], sel.inputs[7])
    gloss = node(nt, "ShaderNodeMix", (1000, 200), data_type="RGBA"); L.new(lp.outputs["Is Glossy Ray"], gloss.inputs["Factor"]); L.new(sel.outputs[2], gloss.inputs[6]); L.new(add.outputs[0], gloss.inputs[7])
    bg = node(nt, "ShaderNodeBackground", (1100, 0)); L.new(gloss.outputs[2], bg.inputs[0])
    L.new(bg.outputs[0], out.inputs[0])


class Library:
    """Stand-ins and the game's own models, instanced on points with geometry nodes."""

    def __init__(self, bpy, look, S, rng):
        self.bpy, self.look, self.S, self.rng = bpy, look, S, rng
        self.hidden = bpy.data.collections.new("library")
        bpy.context.scene.collection.children.link(self.hidden)
        self.hidden.hide_render = True
        self.hidden.hide_viewport = True
        self._models = {}
        self._fungus = None
        self._spires = None

    def mat(self, name, colour, rough=0.8, metal=0.0):
        m = self.bpy.data.materials.new(name)
        m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (colour[0], colour[1], colour[2], 1)
        b.inputs["Roughness"].default_value = rough
        b.inputs["Metallic"].default_value = metal
        return m

    def keep(self, ob):
        self.hidden.objects.link(ob)
        return ob

    def mesh_from(self, name, verts, faces, mats=(), face_mats=None, attrs=None):
        me = self.bpy.data.meshes.new(name)
        me.from_pydata(verts, [], faces)
        for m in mats:
            me.materials.append(m)
        if face_mats is not None:
            me.polygons.foreach_set("material_index", face_mats)
        if attrs:
            for k, vals in attrs.items():
                a = me.attributes.new(k, "FLOAT", "POINT")
                a.data.foreach_set("value", vals)
        for p in me.polygons:
            p.use_smooth = True
        me.update()
        return self.keep(self.bpy.data.objects.new(name, me))

    # ------------------------------------------------------------- fungus: mats, cap clusters with fleshy undersides, frills
    def fungus(self):
        if self._fungus:
            return self._fungus
        import numpy as np
        lk = self.look
        m = self.bpy.data.materials.new("fungus")
        m.use_nodes = True
        nt = m.node_tree
        b = nt.nodes["Principled BSDF"]
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        sep = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(geo.outputs["Normal"], sep.inputs[0])
        r = nt.nodes.new("ShaderNodeMapRange"); r.inputs["From Min"].default_value = -0.2; r.inputs["From Max"].default_value = 0.4
        nt.links.new(sep.outputs["Z"], r.inputs["Value"])
        info = nt.nodes.new("ShaderNodeObjectInfo")
        mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"
        nt.links.new(r.outputs[0], mx.inputs["Factor"])
        mx.inputs[6].default_value = (*lk["fungusFlesh"], 1)
        cap = nt.nodes.new("ShaderNodeMix"); cap.data_type = "RGBA"
        nt.links.new(info.outputs["Random"], cap.inputs["Factor"])
        cap.inputs[6].default_value = (*lk["fungusCap"], 1); cap.inputs[7].default_value = (*lk["fungusMat"], 1)
        nt.links.new(cap.outputs[2], mx.inputs[7])
        nt.links.new(mx.outputs[2], b.inputs["Base Color"])
        b.inputs["Roughness"].default_value = 0.78
        out = []
        rng = np.random.default_rng(3)

        def blob(verts, faces, c, rx, ry, rz, lump, seg=12, ring=8):
            """A lumpy fleshy sac: an ellipsoid pushed in and out, sat on the ground."""
            o = len(verts)
            ph = rng.uniform(0, 6, 3)
            for j in range(ring + 1):
                phi = math.pi * j / ring
                for k in range(seg):
                    a = 2 * math.pi * k / seg
                    d = 1 + lump * (math.sin(a * 3 + ph[0]) * math.sin(phi * 2 + ph[1]) * 0.6 + math.sin(a * 5 + phi * 3 + ph[2]) * 0.4)
                    verts.append((c[0] + math.cos(a) * math.sin(phi) * rx * d, c[1] + math.sin(a) * math.sin(phi) * ry * d, c[2] + math.cos(phi) * rz * d))
            for j in range(ring):
                for k in range(seg):
                    k2 = (k + 1) % seg
                    faces.append((o + j * seg + k, o + j * seg + k2, o + (j + 1) * seg + k2, o + (j + 1) * seg + k))

        def tube(verts, faces, c, hgt, r, lean, seg=8, rings=6):
            """A soft tube with a flared, open mouth (the flesh inside shows)."""
            o = len(verts)
            for j in range(rings + 1):
                t = j / rings
                rr = r * (1 - 0.3 * t + 0.9 * max(0, t - 0.75) ** 1.5 * 6)
                for k in range(seg):
                    a = 2 * math.pi * k / seg
                    verts.append((c[0] + lean[0] * hgt * t * t + math.cos(a) * rr, c[1] + lean[1] * hgt * t * t + math.sin(a) * rr, c[2] + hgt * t - (0.08 * hgt if j == rings else 0)))
            for j in range(rings):
                for k in range(seg):
                    k2 = (k + 1) % seg
                    faces.append((o + j * seg + k, o + j * seg + k2, o + (j + 1) * seg + k2, o + (j + 1) * seg + k))

        for v in range(5):
            verts, faces = [], []
            if v == 0:  # a cluster of fleshy sacs
                for c in range(rng.integers(3, 7)):
                    rr = rng.uniform(0.15, 0.45)
                    blob(verts, faces, (rng.normal(0, 0.3), rng.normal(0, 0.3), rr * 0.4), rr, rr * rng.uniform(0.7, 1.1), rr * rng.uniform(0.6, 1.2), 0.18)
            elif v == 1:  # tube coral: open mouths
                for c in range(rng.integers(5, 10)):
                    tube(verts, faces, (rng.normal(0, 0.25), rng.normal(0, 0.25), -0.05), rng.uniform(0.3, 0.9), rng.uniform(0.04, 0.09), rng.normal(0, 0.25, 2))
            elif v == 2:  # stacked shelf frills on a lump
                blob(verts, faces, (0, 0, 0.15), 0.35, 0.3, 0.35, 0.2)
                for c in range(4):
                    o = len(verts); seg = 16; zc = 0.12 + c * 0.13; rad = 0.55 - c * 0.08; a0 = rng.uniform(0, 6)
                    verts.append((0, 0, zc))
                    for k in range(seg):
                        a = 2 * math.pi * k / seg
                        rr = rad * (1 + 0.25 * math.sin(a * 5 + a0))
                        verts.append((math.cos(a) * rr, math.sin(a) * rr * 0.8, zc + 0.06 * math.sin(a * 7 + a0) - 0.05))
                    for k in range(seg):
                        faces.append((o, o + 1 + k, o + 1 + (k + 1) % seg))
            elif v == 3:  # a low mat with a frilled edge and swollen nodes
                o = len(verts); seg = 18
                verts.append((0, 0, 0.1))
                for k in range(seg):
                    a = 2 * math.pi * k / seg
                    rr = 0.9 * (1 + 0.25 * math.sin(a * 5))
                    verts.append((math.cos(a) * rr, math.sin(a) * rr, 0.02 + 0.05 * math.sin(a * 7)))
                for k in range(seg):
                    faces.append((o, o + 1 + k, o + 1 + (k + 1) % seg))
                for c in range(5):
                    blob(verts, faces, (rng.normal(0, 0.35), rng.normal(0, 0.35), 0.06), 0.12, 0.12, 0.09, 0.25, seg=8, ring=5)
            else:  # a tall drooping hood on a swollen stalk
                tube(verts, faces, (0, 0, -0.05), 0.9, 0.08, (0.1, 0.0))
                blob(verts, faces, (0.09, 0, 0.92), 0.32, 0.28, 0.16, 0.3)
            ob = self.mesh_from(f"fungus_{v}", verts, faces, [m])
            out.append(ob)
        self._fungus = out
        return out

    # ------------------------------------------------------------- spires: tall organic, ribbed, curved, flared roots; one broken stump
    def spires(self):
        if self._spires:
            return self._spires
        import numpy as np
        lk = self.look
        m = self.bpy.data.materials.new("spire")
        m.use_nodes = True
        nt = m.node_tree
        b = nt.nodes["Principled BSDF"]
        at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = "rib"
        mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"
        nt.links.new(at.outputs["Fac"], mx.inputs["Factor"])
        mx.inputs[6].default_value = (*lk["spire"], 1); mx.inputs[7].default_value = (*lk["spireRib"], 1)
        nt.links.new(mx.outputs[2], b.inputs["Base Color"])
        b.inputs["Roughness"].default_value = 0.6
        out = []
        rng = np.random.default_rng(5)

        def tube(verts, faces, rib, base, axis, tall, rad, pods, curl, flare, seg=14, rings=44):
            """One organic tube: swollen pods along it, spiral ribs, a flared root, a curled knob at the top."""
            o = len(verts)
            ax = np.array(axis, float); ax /= np.linalg.norm(ax)
            side = np.cross(ax, [0.0, 0.0, 1.0]) if abs(ax[2]) < 0.99 else np.array([1.0, 0, 0]); side /= np.linalg.norm(side)
            up2 = np.cross(side, ax)
            for j in range(rings + 1):
                t = j / rings
                centre = np.array(base) + ax * tall * t + side * curl[0] * tall * t ** 2.2 + up2 * curl[1] * tall * t ** 2.2
                r = rad * (1 - 0.92 * t) ** 0.7
                for (pt, pw, ps) in pods:
                    r *= 1 + ps * math.exp(-((t - pt) / pw) ** 2)
                r *= 1 + flare * (1 - t) ** 9
                if t > 0.93:
                    r = max(r, rad * 0.18 * (1 - (t - 0.93) / 0.07) ** 0.5 + 0.02)
                for k in range(seg):
                    a = 2 * math.pi * k / seg + t * 2.2
                    ridge = 0.5 + 0.5 * math.cos(a * 4 - t * 9)
                    rr = r * (1 + 0.09 * ridge)
                    p_ = centre + (side * math.cos(a) + up2 * math.sin(a)) * rr
                    verts.append(tuple(p_)); rib.append(1 - ridge * (0.4 + 0.6 * (1 - t)))
            for j in range(rings):
                for k in range(seg):
                    k2 = (k + 1) % seg
                    faces.append((o + j * seg + k, o + j * seg + k2, o + (j + 1) * seg + k2, o + (j + 1) * seg + k))
            tip = len(verts); verts.append(tuple(np.array(base) + ax * tall + side * curl[0] * tall + up2 * curl[1] * tall)); rib.append(0.6)
            for k in range(seg):
                faces.append((o + rings * seg + k, o + rings * seg + (k + 1) % seg, tip))
            return np.array(base) + ax * tall * 0.5

        for v in range(5):
            verts, faces, rib = [], [], []
            tall = [28.0, 20.0, 36.0, 8.0, 24.0][v]
            rad = [2.2, 1.7, 2.6, 2.4, 2.0][v]
            pods = [(rng.uniform(0.2, 0.85), rng.uniform(0.05, 0.12), rng.uniform(0.2, 0.55)) for _ in range(rng.integers(2, 5))]
            curl = rng.uniform(-0.25, 0.25, 2)
            if v == 3:  # a broken stump, torn open at the top
                tube(verts, faces, rib, (0, 0, -0.5), (0.05, 0, 1), tall, rad, [(0.5, 0.2, 0.3)], (0.0, 0.0), 1.8, rings=20)
            else:
                tube(verts, faces, rib, (0, 0, -0.5), (rng.normal(0, 0.06), rng.normal(0, 0.06), 1), tall, rad, pods, curl, 1.6)
                for b_ in range(rng.integers(0 if v != 4 else 2, 4)):
                    t0 = rng.uniform(0.25, 0.6); ang = rng.uniform(0, 2 * math.pi)
                    start = (math.cos(ang) * rad * 0.4, math.sin(ang) * rad * 0.4, tall * t0 - 0.5)
                    tube(verts, faces, rib, start, (math.cos(ang) * 0.6, math.sin(ang) * 0.6, 1), tall * rng.uniform(0.25, 0.45), rad * 0.45,
                         [(rng.uniform(0.3, 0.8), 0.1, 0.4)], rng.uniform(-0.3, 0.3, 2), 0.0, seg=10, rings=20)
            ob = self.mesh_from(f"spire_{v}", verts, faces, [m], attrs={"rib": rib})
            out.append(ob)
        self._spires = out
        return out

    # ------------------------------------------------------------- the game's own models (posed men, bugs, truck), with the default paint (Registry Issue)
    def model(self, name):
        if name in self._models:
            return self._models[name]
        bpy = self.bpy
        path = os.path.join(REPO, "assets", "models", name + ".glb")
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=path)
        new = [o for o in bpy.data.objects if o not in before]
        lod = [o for o in new if o.type == "MESH" and o.name.startswith("LOD1")] or [o for o in new if o.type == "MESH" and o.name.startswith("LOD0")] or [o for o in new if o.type == "MESH" and not o.name.startswith(("Icosphere", "LOD"))]
        keep = lod
        # bake the pose and the parent transforms into plain meshes, join, and give the stand-in paint
        dg = bpy.context.evaluated_depsgraph_get()
        parts = []
        for o in keep:
            ev = o.evaluated_get(dg)
            me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=dg)
            me.transform(o.matrix_world)
            parts.append(me)
        import bmesh
        bm = bmesh.new()
        for me in parts:
            bm.from_mesh(me)
        joined = bpy.data.meshes.new(name + "_baked")
        bm.to_mesh(joined)
        bm.free()
        for o in new:
            bpy.data.objects.remove(o)
        # glTF is y-up: the importer already turned it z-up. Feet at 0.
        zs = [v.co.z for v in joined.vertices]
        if zs:
            lo = min(zs)
            for v in joined.vertices:
                v.co.z -= lo
        if name.startswith(("soldier", "worker")):
            hi = max(v.co.z for v in joined.vertices) or 1.0
            # (an attribute reference goes stale once another is added: set each as it is made)
            joined.attributes.new("hfrac", "FLOAT", "POINT").data.foreach_set("value", [v.co.z / hi for v in joined.vertices])
            joined.attributes.new("side", "FLOAT", "POINT").data.foreach_set("value", [1.0 if -0.30 < v.co.x < -0.12 and 0.74 < v.co.z / hi < 0.92 else 0.0 for v in joined.vertices])  # the man's own left
            joined.attributes.new("front", "FLOAT", "POINT").data.foreach_set("value", [1.0 if v.co.y < -0.02 else 0.0 for v in joined.vertices])  # his front (glTF +z, Blender -y)
        joined.materials.clear()
        joined.materials.append(self.paint(name))
        for p in joined.polygons:
            p.material_index = 0
        ob = self.keep(bpy.data.objects.new(name, joined))
        self._models[name] = ob
        return ob

    def paint(self, name):
        bpy = self.bpy
        key = "paint_" + ("men" if name.startswith(("soldier", "worker")) else name)
        if key in bpy.data.materials:
            return bpy.data.materials[key]
        m = bpy.data.materials.new(key)
        m.use_nodes = True
        nt = m.node_tree
        b = nt.nodes["Principled BSDF"]
        L = nt.links
        if key == "paint_men":
            # The default paint (Registry Issue, data/paint/schemes.json) laid on by height, as a stand-in for the game's paint masks:
            # dull black plates, a soot-grey coat, a worn white upper chest at the front, one orange left shoulder, a black helmet.
            sch = {"plates": "302E2B", "coat": "4A4845", "panel": "CEC7BC", "accent": "E87C2F"}
            hf = nt.nodes.new("ShaderNodeAttribute"); hf.attribute_name = "hfrac"
            sx = nt.nodes.new("ShaderNodeAttribute"); sx.attribute_name = "side"
            fy = nt.nodes.new("ShaderNodeAttribute"); fy.attribute_name = "front"
            def band(lo, hi):
                a1 = nt.nodes.new("ShaderNodeMath"); a1.operation = "GREATER_THAN"; L.new(hf.outputs["Fac"], a1.inputs[0]); a1.inputs[1].default_value = lo
                a2 = nt.nodes.new("ShaderNodeMath"); a2.operation = "LESS_THAN"; L.new(hf.outputs["Fac"], a2.inputs[0]); a2.inputs[1].default_value = hi
                a3 = nt.nodes.new("ShaderNodeMath"); a3.operation = "MULTIPLY"; L.new(a1.outputs[0], a3.inputs[0]); L.new(a2.outputs[0], a3.inputs[1])
                return a3.outputs[0]
            def times(a, b_):
                m_ = nt.nodes.new("ShaderNodeMath"); m_.operation = "MULTIPLY"; L.new(a, m_.inputs[0]); L.new(b_, m_.inputs[1]); return m_.outputs[0]
            cur = nt.nodes.new("ShaderNodeRGB"); cur.outputs[0].default_value = (*hexlin(sch["plates"]), 1); cur = cur.outputs[0]
            for fac, zone in ((band(0.25, 0.66), "coat"), (times(band(0.62, 0.80), fy.outputs["Fac"]), "panel"), (sx.outputs["Fac"], "accent")):
                mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"
                L.new(fac, mx.inputs["Factor"]); L.new(cur, mx.inputs[6]); mx.inputs[7].default_value = (*hexlin(sch[zone]), 1)
                cur = mx.outputs[2]
            L.new(cur, b.inputs["Base Color"])
            b.inputs["Roughness"].default_value = 0.7
        else:
            shell = {"bug_biter": (0.30, 0.21, 0.13), "bug_hurrier": (0.26, 0.19, 0.12), "bug_porter": (0.17, 0.11, 0.07), "bug_beadle": (0.11, 0.11, 0.12), "bug_shoveller": (0.22, 0.15, 0.09), "truck": (0.06, 0.06, 0.06)}.get(name, (0.2, 0.2, 0.2))
            geo = nt.nodes.new("ShaderNodeNewGeometry")
            r = nt.nodes.new("ShaderNodeMapRange"); r.inputs["From Min"].default_value = 0.42; r.inputs["From Max"].default_value = 0.5
            L.new(geo.outputs["Pointiness"], r.inputs["Value"])
            mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"
            L.new(r.outputs[0], mx.inputs["Factor"])
            mx.inputs[6].default_value = (0.20, 0.035, 0.04, 1) if name.startswith("bug") else (*shell, 1)  # raw wine-red flesh between plates
            mx.inputs[7].default_value = (*shell, 1)
            L.new(mx.outputs[2], b.inputs["Base Color"])
            b.inputs["Roughness"].default_value = 0.45 if name.startswith("bug") else 0.6
        return m

    # ------------------------------------------------------------- instancing on points
    def scatter(self, name, xs, zs, ys, yaws, scales, objs, sink=None):
        import numpy as np
        bpy = self.bpy
        k = len(xs)
        if k == 0:
            return
        me = bpy.data.meshes.new(name + "_points")
        me.vertices.add(k)
        co = np.zeros((k, 3), np.float32)
        co[:, 0] = xs; co[:, 1] = -np.asarray(zs); co[:, 2] = np.asarray(ys) + (np.asarray(sink) if sink is not None else 0)
        me.vertices.foreach_set("co", co.ravel())
        for an, vals, t in (("yaw", yaws, "FLOAT"), ("scale", scales, "FLOAT"), ("pick", self.rng.integers(0, len(objs), k), "INT")):
            a = me.attributes.new(an, t, "POINT")
            a.data.foreach_set("value", np.asarray(vals).astype(np.int32 if t == "INT" else np.float32))
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        col = bpy.data.collections.new(name + "_set")
        self.hidden.children.link(col)
        for o in objs:
            col.objects.link(o)
        ng = bpy.data.node_groups.new(name + "_gn", "GeometryNodeTree")
        ng.interface.new_socket("Geometry", in_out="INPUT", socket_type="NodeSocketGeometry")
        ng.interface.new_socket("Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
        N = ng.nodes; L = ng.links
        gi = N.new("NodeGroupInput"); go = N.new("NodeGroupOutput")
        ci = N.new("GeometryNodeCollectionInfo"); ci.inputs["Collection"].default_value = col; ci.inputs["Separate Children"].default_value = True; ci.inputs["Reset Children"].default_value = True
        iop = N.new("GeometryNodeInstanceOnPoints")
        L.new(gi.outputs[0], iop.inputs["Points"]); L.new(ci.outputs[0], iop.inputs["Instance"])
        iop.inputs["Pick Instance"].default_value = True
        pick = N.new("GeometryNodeInputNamedAttribute"); pick.data_type = "INT"; pick.inputs["Name"].default_value = "pick"
        L.new(pick.outputs["Attribute"], iop.inputs["Instance Index"])
        yaw = N.new("GeometryNodeInputNamedAttribute"); yaw.data_type = "FLOAT"; yaw.inputs["Name"].default_value = "yaw"
        comb = N.new("ShaderNodeCombineXYZ"); L.new(yaw.outputs["Attribute"], comb.inputs["Z"])  # game yaw: facing (sin, cos) in (x, z); models face game +z
        e2r = N.new("FunctionNodeEulerToRotation"); L.new(comb.outputs[0], e2r.inputs[0])
        L.new(e2r.outputs[0], iop.inputs["Rotation"])
        sc = N.new("GeometryNodeInputNamedAttribute"); sc.data_type = "FLOAT"; sc.inputs["Name"].default_value = "scale"
        L.new(sc.outputs["Attribute"], iop.inputs["Scale"])
        L.new(iop.outputs[0], go.inputs[0])
        mod = ob.modifiers.new("scatter", "NODES")
        mod.node_group = ng
        return ob

    # ------------------------------------------------------------- buildings: plain stand-ins (the gothic models are another art loop)
    def building(self, kind, x, z, y, yaw):
        bpy = self.bpy
        iron = self.mat("iron", (0.07, 0.07, 0.075), 0.5, 0.6)
        stone = self.mat("poured_grey", (0.16, 0.155, 0.15), 0.85)
        orange = self.mat("orange_panel", hexlin("E87C2F"), 0.5)
        amber = bpy.data.materials.new("amber_window"); amber.use_nodes = True
        bb = amber.node_tree.nodes["Principled BSDF"]; bb.inputs["Base Color"].default_value = (0.05, 0.03, 0.01, 1)
        bb.inputs["Emission Color"].default_value = (1.0, 0.45, 0.12, 1); bb.inputs["Emission Strength"].default_value = 6.0
        def box(sx, sy, sz, ox, oy, oz, mat):
            bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 0))
            o = bpy.context.active_object
            o.scale = (sx, sy, sz)
            o.location = (ox, oy, oz + sz / 2)
            o.data.materials.append(mat)
            return o
        parts = []
        if kind == "ship":
            parts += [box(44, 24, 9, 0, 0, 0, stone), box(30, 18, 6, -4, 0, 9, iron), box(10, 8, 18, 14, 4, 0, iron), box(1.2, 8, 3, 22.6, -4, 4, orange)]
            for k in range(6):
                parts.append(box(0.3, 1.0, 3.4, 22.1, -9 + k * 3, 1.5, amber))
            parts += [box(2.2, 2.2, 26, 14, 4, 0, iron)]
        else:
            parts += [box(22, 14, 10, 0, 0, 0, stone), box(22.4, 14.4, 1.2, 0, 0, 10, iron), box(2.4, 2.4, 22, 7, 4, 0, iron), box(2.4, 2.4, 19, 3, 4, 0, iron), box(1.0, 6, 3, 11.3, -2, 3, orange)]
            for k in range(4):
                parts.append(box(0.3, 1.0, 4.0, -11.2, -4.5 + k * 3, 3, amber))
        bpy.ops.object.select_all(action="DESELECT")
        for p in parts:
            p.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        o = bpy.context.active_object
        o.location = (x, -z, y - 0.2)
        o.rotation_euler = (0, 0, yaw)
        for p in bpy.context.selected_objects:
            p.select_set(False)
        # its flat pad
        bpy.ops.mesh.primitive_cylinder_add(radius=26 if kind == "ship" else 16, depth=0.6, location=(x, -z, y - 0.15), vertices=8)
        pad = bpy.context.active_object
        pad.data.materials.append(self.mat("pad", self.look["trodden"], 0.9))
        pad.select_set(False)

    def smoke(self, x, z, y, s, fire=False):
        bpy = self.bpy
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x, -z, y + 160 * s))
        o = bpy.context.active_object
        o.scale = (60 * s, 60 * s, 320 * s)
        m = bpy.data.materials.new("smoke")
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        vol = nt.nodes.new("ShaderNodeVolumePrincipled")
        vol.inputs["Color"].default_value = (0.03, 0.028, 0.027, 1)
        vol.inputs["Anisotropy"].default_value = 0.2
        tc = nt.nodes.new("ShaderNodeTexCoord")
        sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Object"], sep.inputs[0])
        # a column that widens as it rises and leans with the wind: distance from a leaning axis
        lean = nt.nodes.new("ShaderNodeMath"); lean.operation = "MULTIPLY"; nt.links.new(sep.outputs["Z"], lean.inputs[0]); lean.inputs[1].default_value = 0.35
        dx = nt.nodes.new("ShaderNodeMath"); dx.operation = "SUBTRACT"; nt.links.new(sep.outputs["X"], dx.inputs[0]); nt.links.new(lean.outputs[0], dx.inputs[1])
        comb = nt.nodes.new("ShaderNodeCombineXYZ"); nt.links.new(dx.outputs[0], comb.inputs["X"]); nt.links.new(sep.outputs["Y"], comb.inputs["Y"])
        ln = nt.nodes.new("ShaderNodeVectorMath"); ln.operation = "LENGTH"; nt.links.new(comb.outputs[0], ln.inputs[0])
        wid = nt.nodes.new("ShaderNodeMath"); wid.operation = "MULTIPLY_ADD"; nt.links.new(sep.outputs["Z"], wid.inputs[0]); wid.inputs[1].default_value = 0.34; wid.inputs[2].default_value = 0.3
        rr = nt.nodes.new("ShaderNodeMath"); rr.operation = "DIVIDE"; nt.links.new(ln.outputs["Value"], rr.inputs[0]); nt.links.new(wid.outputs[0], rr.inputs[1])
        fall = nt.nodes.new("ShaderNodeMapRange"); nt.links.new(rr.outputs[0], fall.inputs["Value"]); fall.inputs["From Min"].default_value = 1.0; fall.inputs["From Max"].default_value = 0.3
        nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 1.6; nz.inputs["Detail"].default_value = 5
        nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
        nr = nt.nodes.new("ShaderNodeMapRange"); nt.links.new(nz.outputs["Fac"], nr.inputs["Value"]); nr.inputs["From Min"].default_value = 0.2; nr.inputs["From Max"].default_value = 0.5
        top = nt.nodes.new("ShaderNodeMapRange"); nt.links.new(sep.outputs["Z"], top.inputs["Value"]); top.inputs["From Min"].default_value = 0.5; top.inputs["From Max"].default_value = 0.2
        bot = nt.nodes.new("ShaderNodeMapRange"); nt.links.new(sep.outputs["Z"], bot.inputs["Value"]); bot.inputs["From Min"].default_value = -0.5; bot.inputs["From Max"].default_value = -0.47
        d1 = nt.nodes.new("ShaderNodeMath"); d1.operation = "MULTIPLY"; nt.links.new(fall.outputs[0], d1.inputs[0]); nt.links.new(nr.outputs[0], d1.inputs[1])
        d2 = nt.nodes.new("ShaderNodeMath"); d2.operation = "MULTIPLY"; nt.links.new(d1.outputs[0], d2.inputs[0]); nt.links.new(top.outputs[0], d2.inputs[1])
        d3 = nt.nodes.new("ShaderNodeMath"); d3.operation = "MULTIPLY"; nt.links.new(d2.outputs[0], d3.inputs[0]); nt.links.new(bot.outputs[0], d3.inputs[1])
        d4 = nt.nodes.new("ShaderNodeMath"); d4.operation = "MULTIPLY"; nt.links.new(d3.outputs[0], d4.inputs[0]); d4.inputs[1].default_value = 0.15 / s
        nt.links.new(d4.outputs[0], vol.inputs["Density"])
        if fire:
            em = nt.nodes.new("ShaderNodeMapRange"); nt.links.new(sep.outputs["Z"], em.inputs["Value"]); em.inputs["From Min"].default_value = -0.46; em.inputs["From Max"].default_value = -0.49
            e2 = nt.nodes.new("ShaderNodeMath"); e2.operation = "MULTIPLY"; nt.links.new(em.outputs[0], e2.inputs[0]); nt.links.new(d1.outputs[0], e2.inputs[1])
            e3 = nt.nodes.new("ShaderNodeMath"); e3.operation = "MULTIPLY"; nt.links.new(e2.outputs[0], e3.inputs[0]); e3.inputs[1].default_value = 0.04
            vol.inputs["Emission Color"].default_value = (1.0, 0.42, 0.12, 1)
            nt.links.new(e3.outputs[0], vol.inputs["Emission Strength"])
        nt.links.new(vol.outputs[0], out.inputs["Volume"])
        o.data.materials.append(m)
        o.select_set(False)

    def pool(self, name, x, z, y, r, colour, metal, rough, film=False):
        bpy = self.bpy
        import numpy as np
        seg = 40
        rng = np.random.default_rng(len(name))
        verts = [(0, 0, 0.02)]
        ph0, ph1 = rng.uniform(0, 6, 2)
        for k in range(seg):
            a = 2 * math.pi * k / seg
            rr = r * (1 + 0.16 * math.sin(a * 2 + ph0) + 0.08 * math.sin(a * 3 + ph1) + 0.03 * math.sin(a * 6))
            verts.append((math.cos(a) * rr * 1.3, math.sin(a) * rr, 0.004))
        faces = [(0, 1 + k, 1 + (k + 1) % seg) for k in range(seg)]
        me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces)
        m = bpy.data.materials.new(name); m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (colour[0], colour[1], colour[2], 1)
        b.inputs["Metallic"].default_value = metal
        b.inputs["Roughness"].default_value = rough
        b.inputs["Coat Weight"].default_value = 0.6
        if film and "Thin Film Thickness" in b.inputs:
            b.inputs["Thin Film Thickness"].default_value = 520.0  # shimmers violet, blue and green-gold
            b.inputs["Thin Film IOR"].default_value = 1.6
        me.materials.append(m)
        o = bpy.data.objects.new(name, me)
        o.location = (x, -z, y)
        bpy.context.scene.collection.objects.link(o)

    def spores(self, x, z, y, sx, sz, sy, count):
        import numpy as np
        bpy = self.bpy
        if count <= 0:
            return
        m = bpy.data.materials.new("spores"); m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        sp = self.look["spores"]
        b.inputs["Base Color"].default_value = (*sp, 1); b.inputs["Roughness"].default_value = 0.9
        b.inputs["Alpha"].default_value = 0.45
        import bmesh
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.006)
        me = bpy.data.meshes.new("spore"); bm.to_mesh(me); bm.free()
        me.materials.append(m)
        dot = self.keep(bpy.data.objects.new("spore", me))
        rng = self.rng
        xs = x + rng.uniform(-sx, sx, count); zs = z + rng.uniform(-sz, sz, count); ys = y + rng.uniform(0, sy, count) ** 1.6
        self.scatter("spores", xs, zs, ys, rng.uniform(0, 6.3, count), rng.uniform(0.6, 1.8, count), [dot])


def camera(bpy, scn, shot, half, ground_at, to_hive, across_dir, width):
    from mathutils import Vector
    cd = bpy.data.cameras.new("cam")
    cam = bpy.data.objects.new("cam", cd)
    scn.collection.objects.link(cam)
    scn.camera = cam
    cd.sensor_fit = "VERTICAL"
    cd.clip_end = 40000
    if shot == "D":
        cd.angle = math.radians(56)  # about a 90-degree first-person field across
        eye = Vector((1.0, -(-0.5), ground_at(1.0, -0.5) + 1.7))
        look_at = Vector((2.4, -12.0, ground_at(2.4, 12.0) + 1.1))
        cam.location = eye
        cam.rotation_euler = (look_at - eye).to_track_quat("-Z", "Y").to_euler()
        return
    if shot == "I":
        cd.type = "ORTHO"
        cd.ortho_scale = 4.0
        eye = Vector((0, 12, 14))
        cam.location = eye
        cam.rotation_euler = (Vector((0, 0, 0.8)) - eye).to_track_quat("-Z", "Y").to_euler()
        return
    # the game's camera: 18 degrees tall, pitched by PlayCamera.PitchFor(width) (A tilts low, as a film shot, so the sky shows)
    cd.angle = math.radians(18)
    vw = {"A": 1500.0, "B": 190.0, "C": 300.0}[shot]
    pitch = {"A": 7.0, "B": 42 + math.log(190 / 70) / math.log(1100 / 70) * 22, "C": 42 + math.log(300 / 70) / math.log(1100 / 70) * 22}[shot]
    aspect = 16 / 9
    dist = vw / 2 / (math.tan(math.radians(9)) * aspect)
    if shot == "A":
        fx, fz = 0.0, 600.0
        view = Vector((0, -1, 0))
    elif shot == "B":
        f = to_hive * 34 + across_dir * 4
        fx, fz = f[0], f[1]
        v = across_dir * 0.8 + to_hive * 0.6
        view = Vector((v[0], -v[1], 0)).normalized()
    else:
        fx, fz = 20.0, 70.0
        view = Vector((0.35, -1, 0)).normalized()
    focus = Vector((fx, -fz, ground_at(fx, fz)))
    p = math.radians(pitch)
    eye = focus - view * dist * math.cos(p) + Vector((0, 0, dist * math.sin(p)))
    cam.location = eye
    cam.rotation_euler = (focus - eye).to_track_quat("-Z", "Y").to_euler()


def render_settings(bpy, scn, look, S, samples, shot):
    r = scn.render
    r.engine = "CYCLES"
    c = scn.cycles
    c.device = "CPU"
    c.samples = samples if shot != "I" else 32
    c.use_adaptive_sampling = True
    c.use_denoising = True
    c.max_bounces = 4
    c.diffuse_bounces = 2
    c.glossy_bounces = 2
    c.transmission_bounces = 2
    c.volume_bounces = 0
    c.transparent_max_bounces = 4
    c.caustics_reflective = False
    c.caustics_refractive = False
    c.volume_step_rate = 4.0
    c.volume_max_steps = 128
    c.blur_glossy = 1.0
    w = int(sys.argv[sys.argv.index("--width") + 1]) if "--width" in sys.argv else 1280
    if shot == "I":
        r.resolution_x, r.resolution_y = 200, 110
    else:
        r.resolution_x, r.resolution_y = w, w * 9 // 16
    r.resolution_percentage = 100
    scn.view_settings.view_transform = "AgX"
    try:
        scn.view_settings.look = "AgX - Medium High Contrast"
    except TypeError:
        pass
    scn.view_settings.exposure = math.log2(look["exposure"] / 0.68) - 1.1
    vl = scn.view_layers[0]
    vl.use_pass_z = True
    # haze (look haze, hazeTint): far things fade toward the ember horizon; the sky itself is left alone
    scn.use_nodes = True
    nt = scn.node_tree
    nt.nodes.clear()
    rl = nt.nodes.new("CompositorNodeRLayers")
    comp = nt.nodes.new("CompositorNodeComposite")
    m1 = nt.nodes.new("CompositorNodeMath"); m1.operation = "MULTIPLY"; m1.inputs[1].default_value = -look["haze"] * (1.0 if shot != "D" else 3.0)
    nt.links.new(rl.outputs["Depth"], m1.inputs[0])
    m2 = nt.nodes.new("CompositorNodeMath"); m2.operation = "EXPONENT"; nt.links.new(m1.outputs[0], m2.inputs[0])
    m3 = nt.nodes.new("CompositorNodeMath"); m3.operation = "SUBTRACT"; m3.inputs[0].default_value = 1.0; nt.links.new(m2.outputs[0], m3.inputs[1])
    sky = nt.nodes.new("CompositorNodeMath"); sky.operation = "LESS_THAN"; sky.inputs[1].default_value = 1e7; nt.links.new(rl.outputs["Depth"], sky.inputs[0])
    m4 = nt.nodes.new("CompositorNodeMath"); m4.operation = "MULTIPLY"; nt.links.new(m3.outputs[0], m4.inputs[0]); nt.links.new(sky.outputs[0], m4.inputs[1])
    mix = nt.nodes.new("CompositorNodeMixRGB"); mix.blend_type = "MIX"
    nt.links.new(m4.outputs[0], mix.inputs[0]); nt.links.new(rl.outputs["Image"], mix.inputs[1])
    hzc = look["horizon"]; t = look["hazeTint"]
    mix.inputs[2].default_value = (hzc[0] * S, hzc[1] * S, hzc[2] * S, 1)  # far things fade to the sky at the horizon
    hs = nt.nodes.new("CompositorNodeHueSat")
    nt.links.new(mix.outputs[0], hs.inputs["Image"])
    hs.inputs["Saturation"].default_value = look["saturation"] / 0.92
    cb = nt.nodes.new("CompositorNodeColorBalance")
    cb.correction_method = "LIFT_GAMMA_GAIN"
    cool = look["gradeCool"]; k = look["shadowCool"]
    cb.lift = (1 + (cool[0] - 1) * k, 1 + (cool[1] - 1) * k, 1 + (cool[2] - 1) * k)
    warm = look["gradeWarm"]; k2 = look["highlightWarm"]
    cb.gain = (1 + (warm[0] - 1) * k2, 1 + (warm[1] - 1) * k2, 1 + (warm[2] - 1) * k2)
    nt.links.new(hs.outputs[0], cb.inputs["Image"])
    nt.links.new(cb.outputs[0], comp.inputs["Image"])


def insets(bpy, scn, lib, look, S, ground_at):
    """A soldier and a bug at about 60 pixels, on ash and on fungus, under the same sky (for the readability rule)."""
    land = bpy.data.objects["land"]
    m = land.data
    for kind, file in (("ash", "inset_ash.png"), ("fungus", "inset_fungus.png")):
        val = 1.0 if kind == "fungus" else 0.0
        for a in ("living",):
            m.attributes[a].data.foreach_set("value", [val] * len(m.vertices))
        for a in ("trodden", "dug", "burnt", "flesh", "basalt", "water", "glow"):
            m.attributes[a].data.foreach_set("value", [0.0] * len(m.vertices))
        m.update()
        if "insetmen" not in bpy.data.objects:
            import numpy as np
            lib.scatter("insetmen", np.array([-0.85]), np.array([0.0]), np.array([0.0]), np.array([2.7]), np.array([1.0]), [lib.model(MAN)])
            lib.scatter("insetbug", np.array([0.95]), np.array([0.2]), np.array([0.0]), np.array([-1.9]), np.array([1.0]), [lib.model("bug_biter")])
            for o in bpy.data.objects:
                if o.name.startswith("fungus") and o.type == "MESH" and o.users_collection and o.users_collection[0].name != "library" and o.name == "fungus":
                    pass
        f = bpy.data.objects.get("fungus")
        if f:
            f.hide_render = kind != "fungus"
        scn.render.resolution_x, scn.render.resolution_y = 200, 110
        scn.render.filepath = os.path.join(OUT, file)
        bpy.ops.render.render(write_still=True)
        print("wrote", scn.render.filepath)


if __name__ == "__main__":
    try:
        import bpy  # noqa: F401
        argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
        blender_main(argv)
    except ImportError:
        drive(sys.argv[1:])
