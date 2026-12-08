"""v0.1.2 (warart): card pictures rendered by tools/blender/render_cards.py (it loads this file and calls cards(k), k being render_cards).

    make.plough           the Construction Vehicle re-rendered in its stowed pose with its own textures, normal maps and the army's paint, as the game draws it
    make.transport        the CX-12 Troop Transport (the approved truck model, no cargo) the same way; the command panel and the group strip use it as its icon
    building.trench_line  a real piece of the game's trench: the ground cut with Earth.TrenchHeight and Earth.Parapet (src/Dirtside.Sim/Earth/Earth.cs), the
                          timber modules and duckboards laid as TrenchWorks.Timber lays them, in the trench's own textures (ground_trench.frag: mud floor,
                          clod and chalk walls)
    building.bank         a real piece of an earth bank: the mounds LayPiece heaps every 2 m (war.json builders.bankRadius, bankHeight; Earth's Mounded shape)

The places' cards (crate, advanced furnace, spotlight, barbed wire, tank traps) are shot by tools/blender/war/build_crate.py, build_defences.py and
build_war.py card, from the same files the game draws.
"""
import json
import math
import os

import bpy
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
TEX = os.path.join(ROOT, "assets", "textures")
C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))   # game (x, y up, z) to Blender (x, -z, y)
FLOOR_HALF, TOP_HALF, DEPTH = 0.62, 0.86, 1.7                            # Earth.FloorHalf, TopHalf, TrenchDepth


def _normals(k):
    """Adds each own.* material's normal map (nor_gl.png beside its Diffuse), which render_cards.own leaves out, so the paint reads as the game shades it."""
    for m in bpy.data.materials:
        if not m.name.startswith("card:") or not m.use_nodes: continue
        _, model, set_name = m.name.split(":"); path = os.path.join(ROOT, "assets", "textures", "models", model, set_name, "nor_gl.png")
        nt = m.node_tree; b = nt.nodes.get("Principled BSDF")
        if not os.path.exists(path) or b is None or b.inputs["Normal"].is_linked: continue
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(path, check_existing=True); t.image.colorspace_settings.name = "Non-Color"
        n = nt.nodes.new("ShaderNodeNormalMap"); n.inputs["Strength"].default_value = 1.0; nt.links.new(t.outputs[0], n.inputs["Color"]); nt.links.new(n.outputs[0], b.inputs["Normal"])


def _library(name, folder, tile=1.0, tint=(1, 1, 1)):
    """A library material from assets/textures/<folder> (Diffuse, arm, nor_gl), on the model's own UVs, as the game's library sets."""
    key = "lib:" + folder
    if key in bpy.data.materials: return bpy.data.materials[key]
    m = bpy.data.materials.new(key); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; d = os.path.join(TEX, folder)
    def img(stem, colour):
        for ext in (".png", ".jpg"):
            p = os.path.join(d, stem + ext)
            if os.path.exists(p):
                t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(p, check_existing=True); t.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"; t.image.alpha_mode = "CHANNEL_PACKED"; return t
    base, arm, nor = img("Diffuse", True), img("arm", False), img("nor_gl", False)
    if base:
        mul = nt.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"; mul.inputs[0].default_value = 1.0; nt.links.new(base.outputs[0], mul.inputs[6]); mul.inputs[7].default_value = (*tint, 1); nt.links.new(mul.outputs[2], b.inputs["Base Color"])
    if arm: s = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(arm.outputs[0], s.inputs[0]); nt.links.new(s.outputs[1], b.inputs["Roughness"]); nt.links.new(s.outputs[2], b.inputs["Metallic"])
    if nor: n = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(nor.outputs[0], n.inputs["Color"]); nt.links.new(n.outputs[0], b.inputs["Normal"])
    return m


LIBRARY = {"planks": "weathered_brown_planks", "burlap": "burlap", "metal": "metal", "cloth": "cloth", "paint": "paint"}


def _dress(objs):
    """The trench kit's library materials (planks, burlap...) with their own textures instead of render_cards' plain colours."""
    for o in objs:
        if o.type != "MESH": continue
        for i, m in enumerate(o.data.materials):
            if m and m.name.startswith("worn:"):
                lib = LIBRARY.get(m.name[5:].split(".")[0])
                if lib: o.data.materials[i] = _library(m.name, lib)


