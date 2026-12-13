"""v0.3.10: review pictures of the Snuffer with its darts in their places, coloured as the game colours it (crowd.frag's shell look, worked into the map before the render), beside
other models for size. Reads only the shipped files. Uses look.py's reading and camera functions.

    python tools/run.py --gpu --max 10 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/bugs/look_snuffer.py -- bug_snuffer --gpu --set rest,up --out DIR
--set, several with commas: rest, up (four views of the walking and the hunting pose), face, back, dart (the four dart models), size (beside a soldier, a Basket bug and a Truck
bug), far (60 m and the map's height, beside the other bugs), limb (working limbs, feelers, bladders close), spent (the burst dart), clip (--clip NAME [--n 8] [--view side|iso|front|back]), hero (close, low sun), lods
"""
import os, sys
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "look.py"), encoding="utf-8").read(); exec(compile(src[:src.index("os.makedirs(OUT")], "look.py", "exec"))
UMBER, HORN, SOFT = np.array([.150, .098, .058]), np.array([.36, .30, .22]), np.array([.66, .50, .56])
if True:                                                         # CrowdLook.Umber and Horn, from the code itself, so this can't drift
    import re
    cs = open(os.path.join(ROOT, "src", "Dirtside", "Crowd", "CrowdKind.cs"), encoding="utf-8").read()
    for nm in ("Umber", "Horn"):
        m_ = re.search(r"Vector3[^;]*\b" + nm + r" = new\(([^)]*)\)", cs)
        if m_: v_ = np.array([float(x.strip().rstrip("f")) for x in m_.group(1).split(",")]); UMBER, HORN = (v_, HORN) if nm == "Umber" else (UMBER, v_)
def near(c, to, keep): return to * np.power(np.maximum(np.array(c, float), .004) / to, keep)
def lin(x): return np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4)
def srgb(x): x = np.clip(x, 0, 1); return np.where(x < .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055)
def smooth(a_, b_, x): t = np.clip((x - a_) / (b_ - a_), 0, 1); return t * t * (3 - 2 * t)
_facts = {}
def facts(n):
    if n not in _facts: p = os.path.join(ROOT, "assets", "models", n + ".body.json"); _facts[n] = json.load(open(p)) if os.path.exists(p) else {}
    return _facts[n]
