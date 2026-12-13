"""v0.1.1 (A4): the card pictures of the men, the vehicles and the buildings that have no built model, from the game's own models.

    blender -b --factory-startup --python tools/blender/render_cards.py -- [name ...] [--out DIR] [--samples N]

Writes <out>/<name>.png (768 px, see-through background), where name is make.<make>, recipe.<recipe> or building.<kind>
(default out: this repo's assets/ui/cards). tools/icons/make_icons.py cuts each out and puts it on the sheet as card.<name>.
Every picture: front three-quarter, a little from above, plain even light on a clear background (the owner, 6 Dec 2026),
rendered on the CPU through preview.render. The buildings that do have a model are shot by build_war.py's card mode.

Models: the current game .glb files in assets/models, their near level (LOD0) only; their colours are their vertex colours.
Axes as the game's (X front, Y up, Z right) turned to Blender's by the importer; pieces are placed from the .vehicle.json files.

STAND-INS: none. v0.1.2 (vehiclelook): recipe.gun_tank, the howitzer tank, is rendered from its own model by tools/blender/cards/v012_vehiclelook.py.

v0.1.2 (warart): the trench line, the bank, the Construction Vehicle and the transport are rendered by tools/blender/cards/v012_warart.py from the game's
own trench, bank and models; the crate's and the advanced furnace's cards come from their models (tools/blender/war/build_crate.py, build_war.py card).
The belt and inserter cards went with belts.
"""
import json
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import preview  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE)); MODELS = os.path.join(ROOT, "assets", "models")
SIZE = 768; YAW = 60.0; PITCH = 24.0   # front three-quarter (the game's front, +X, and its right side), a little from above


def game(x, y, z):
    return Vector((x, -z, y))


def paint(name, rgb, rough=0.7, metal=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal; return m


def holder(name, at=(0, 0, 0), parent=None, yaw=0.0, pitch=0.0):
    h = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(h); h.parent = parent
    h.location = game(*at); h.rotation_euler = (0.0, -math.radians(pitch), math.radians(yaw)); return h


def load(model, at=(0, 0, 0), parent=None, yaw=0.0, pitch=0.0):
    """A .glb from assets/models under a holder at a game point; only its near level is kept, its colours are its vertex colours."""
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(MODELS, model + ".glb")); new = [o for o in bpy.data.objects if o not in before]
    for o in list(new):
        base = o.name.split(".")[0]
        if o.type == "MESH" and (base in ("LOD1", "LOD2") or base.startswith("Icosphere")): new.remove(o); bpy.data.objects.remove(o)
    h = holder(model, at, parent, yaw, pitch)
    for o in new:
        if o.parent is None: o.parent = h
        if o.type == "MESH":
            for i, m in enumerate(o.data.materials):
                if not m: continue
                if m.name.startswith("own."): o.data.materials[i] = own(model, m.name.split(".")[1])
                else: o.data.materials[i] = paint("worn:" + m.name, WORN.get(m.name.split(".")[0], (0.3, 0.3, 0.28)), 0.85)   # library materials: their textures aren't loaded here, so a plain colour
    return h


def linear(hex_):
    v = int(hex_, 16); c = [(v >> 16 & 255) / 255, (v >> 8 & 255) / 255, (v & 255) / 255]; return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def scheme():
    """The colours our army wears (data/paint/schemes.json "wears"), linear."""
    d = json.load(open(os.path.join(ROOT, "data", "paint", "schemes.json"), encoding="utf-8")); s = next(x for x in d["schemes"] if x["name"] == d["wears"])
    return {k: linear(s[k]) for k in ("plates", "coat", "panel", "accent", "band")}


