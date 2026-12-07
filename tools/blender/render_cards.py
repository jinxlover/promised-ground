"""v0.1.1 (A4): the card pictures of the men, the vehicles and the buildings that have no built model, from the game's own models.

    blender -b --factory-startup --python tools/blender/render_cards.py -- [name ...] [--out DIR] [--samples N]

Writes <out>/<name>.png (768 px, see-through background), where name is make.<make>, recipe.<recipe> or building.<kind>
(default out: this repo's assets/ui/cards). tools/icons/make_icons.py cuts each out and puts it on the sheet as card.<name>.
Every picture: front three-quarter, a little from above, plain even light on a clear background (the owner, 6 Dec 2026),
rendered on the CPU through preview.render. The buildings that do have a model are shot by build_war.py's card mode.

Models: the current game .glb files in assets/models, their near level (LOD0) only; their colours are their vertex colours.
Axes as the game's (X front, Y up, Z right) turned to Blender's by the importer; pieces are placed from the .vehicle.json files.

STAND-INS (no model in the game yet; plain, readable, named here so the rule "everything has a picture" still holds):
  building.trench_line       a short trench piece from the trench kit (revet_a, duckboard, sandbag_a.glb) cut in an earth bank
  building.bank              a low earth bank: an earth-coloured shaped box
  building.belt              a belt: steel side rails and a dark belt with yellow bars, in its game colours (Places/BeltDraw.cs)
  building.arm               an inserter: a steel foot and a yellow arm, in its game colours
  building.crate             an ammo crate: debris_crate.glb
  building.advanced_furnace  a grey box, a yellow band, two short dark stacks
  recipe.gun_tank            the howitzer tank as the game draws it today (CrowdKind.Tank: black hull and turret, long white barrel, orange bands)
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

def make_squad():
    """The Rifle squad: one rifleman (the owner, 6 Dec 2026)."""
    load("soldier_rifle")


def make_officer():
    load("soldier_sergeant")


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
    make_worker(); _shovel((0.45, 0, -0.75)); _pick((0.35, 0, 0.9))


def make_transport():
    load("truck")


def make_plough():
    """The Construction Vehicle: the plough model in its driving pose (plough.vehicle.json "stowed")."""
    v = vehicle("plough"); s = v["stowed"]; ch = {c["piece"]: c for c in v["chain"]}
    hull = load("plough_hull"); cab = load("plough_cab", ch["plough_cab"]["at"], hull, yaw=s["slew"])
    boom = load("plough_boom", ch["plough_boom"]["at"], cab, pitch=s["boom"]); stick = load("plough_stick", ch["plough_stick"]["at"], boom, pitch=s["stick"])
    load("plough_bucket", ch["plough_bucket"]["at"], stick, pitch=s["bucket"]); load("plough_blade", ch["plough_blade"]["at"], hull, pitch=s["blade"])


def recipe_gun_truck():
    """The Sower: hull, mount, rack raised a little with its rockets in, legs folded."""
    v = vehicle("sower"); hull = load("sower_hull"); mount = load("sower_mount", v["turret_at"], hull)
    rack = load("sower_rack", v["gun_at"], mount, pitch=18); load("sower_legs", v["legs"]["at"], hull, pitch=v["legs"]["up"])
    for slot in v["rockets"]["slots"]: load("sower_rocket", slot, rack)


def recipe_ox():
    """The battle tank (the Ox): hull, turret, gun level."""
    v = vehicle("ox"); hull = load("ox_hull"); turret = load("ox_turret", v["turret_at"], hull); load("ox_gun", v["gun_at"], turret)


def recipe_gun_tank():
    """STAND-IN: the howitzer tank as the game draws it today (CrowdKind.Tank, howitzer: 7.2 long, 3.4 wide, hull 2.4, turret 1.3, gun 6.5)."""
    l, w, h, track, turret, gun = 3.6, 1.7, 1.2, 0.45, 1.3, 6.5
    black, soot, white, orange = paint("black", (0.06, 0.06, 0.065), 0.6, 0.5), paint("soot", (0.13, 0.13, 0.13), 0.8, 0.5), paint("white", (0.86, 0.85, 0.80), 0.6), paint("orange", (0.92, 0.42, 0.08), 0.6)
    box((0, track + h, 0), (l * .92, h, w * .8), black); box((-l * .1, 2 * h + track + turret / 2, 0), (l * .42, turret / 2, w * .62), black)
    box((0, track, w * .9), (l, track, w * .18), soot); box((0, track, -w * .9), (l, track, w * .18), soot)
    box((l * .32 + gun / 2, 2 * h + track + turret * .75, 0), (gun / 2, .22, .22), white)
    box((l * .95, track + h, 0), (.06, h * .8, w * .75), orange); box((-l * .1, 2 * h + track + turret + .02, 0), (l * .2, .03, w * .3), orange)


EARTH = (0.24, 0.17, 0.10)


def building_trench_line():
    """STAND-IN: a short trench piece from the trench kit: an earth bank either side, revetted walls, a duckboard floor, sandbags on the lips."""
    earth = paint("earth", EARTH, 0.95)
    for z in (-1.55, 1.55): box((0, 0.35, z), (2.6, 0.35, 0.9), earth)
    box((0, -0.05, 0), (2.6, 0.05, 0.7), paint("floor", (0.16, 0.11, 0.07), 0.95))
    for x in (-1.5, 0.0, 1.5):
        load("revet_a", (x, 0, -0.66), yaw=90); load("revet_a", (x, 0, 0.66), yaw=-90); load("duckboard", (x, 0.0, 0), yaw=90)
    for x in (-2.1, -1.4, -0.7, 0.0, 0.7, 1.4, 2.1): load("sandbag_a", (x, 0.7, -0.95), yaw=5 * x); load("sandbag_a", (x + 0.35, 0.7, 0.95), yaw=-5 * x)


def building_bank():
    """STAND-IN: a low earth bank, a shaped box in earth colour."""
    bpy.ops.mesh.primitive_cube_add(size=2); o = bpy.context.active_object; o.scale = (3.0, 0.9, 0.6); o.location = game(0, 0.6, 0)
    for v in o.data.vertices:
        if v.co.z > 0: v.co.y *= 0.45   # narrow at the top
    o.data.update()
    o.data.materials.append(paint("earth", EARTH, 0.95))


STEEL, YELLOW, SOOT = (0.33, 0.34, 0.36), (0.85, 0.62, 0.05), (0.06, 0.055, 0.05)


def building_crate():
    """STAND-IN until it has its own: the ammo crate as debris_crate.glb."""
    load("debris_crate")


def building_advanced_furnace():
    """STAND-IN: a grey box with a yellow band and two short dark stacks."""
    grey, y, d = paint("grey", (0.17, 0.18, 0.19), 0.6, 0.3), paint("yellow", YELLOW, 0.6), paint("stack", SOOT, 0.8)
    box((0, 1.5, 0), (2.2, 1.5, 2.2), grey); box((0, 2.2, 0), (2.22, 0.18, 2.22), y)
    for z in (-0.9, 0.9): rod((-0.6, 3.0, z), (-0.6, 4.3, z), 0.35, d)


PICTURES = {f.__name__.replace("_", ".", 1): f for f in [make_squad, make_engineers, make_labourers, make_transport, make_officer, make_plough, recipe_gun_truck, recipe_gun_tank, recipe_ox,
                                                       building_trench_line, building_bank, building_crate, building_advanced_furnace]}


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