def _ground(name, tile, tint=(1, 1, 1), chalk=False):
    """The ground's own texture sets (assets/textures/ground/<name>_a.png, _n.png) box-mapped in world metres, as the ground shaders tile them."""
    key = f"ground:{name}:{chalk}"
    if key in bpy.data.materials: return bpy.data.materials[key]
    m = bpy.data.materials.new(key); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; tc = nt.nodes.new("ShaderNodeTexCoord"); mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1 / tile, 1 / tile, 1 / tile); nt.links.new(tc.outputs["Object"], mp.inputs[0])
    def img(path, colour):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(path, check_existing=True); t.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"; t.image.alpha_mode = "CHANNEL_PACKED"; t.projection = "BOX"; t.projection_blend = .3; nt.links.new(mp.outputs[0], t.inputs[0]); return t
    a = img(os.path.join(TEX, "ground", name + "_a.png"), True); n = img(os.path.join(TEX, "ground", name + "_n.png"), False)
    col = a.outputs[0]
    if chalk:   # chalk below in the walls, as ground_trench.frag mixes it
        c = img(os.path.join(TEX, "ground", "chalk_a.png"), True); sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Object"], sep.inputs[0])
        ramp = nt.nodes.new("ShaderNodeMapRange"); ramp.inputs[1].default_value = -.6; ramp.inputs[2].default_value = -1.5; nt.links.new(sep.outputs[2], ramp.inputs[0])
        mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"; nt.links.new(ramp.outputs[0], mx.inputs[0]); nt.links.new(a.outputs[0], mx.inputs[6]); nt.links.new(c.outputs[0], mx.inputs[7]); col = mx.outputs[2]
    mul = nt.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"; mul.inputs[0].default_value = 1.0; nt.links.new(col, mul.inputs[6]); mul.inputs[7].default_value = (*tint, 1)
    nt.links.new(mul.outputs[2], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = .92
    nm = nt.nodes.new("ShaderNodeNormalMap"); nm.inputs["Strength"].default_value = .8; nt.links.new(n.outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], b.inputs["Normal"]); return m


def _smooth(a, b, v):
    t = min(1.0, max(0.0, (v - a) / (b - a))); return t * t * (3 - 2 * t)   # Land.Smooth


def _patch(name, height, x0, x1, z0, z1, step, bottom, mats, pick):
    """A diorama block of ground: a height field from x0..x1, z0..z1 (game metres) on earth sides down to bottom. pick(a, b, c, d heights) -> material index."""
    nx, nz = round((x1 - x0) / step), round((z1 - z0) / step); V = []; F = []; M = []; H = [[height(x0 + i * step, z0 + j * step) for i in range(nx + 1)] for j in range(nz + 1)]
    for j in range(nz + 1):
        for i in range(nx + 1): x, z = x0 + i * step, z0 + j * step; V.append((x, -z, H[j][i]))
    idx = lambda i, j: j * (nx + 1) + i
    for j in range(nz):
        for i in range(nx): F.append((idx(i, j), idx(i, j + 1), idx(i + 1, j + 1), idx(i + 1, j))); M.append(pick(H[j][i], H[j + 1][i], H[j + 1][i + 1], H[j][i + 1]))
    rim = [(i, 0) for i in range(nx)] + [(nx, j) for j in range(nz)] + [(i, nz) for i in range(nx, 0, -1)] + [(0, j) for j in range(nz, 0, -1)]
    base = len(V)
    for i, j in rim: V.append((x0 + i * step, -(z0 + j * step), bottom))
    for e in range(len(rim)):
        (i, j), (i2, j2) = rim[e], rim[(e + 1) % len(rim)]; F.append((idx(i2, j2), idx(i, j), base + e, base + (e + 1) % len(rim))); M.append(len(mats) - 1)
    F.append(tuple(range(base + len(rim) - 1, base - 1, -1))); M.append(len(mats) - 1)
    me = bpy.data.meshes.new(name); me.from_pydata(V, [], F); me.update()
    for m in mats: me.materials.append(m)
    for p, mi in zip(me.polygons, M): p.material_index = mi; p.use_smooth = True
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o


def _placed(k, model, rows):
    """A glb from assets/models placed by a System.Numerics row matrix (rows X, Y, Z images and the translation), as the game's MeshPass draws it."""
    h = k.load(model); M = Matrix(((rows[0][0], rows[1][0], rows[2][0], rows[3][0]), (rows[0][1], rows[1][1], rows[2][1], rows[3][1]), (rows[0][2], rows[1][2], rows[2][2], rows[3][2]), (0, 0, 0, 1)))
    h.matrix_world = C @ M @ C.inverted(); return h


