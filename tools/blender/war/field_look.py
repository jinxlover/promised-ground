"""v0.3.10 (art-field): looking at places as the game lights them, for the airstrip's and hangar's review sheets (build_strip.py, build_hangar.py). Cycles on the processor, no window.

    blender -b --factory-startup --python tools/blender/war/field_look.py -- strip|stages|crossing|field|hangar [--only NAMES] [--craft ROOT] --pics DIR

The materials repeat the weathering of src/Dirtside/shaders/place.frag (broad shade, worn edges, soot, mud near the ground, not on the strip's own layers), so a picture here is
close to the game's; the light is ART.md's: a low warm sun, a rust-grey sky, charcoal ash underfoot.
"""
import json, math, os, sys
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.join(os.path.dirname(HERE), "humans")); sys.path.insert(0, os.path.dirname(HERE))
import build_war as bw  # noqa: E402
import kit  # noqa: E402
from kit import V, at, rot  # noqa: E402

LAID = ("plank", "plankwhite", "ballast")                 # the strip's own layers: no mud climbs them (place.frag "laid")
PAINT = (.16, .155, .15)                                 # the paint masks are grey as made: a flat soot black for a size mark
LOOSE = ("lumps", "earth"); STONE = ("concrete", "brick"); WOOD = ("timber", "burlap")


