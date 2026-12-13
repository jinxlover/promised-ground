"""B11 step 2: look at the converted clips on our own men, as the game decodes them. Blender -b, Workbench (graphics card):

    python tools/run.py --gpu --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/mixamo/clip_strips.py -- OUT KIND clip [clip ...]

Per clip: six frames spread over it, the game's 3/4 camera following the man, plain stand-in colours (rifle black, hands
pale), a 0.5 m grid on the ground. After the clips' names (v0.3.10): "side" looks level from his right side, "still" keeps the camera where it was
for the first frame (a foot that slides then shows against the grid, and in a level picture against the ground), "fixed=A-B" takes every frame from A to B,
"n=12" so many frames, "tag=_x" put after the file's name, "props=FILE.json" draws [[ahead, up, right, half, half, half, r, g, b], ...] boxes with him (what his hands should meet). Writes OUT/<kind>_<clip>.png (one strip). Compare with the A/B sheet's B side
(E:/Dirtside-data/v012-prep/ab-sheet): smooth, realistic, loose, feet on the ground, rifle in the hands.
"""
import bpy, json, math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
from glbio import Glb, read_wlanim, decode  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:]; OUT, KIND = args[0], args[1]
OPTS = {a.split("=")[0]: a.split("=")[1] if "=" in a else "1" for a in args[2:] if "=" in a or a in ("side", "still")}
CLIPS = [a for a in args[2:] if "=" not in a and a not in ("side", "still")]
os.makedirs(OUT, exist_ok=True)
G = Glb(os.path.join(ROOT, "assets", "models", f"{KIND}.glb"))


def to_b(v): return np.stack([v[..., 0], -v[..., 2], v[..., 1]], -1)


def skin(M):
    S = M @ G.IBM; vh = np.c_[G.pos, np.ones(len(G.pos))]; out = np.zeros((len(G.pos), 3))
    for k in range(4): out += G.weights[:, k:k + 1] * np.einsum("vab,vb->va", S[G.joints[:, k]][:, :3, :], vh)
    return out


bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
me = bpy.data.meshes.new("man"); me.from_pydata(to_b(G.pos).tolist(), [], G.tris.tolist())
ca = me.color_attributes.new("col", "FLOAT_COLOR", "POINT"); col = np.tile([0.36, 0.38, 0.30], (len(G.pos), 1))
col[np.isin(G.dom, [G.ix[n] for n in G.names if "Hand" in n])] = (0.62, 0.55, 0.45)
col[G.dom == G.ix["Rifle"]] = (0.08, 0.08, 0.09); col[G.dom == G.ix["Head"]] = (0.30, 0.32, 0.26)
ca.data.foreach_set("color", np.c_[col, np.ones(len(col))].astype(np.float32).ravel()); me.color_attributes.active_color = ca
for p in me.polygons: p.use_smooth = True
man = bpy.data.objects.new("man", me); sc.collection.objects.link(man)
V, F = [(-60, -60, 0), (60, -60, 0), (60, 60, 0), (-60, 60, 0)], [(0, 1, 2, 3)]
def mesh(nm, verts, faces, rgb):
    m = bpy.data.meshes.new(nm); m.from_pydata(verts, [], faces); c = m.color_attributes.new("col", "FLOAT_COLOR", "POINT")
    c.data.foreach_set("color", np.tile([*rgb, 1.0], len(verts)).astype(np.float32)); m.color_attributes.active_color = c
    o = bpy.data.objects.new(nm, m); sc.collection.objects.link(o)
mesh("ground", V, F, (0.42, 0.43, 0.42))
GV, GF = [], []
for x in np.arange(-20, 20.01, 0.5):
    for a, b in (((x, -20), (x, 20)), ((-20, x), (20, x))):
        a3, b3 = np.array([*a, 0.002]), np.array([*b, 0.002]); d = b3 - a3; n = np.array([-d[1], d[0], 0]); n = n / np.linalg.norm(n) * (0.022 if abs(x % 1) < 1e-6 else 0.011)
        k = len(GV); GV += [tuple(a3 - n), tuple(b3 - n), tuple(b3 + n), tuple(a3 + n)]; GF.append((k, k + 1, k + 2, k + 3))