def cards(k):
    def make_plough():
        """The Construction Vehicle in its stowed pose (plough.vehicle.json), its own textures and paint, normal maps on."""
        v = k.vehicle("plough"); s = v["stowed"]; ch = {c["piece"]: c for c in v["chain"]}
        hull = k.load("plough_hull"); cab = k.load("plough_cab", ch["plough_cab"]["at"], hull, yaw=s["slew"])
        boom = k.load("plough_boom", ch["plough_boom"]["at"], cab, pitch=s["boom"]); stick = k.load("plough_stick", ch["plough_stick"]["at"], boom, pitch=s["stick"])
        k.load("plough_bucket", ch["plough_bucket"]["at"], stick, pitch=s["bucket"]); k.load("plough_blade", ch["plough_blade"]["at"], hull, pitch=s["blade"]); _normals(k)

    def make_transport():
        """The CX-12 Troop Transport: the approved truck, repaired, no load, normal maps on."""
        hull = k.load("truck"); k.wheels(k.vehicle("truck"), hull); _normals(k)   # v0.1.2 (vehiclelook): the wheels are their own pieces

    def building_trench_line():
        """Eight metres of the game's own trench, cut as Earth cuts it, timbered as TrenchWorks lays it."""
        def parapet(d):
            if d >= 3.1: return 0.0
            return .46 * (_smooth(TOP_HALF - .1, 1.45, d) * .9 + .1) * (1 - _smooth(1.6, 3.1, d))
        def height(x, z):
            d = abs(z) + .02 * math.sin(x * 2.3) + .015 * math.sin(x * 5.1 + z * 3); top = parapet(d) + .03 * math.sin(x * 1.7 + z * 2.9) * min(1, max(0, d - 1)); floor = min(top, -DEPTH)
            return floor + (top - floor) * min(1.0, max(0.0, (d - FLOOR_HALF) / (TOP_HALF - FLOOR_HALF)))
        mats = [_ground("mud", 2.56, (.92 * 1.2, .85 * 1.2, .75 * 1.2)), _ground("clods", 2.56, (1.05, .95, .85), chalk=True), _ground("clods", 2.56, (1.0, .95, .88)), _ground("clods", 2.56, (.6, .55, .5))]
        def pick(*h): lo, hi = min(h), max(h); return 0 if hi < -DEPTH + .05 else 1 if lo < -.1 else 2
        _patch("trench", height, -4.0, 4.0, -2.8, 2.8, .06, -2.05, mats, pick)
        lean = (TOP_HALF - FLOOR_HALF) / 1.7; scale = min(1.7 + parapet(TOP_HALF), 1.95) / 1.7; walls = ("revet_a", "revet_b", "revet_c")
        for s in range(8):
            mx = -4.0 + s + .5
            for side in (-1, 1):
                rx, rz = 0.0, -side; wx = side                                                 # right = (d.Y, -d.X) * side with d = +X; walk = d * side
                foot = (mx + rx * FLOOR_HALF - wx * .5, -DEPTH, rz * FLOOR_HALF)
                _placed(k, walls[(s * 7 + side + 3) % 3], ((wx, 0, 0), (rx * lean, scale, rz * lean), (-rx, 0, -rz), (foot[0] - rx * .006, foot[1], foot[2] - rz * .006)))
            if (s * 5 + 2) % 8 < 5: _placed(k, "duckboard", ((1, 0, 0), (0, 1, 0), (0, 0, 1), (mx - .5, -DEPTH + .005, 0)))
        _dress(bpy.context.scene.objects)

    def building_bank():
        """Six metres of an earth bank as a bank line heaps it: a mound every 2 m (war.json builders.bankRadius 1.5, bankHeight 0.9)."""
        b = json.load(open(os.path.join(ROOT, "data", "battle", "war.json"), encoding="utf-8"))["builders"]; r, h = float(b["bankRadius"]), float(b["bankHeight"])
        def height(x, z):
            y = 0.0
            for c in (-4.0, -2.0, 0.0, 2.0, 4.0):
                s = math.hypot(x - c, z) / (r * (1 + .18 * math.sin(c * 1.3 + 1)))
                if s < 1: y += h * (1 - s) * (1 + .35 * s) + .03 * math.sin(x * 4.1 + z * 3.3) * min(1, 3 - 3 * s)
            return y
        mats = [_ground("clods", 2.56, (1.0, .92, .82)), _ground("ashmud", 2.56, (1.0, .97, .92)), _ground("clods", 2.56, (.6, .55, .5))]
        _patch("bank", height, -3.0, 3.0, -2.2, 2.2, .06, -.5, mats, lambda *hh: 0 if max(hh) > .05 else 1)

    return {"make.plough": make_plough, "make.transport": make_transport, "building.trench_line": building_trench_line, "building.bank": building_bank}