def materials(charred=False):
    info = json.load(open(os.path.join(kit.ROOT, "assets", "textures", "places", "layers.json"))); out = []
    for i, l in enumerate(info["layers"]):
        m = bpy.data.materials.new(l["name"]); m.use_nodes = True; nt = m.node_tree; N, K = nt.nodes, nt.links; bs = N["Principled BSDF"]; nm = l["name"]
        uv = N.new("ShaderNodeUVMap"); mp = N.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1 / l["tile"], -1 / l["tile"], 1); K.new(uv.outputs[0], mp.inputs[0]); t = []
        for c, cs in (("c", "sRGB"), ("d", "Non-Color")):
            n = N.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(os.path.join(kit.ROOT, "assets", "textures", "places", f"{i:02d}_{nm}.{c}.png")); n.image.colorspace_settings.name = cs; n.image.alpha_mode = "CHANNEL_PACKED"; K.new(mp.outputs[0], n.inputs[0]); t.append(n)
        vc = N.new("ShaderNodeVertexColor"); vc.layer_name = "Col"; sp = N.new("ShaderNodeSeparateColor"); K.new(vc.outputs[0], sp.inputs[0]); geo = N.new("ShaderNodeNewGeometry"); xyz = N.new("ShaderNodeSeparateXYZ"); K.new(geo.outputs["Position"], xyz.inputs[0])

        def noise(scale):
            n = N.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = 1.0; K.new(geo.outputs["Position"], n.inputs["Vector"]); return n.outputs[0]

        def calc(op, a, b=None, c=None, clamp=False):
            n = N.new("ShaderNodeMath"); n.operation = op; n.use_clamp = clamp
            for j, v in enumerate((a, b, c)):
                if v is None: continue
                if isinstance(v, (int, float)): n.inputs[j].default_value = v
                else: K.new(v, n.inputs[j])
            return n.outputs[0]

        def ease(x, a, b):
            n = N.new("ShaderNodeMapRange"); n.interpolation_type = "SMOOTHSTEP"; n.inputs[1].default_value = a; n.inputs[2].default_value = b; K.new(x, n.inputs[0]); return n.outputs[0]

        def blend(fac, a, colour):
            n = N.new("ShaderNodeMix"); n.data_type = "RGBA"; K.new(fac, n.inputs[0]); K.new(a, n.inputs[6])
            if isinstance(colour, tuple): n.inputs[7].default_value = (*colour, 1)
            else: K.new(colour, n.inputs[7])
            return n.outputs[2]
        big, mid, fine = noise(.35), noise(2.0), noise(9.0); col = t[0].outputs[0]; rough = t[0].outputs[1]; metal = t[1].outputs[1]
        sd = N.new("ShaderNodeSeparateColor"); K.new(t[1].outputs[0], sd.inputs[0])
        if nm == "lumps": h = N.new("ShaderNodeMix"); h.data_type = "RGBA"; h.blend_type = "MULTIPLY"; h.inputs[0].default_value = 1; K.new(col, h.inputs[6]); h.inputs[7].default_value = (.16, .15, .15, 1); col = h.outputs[2]
        if nm == "burlap": bw_ = N.new("ShaderNodeRGBToBW"); K.new(col, bw_.inputs[0]); g_ = N.new("ShaderNodeCombineColor"); [K.new(calc("MULTIPLY", bw_.outputs[0], f), g_.inputs[j]) for j, f in enumerate((.66, .62, .56))]; col = blend(ease(sp.outputs[1], .88, .94), col, g_.outputs[0])
        if nm not in ("glow", "fire"):
            shade = calc("MULTIPLY_ADD", big, .36, .82); h = N.new("ShaderNodeMix"); h.data_type = "RGBA"; h.blend_type = "MULTIPLY"; h.inputs[0].default_value = 1; g = N.new("ShaderNodeCombineColor")
            for j in range(3): K.new(shade, g.inputs[j])
            K.new(col, h.inputs[6]); K.new(g.outputs[0], h.inputs[7]); col = h.outputs[2]; ao = N.new("ShaderNodeMix"); ao.data_type = "RGBA"; ao.blend_type = "MULTIPLY"; ao.inputs[0].default_value = .8; g2 = N.new("ShaderNodeCombineColor")
            for j in range(3): K.new(sd.outputs[2], g2.inputs[j])
            K.new(col, ao.inputs[6]); K.new(g2.outputs[0], ao.inputs[7]); col = ao.outputs[2]
            if nm not in LOOSE and nm != "ballast":
                w = calc("MULTIPLY", sp.outputs[2], ease(calc("ADD", calc("MULTIPLY", fine, .6), calc("MULTIPLY_ADD", sp.outputs[2], .15, .12)), .30, .62)); f = calc("MULTIPLY", w, .55 if nm in STONE else .8)
                col = blend(f, col, (.34, .32, .28) if nm in STONE else (.30, .22, .14) if nm in WOOD else (.36, .34, .31))
                if nm not in STONE and nm not in WOOD: metal = calc("MAXIMUM", metal, calc("MULTIPLY", w, .85))
            soot = calc("MULTIPLY", calc("MULTIPLY", sp.outputs[1], 1.1, clamp=True), calc("MULTIPLY", ease(calc("ADD", calc("MULTIPLY", big, .5), calc("MULTIPLY_ADD", mid, .5, .12)), .26, .70), .68)); col = blend(soot, col, (.026, .023, .021)); metal = calc("MULTIPLY", metal, calc("MULTIPLY_ADD", soot, -.7, 1.0))
            burnt = ease(sp.outputs[1], .96, 1.0); col = blend(calc("MULTIPLY", burnt, calc("MULTIPLY_ADD", ease(mid, .25, .6), .22, .74)), col, (.014, .012, .011)); metal = calc("MULTIPLY", metal, calc("MULTIPLY_ADD", burnt, -.9, 1.0))
            if nm not in LOOSE and nm not in LAID:
                mud = calc("MULTIPLY", ease(calc("SUBTRACT", .95, calc("ADD", xyz.outputs[2], calc("MULTIPLY", calc("SUBTRACT", mid, .5), .9))), 0.0, .95), .55); col = blend(mud, col, (.085, .070, .056)); metal = calc("MULTIPLY", metal, calc("SUBTRACT", 1.0, mud))
            if charred: col = blend(calc("MULTIPLY_ADD", mid, .24, .72), col, (.014, .012, .011)); metal = calc("MULTIPLY", metal, .15)
        if nm == "glow": red = calc("GREATER_THAN", sp.outputs[2], .98); col = blend(red, col, (.5, .02, .01))   # full wear: the crossing lamp's red glass
        K.new(col, bs.inputs["Base Color"]); K.new(rough, bs.inputs["Roughness"]); K.new(metal, bs.inputs["Metallic"])
        cc = N.new("ShaderNodeCombineColor"); cc.inputs[2].default_value = 1.0; K.new(sd.outputs[0], cc.inputs[0]); K.new(sd.outputs[1], cc.inputs[1]); n = N.new("ShaderNodeNormalMap"); n.inputs["Strength"].default_value = 1.0; K.new(cc.outputs[0], n.inputs["Color"]); K.new(n.outputs[0], bs.inputs["Normal"])
        if nm in ("glow", "fire"): bs.inputs["Emission Strength"].default_value = 3.0; K.new(blend(red, t[0].outputs[0], (.42, .012, .006)) if nm == "glow" else t[0].outputs[0], bs.inputs["Emission Color"])
        out.append(m)
    return out


