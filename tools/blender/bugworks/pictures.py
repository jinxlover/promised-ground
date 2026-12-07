"""Pictures of the bug works for the owner (track bugart): Cycles on the processor, the approved planet look (planet.json look).

Everything is drawn from the written .place files, so the pictures show what the game will load. Growth, hurt and the seed's
optional pieces are imitated as the shader will do them (grown.py): faces whose growth is past the build are not there, the
newest growth is dark wet paste, hurt takes growth away from the top of the order down, and a seed leaves out some optional groups.
"""
import json, math, os, struct
import bpy
import numpy as np
from mathutils import Vector as V

import grown as gr

ROOT = gr.ROOT; MODELS = os.path.join(ROOT, "assets", "models")
LOOK = json.load(open(os.path.join(ROOT, "data", "battle", "planet.json"), encoding="utf-8"))["look"]
NEAR_PIXELS = 130.0   # PlacePass.NearPixels: near level while the bounding radius is at least this many pixels, the middle down to a quarter of it


# ------------------------------------------------------------------------------------------------ the files

def read_place(path):
    """Head and levels: each level (P, UV, N, C, W, I): positions, uv, normals, colours, (layer, part, step, spare), indices."""
    data = open(path, "rb").read(); n = struct.unpack_from("<I", data, 4)[0]; head = json.loads(data[8:8 + n]); at = 8 + n; levels = []
    dt = np.dtype([("p", "<f4", 3), ("uv", "<f2", 2), ("n", "i1", 4), ("t", "i1", 4), ("c", "u1", 4), ("w", "u1", 4)])
    for lv in head["levels"]:
        v = np.frombuffer(data, dt, lv["vertices"], at); at += lv["vertices"] * 32; i = np.frombuffer(data, "<u4", lv["indices"], at); at += lv["indices"] * 4
        levels.append((v["p"].astype(float), v["uv"].astype(float), v["n"][:, :3].astype(float) / 127, v["c"].astype(float) / 255, v["w"], i.reshape(-1, 3)))
    return head, levels


def radius_of(head):
    lo, hi = V(head["min"]), V(head["max"]); return (hi - lo).length / 2


def level_for(head, width, res_x=1600):
    """The level the game draws at this camera width (PlacePass: radius in pixels against NearPixels)."""
    px = radius_of(head) / width * res_x; return 0 if px >= NEAR_PIXELS else 1 if px >= NEAR_PIXELS / 4 else 2


def placed(folder, name):
    return read_place(os.path.join(folder, name + ".place"))


# ------------------------------------------------------------------------------------------------ materials

WET = None


