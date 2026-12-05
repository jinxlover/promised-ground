"""Pictures of an exported bug (reads the shipped .glb, textures and clips, nothing else). On the processor, or with --gpu through the turn-taker (tools/run.py --gpu):

python tools/run.py --max 5 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/bugs/look.py -- bug_hurrier --set sheet --out E:/Dirtside-data/out/bugs/h1

--set sheet (front, side, top, three-quarter: the concept sheet's views) | face | game | lods | clip (with --clip run [--n 8]) | crowd | gore ; several with commas
--look iron: tinted as the game does. --lod N. --res N
"""
import bpy, sys, os, json, struct, math
import numpy as np
from mathutils import Vector, Matrix
a = sys.argv[sys.argv.index("--") + 1:]; opt = lambda k, d=None: a[a.index(k) + 1] if k in a else d
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..")); name = a[0]; OUT = opt("--out"); RES = int(opt("--res", 900)); SETS = opt("--set", "sheet").split(",")
CT = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}; NC = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4, MAT4=16)
def glb(path):
    d = open(path, "rb").read(); n = struct.unpack_from("<I", d, 12)[0]; js = json.loads(d[20:20 + n]); b = d[28 + n:]
    def acc(i): x = js["accessors"][i]; v = js["bufferViews"][x["bufferView"]]; return np.frombuffer(b, CT[x["componentType"]], x["count"] * NC[x["type"]], v.get("byteOffset", 0)).reshape(x["count"], -1)
    meshes = {}
    for nd in js["nodes"]:
        if "mesh" in nd: p = js["meshes"][nd["mesh"]]["primitives"][0]; q = {k: acc(i) for k, i in p["attributes"].items()}; q["idx"] = acc(p["indices"]).reshape(-1, 3); meshes[nd["name"]] = q
    sk = None
    if "skins" in js:
        s = js["skins"][0]; jn = s["joints"]; par = {c: i for i, nd in enumerate(js["nodes"]) for c in nd.get("children", [])}; sk = dict(names=[js["nodes"][j]["name"] for j in jn], parent=[jn.index(par[j]) if par.get(j) in jn else -1 for j in jn], t=np.array([js["nodes"][j]["translation"] for j in jn]), ib=acc(s["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1))
    return meshes, sk
def zup(v): return np.stack([v[:, 0], -v[:, 2], v[:, 1]], -1)
def clip(path):
    d = open(path, "rb").read(); _, nb, nf, fps, fl = struct.unpack_from("<IIIfI", d, 4); at = 24; names = []
    for _ in range(nb): n = d[at]; names.append(d[at + 1:at + 1 + n].decode()); at += 5 + n
    r = np.frombuffer(d, np.float32, nf * (3 + 4 * nb), at).reshape(nf, -1); return names, fps, fl & 1, r[:, :3], r[:, 3:].reshape(nf, nb, 4)
def qm(q): x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
def pose(m, sk, root, quats, inplace=True):
    W = []
    for j, p in enumerate(sk["parent"]):
        M = np.eye(4); M[:3, :3] = qm(quats[j]); M[:3, 3] = sk["t"][j] if p >= 0 else root
        W.append(M if p < 0 else W[p] @ M)
    S = np.stack([w @ i for w, i in zip(W, sk["ib"])]); J, Wt = m["JOINTS_0"].astype(int), m["WEIGHTS_0"]; B = (S[J] * Wt[..., None, None]).sum(1); out = dict(m)
    out["POSITION"] = np.einsum("nij,nj->ni", B[:, :3, :3], m["POSITION"]) + B[:, :3, 3]; n = np.einsum("nij,nj->ni", B[:, :3, :3], m["NORMAL"]); out["NORMAL"] = n / np.linalg.norm(n, axis=1, keepdims=True); return out
def material(tex, look=None):
    k = "m_" + tex + str(look)
    if k in bpy.data.materials: return bpy.data.materials[k]
    d = os.path.join(ROOT, "assets", "textures", "models", tex, "body"); m = bpy.data.materials.new(k); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N = lambda t: nt.nodes.new(t); L = nt.links.new
    o, b = N("ShaderNodeOutputMaterial"), N("ShaderNodeBsdfPrincipled"); L(b.outputs[0], o.inputs[0]); im = {}
    for f in ("Diffuse", "nor_gl", "arm"):
        t = N("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(d, f + ".png"), check_existing=True); t.image.alpha_mode = "CHANNEL_PACKED"; im[f] = t
        if f != "Diffuse": t.image.colorspace_settings.name = "Non-Color"
    col = im["Diffuse"].outputs[0]
    if look:
        bw = N("ShaderNodeRGBToBW"); L(col, bw.inputs[0]); mul = N("ShaderNodeMath"); mul.operation = "MULTIPLY"; mul.inputs[1].default_value = 1 / .095; L(bw.outputs[0], mul.inputs[0]); cm = N("ShaderNodeVectorMath"); cm.operation = "SCALE"; cm.inputs[0].default_value = look["shell"]; L(mul.outputs[0], cm.inputs["Scale"])
        mx = N("ShaderNodeMix"); mx.data_type = "RGBA"; L(im["Diffuse"].outputs[1], mx.inputs[0]); L(col, mx.inputs[6]); L(cm.outputs[0], mx.inputs[7]); col = mx.outputs[2]
    sp = N("ShaderNodeSeparateColor"); L(im["arm"].outputs[0], sp.inputs[0]); ao = N("ShaderNodeMix"); ao.data_type = "RGBA"; ao.blend_type = "MULTIPLY"; ao.inputs[0].default_value = .55; L(col, ao.inputs[6]); L(sp.outputs[0], ao.inputs[7]); L(ao.outputs[2], b.inputs["Base Color"])
    L(sp.outputs[1], b.inputs["Roughness"]); L(sp.outputs[2], b.inputs["Metallic"]); nm = N("ShaderNodeNormalMap"); L(im["nor_gl"].outputs[0], nm.inputs[1]); L(nm.outputs[0], b.inputs["Normal"]); return m
def to_mesh(m, nm, mat):
    P, I = zup(m["POSITION"]), m["idx"]; me = bpy.data.meshes.new(nm); me.from_pydata(P.tolist(), [], I.tolist()); uv = me.uv_layers.new(name="UVMap"); t = m["TEXCOORD_0"][I.ravel()].copy(); t[:, 1] = 1 - t[:, 1]; uv.data.foreach_set("uv", t.ravel())
    me.polygons.foreach_set("use_smooth", np.ones(len(I), bool)); me.normals_split_custom_set_from_vertices(zup(m["NORMAL"]).tolist()); me.materials.append(mat); o = bpy.data.objects.new(nm, me); bpy.context.scene.collection.objects.link(o); return o
def new_scene(bg, sun, sky, ground, size, rot=(50, 0, 150)):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; p = None
    if "--gpu" in a:
        p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = "OPTIX"; p.get_devices()
        for d in p.devices: d.use = d.type == "OPTIX"
    sc.cycles.device = "GPU" if p else "CPU"; sc.cycles.samples = 48 if p else 20; sc.render.use_persistent_data = True; sc.render.threads_mode = "FIXED"; sc.render.threads = 8; sc.cycles.use_denoising = True; sc.cycles.denoiser = "OPTIX" if p else "OPENIMAGEDENOISE"; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"; sc.view_settings.exposure = .35; sc.world = sc.world or bpy.data.worlds.new("w"); sc.world.use_nodes = True
    w = sc.world.node_tree.nodes["Background"]; w.inputs[0].default_value = (*sky, 1); w.inputs[1].default_value = bg; l = bpy.data.lights.new("sun", "SUN"); l.energy = sun; l.angle = .02; l.color = (1, .93, .82); s = bpy.data.objects.new("sun", l); s.rotation_euler = [math.radians(x) for x in rot]; sc.collection.objects.link(s)
    me = bpy.data.meshes.new("g"); r = size * 60; me.from_pydata([(-r, -r, 0), (r, -r, 0), (r, r, 0), (-r, r, 0)], [], [(0, 1, 2, 3)]); g = bpy.data.objects.new("g", me); m = bpy.data.materials.new("g"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*ground, 1); b.inputs["Roughness"].default_value = .9; me.materials.append(m); sc.collection.objects.link(g); return sc
def shoot(sc, target, dirn, dist, width, path, res, ortho=True, up=False):
    cd = bpy.data.cameras.new("c"); c = bpy.data.objects.new("c", cd); sc.collection.objects.link(c); d = Vector(dirn).normalized(); c.location = Vector(target) + d * dist; c.rotation_euler = (d.to_track_quat("Z", "Y")).to_euler()
    if up: c.rotation_euler = (0, 0, math.radians(90))
    if ortho: cd.type = "ORTHO"; cd.ortho_scale = width
    else: cd.angle = 2 * math.atan(width / 2 / dist)
    cd.clip_end = dist * 10; sc.camera = c; sc.render.resolution_x, sc.render.resolution_y = res; sc.render.filepath = path; bpy.ops.render.render(write_still=True)
def grid(files, cols, out):
    ims = []
    for f in files: i = bpy.data.images.load(f, check_existing=False); w, h = i.size; x = np.zeros(w * h * 4, np.float32); i.pixels.foreach_get(x); ims.append(x.reshape(h, w, 4)); bpy.data.images.remove(i)
    h, w = ims[0].shape[:2]; rows = (len(ims) + cols - 1) // cols; S = np.ones((rows * h, cols * w, 4), np.float32)
    for k, im in enumerate(ims): r, c = divmod(k, cols); S[(rows - 1 - r) * h:(rows - r) * h, c * w:(c + 1) * w] = im
    i = bpy.data.images.new("s", cols * w, rows * h); i.pixels.foreach_set(S.ravel()); i.filepath_raw = out; i.file_format = "PNG"; i.save()
    for f in files: os.remove(f)
    print("PICTURE", out)

os.makedirs(OUT, exist_ok=True); M, sk = glb(os.path.join(ROOT, "assets", "models", name + ".glb")); m0 = M["LOD" + opt("--lod", "0")]; H = float(m0["POSITION"][:, 1].max()); LN = float(np.ptp(m0["POSITION"][:, 0])); WD = float(np.ptp(m0["POSITION"][:, 2])); lk = None
if opt("--look"): lk = json.load(open(os.path.join(ROOT, "assets", "models", name + ".body.json")))["looks"][opt("--look")]
mat = material(name.replace(".gore", ""), lk); T = lambda n: os.path.join(OUT, f"_{n}.png"); tag = opt("--tag", ""); R = max(LN, WD) * 1.04; cen = (float(m0["POSITION"][:, 0].mean()), 0, H * .46); STUDIO = dict(bg=.75, sun=3.2, sky=(.75, .8, .9), ground=(.23, .23, .235), size=LN, rot=(42, 0, 205))
xc = float((m0["POSITION"][:, 0].max() + m0["POSITION"][:, 0].min()) / 2); cen = (xc, 0, H * .46)
for st in SETS:
    if st in ("sheet", "face", "back"):
        sc = new_scene(**STUDIO); to_mesh(m0, "b", mat); f = []
        V = dict(sheet=[((1, 0, .08), 0), ((0, 1, .08), 0), ((0, 0, 1), 1), ((.72, .62, .42), 0)], back=[((-.7, .65, .5), 0), ((-1, 0, .15), 0), ((.3, 1, -.02), 0), ((.8, -.6, .75), 0)])
        if st == "face":
            hd = sk["t"]; W = np.zeros((len(sk["names"]), 3))
            for j, p in enumerate(sk["parent"]): W[j] = sk["t"][j] + (W[p] if p >= 0 else 0)
            h = W[sk["names"].index("head")]; jw = W[sk["names"].index("jaw_l")]; t = ((h[0] + jw[0]) / 2 + .04 * H, 0, (h[1] + jw[1]) / 2 - .02 * H); w = LN * .36
            for i, d in enumerate(((1, .25, .12), (.45, 1, .25))): shoot(sc, t, d, LN * 4, w, T(i), (RES, RES)); f.append(T(i))
        else:
            for i, (d, up) in enumerate(V[st]): shoot(sc, cen, d, LN * 4, R if not up else R, T(i), (RES, int(RES * .72))); f.append(T(i))
        grid(f, 2, os.path.join(OUT, f"{name}{tag}_{st}.png"))
    if st == "lods":
        f = []
        for k in range(3): sc = new_scene(**STUDIO); to_mesh(M[f"LOD{k}"], "b", mat); shoot(sc, cen, (.72, .62, .42), LN * 4, R, T(k), (RES, int(RES * .72))); f.append(T(k))
        grid(f, 3, os.path.join(OUT, f"{name}{tag}_lods.png"))
    if st in ("game", "crowd"):
        sc = new_scene(bg=.45, sun=5.0, sky=(.55, .68, .95), ground=(.085, .075, .040), size=LN, rot=(66, 0, 120)); rng = np.random.default_rng(4); n = 1 if st == "game" else 26; cl = None; p = os.path.join(ROOT, "assets", "anim", f"{name}_run.wlanim")
        if not os.path.exists(p): p = p.replace("_run", "_walk")
        if os.path.exists(p): cl = clip(p)
        pts = [(0, 0)] if n == 1 else []
        while len(pts) < n:
            q = rng.uniform(-1, 1, 2) * (LN * 3.2, LN * 2.6)
            if all(np.hypot(*(q - r)) > LN * .72 for r in pts): pts.append(tuple(q))
        for i, q in enumerate(pts):
            m = m0
            if cl: fr = rng.integers(len(cl[3])); r = cl[3][fr].copy(); r[0] = cl[3][0][0]; m = pose(m0, sk, r, cl[4][fr])
            o = to_mesh(m, f"b{i}", mat); o.location = (q[0], q[1], 0); o.rotation_euler = (0, 0, rng.uniform(-.35, .35) if n > 1 else .5)
        shoot(sc, (0, 0, H * .3), (math.cos(math.radians(40)) * .75, -math.cos(math.radians(40)) * .66, math.sin(math.radians(40))), LN * 40, R * (1.15 if n == 1 else 5), os.path.join(OUT, f"{name}{tag}_{st}.png"), (1600, 900), ortho=False); print("PICTURE", st)
    if st == "clip":
        for cn in opt("--clip").split("+"):
            names, fps, loops, root, q = clip(os.path.join(ROOT, "assets", "anim", f"{name}_{cn}.wlanim")); n = int(opt("--n", 8)); f = []; sc = new_scene(**STUDIO); d = dict(side=(.15, 1, .12), iso=(.72, .62, .42), front=(1, .1, .1))[opt("--view", "iso")]
            for i, fr in enumerate(np.linspace(0, len(root) - (2 if loops else 1), n).astype(int)):
                r = root[fr].copy(); r[0] -= (root[-1][0] - root[0][0]) * fr / (len(root) - 1) if loops else 0; o = to_mesh(pose(m0, sk, r, q[fr]), "b", mat); shoot(sc, cen, d, LN * 4, R * 1.15, T(i), (RES // 2 + 60, int(RES * .36) + 60)); f.append(T(i)); bpy.data.objects.remove(o)
            grid(f, 4, os.path.join(OUT, f"{name}{tag}_{cn}.png"))
    if st == "gore":
        G, _ = glb(os.path.join(ROOT, "assets", "models", name + ".gore.glb")); sc = new_scene(**STUDIO); x = y = 0; big = max(float(np.ptp(m["POSITION"], axis=0).max()) for m in G.values()); cols = 6
        for i, (n, m) in enumerate(G.items()): o = to_mesh(m, n, mat); o.location = ((i % cols) * big * .8, -(i // cols) * big * .8, -float(m["POSITION"][:, 1].min())); o.rotation_euler = (0, 0, 2.2)
        rows = (len(G) + cols - 1) // cols; shoot(sc, ((cols - 1) * big * .4, -(rows - 1) * big * .4, 0), (0, -.6, 1), big * 20, big * .8 * cols + big * .3, os.path.join(OUT, f"{name}{tag}_gore.png"), (1600, int(1600 * (rows + .4) / (cols + .3))))