def ground(hole=None):
    """Charcoal ash to the far edge; hole (x0, x1, z0, z1): left open, so what is dug there shows."""
    m = bpy.data.materials.new("ash"); m.use_nodes = True; nt = m.node_tree; N, K = nt.nodes, nt.links; bs = N["Principled BSDF"]; geo = N.new("ShaderNodeNewGeometry"); mp = N.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (.5, .5, .5); K.new(geo.outputs["Position"], mp.inputs[0])
    t = N.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(kit.ROOT, "assets", "textures", "places", "17_earth.c.png")); t.image.alpha_mode = "CHANNEL_PACKED"; K.new(mp.outputs[0], t.inputs[0]); n = N.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = .12; n.inputs["Detail"].default_value = 6; K.new(geo.outputs["Position"], n.inputs["Vector"])
    r = N.new("ShaderNodeValToRGB"); r.color_ramp.elements[0].position = .35; r.color_ramp.elements[0].color = (.55, .53, .52, 1); r.color_ramp.elements[1].position = .68; r.color_ramp.elements[1].color = (1.5, 1.42, 1.36, 1); K.new(n.outputs[0], r.inputs[0])
    x = N.new("ShaderNodeMix"); x.data_type = "RGBA"; x.blend_type = "MULTIPLY"; x.inputs[0].default_value = 1; K.new(t.outputs[0], x.inputs[6]); K.new(r.outputs[0], x.inputs[7]); K.new(x.outputs[2], bs.inputs["Base Color"]); bs.inputs["Roughness"].default_value = .95
    b = N.new("ShaderNodeBump"); b.inputs["Strength"].default_value = .6; b.inputs["Distance"].default_value = .06; K.new(t.outputs[0], b.inputs["Height"]); K.new(b.outputs[0], bs.inputs["Normal"]); F = 900
    quads = [(-F, F, -F, F)] if hole is None else [(-F, hole[0], -F, F), (hole[1], F, -F, F), (hole[0], hole[1], -F, hole[2]), (hole[0], hole[1], hole[3], F)]
    for q in quads:
        me = bpy.data.meshes.new("ash"); me.from_pydata([(a, -c, -.015) for a, c in ((q[0], q[2]), (q[1], q[2]), (q[1], q[3]), (q[0], q[3]))], [], [(3, 2, 1, 0)]); me.materials.append(m); bpy.context.scene.collection.objects.link(bpy.data.objects.new("ash", me))