def materials():
    info = json.load(open(os.path.join(ROOT, "assets", "textures", "places", "layers.json"))); out = []
    for i, l in enumerate(info["layers"]):
        m = bpy.data.materials.new(l["name"]); m.use_nodes = True; nt = m.node_tree; N, Lk = nt.nodes, nt.links; bs = N["Principled BSDF"]
        uv = N.new("ShaderNodeUVMap"); mp = N.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1 / l["tile"], -1 / l["tile"], 1); Lk.new(uv.outputs[0], mp.inputs[0]); t = []
        for c, cs in (("c", "sRGB"), ("d", "Non-Color")):
            n = N.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(os.path.join(ROOT, "assets", "textures", "places", f"{i:02d}_{l['name']}.{c}.png")); n.image.colorspace_settings.name = cs; n.image.alpha_mode = "CHANNEL_PACKED"; Lk.new(mp.outputs[0], n.inputs[0]); t.append(n)
        vc = N.new("ShaderNodeVertexColor"); vc.layer_name = "Col"; sp = N.new("ShaderNodeSeparateColor"); Lk.new(vc.outputs[0], sp.inputs[0])
        ao = N.new("ShaderNodeMix"); ao.data_type = "RGBA"; ao.blend_type = "MULTIPLY"; ao.inputs[0].default_value = 1.0; Lk.new(t[0].outputs[0], ao.inputs[6]); Lk.new(vc.outputs[0], ao.inputs[7])
        Lk.new(ao.outputs[2], bs.inputs["Base Color"]); Lk.new(t[0].outputs[1], bs.inputs["Roughness"]); Lk.new(t[1].outputs[1], bs.inputs["Metallic"])
        sd = N.new("ShaderNodeSeparateColor"); Lk.new(t[1].outputs[0], sd.inputs[0]); cc = N.new("ShaderNodeCombineColor"); cc.inputs[2].default_value = 1.0; Lk.new(sd.outputs[0], cc.inputs[0]); Lk.new(sd.outputs[1], cc.inputs[1])
        nm = N.new("ShaderNodeNormalMap"); Lk.new(cc.outputs[0], nm.inputs["Color"]); Lk.new(nm.outputs[0], bs.inputs["Normal"])
        if l["name"] in ("glow", "fire"): bs.inputs["Emission Strength"].default_value = 2.2; Lk.new(t[0].outputs[0], bs.inputs["Emission Color"])
        if l["name"] == "lumps":   # the game tints broken ore by what the work holds (place.frag: tint * 1.7); here iron ore
            tn = N.new("ShaderNodeMix"); tn.data_type = "RGBA"; tn.blend_type = "MULTIPLY"; tn.inputs[0].default_value = 1.0; tn.inputs[7].default_value = (.85, .62, .5, 1); L_ = Lk; L_.new(ao.outputs[2], tn.inputs[6]); L_.new(tn.outputs[2], bs.inputs["Base Color"])
        if l["name"] in ("resin", "sap"):   # light through thin edges
            bs.inputs["Subsurface Weight"].default_value = .35; bs.inputs["Subsurface Radius"].default_value = (.9, .45, .15); bs.inputs["Coat Weight"].default_value = .5
        out.append(m)
    w = bpy.data.materials.new("wet"); w.use_nodes = True; b = w.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (.045, .04, .035, 1); b.inputs["Roughness"].default_value = .12; b.inputs["Coat Weight"].default_value = .6
    out.append(w); global WET; WET = len(out) - 1; return out


def flat(name, rgb, emit=0.0, rough=.9):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough
    if emit: b.inputs["Emission Color"].default_value = (*rgb, 1); b.inputs["Emission Strength"].default_value = emit
    return m


# ------------------------------------------------------------------------------------------------ a place in the scene

def hidden_groups(seed):
    """Optional groups (1..7) a seed leaves out: about two in five."""
    return {g for g in range(1, 8) if gr.rnd(seed * 3.7 + 1, g) < .4}


def to_mesh(place, name, mats, at=(0, 0, 0), yaw=0.0, level=0, built=1.0, health=1.0, seed=None, wet=.12):
    """A .place in the scene (game x, y, z -> Blender x, -z, y), as the shader will show it at this build, health and seed."""
    head, levels = place; P, UV, N, C, W, I = levels[level]; spare = W[:, 3]; g = (spare >> 3) / 31; opt = spare & 7; hide = hidden_groups(seed) if seed is not None else set()
    keep_to = min(built, .2 + .8 * health if health < 1 else 1.0)   # hurt takes growth away in reverse: the life first, the frame last
    tg = g[I[:, 0]]; to = opt[I[:, 0]]; keep = (tg <= keep_to + 1e-6) & ~np.isin(to, list(hide)) if hide else (tg <= keep_to + 1e-6)
    tris = I[keep]; layer = W[tris[:, 0], 0].astype(int)
    if built < 1: layer = np.where(tg[keep] > built - wet, WET, layer)
    used, inv = np.unique(tris.reshape(-1), return_inverse=True); c, s = math.cos(yaw), math.sin(yaw); p = P[used]
    vs = [(x * c + z * s + at[0], -(-x * s + z * c + at[2]), y + at[1]) for x, y, z in p]
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], inv.reshape(-1, 3).tolist()); me.uv_layers.new(name="UVMap"); me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    for m in mats: me.materials.append(m)
    me.polygons.foreach_set("material_index", layer.tolist()); ul, cl = me.uv_layers["UVMap"], me.color_attributes["Col"]
    loops = np.zeros(len(me.loops), int); me.loops.foreach_get("vertex_index", loops); src = used[loops]
    ul.data.foreach_set("uv", UV[src].reshape(-1)); op = C[src, 2]; shade = .62 + .38 * op; col = np.stack([shade, shade, shade, np.ones_like(shade)], 1); cl.data.foreach_set("color", col.reshape(-1))
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o