def own(model, set_name):
    """An own.<set> material as crowd.frag paints it: the albedo map, and where its alpha says so, the army's colours through the
    paint mask (r coat, g panel, b accent, a band, the rest plates) times the map's tone (green / 0.2159). Roughness and metal from arm."""
    key = f"card:{model}:{set_name}"
    if key in bpy.data.materials: return bpy.data.materials[key]
    d = os.path.join(ROOT, "assets", "textures", "models", model, set_name); m = bpy.data.materials.new(key); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    if not os.path.exists(os.path.join(d, "Diffuse.png")): b.inputs["Base Color"].default_value = (0.3, 0.3, 0.28, 1); return m
    def tex(name, colour):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(d, name), check_existing=True); t.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"; t.image.alpha_mode = "CHANNEL_PACKED"; return t
    base, arm = tex("Diffuse.png", True), tex("arm.png", False); sep_arm = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(arm.outputs[0], sep_arm.inputs[0])
    nt.links.new(sep_arm.outputs[1], b.inputs["Roughness"]); nt.links.new(sep_arm.outputs[2], b.inputs["Metallic"])
    colour = base.outputs[0]
    if os.path.exists(os.path.join(d, "paint.png")):
        sc = scheme(); body = os.path.join(MODELS, model + ".body.json"); band = sc["band"]
        try: band = tuple(json.load(open(body, encoding="utf-8"))["paint"]["own"][:3])
        except (OSError, KeyError, TypeError, ValueError): pass
        mask = tex("paint.png", False); sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(mask.outputs[0], sep.inputs[0])
        def vm(op, a, b_=None, scale=None):
            n = nt.nodes.new("ShaderNodeVectorMath"); n.operation = op
            for i, x in enumerate((a, b_)):
                if x is None: continue
                if isinstance(x, tuple): n.inputs[i].default_value = x
                else: nt.links.new(x, n.inputs[i])
            if scale is not None: nt.links.new(scale, n.inputs["Scale"])
            return n.outputs[0]
        def mm(op, a, b_):
            n = nt.nodes.new("ShaderNodeMath"); n.operation = op
            for i, x in enumerate((a, b_)):
                if isinstance(x, float): n.inputs[i].default_value = x
                else: nt.links.new(x, n.inputs[i])
            return n.outputs[0]
        rest = mm("MAXIMUM", mm("SUBTRACT", mm("SUBTRACT", mm("SUBTRACT", mm("SUBTRACT", 1.0, sep.outputs[0]), sep.outputs[1]), sep.outputs[2]), mask.outputs[1]), 0.0)
        coat = vm("ADD", vm("ADD", vm("SCALE", sc["coat"], scale=sep.outputs[0]), vm("SCALE", sc["panel"], scale=sep.outputs[1])), vm("ADD", vm("SCALE", sc["accent"], scale=sep.outputs[2]), vm("SCALE", band, scale=mask.outputs[1])))
        coat = vm("ADD", coat, vm("SCALE", sc["plates"], scale=rest)); sep_b = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(base.outputs[0], sep_b.inputs[0])
        coated = vm("SCALE", coat, scale=mm("DIVIDE", sep_b.outputs[1], 0.2159))
        mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"; nt.links.new(base.outputs[1], mix.inputs[0]); nt.links.new(base.outputs[0], mix.inputs[6]); nt.links.new(coated, mix.inputs[7]); colour = mix.outputs[2]
    nt.links.new(colour, b.inputs["Base Color"]); return m