def stage(hole=None, sun=(28, 40), samples=24, night=False):
    """sun: degrees up and round (0 from the front, +Z). Returns the camera."""
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = samples; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 4; sc.render.threads_mode = "FIXED"; sc.render.threads = 8; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"
    w = bpy.data.worlds.new("sky"); w.use_nodes = True; nt = w.node_tree; bg = nt.nodes["Background"]; tc = nt.nodes.new("ShaderNodeTexCoord"); s = nt.nodes.new("ShaderNodeSeparateXYZ"); r = nt.nodes.new("ShaderNodeValToRGB"); nt.links.new(tc.outputs["Generated"], s.inputs[0]); nt.links.new(s.outputs[2], r.inputs[0]); nt.links.new(r.outputs[0], bg.inputs[0])
    r.color_ramp.elements[0].position = 0.0; r.color_ramp.elements[0].color = (.50, .38, .31, 1); r.color_ramp.elements[1].position = .75; r.color_ramp.elements[1].color = (.26, .23, .24, 1); e = r.color_ramp.elements.new(.18); e.color = (.46, .39, .36, 1); bg.inputs[1].default_value = .10 if night else 1.5; sc.world = w
    o = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); o.data.energy = .12 if night else 6.4; o.data.color = (.6, .7, 1) if night else (1, .92, .82); o.data.angle = .012; o.rotation_euler = (math.radians(90 - sun[0]), 0, math.radians(sun[1])); sc.collection.objects.link(o); ground(hole)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; return cam


def show(fn, mats, at_=(0, 0, 0), yaw=0.0, d=0, name=None, full=None, busy=0.0):
    """One level of a place as a mesh. full: a STACK part's steps past it are left out. busy: how far its OPEN parts have gone."""
    k = kit.Kit(d); fn(k)
    if busy: k.faces = [([p + V(k.parts[f[5] - 1]["axis"]) * k.parts[f[5] - 1]["amp"] * busy for p in f[0]], *f[1:]) if f[5] and k.parts[f[5] - 1]["type"] == kit.OPEN else f for f in k.faces]
    if full is not None: k.faces = [f for f in k.faces if not f[5] or k.parts[f[5] - 1]["type"] not in (kit.STACK, kit.RIDE) or f[6] < full]
    o = bw.bb.to_mesh(k, name or getattr(fn, "__name__", "part"), mats, at_, yaw); c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw)); ns = []
    for f in k.faces:   # round things are smooth in the game: their own normals
        n = Vector((0, 0, 0))
        for i in range(1, len(f[0]) - 1): n += (f[0][i] - f[0][0]).cross(f[0][i + 1] - f[0][0])
        if n.length >= 1e-10: ns += [(q.x * c + q.z * s, -(-q.x * s + q.z * c), q.y) for q in (f[4] or [n.normalized()] * len(f[0]))]
    o.data.normals_split_custom_set(ns); return o


def look(cam, path, target, az, el, width, res, fov=24.0):
    """az 0 looks from the front (+Z of the game); width = metres across the picture at the target."""
    sc = bpy.context.scene; a, e = math.radians(az), math.radians(el); t = Vector((target[0], -target[2], target[1])); cam.data.sensor_fit = "HORIZONTAL"; cam.data.angle = math.radians(fov); cam.data.clip_end = 4000; cam.data.clip_start = .05; dist = width / 2 / math.tan(math.radians(fov / 2))
    cam.location = t + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist; cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler(); sc.render.resolution_x, sc.render.resolution_y = res; sc.render.filepath = path; bpy.ops.render.render(write_still=True); print("render:", path, flush=True)


def from_eye(cam, path, eye, target, res, fov=60.0):
    """A man's view from eye to target (game metres)."""
    sc = bpy.context.scene; cam.data.sensor_fit = "HORIZONTAL"; cam.data.angle = math.radians(fov); cam.data.clip_start = .05; cam.data.clip_end = 4000; cam.location = (eye[0], -eye[2], eye[1]); t = Vector((target[0], -target[2], target[1])); cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler(); sc.render.resolution_x, sc.render.resolution_y = res; sc.render.filepath = path; bpy.ops.render.render(write_still=True); print("render:", path, flush=True)


def soldier(x, z, yaw=0.0, name="soldier_rifle", y=0.0):
    """One of our men, for size (assets/models, his own textures)."""
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(kit.ROOT, "assets", "models", name + ".glb")); new = [o for o in bpy.data.objects if o not in before]; dressed(new, name)
    for o in new:
        if "LOD1" in o.name or "LOD2" in o.name: o.hide_render = True
    for o in new:
        if o.parent is None: o.location = (x, -z, y); o.rotation_mode = "XYZ"; o.rotation_euler = (o.rotation_euler[0], o.rotation_euler[1], math.radians(yaw))
    return new