def vents_of(place, at=(0, 0, 0), yaw=0.0):
    c, s = math.cos(yaw), math.sin(yaw); return [((x * c + z * s + at[0]), -(-x * s + z * c + at[2]), y + at[1], r) for x, y, z, r in place[0].get("vents", [])]


def glow(place, at=(0, 0, 0), yaw=0.0, strength=1.0):
    """Night: a slow, faint breathing glow in the vents, pale amber (never neon green)."""
    m = flat("ventglow", (1.0, .78, .55), emit=1.6 * strength)
    for x, y, z, r in vents_of(place, at, yaw):
        bpy.ops.mesh.primitive_uv_sphere_add(radius=r * .8, location=(x, y, z - r * .9), segments=10, ring_count=6); bpy.context.active_object.data.materials.append(m)
        l = bpy.data.objects.new("vent", bpy.data.lights.new("vent", "POINT")); l.data.energy = 14 * strength * max(.4, r * 2); l.data.color = (1.0, .74, .46); l.data.shadow_soft_size = r; l.location = (x, y, z + .3); bpy.context.scene.collection.objects.link(l)


FIGURES = {"soldier_rifle": (.24, .21, .17), "bug_biter": (.16, .11, .08), "bug_porter": (.2, .15, .1),
           "spire_a": tuple(LOOK["spire"]), "spire_stump": tuple(LOOK["spire"])}   # the woods in the look's spire colour (the game tints them)   # a plain coat for scale (its own team colours are the game's)


def glb(name, at=(0, 0, 0), yaw=0.0, colour=None):
    """A model of the game (bug bodies, a soldier, the spires) for size and company."""
    before = set(bpy.context.scene.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(MODELS, name + ".glb")); new = [o for o in bpy.context.scene.objects if o not in before]
    roots = [o for o in new if o.parent is None]
    for o in roots: o.location = (at[0], -at[2], at[1] + ground_height(at[0], at[2])); o.rotation_euler = (0, 0, yaw)
    colour = colour or FIGURES.get(name)
    if colour:
        m = flat("standin_" + name, colour, rough=.6)
        for o in new:
            if o.type == "MESH": o.data.materials.clear(); o.data.materials.append(m)
    return new


def box(hw, hd, h, at, colour=(.20, .14, .17), band=(.10, .32, .16)):
    """Today's stand-in box (WarYard): the kind's footprint in its colour, a green edge for theirs."""
    bpy.ops.mesh.primitive_cube_add(size=1, location=(at[0], -at[2], at[1] + h / 2)); b = bpy.context.active_object; b.scale = (2 * hw * .95, 2 * hd * .95, h); b.data.materials.append(flat("box", colour))
    bpy.ops.mesh.primitive_cube_add(size=1, location=(at[0], -at[2], at[1] + h + .08)); e = bpy.context.active_object; e.scale = (2 * hw * .97, 2 * hd * .97, .16); e.data.materials.append(flat("band", band)); return [b, e]


# ------------------------------------------------------------------------------------------------ the stage

SAMPLES = 14