def skin_of(tex, look="plain"):
    """The game's colour for a kind, as a plain material: its Diffuse worked through crowd.frag's look."""
    k = "g_" + tex
    if k in bpy.data.materials: return bpy.data.materials[k]
    d = os.path.join(ROOT, "assets", "textures", "models", tex, "body"); lk = facts(tex).get("looks", {}).get(look); m = bpy.data.materials.new(k); m.use_nodes = True; nt = m.node_tree; N = lambda t: nt.nodes.new(t); Lk = nt.links.new; b = nt.nodes["Principled BSDF"]
    dif = bpy.data.images.load(os.path.join(d, "Diffuse.png")); dif.alpha_mode = "CHANNEL_PACKED"; w, h = dif.size; px = np.zeros(w * h * 4, np.float32); dif.pixels.foreach_get(px); px = px.reshape(-1, 4); arm = bpy.data.images.load(os.path.join(d, "arm.png")); arm.colorspace_settings.name = "Non-Color"; ap = np.zeros(w * h * 4, np.float32); arm.pixels.foreach_get(ap); ap = ap.reshape(-1, 4)
    base = lin(px[:, :3]); rough, metal = ap[:, 1].copy(), ap[:, 2].copy(); on_ = px[:, 3] > .5; TONE = float((base[on_] @ np.array([.2126, .7152, .0722])).mean()) if on_.any() else .1
    if lk and "shell" in lk:
        sh = px[:, 3:4]; tone = (base @ np.array([.2126, .7152, .0722]))[:, None] / TONE; plate = near(lk["shell"], UMBER, .36) * (tone * .7 + base / TONE * .3); wt = smooth(1.5, 2.3, tone); plate = plate * (1 - wt * .6) + near(lk["wear"], HORN, .45) * np.minimum(tone * .38, 1) * wt * .6
        base = base * SOFT * (1 - sh) + plate * sh; rough = rough * (1 - sh[:, 0]) + np.clip(rough * lk["rough"] / .75, .08, 1) * sh[:, 0]; metal = metal * (1 - sh[:, 0]) + lk["metal"] * sh[:, 0]
    out = np.ones((w * h, 4), np.float32); out[:, :3] = srgb(base * (.35 + .65 * ap[:, 0:1])); im = bpy.data.images.new(k + "_c", w, h); im.pixels.foreach_set(out.ravel()); im.pack()
    o2 = np.ones((w * h, 4), np.float32); o2[:, 0] = rough; o2[:, 1] = metal; i2 = bpy.data.images.new(k + "_r", w, h, is_data=True); i2.pixels.foreach_set(o2.ravel()); i2.pack()
    t = N("ShaderNodeTexImage"); t.image = im; Lk(t.outputs[0], b.inputs["Base Color"]); t2 = N("ShaderNodeTexImage"); t2.image = i2; s = N("ShaderNodeSeparateColor"); Lk(t2.outputs[0], s.inputs[0]); Lk(s.outputs[0], b.inputs["Roughness"]); Lk(s.outputs[1], b.inputs["Metallic"])
    t3 = N("ShaderNodeTexImage"); t3.image = bpy.data.images.load(os.path.join(d, "nor_gl.png")); t3.image.colorspace_settings.name = "Non-Color"; nm = N("ShaderNodeNormalMap"); Lk(t3.outputs[0], nm.inputs[1]); Lk(nm.outputs[0], b.inputs["Normal"]); return m
_g = {}
def load(n):
    if n not in _g: _g[n] = glb(os.path.join(ROOT, "assets", "models", n + ".glb"))
    return _g[n]
def world(sk, root=None, quats=None):
    W = []
    for j, p in enumerate(sk["parent"]):
        M_ = np.eye(4); M_[:3, :3] = qm(quats[j]) if quats is not None else np.eye(3); M_[:3, 3] = sk["t"][j] if p >= 0 or root is None else root; W.append(M_ if p < 0 else W[p] @ M_)
    return W
def frame_of_clip(n, c, fr):
    names, fps, loops, root, q = clip(os.path.join(ROOT, "assets", "anim", f"{n}_{c}.wlanim")); fr = int(round(fr * (len(root) - 1))) if isinstance(fr, float) else fr % len(root); return root[fr], q[fr]
def stand(n, at=(0, 0), yaw=0.0, anim=None, darts=(1, 1, 1, 1), lod="LOD0", grow=None, name_="x"):
    """One body (a bug or a man) in a frame of a clip, the Snuffer's darts on its sockets. darts: 0 empty, 1 whole, between: growing (0..1)."""
    Ms, sk = load(n); m = Ms[lod if lod in Ms else sorted(Ms)[-1]]; root = q = None
    if anim and sk: root, q = frame_of_clip(n, *anim); root = root.copy(); root[0] = clip(os.path.join(ROOT, "assets", "anim", f"{n}_{anim[0]}.wlanim"))[3][0][0]; m = pose(m, sk, root, q)
    obs = [to_mesh(m, name_, skin_of(n))]
    if n == "bug_snuffer":
        W = world(sk, root, q); js = facts(n)
        for i, a_ in enumerate(darts):
            if a_ <= 0: continue
            model, scale, back = ("held_dart", 1.0, 0.0) if a_ >= 1 else growing(a_); D, _ = load(model); d_ = D["LOD0" if lod == "LOD0" else "LOD1"]; jn = js["sockets"][f"dart_{i + 1}"]; Wj = W[sk["names"].index(jn)]; P = d_["POSITION"] * scale + np.array(js[f"dart_{i + 1}"]) - np.array([back, 0, 0]); d2 = dict(d_); d2["POSITION"] = P @ Wj[:3, :3].T + Wj[:3, 3]; d2["NORMAL"] = d_["NORMAL"] @ Wj[:3, :3].T
            obs.append(to_mesh(d2, name_ + f"_d{i}", skin_of(model)))
    for o in obs: o.location = (at[0], at[1], 0); o.rotation_euler = (0, 0, math.radians(yaw))
    return obs