def dressed(objs, model, root=None, painted=False):
    """Gives an imported model its own maps back (the .glb holds none, docs/asset-conventions.md)."""
    for o in objs:
        for s in getattr(o, "material_slots", ()):
            m = s.material
            if not m or not m.name.split(".")[0] == "own" or m.get("dressed"): continue
            folder = os.path.join(root or kit.ROOT, "assets", "textures", "models", model, m.name.split(".")[1].split("@")[0])
            if not os.path.isdir(folder): continue
            m["dressed"] = 1; nt = m.node_tree; N, K = nt.nodes, nt.links; bs = next(n for n in N if n.type == "BSDF_PRINCIPLED"); tex = lambda f, cs: None
            def tex(f, cs): n = N.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(os.path.join(folder, f)); n.image.colorspace_settings.name = cs; return n
            dk = N.new("ShaderNodeMix"); dk.data_type = "RGBA"; dk.blend_type = "MULTIPLY"; dk.inputs[0].default_value = 1; dk.inputs[7].default_value = (*PAINT, 1); K.new(tex("Diffuse.png", "sRGB").outputs[0], dk.inputs[6]); K.new(dk.outputs[2], bs.inputs["Base Color"]); a = tex("arm.png", "Non-Color"); sp = N.new("ShaderNodeSeparateColor"); K.new(a.outputs[0], sp.inputs[0]); K.new(sp.outputs[1], bs.inputs["Roughness"]); K.new(sp.outputs[2], bs.inputs["Metallic"]); n = N.new("ShaderNodeNormalMap"); K.new(tex("nor_gl.png", "Non-Color").outputs[0], n.inputs["Color"]); K.new(n.outputs[0], bs.inputs["Normal"])


def load(name, at_, root=None):
    """One of the aircraft's own loads (round_air_*), its middle at at_, pointing along +Z."""
    root = root or kit.ROOT; before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(root, "assets", "models", name + ".glb")); new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.type != "MESH" or "LOD0" not in o.name: bpy.data.objects.remove(o); continue
        o.parent = None; o.matrix_world = Matrix.Translation((at_[0], -at_[2], at_[1]))
        for s in o.material_slots: s.material["dressed"] = 0
        dressed([o], s.material.name.split(".")[0] if False else "round_air_bigbomb", root)