def stage(light="day", ground=True, res=(1600, 900), samples=None):
    """The approved planet look: ember sky, low warm sun (look.sun, sunElevation 24), living fungus ground. dusk: low red sun; night: the vents."""
    bpy.ops.wm.read_factory_settings(use_empty=True); _FUNGUS.clear(); HOLES.clear(); GROUNDS.clear(); sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = samples or SAMPLES; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 4
    sc.render.threads_mode = "FIXED"; sc.render.threads = 8; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"; sc.render.resolution_x, sc.render.resolution_y = res
    w = bpy.data.worlds.new("sky"); w.use_nodes = True; bg = w.node_tree.nodes["Background"]; hz = LOOK["horizon"]; sky = LOOK["sky"]; m = max(sky)
    if light == "day": bg.inputs[0].default_value = (.5 + sky[0] / m * .3, .5 + sky[1] / m * .3, .5 + sky[2] / m * .3, 1); bg.inputs[1].default_value = .55
    elif light == "dusk": bg.inputs[0].default_value = (hz[0] * .5, hz[1] * .45, hz[2] * .55, 1); bg.inputs[1].default_value = .45
    elif light == "night": bg.inputs[0].default_value = (.03, .03, .045, 1); bg.inputs[1].default_value = 1.0
    else: bg.inputs[0].default_value = (1, 1, 1, 1); bg.inputs[1].default_value = 1.0   # "white": silhouettes
    sc.world = w
    if light in ("day", "dusk", "night"):
        sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); su = LOOK["sun"]; ms = max(su); t = LOOK["sunToward"]; el = {"day": LOOK["sunElevation"], "dusk": 5, "night": 40}[light]
        sun.data.color = (1, .75, .6) if light == "dusk" else (.55, .62, .8) if light == "night" else (su[0] / ms, su[1] / ms, su[2] / ms); sun.data.energy = {"day": 4.4, "dusk": 2.0, "night": .16}[light]; sun.data.angle = .03
        az = math.atan2(-t[1], t[0]); sun.rotation_euler = (math.radians(90 - el), 0, az + math.pi / 2); sc.collection.objects.link(sun)
    if ground and light != "white":
        bpy.ops.mesh.primitive_plane_add(size=8000, location=(0, 0, -.02)); g = bpy.context.active_object; g.data.materials.append(fungus()); g.name = "ground"
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_end = 6000; return cam


_FUNGUS = {}
HOLES = []   # where the land is cut in this scene (x, z, r)
GROUNDS = []  # the rules' ground under the works of this scene: (h(x, z) in the work's frame, at, yaw, reach)


def fungus(kind="fungus"):
    """Living fungus ground (look.fungusMat, fungusCap, fungusFlesh), or our dead ash (look.ash, ashDrift)."""
    if kind in _FUNGUS: return _FUNGUS[kind]
    m = bpy.data.materials.new(kind); m.use_nodes = True; N, L = m.node_tree.nodes, m.node_tree.links; b = N["Principled BSDF"]; b.inputs["Roughness"].default_value = .95
    tc = N.new("ShaderNodeTexCoord"); nz = N.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = .08; nz.inputs["Detail"].default_value = 8; L.new(tc.outputs["Object"], nz.inputs["Vector"])
    nz2 = N.new("ShaderNodeTexNoise"); nz2.inputs["Scale"].default_value = 1.3; nz2.inputs["Detail"].default_value = 6; L.new(tc.outputs["Object"], nz2.inputs["Vector"])
    ramp = N.new("ShaderNodeValToRGB"); L.new(nz.outputs["Fac"], ramp.inputs[0]); e = ramp.color_ramp.elements
    cols = (LOOK["fungusMat"], LOOK["fungusCap"], LOOK["fungusFlesh"]) if kind == "fungus" else (LOOK["ash"], LOOK["ashDrift"], LOOK["wildAsh"])
    e[0].position, e[1].position = .35, .62; e[0].color = (*cols[0], 1); e[1].color = (*cols[1], 1); e.new(.8).color = (*cols[2], 1)
    mix = N.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.blend_type = "MULTIPLY"; L.new(nz2.outputs["Fac"], mix.inputs[0]); L.new(ramp.outputs[0], mix.inputs[6]); mix.inputs[7].default_value = (.75, .72, .78, 1)
    L.new(mix.outputs[2], b.inputs["Base Color"]); bump = N.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = .25; L.new(nz2.outputs["Fac"], bump.inputs["Height"]); L.new(bump.outputs[0], b.inputs["Normal"])
    _FUNGUS[kind] = m; return m