def growing(g_):
    """How a dart grows (docs/reports/v0310-art-bug.md): first the bud, then the dart sliding up out of the hollow stem. Returns model, scale, how far it is still down the stem."""
    if g_ < .4: s = .25 + .75 * g_ / .4; return "held_dart_bud", s, 0.0
    t = (g_ - .4) / .6; return "held_dart", .82 + .18 * t, .86 * (1 - t)
def still(n, at, z=0.0, yaw=0.0, turn=None, lod="LOD0"):
    Ms, _ = load(n); o = to_mesh(Ms[lod], n, skin_of(n)); o.location = (at[0], at[1], z); o.rotation_euler = turn or (0, 0, math.radians(yaw)); return o

os.makedirs(OUT, exist_ok=True); tag = opt("--tag", ""); T = lambda n: os.path.join(OUT, f"_{tag}{n}.png"); DAY = dict(bg=.75, sun=3.2, sky=(.75, .8, .9), ground=(.23, .23, .235), size=5, rot=(42, 0, 205)); CEN = (-.15, 0, .95)
FIELD = dict(bg=.42, sun=4.6, sky=(.62, .55, .55), ground=(.105, .095, .085), size=5, rot=(62, 0, 120)); V4 = [((1, 0, .10), 0), ((0, 1, .08), 0), ((0, 0, 1), 0), ((.72, .62, .42), 0)]
for st in SETS:
    if st in ("rest", "up", "back", "belly"):
        sc = new_scene(**DAY); up_ = st == "up"; stand(name, anim=("aim", 0) if up_ else None); f = []
        vs = dict(rest=V4, up=V4, back=[((-.8, .55, .45), 0), ((-1, 0, .12), 0), ((-.5, -.2, 1.0), 0), ((.9, -.5, .75), 0)], belly=[((.6, .5, -.45), 0), ((0, .1, -1), 0)])[st]
        if st == "belly": bpy.data.objects.remove(bpy.data.objects["g"])
        for i, (d, u_) in enumerate(vs): shoot(sc, (CEN[0] + (0 if not up_ else -.5), 0, 2.35 if up_ and not u_ else CEN[2]), d, 30, 7.4 if up_ else 5.9, T(i), (RES, int(RES * (.80 if up_ else .66))), up=bool(u_)); f.append(T(i))
        grid(f, 2, os.path.join(OUT, f"snuffer{tag}_{st}.png"))
    if st == "face":
        sc = new_scene(**DAY); stand(name); f = []
        for i, (d, t_, w_) in enumerate((((1, .30, .12), (1.8, 0, .95), 1.9), ((.55, 1, .30), (1.75, 0, .95), 1.9), ((-.75, .55, .75), (-1.45, .1, 1.75), 2.3), ((.7, .5, .9), (-.5, .2, 1.85), 2.0))): shoot(sc, t_, d, 20, w_, T(i), (RES, int(RES * .72))); f.append(T(i))
        grid(f, 2, os.path.join(OUT, f"snuffer{tag}_face.png"))
    if st == "dart":
        sc = new_scene(**dict(DAY, size=2)); z = .45; still("held_dart", (-1.1, .9), z); still("held_dart_bud", (-.45, .35), z); still("round_dart", (0, -.35), z, turn=(0, 0, math.radians(90))); still("round_dart_spent", (-.35, -1.75)); f = []
        for i, (d, t_, w_) in enumerate((((.25, -1, .9), (0, -.4, .3), 3.3), ((.6, -1, .35), (1.0, -.1, .45), 1.1), ((-.8, -.8, .4), (-1.0, -.2, .45), 1.1), ((.5, -1, .8), (-.1, -1.75, .1), 2.2))): shoot(sc, t_, d, 20, w_, T(i), (RES, int(RES * .72))); f.append(T(i))
        grid(f, 2, os.path.join(OUT, f"snuffer{tag}_dart.png"))
    if st == "size":
        sc = new_scene(**dict(DAY, size=14)); [stand(n_, (p_ * .707, p_ * .707), -62, an_) for n_, p_, an_ in (("bug_porter", -9.2, ("walk", .3)), (name, -5.2, ("walk", .2)), ("soldier_rifle", -2.2, None), (name, 1.2, ("aim", 0)), ("bug_shoveller", 6.2, ("idle", 0)), ("bug_hurrier", 9.8, ("idle", 0)))]
        shoot(sc, (.2, .2, 1.9), (.75, -.75, .28), 60, 24, os.path.join(OUT, f"snuffer{tag}_size.png"), (2000, 700)); print("PICTURE size")
    if st == "far":
        cast = [(name, ("aim", 0)), (name, ("walk", .2)), ("bug_porter", ("walk", .4)), ("bug_shoveller", ("walk", .4)), ("bug_beadle", ("idle", 0)), ("bug_censer", ("walk", .2)), ("bug_taper", ("walk", .2)), ("bug_bier", ("walk", .2)), ("bug_lych", ("walk", .2)), ("bug_guard", ("walk", .2)), ("bug_hurrier", ("run", .2)), ("bug_mason", ("walk", .2))]; f = []
        for i, (w_, lod, res) in enumerate(((60, "LOD1", (1600, 900)), (300, "LOD2", (1600, 900)))):
            sc = new_scene(**dict(FIELD, size=60)); k_ = w_ / 60; rng = np.random.default_rng(3)
            for j in range(12 if i == 0 else 60): n_, an = cast[j % 12] if i == 0 else cast[0 if j in (7, 22, 41) else 1 if j in (13, 34, 52) else int(rng.integers(2, 12))]; c_, r_ = (j % 4, j // 4) if i == 0 else (j % 10, j // 10); stand(n_, ((r_ - (1 if i == 0 else 2.5)) * (13 if i == 0 else 26) + rng.uniform(-1, 1) * (1.5 if i == 0 else 8), (c_ - (1.5 if i == 0 else 4.5)) * (13 if i == 0 else 26) + rng.uniform(-1, 1) * (1.5 if i == 0 else 8)), 180 + rng.uniform(-25, 25), an, lod=lod if n_ != name else lod)
            shoot(sc, (0, 0, 0), (-.64, 0, .77), 200 * k_, w_, T(i), res, ortho=False); f.append(T(i))
        grid(f, 1, os.path.join(OUT, f"snuffer{tag}_far.png"))
    if st == "lods":                                              # the three levels from the front three-quarter and from the side; then close on the working limb and the bladders of each
        f = []
        for d, t_, w_ in (((.72, -.62, .30), (-.1, 0, 1.15), 5.6), ((0, -1, .06), (.2, 0, 1.15), 5.6), ((.8, -.9, .10), (1.35, -.55, .70), 2.2), ((-.8, -.55, .45), (-1.5, 0, 1.6), 3.0)):
            for k_ in range(3): sc = new_scene(**DAY); stand(name, anim=("walk", .2), lod=f"LOD{k_}"); shoot(sc, t_, d, 30, w_, T(len(f)), (RES, int(RES * .72))); f.append(T(len(f)))
        grid(f, 3, os.path.join(OUT, f"snuffer{tag}_lods.png"))
    if st == "limb":                                              # what is looked at close by: the working limbs, the feelers, the bladders, in soft and in low light
        f = []
        for i, (d, t_, w_, an_, low_) in enumerate((((.9, .7, .25), (1.75, .65, .35), 1.5, ("aim", 0), 0), ((.35, 1, .10), (1.75, .7, .40), 1.3, None, 0), ((.9, .55, .35), (2.05, .25, 1.25), 1.0, None, 1), ((-.9, .35, .40), (-1.65, .2, 1.72), 1.5, None, 0), ((-.75, -.55, .55), (-1.65, -.4, 1.72), .95, ("aim", 0), 1), ((-.4, 1, .25), (-1.5, .7, 1.75), 1.1, ("aim", 0), 1))):
            sc = new_scene(**(FIELD if low_ else DAY)); stand(name, anim=an_); shoot(sc, t_, d, 20, w_, T(i), (RES, int(RES * .72))); f.append(T(i))
        grid(f, 2, os.path.join(OUT, f"snuffer{tag}_limb.png"))
    if st == "spent":
        sc = new_scene(**dict(DAY, size=2, ground=(.115, .10, .09))); still("round_dart_spent", (0, 0)); still("round_dart_spent", (0, -6), lod="LOD1"); f = []
        for i, (d, t_, w_) in enumerate((((.3, -1, .8), (.1, 0, .05), 2.9), ((1, -.5, .35), (.2, 0, .1), 1.7), ((0, 0, 1), (.1, 0, 0), 2.9), ((.3, -1, .8), (.1, -6, .05), 2.9))): shoot(sc, t_, d, 20, w_, T(i), (RES, int(RES * .72)), up=d[2] == 1 and d[0] == 0); f.append(T(i))
        grid(f, 2, os.path.join(OUT, f"snuffer{tag}_spent.png"))
    if st == "hero":
        sc = new_scene(bg=.38, sun=5.2, sky=(.60, .42, .40), ground=(.13, .12, .115), size=5, rot=(66, 0, 150)); stand(name, (0, 0), 0, ("aim", 0), darts=(1, 1, 1, .8)); stand("soldier_rifle", (-.6, 2.35), 30)
        shoot(sc, (-.1, .35, 2.2), (.95, .55, .12), 10.5, 6.6, os.path.join(OUT, f"snuffer{tag}_hero.png"), (1500, 1300), ortho=False); print("PICTURE hero")
    if st == "clip":
        for cn in opt("--clip").split("+"):
            n_ = int(opt("--n", 8)); f = []; sc = new_scene(**DAY); d = dict(side=(.12, 1, .12), iso=(.72, .62, .42), front=(1, .1, .1), back=(-.75, .6, .5))[opt("--view", "iso")]; full = cn in ("rise", "aim", "reload", "stand_down", "work", "die", "die_b", "die_c") or cn.startswith("launch"); dz = [float(x) for x in opt("--darts", "1,1,1,1").split(",")]
            names, fps, loops, root, q = clip(os.path.join(ROOT, "assets", "anim", f"{name}_{cn}.wlanim"))
            for i, fr in enumerate(np.linspace(0, len(root) - (2 if loops else 1), n_).astype(int)):
                dd = list(dz)
                if cn.startswith("launch") and fr >= float(opt("--let", 24)): dd[int(cn[-1]) - 1] = 0
                if cn == "reload": dd[1] = min(1, i / (n_ - 1) + .05)
                obs = stand(name, anim=(cn, int(fr)), darts=dd); shoot(sc, (-.4, 0, 2.2 if full else 1.0), d, 30, 8.0 if full else 6.4, T(i), (RES // 2 + 80, int(RES * (.50 if full else .36)) + 60)); f.append(T(i))
                for o in obs: bpy.data.objects.remove(o)
            grid(f, 4, os.path.join(OUT, f"snuffer{tag}_{cn}.png"))