mesh("grid", GV, GF, (0.27, 0.28, 0.28))
for x, y, z, hx, hy, hz, *rgb in (json.load(open(OPTS["props"])) if "props" in OPTS else []):
    v = [(x + a * hx, -(z + c * hz), y + b * hy) for a in (-1, 1) for b in (-1, 1) for c in (-1, 1)]; mesh("prop", v, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], rgb)
sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading
sh.light, sh.color_type, sh.show_shadows, sh.show_cavity = "STUDIO", "VERTEX", True, True; sh.cavity_type = "WORLD"; sh.shadow_intensity = 0.45
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 300, 340, 100; sc.render.image_settings.file_format = "PNG"
sc.world = bpy.data.worlds.new("W"); sc.world.color = (0.16, 0.17, 0.19); sc.view_settings.view_transform = "Standard"
cd = bpy.data.cameras.new("cam"); cd.lens = 50; cd.sensor_fit = "VERTICAL"; cd.sensor_height = 24
cam = bpy.data.objects.new("cam", cd); sc.collection.objects.link(cam); sc.camera = cam
pitch, dist = math.radians(35), 4.4; horiz = np.array([0.75, -0.66]); horiz /= np.linalg.norm(horiz)
if "side" in OPTS: pitch, dist, horiz = math.radians(3), 4.6, np.array([0.0, -1.0])

for clip in CLIPS:
    path = os.path.join(ROOT, "assets", "anim", f"{KIND}_{clip}.wlanim")
    names, parents, fps, loops, root, q = read_wlanim(path); assert names == G.names, path
    M = decode(root, q, G); N = len(M); frames = np.linspace(0, N - 1, int(OPTS.get("n", 6))).round().astype(int)
    if "fixed" in OPTS: a, b = map(int, OPTS["fixed"].split("-")); frames = np.arange(a, min(b, N - 1) + 1)
    aim_h = float(np.clip(np.median(M[:, 0, 1, 3]) - 0.1, 0.25, 0.85)); shots = []
    for i, t in enumerate(frames):
        me.vertices.foreach_set("co", to_b(skin(M[t])).astype(np.float32).ravel()); me.update()
        hx, hz = M[frames[0] if "still" in OPTS else t, 0, [0, 2], 3]
        tgt = np.array([hx, -hz, aim_h]); pos = tgt + np.array([horiz[0] * dist * math.cos(pitch), horiz[1] * dist * math.cos(pitch), dist * math.sin(pitch)])
        cam.location = pos.tolist(); cam.rotation_euler = Vector((tgt - pos).tolist()).to_track_quat("-Z", "Y").to_euler()
        f = os.path.join(OUT, "_f", f"{KIND}_{clip}_{i}.png"); sc.render.filepath = f; bpy.ops.render.render(write_still=True); shots.append(f)
    print("rendered", clip, N, "frames", flush=True)
    rows = []   # v0.3.10: the frames joined, eight to a row
    for k in range(0, len(shots), 8):
        row = [np.empty((340, 300, 4), np.float32) for _ in range(min(8, len(shots)))]
        for c, a in enumerate(row):
            if k + c >= len(shots): a[:] = (0.2, 0.2, 0.2, 1); continue
            im = bpy.data.images.load(shots[k + c], check_existing=False); im.pixels.foreach_get(buf := np.empty(340 * 300 * 4, np.float32)); a[:] = buf.reshape(340, 300, 4); bpy.data.images.remove(im)
        rows.append(np.concatenate(row, 1))
    px = np.concatenate(rows[::-1], 0); im = bpy.data.images.new("strip", px.shape[1], px.shape[0]); im.pixels.foreach_set(px.ravel())
    im.filepath_raw = os.path.join(OUT, f"{KIND}_{clip}{OPTS.get('tag', '')}.png"); im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)