def cut_ground(holes):
    """The far ground plane gets round holes where the land is cut (a dig): [(x, z, r)] in game metres."""
    g = bpy.data.objects.get("ground")
    if g is None or not holes: return
    m = fungus().copy(); N, L = m.node_tree.nodes, m.node_tree.links; out = N["Material Output"]; bs = N["Principled BSDF"]; tc = N.new("ShaderNodeTexCoord"); inside = None
    for x, z, r in holes:
        d = N.new("ShaderNodeVectorMath"); d.operation = "DISTANCE"; L.new(tc.outputs["Object"], d.inputs[0]); d.inputs[1].default_value = (x, -z, 0)
        c = N.new("ShaderNodeMath"); c.operation = "LESS_THAN"; L.new(d.outputs["Value"], c.inputs[0]); c.inputs[1].default_value = r
        if inside is None: inside = c
        else: mx = N.new("ShaderNodeMath"); mx.operation = "MAXIMUM"; L.new(inside.outputs[0], mx.inputs[0]); L.new(c.outputs[0], mx.inputs[1]); inside = mx
    tr = N.new("ShaderNodeBsdfTransparent"); mix = N.new("ShaderNodeMixShader"); L.new(inside.outputs[0], mix.inputs[0]); L.new(bs.outputs[0], mix.inputs[1]); L.new(tr.outputs[0], mix.inputs[2]); L.new(mix.outputs[0], out.inputs["Surface"])
    g.data.materials.clear(); g.data.materials.append(m)


def land(h, half, cell, at=(0, 0, 0), yaw=0.0, kind="fungus", cut=None):
    """A patch of the rules' ground (a heap, a crater, a dig) as a mesh: h(x, z) in the work's own frame; cut(x, z) True leaves a hole."""
    n = int(2 * half / cell); c, s = math.cos(yaw), math.sin(yaw); vs, fs = [], []
    for j in range(n + 1):
        for i in range(n + 1):
            x, z = -half + i * cell, -half + j * cell; e = max(0.0, 1 - max(abs(x), abs(z)) / half); y = h(x, z) * min(1.0, e * 4)
            vs.append((x * c + z * s + at[0], -(-x * s + z * c + at[2]), y + at[1] - .01))
    for j in range(n):
        for i in range(n):
            x, z = -half + (i + .5) * cell, -half + (j + .5) * cell
            if cut and cut(x, z): continue
            a = j * (n + 1) + i; fs.append((a + n + 1, a + n + 2, a + 1, a))
    me = bpy.data.meshes.new("land"); me.from_pydata(vs, [], fs); me.materials.append(fungus(kind)); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    o = bpy.data.objects.new("land", me); bpy.context.scene.collection.objects.link(o); return o


def patch(r, at, colour, name="patch"):
    """A flat round patch on the ground (the char patch, ash)."""
    bpy.ops.mesh.primitive_circle_add(radius=r, vertices=40, fill_type="NGON", location=(at[0], -at[2], at[1] + .015)); o = bpy.context.active_object; o.data.materials.append(flat(name, colour, rough=.98)); return o


# ------------------------------------------------------------------------------------------------ cameras

def rts(cam, focus, width=115.0, res=(1600, 900), turn=0.0):
    """The game camera (PlayCamera.PitchFor, 18 degree lens) looking at focus, width metres across."""
    pitch = (33 + (width - 12) / 58 * 9) if width < 70 else 42 + math.log(width / 70) / math.log(1100 / 70) * 22 if width <= 1100 else 64
    fov = math.radians(18); aspect = res[0] / res[1]; dist = width / 2 / (math.tan(fov / 2) * aspect)
    h = V((math.cos(turn - .69), math.sin(turn - .69), 0)); f = V((focus[0], -focus[2], focus[1]))
    cam.location = f + h * dist * math.cos(math.radians(pitch)) + V((0, 0, dist * math.sin(math.radians(pitch))))
    cam.rotation_euler = (f - cam.location).to_track_quat("-Z", "Y").to_euler(); cam.data.sensor_fit = "VERTICAL"; cam.data.sensor_height = 24.0; cam.data.lens = 12.0 / math.tan(fov / 2)
    sc = bpy.context.scene; sc.render.resolution_x, sc.render.resolution_y = res