def look_shell(model, look="plain"):
    """v0.3.3 (v033-hill): a bug's own.* materials coloured as crowd.frag colours its shell in the game: where the texture's alpha says shell, the body.json look's shell times
    the texture's tone (its brightness over the shell's mean), its palest edges going to the look's wear; the rest (flesh) darkened to raw wine red. For a bug whose painted
    texture alone would not show the game's colour (the Verger's blue-black ore)."""
    import numpy as np
    try: lk = json.load(open(os.path.join(MODELS, model + ".body.json"), encoding="utf-8"))["looks"][look]
    except (OSError, KeyError, TypeError, ValueError): return
    for m in [m for m in bpy.data.materials if m.name.startswith(f"card:{model}:") and m.use_nodes]:
        nt = m.node_tree; base = next((n for n in nt.nodes if n.type == "TEX_IMAGE" and n.image and os.path.basename(n.image.filepath) == "Diffuse.png"), None); b = nt.nodes["Principled BSDF"]
        if base is None: continue
        img = base.image; px = np.empty(len(img.pixels), np.float32); img.pixels.foreach_get(px); px = px.reshape(-1, 4); lin = np.where(px[:, :3] <= 0.04045, px[:, :3] / 12.92, ((px[:, :3] + 0.055) / 1.055) ** 2.4)
        luma = lin @ np.array([0.2126, 0.7152, 0.0722], np.float32); shell = px[:, 3] > 0.5; k = float(luma[shell].mean()) if shell.any() else 0.2; k = max(k, 1e-3)
        def node(kind, **kw):
            n = nt.nodes.new(kind)
            for a, v in kw.items(): setattr(n, a, v)
            return n
        def math_(op, a, b_):
            n = node("ShaderNodeMath", operation=op)
            for i, x in enumerate((a, b_)):
                if isinstance(x, float): n.inputs[i].default_value = x
                else: nt.links.new(x, n.inputs[i])
            return n.outputs[0]
        def vec(op, a, b_=None, scale=None):
            n = node("ShaderNodeVectorMath", operation=op)
            for i, x in enumerate((a, b_)):
                if x is None: continue
                if isinstance(x, tuple): n.inputs[i].default_value = x
                else: nt.links.new(x, n.inputs[i])
            if scale is not None:
                if isinstance(scale, float): n.inputs["Scale"].default_value = scale
                else: nt.links.new(scale, n.inputs["Scale"])
            return n.outputs[0]
        def mix(f, a, b_):
            n = node("ShaderNodeMix", data_type="RGBA")
            if isinstance(f, float): n.inputs[0].default_value = f
            else: nt.links.new(f, n.inputs[0])
            nt.links.new(a, n.inputs[6]); nt.links.new(b_, n.inputs[7]); return n.outputs[2]
        sep = node("ShaderNodeSeparateColor"); nt.links.new(base.outputs[0], sep.inputs[0])
        luma_ = math_("ADD", math_("ADD", math_("MULTIPLY", sep.outputs[0], 0.2126), math_("MULTIPLY", sep.outputs[1], 0.7152)), math_("MULTIPLY", sep.outputs[2], 0.0722)); tone = math_("DIVIDE", luma_, k)
        sh = tuple(lk["shell"]); wr = tuple(lk["wear"])
        plate = mix(0.3, vec("SCALE", sh, scale=tone), vec("MULTIPLY", vec("SCALE", base.outputs[0], scale=1.0 / k), sh))
        edge = node("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP"); nt.links.new(tone, edge.inputs["Value"]); edge.inputs["From Min"].default_value = 1.5; edge.inputs["From Max"].default_value = 2.3
        plate = mix(math_("MULTIPLY", edge.outputs[0], 0.54), plate, vec("SCALE", wr, scale=math_("MINIMUM", math_("MULTIPLY", tone, 0.38), 1.0)))
        flesh = vec("MULTIPLY", base.outputs[0], (0.66, 0.50, 0.56))
        out = mix(base.outputs[1], flesh, plate); nt.links.new(out, b.inputs["Base Color"])


WORN = {"planks": (0.30, 0.20, 0.10), "burlap": (0.42, 0.34, 0.20), "metal": (0.20, 0.20, 0.21), "earth": (0.22, 0.16, 0.10), "paint": (0.30, 0.30, 0.26), "cloth": (0.30, 0.28, 0.20)}


def box(at, half, mat, parent=None, yaw=0.0):
    """A plain box in game metres: middle and half sizes (x front, y up, z right)."""
    bpy.ops.mesh.primitive_cube_add(size=2); o = bpy.context.active_object; o.scale = (half[0], half[2], half[1]); o.location = game(*at); o.rotation_euler = (0, 0, math.radians(yaw))
    o.data.materials.append(mat); o.parent = parent; return o


def rod(a, b, r, mat):
    """A round bar from one game point to another."""
    a, b = game(*a), game(*b); d = b - a; bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=d.length, vertices=12, location=(a + b) / 2)
    o = bpy.context.active_object; o.rotation_euler = d.to_track_quat("Z", "Y").to_euler(); o.data.materials.append(mat); return o


def vehicle(name):
    return json.load(open(os.path.join(MODELS, name + ".vehicle.json"), encoding="utf-8"))


# ---- One function per picture. Each builds its scene from nothing.