def craft(name, park, yaw=0.0, root=None, wear=True, pose=None):
    """One of our aircraft put together from its pieces (tools/blender/build_air.py, <name>.vehicle.json), its origin at park (game metres), nose toward +Z. root: the copy of the
    project its models are in. pose: {moving part: degrees or, for one that slides, metres}. Returns its objects (the near level only)."""
    root = root or kit.ROOT; folder = os.path.join(root, "assets", "models"); info = json.load(open(os.path.join(folder, name + ".vehicle.json"), encoding="utf-8")); C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    base = at(*park) @ rot("Y", yaw - 90); frames = {}; todo = [(p, None, at(0, 0, 0)) for k, p in info["pieces"].items()]; out = []

    pose = pose or {}

    def where(key):
        if key not in frames: p = info["moving"][key]; a = V(p.get("axis", (0, 1, 0))); m = at(*p["at"]) @ (Matrix.Rotation(math.radians(pose.get(key, p.get("rest", 0))), 4, a) if "axis" in p else at(*(V(p.get("slide", (0, 0, 0))) * pose.get(key, 0)))); frames[key] = (where(p["on"]) if p.get("on") else Matrix.Identity(4)) @ m
        return frames[key]
    for key, p in info["moving"].items():
        if p.get("piece"): todo.append((p["piece"], key, where(key)))
    w = info.get("wheels")
    for leg, p in (w or {}).get("at", {}).items(): todo.append((w["piece"], leg, at(*p)))
    for piece, key, m in todo:
        before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(folder, piece + ".glb")); new = [o for o in bpy.data.objects if o not in before]
        for o in new:
            if o.type != "MESH" or "LOD0" not in o.name: bpy.data.objects.remove(o); continue
            o.parent = None; o.matrix_world = C @ base @ m @ C.inverted(); o.name = name + ":" + piece; out.append(o)
    if wear: dressed(out, info["pieces"]["Hull"], root, painted=True)
    return out


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def strip_pictures(pics, only=None):
    import build_strip as bs
    clear(); cam = stage(hole=(-30, 30, -20, 160), sun=(26, 115)); mats = materials(); P = bs.PLACES
    for i, n in enumerate(("strip_end", "strip_a", "strip_b", "strip_broken", "strip_mended", "strip_c", "strip_lifted", "strip_d")):
        if i < 6: show(P[n], mats, (0, 0, 30 * i), name=n)
    soldier(3, 4, 20, y=.12); soldier(5, 6, 200, y=.12)
    g = bpy.data.meshes.new("under"); g.from_pydata([(-30, 20, -.015), (-17.2, 20, -.015), (-17.2, -160, -.015), (-30, -160, -.015), (17.2, 20, -.015), (30, 20, -.015), (30, -160, -.015), (17.2, -160, -.015), (-18.0, 20, -.015), (18, 20, -.015), (18, 15.2, -.015), (-18, 15.2, -.015)], [], [(3, 2, 1, 0), (7, 6, 5, 4), (11, 10, 9, 8)]); g.materials.append(bpy.data.materials["ash"]); bpy.context.scene.collection.objects.link(bpy.data.objects.new("under", g))
    R = os.path.join(pics, "strip_")
    if only == "long": look(cam, R + "long.png", (0, 0, 60), 200, 30, 130, (1600, 900)); return
    if only == "hole": look(cam, R + "hole.png", (-1, 0, 90), 210, 32, 26, (1600, 900)); return
    look(cam, R + "long.png", (0, 0, 60), 200, 30, 130, (1600, 900)); look(cam, R + "end.png", (0, 0, -2), 205, 34, 44, (1600, 900)); from_eye(cam, R + "eye.png", (-4, 1.75, -13), (3, .6, 8), (1600, 900)); from_eye(cam, R + "hero.png", (1.5, .75, 1.0), (6.5, .1, 7.5), (1600, 900), 50)
    look(cam, R + "hole.png", (-1, 0, 90), 210, 32, 26, (1600, 900)); look(cam, R + "mended.png", (0, 0, 120), 210, 34, 26, (1600, 900)); look(cam, R + "top.png", (0, 0, 60), 180, 89, 60, (900, 1500))


def field_pictures(pics, root=None):
    """The whole home end: strip, link, lane, two hangars with their aprons, the craft in and on the way, men for size, the Muster hall behind."""
    import build_strip as bs
    import build_hangar as bh
    clear(); cam = stage(sun=(30, 215), samples=28); mats = materials(); P = bs.PLACES; R = os.path.join(pics, "field_")
    for i, n in enumerate(("strip_end", "strip_b", "strip_c", "strip_d", "strip_a", "strip_b")): show(P[n], mats, (0, 0, 30 * i), name=n, d=0 if i < 3 else 1)
    show(P["strip_link"], mats)
    for i in range(3): show(P["strip_lane"], mats, (25, 0, 30 * i), -90)
    for i in (1, 2):
        show(P["strip_apron_2"], mats, (42, 0, 30 * i), -90); show(bh.placed, mats, (63, 0, 30 * i), -90, full=.85)
    for i in (1, 2, 3): show(P["strip_crossing"], mats, (-17.3, 0, 30 * i + 6)); show(P["strip_crossing"], mats, (17.3, 0, 30 * i + 6), 180)
    show(lambda k: bw.merge_still(k, bw.whole("muster_hall"), Matrix.Identity(4)), mats, (63, 0, -14), -90, name="muster_hall")

    def put(name, bay, i, out=0.0): craft(name, (63 - bh.PARK[name] - out, bs.DECK, 30 * i + bh.BAYS[bay]), -90, root)
    put("sparrow", 0, 1); put("lifter", 1, 1); put("billygoat", 1, 2); craft("sparrow", (1.0, bs.DECK, 6.0), 0, root); craft("sparrow", (39, bs.DECK, 52.7), -90, root)
    for x, z, y in ((36, 56, 200), (34.5, 50.5, 20), (48, 41, 90), (14.5, 7, -80), (20, 33, 10)): soldier(x, z, y, y=bs.DECK)
    look(cam, R + "far.png", (30, 0, 42), 238, 32, 150, (1800, 1100)); look(cam, R + "near.png", (42, 1, 44), 252, 22, 62, (1800, 1000)); from_eye(cam, R + "eye.png", (30.5, 1.9, 60), (47, 2.6, 44), (1800, 1000), 64); look(cam, R + "wide.png", (20, 0, 80), 215, 45, 320, (1800, 1100))


