"""B11 step 2: look at the converted clips on our own men, as the game decodes them. Blender -b, Workbench (graphics card):

    python tools/run.py --gpu --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/mixamo/clip_strips.py -- OUT KIND clip [clip ...]

Per clip: six frames spread over it, the game's 3/4 camera following the man, plain stand-in colours (rifle black, hands
pale), a 0.5 m grid on the ground. Writes OUT/<kind>_<clip>.png (one strip). Compare with the A/B sheet's B side
(E:/Dirtside-data/v012-prep/ab-sheet): smooth, realistic, loose, feet on the ground, rifle in the hands.
"""
import bpy, math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
from glbio import Glb, read_wlanim, decode  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:]; OUT, KIND, CLIPS = args[0], args[1], args[2:]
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
sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading
sh.light, sh.color_type, sh.show_shadows, sh.show_cavity = "STUDIO", "VERTEX", True, True; sh.cavity_type = "WORLD"; sh.shadow_intensity = 0.45
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 300, 340, 100; sc.render.image_settings.file_format = "PNG"
sc.world = bpy.data.worlds.new("W"); sc.world.color = (0.16, 0.17, 0.19); sc.view_settings.view_transform = "Standard"
cd = bpy.data.cameras.new("cam"); cd.lens = 50; cd.sensor_fit = "VERTICAL"; cd.sensor_height = 24
cam = bpy.data.objects.new("cam", cd); sc.collection.objects.link(cam); sc.camera = cam
pitch, dist = math.radians(35), 4.4; horiz = np.array([0.75, -0.66]); horiz /= np.linalg.norm(horiz)

for clip in CLIPS:
    path = os.path.join(ROOT, "assets", "anim", f"{KIND}_{clip}.wlanim")
    names, parents, fps, loops, root, q = read_wlanim(path); assert names == G.names, path
    M = decode(root, q, G); N = len(M); frames = np.linspace(0, N - 1, 6).round().astype(int)
    aim_h = float(np.clip(np.median(M[:, 0, 1, 3]) - 0.1, 0.25, 0.85)); shots = []
    for i, t in enumerate(frames):
        me.vertices.foreach_set("co", to_b(skin(M[t])).astype(np.float32).ravel()); me.update()
        hx, hz = M[t, 0, 0, 3], M[t, 0, 2, 3]
        tgt = np.array([hx, -hz, aim_h]); pos = tgt + np.array([horiz[0] * dist * math.cos(pitch), horiz[1] * dist * math.cos(pitch), dist * math.sin(pitch)])
        cam.location = pos.tolist(); cam.rotation_euler = Vector((tgt - pos).tolist()).to_track_quat("-Z", "Y").to_euler()
        f = os.path.join(OUT, "_f", f"{KIND}_{clip}_{i}.png"); sc.render.filepath = f; bpy.ops.render.render(write_still=True); shots.append(f)
    print("rendered", clip, N, "frames", flush=True)