def armed(model, laser, at=(0, 0, 0), yaw=0.0):
    """v0.1.2 (humans W5): a man and the laser he holds on his Rifle joint (the crowd draws it there: CrowdPart Weapon), in his bind pose: the laser's crowd model
    (held_laser_<laser>.glb) moved into the man's frame and written beside the work files, then both loaded under one holder."""
    sys.path.insert(0, os.path.join(HERE, "humans")); import menglb as M
    import numpy as np
    man = M.load(os.path.join(MODELS, model + ".glb")); B = M.bind(man)[man["names"].index("Rifle")]; gun = M.load(os.path.join(MODELS, f"held_laser_{laser}.glb"))
    pieces = []
    for p in gun["lods"][0]:
        a = dict(p["attr"]); a["POSITION"] = ((B[:3, :3] @ a["POSITION"].T).T + B[:3, 3]).astype(np.float32); a["NORMAL"] = (B[:3, :3] @ a["NORMAL"].T).T.astype(np.float32)
        pieces.append((f"LOD0_{len(pieces)}", {"attr": a, "idx": p["idx"], "material": p["material"]}))
    work = r"E:/Dirtside-data/work/cards"; os.makedirs(work, exist_ok=True); path = os.path.join(work, f"{model}_{laser}.glb")
    M.write_static(path, pieces, gun["materials"], "render_cards armed")
    colour = {x["name"]: tuple(x.get("pbrMetallicRoughness", {}).get("baseColorFactor", [0.1, 0.1, 0.1, 1])[:3]) for x in gun["materials"]}
    h = load(model, at, yaw=yaw)
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=path)
    for o in [o for o in bpy.data.objects if o not in before]:
        if o.parent is None: o.parent = h
        if o.type == "MESH":
            for i, m in enumerate(o.data.materials):
                if m: o.data.materials[i] = paint("gun:" + m.name, colour.get(m.name.split(".0")[0], (0.1, 0.1, 0.1)), 0.6)
    return h


def make_squad():
    """The Rifle squad: one rifleman (the owner, 6 Dec 2026), his laser rifle in his hands."""
    armed("soldier_rifle", "rifle")


def make_officer():
    """v0.1.2 (humans W5, B4 stand-in 4): the officer in his own body (comb, rank bars, binoculars on a strap), his laser pistol."""
    armed("soldier_officer", "pistol")


def make_labourers():
    """Workers: two workers."""
    load("worker", (0.0, 0, -0.55), yaw=-8); load("worker", (-0.7, 0, 0.6), yaw=10)


def _shovel(at, lean=8.0):
    x, y, z = at; wood, iron = paint("handle", (0.30, 0.19, 0.08)), paint("blade", (0.22, 0.22, 0.23), 0.45, 0.6)
    rod((x, 0.25, z), (x + math.sin(math.radians(lean)) * 1.1, 1.35, z), 0.025, wood); box((x - 0.02, 0.17, z), (0.02, 0.16, 0.12), iron)


def _pick(at):
    x, y, z = at; wood, iron = paint("handle", (0.30, 0.19, 0.08)), paint("pick", (0.22, 0.22, 0.23), 0.45, 0.6)
    rod((x, 0.0, z), (x + 0.12, 0.95, z), 0.025, wood); rod((x - 0.25, 0.92, z), (x + 0.45, 1.0, z), 0.03, iron)


def make_engineers():
    """Engineers: two workers with their tools, a shovel and a pick beside them."""
    make_labourers(); _shovel((0.45, 0, -0.75)); _pick((0.35, 0, 0.9))


def make_medics():
    """v0.3.9 (v039-medics): the Medic team: two of them, and between them a stretcher stood upright, its two poles above their heads and the white square with the
    orange open hand on it (GAME_BIBLE 8.3)."""
    load("soldier_rifle", (0.0, 0, -0.78), yaw=-8); load("soldier_rifle", (0.0, 0, 0.78), yaw=8)
    ash, sack, iron = paint("ash", (0.20, 0.11, 0.045)), paint("sacking", (0.20, 0.14, 0.075), 0.95), paint("feet", (0.2, 0.2, 0.21), 0.45, 0.6); x, z = -0.05, 0.0
    for s in (-1, 1): rod((x, 0.0, z + s * 0.28), (x - 0.12, 2.6, z + s * 0.28), 0.024, ash)
    for y in (0.42, 2.2): rod((x - 0.046 * y, y, z - 0.28), (x - 0.046 * y, y, z + 0.28), 0.013, iron)
    sheet = box((x - 0.06, 1.31, z), (0.008, 0.92, 0.27), sack); sheet.rotation_euler = (0, -math.radians(2.64), 0)
    white, orange = paint("square", (0.82, 0.80, 0.72), 0.9), paint("hand", (0.80, 0.22, 0.02), 0.8); f = x - 0.035
    box((f, 1.62, z), (0.012, 0.25, 0.25), white); f += 0.02
    box((f, 1.55, z), (0.008, 0.085, 0.09), orange)
    for i in range(4): box((f, 1.70 + (0.012 if i in (1, 2) else 0), z - 0.069 + i * 0.046), (0.008, 0.075, 0.016), orange)
    t = box((f, 1.585, z + 0.125), (0.008, 0.062, 0.018), orange); t.rotation_euler = (math.radians(-40), 0, 0)