def stage_pictures(pics):
    import build_strip as bs
    clear(); cam = stage(sun=(26, 115)); mats = materials(); P = bs.PLACES; R = os.path.join(pics, "strip_")
    for i, (n, f) in enumerate((("strip_earth", None), ("strip_stone", None), ("strip_laying", .45), ("strip_lifted", None))): show(P[n], mats, (0, 0, 30 * i), name=n, full=f)
    soldier(3, 60, 20, y=.12); look(cam, R + "stages.png", (0, 0, 45), 215, 34, 95, (1800, 1000)); look(cam, R + "laying.png", (0, 0, 60), 215, 28, 30, (1600, 900)); look(cam, R + "lifted.png", (0, 0, 90), 215, 28, 24, (1600, 900)); look(cam, R + "earth.png", (0, 0, 2), 215, 28, 34, (1600, 900))


def crossing_pictures(pics, only=None):
    """The crossing post: its red lamp and raised board at dusk and by day; the stone between strip and lane, close and from a little way."""
    import build_strip as bs
    P = bs.PLACES; R = os.path.join(pics, "strip_")
    for night in (True, False):
        if only and not (set(only.split(",")) & ({"crossing"} if night else {"crossing", "joint"})): continue
        clear(); cam = stage(sun=(30, 200), night=night, samples=40 if night else 24); mats = materials()
        for i, n in enumerate(("strip_a", "strip_b")): show(P[n], mats, (0, 0, 30 * i), name=n); show(P["strip_lane"], mats, (25, 0, 30 * i), -90)
        show(P["strip_crossing"], mats, (17.3, 0, 6), 180, busy=1.0); show(P["strip_crossing"], mats, (-17.3, 0, 6), busy=1.0); show(P["strip_crossing"], mats, (17.3, 0, 36), 180, busy=1.0); soldier(19.6, 5.2, -80, y=.06); soldier(20.6, 6.6, -100, y=.06)
        bpy.context.scene.view_settings.exposure = 1.6 if night else 0.0
        from_eye(cam, R + ("crossing_dusk.png" if night else "crossing_day.png"), (23.6, 1.9, 2.0), (16.4, 1.6, 7.2), (1600, 900), 50)
        if not night: look(cam, R + "joint.png", (17.5, 0, 14), 60, 24, 30, (1600, 900)); from_eye(cam, R + "joint_eye.png", (20.5, 1.75, 10), (16.6, 0, 16.5), (1600, 900), 60)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d; pics = os.path.abspath(opt("--pics", ".")); os.makedirs(pics, exist_ok=True)
    if "strip" in argv: strip_pictures(pics, opt("--only"))
    if "stages" in argv: stage_pictures(pics)
    if "crossing" in argv: crossing_pictures(pics, opt("--only"))
    if "field" in argv: field_pictures(pics, opt("--craft"))
    if "hangar" in argv:
        import build_hangar as bh; bh.pictures(pics, opt("--only"), opt("--craft"))
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