def shoot(cam, target, az, el, width, res):
    """az 0 looks from the front (+Z of the game); width = metres across the picture at the target."""
    sc = bpy.context.scene; a, e = math.radians(az), math.radians(el); t = V((target[0], -target[2], target[1])); cam.data.sensor_fit = "AUTO"; cam.data.angle = math.radians(24)
    d = width / 2 / math.tan(math.radians(12)); cam.location = t + V((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * d; cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.resolution_x, sc.render.resolution_y = res


def ground_height(x, z):
    """The rules' ground of this scene at a point (for figures standing on a heap)."""
    y = 0.0
    for h, a, yaw, r in GROUNDS:
        dx, dz = x - a[0], z - a[2]
        if abs(dx) > r or abs(dz) > r: continue
        c, s_ = math.cos(yaw), math.sin(yaw); y += h(dx * c - dz * s_, dx * s_ + dz * c)
    return y


def finish_land(cell=None):
    """One mesh of the rules' ground under every work of the scene (heaps and craters summed, digs cut out), and the far ground
    plane opened round it, so nothing below the plain land is hidden."""
    if not GROUNDS and not HOLES: return
    if bpy.data.objects.get("land"): return
    pts = [(a[0], a[2], r) for h, a, y, r in GROUNDS] + [(x, z, r + 2) for x, z, r in HOLES]
    x0 = min(x - r for x, z, r in pts) - 2; x1 = max(x + r for x, z, r in pts) + 2; z0 = min(z - r for x, z, r in pts) - 2; z1 = max(z + r for x, z, r in pts) + 2
    cell = cell or max(.35, max(x1 - x0, z1 - z0) / 320); nx, nz = int((x1 - x0) / cell) + 1, int((z1 - z0) / cell) + 1; x1, z1 = x0 + nx * cell, z0 + nz * cell
    height = ground_height
    vs = [(x0 + i * cell, -(z0 + j * cell), height(x0 + i * cell, z0 + j * cell) - .01) for j in range(nz + 1) for i in range(nx + 1)]; fs = []
    for j in range(nz):
        for i in range(nx):
            x, z = x0 + (i + .5) * cell, z0 + (j + .5) * cell
            if any(math.hypot(x - hx, z - hz) < hr for hx, hz, hr in HOLES): continue
            a = j * (nx + 1) + i; fs.append((a + nx + 1, a + nx + 2, a + 1, a))
    me = bpy.data.meshes.new("land"); me.from_pydata(vs, [], fs); me.materials.append(fungus()); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    o = bpy.data.objects.new("land", me); bpy.context.scene.collection.objects.link(o)
    g = bpy.data.objects.get("ground")
    if g:   # the far plane, with a square hole where the land mesh lies
        z = g.location.z; bpy.data.objects.remove(g); F = 4000; q = [(-F, F), (F, F), (F, -F), (-F, -F), (x0, -z0), (x1, -z0), (x1, -z1), (x0, -z1)]
        me = bpy.data.meshes.new("ground"); me.from_pydata([(a, b, z) for a, b in q], [], [(0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]); me.materials.append(fungus())
        for p_ in me.polygons:
            if p_.normal.z < 0: p_.flip()
        o = bpy.data.objects.new("ground", me); bpy.context.scene.collection.objects.link(o)


def snap(path):
    finish_land(); bpy.context.scene.render.filepath = path; bpy.ops.render.render(write_still=True); print("render:", path, flush=True)


def label(text, x, z, size=1.0, y=.6):
    cu = bpy.data.curves.new("t", "FONT"); cu.body = text; cu.size = size; cu.align_x = "CENTER"; o = bpy.data.objects.new("t:" + text, cu); o.location = (x, -z, y)
    cu.materials.append(flat("lab", (.95, .95, .92), emit=.8)); bpy.context.scene.collection.objects.link(o); return o


def silhouettes():
    """Every mesh flat black (for the silhouette pictures on white)."""
    m = flat("black", (0, 0, 0), rough=1)
    for o in bpy.context.scene.objects:
        if o.type == "MESH": o.data.materials.clear(); o.data.materials.append(m)