def wheels(v, hull, flat=()):
    """v0.1.2 (vehiclelook): a truck's or the Sower's wheels, their own pieces now (the sidecar's wheel_pieces): the left model at each wheel, turned half round on the right."""
    w = v.get("wheel_pieces")
    if not w: return
    for name, at in w["at"].items():
        model = w["flat"] if name in flat else w["whole"]; drop = w["radius"] - w["flat_radius"] if name in flat else 0.0
        load(model, (at[0], at[1] - drop, at[2]), hull, yaw=180.0 if "_R" in name else 0.0)


def recipe_gun_truck():
    """The Sower: hull, mount, rack raised a little with its rockets in, legs folded."""
    v = vehicle("sower"); hull = load("sower_hull"); wheels(v, hull); mount = load("sower_mount", v["turret_at"], hull)
    rack = load("sower_rack", v["gun_at"], mount, pitch=18); load("sower_legs", v["legs"]["at"], hull, pitch=v["legs"]["up"])
    for slot in v["rockets"]["slots"]: load("sower_rocket", slot, rack)


def recipe_ox():
    """The battle tank (the Ox): hull, turret, gun level."""
    v = vehicle("ox"); hull = load("ox_hull"); turret = load("ox_turret", v["turret_at"], hull); load("ox_gun", v["gun_at"], turret)


EARTH = (0.24, 0.17, 0.10)
STEEL, YELLOW, SOOT = (0.33, 0.34, 0.36), (0.85, 0.62, 0.05), (0.06, 0.055, 0.05)


PICTURES = {f.__name__.replace("_", ".", 1): f for f in [make_squad, make_engineers, make_medics, make_labourers, make_officer, recipe_gun_truck, recipe_ox]}


def v012_cards():
    """v0.1.2 (C0): each track renders its own cards in tools/blender/cards/v012_<track>.py. A module there defines cards(k), k being this module (load, paint, box, rod,
    holder, vehicle and the colours), and returns {card name: function}, e.g. {"building.home": building_home}. A name made twice stops the run."""
    import importlib.util
    folder = os.path.join(os.path.dirname(os.path.abspath(__file__)), "cards"); out = {}
    if not os.path.isdir(folder): return out
    for f in sorted(os.listdir(folder)):
        if not (f.startswith("v012_") and f.endswith(".py")): continue
        spec = importlib.util.spec_from_file_location(f[:-3], os.path.join(folder, f)); mod = importlib.util.module_from_spec(spec); spec.loader.exec_module(mod)
        for n, fn in (mod.cards(sys.modules[__name__]) if hasattr(mod, "cards") else {}).items():
            if n in PICTURES or n in out: sys.exit(f"render_cards: {n} is made twice")
            out[n] = fn
    return out


PICTURES.update(v012_cards())


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else os.path.join(ROOT, "assets", "ui", "cards")
    samples = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 16
    names = [a for a in argv if a in PICTURES] or list(PICTURES); os.makedirs(out, exist_ok=True)
    for n in names:
        bpy.ops.wm.read_factory_settings(use_empty=True); PICTURES[n](); bpy.context.view_layer.update()   # so every matrix is right before the picture is framed
        objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
        preview.render(objs, os.path.join(out, n + ".png"), size=SIZE, samples=samples, pitch=PITCH, yaw=YAW, lens=50, setup=False, clear=True)
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
