"""v0.1.2 humans (B4 stand-ins 8, 9, 10; B16 4.2): what our men hold and carry, small real models the crowd draws on a man's joint (src/Dirtside/Crowd/CrowdPart.cs Props).
Register rows: GAME_BIBLE 8.25 (and 8.20 for the lasers).

    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/humans/build_held.py -- [name ...] [--out DIR]

Writes <out>/<name>.glb and <name>.body.json (default out: this repo's assets/models). Plain library paints (metal.*, paint.*), like the carried goods
(tools/blender/war/build_goods.py), so a hundred men's kit costs no texture sets. Game axes: +X his front, +Y up, +Z his right; each model's origin and axis are what
CrowdPart puts on the joint (said per model below). Nothing here holds game numbers.

  held_binoculars    two short dark tubes on a bridge, eye cups, a strap loop; origin between the tubes, looking along +X
  held_rank_bar      one small metal bar with two rivets; across Z
  held_bottle        the flamer's fuel bottle: tall steel bottle, valve, two webbing bands, the hose stub; upright along +Y, origin in its middle
  held_tube          the launcher's tube along +Y (the Rifle joint's barrel axis): dark tube, fat warhead at +Y, sight, grip, orange band at the back; origin at its middle
  held_tool          the folding entrenching tool opened, as in his hands: haft along +Y from the grip (origin) to the square blade
  held_tool_folded   the same tool folded, the blade turned back along the haft, as strapped to the pack; along +Y, origin in its middle
  kit_pick           the Engineers' pick: haft along +Y, the head across Z at the top; origin in the haft's middle
  kit_cutters        the wire cutters in their webbing sleeve; along +Y, origin in the middle
  kit_sandbags       a folded bundle of empty sandbags tied twice; long across Z, origin in the middle
  held_mine          v0.3.2 (v032-field): one of our land mines as a Biter carries it home: the dished iron disc lying flat (Y up), its cap, three prongs and the orange band;
                     origin in its middle (CrowdField.cs stands it on its rim between the jaws)
  held_flare         v0.3.2 (v032-field): the signal flare tube in a man's hand along +Y: dark tube, white flash band and the open mouth at +Y, the striker cap with its orange band at -Y;
                     origin at his grip
  worn_medic         v0.3.9 (v039-signs): the medic's two poles on his back with the white square and the orange open hand (both faces); in the man's own bind pose (origin at his feet)
  worn_ammo          v0.3.9 (v039-signs): the ammunition bearer's box in front, box behind, and straps; in the man's own bind pose
  worn_wire          v0.3.9 (v039-signs): the squad engineer's coil of wire with the stakes across it; in the man's own bind pose
  held_laser_<kind>  the five laser small arms (tools/blender/weapons/build_lasers.py) for the crowd: the same mesh at about a fifth of the triangles, each of its own
                     texture sets painted as one library paint of that set's mean colour. Frame: the Rifle joint's (bore +Y, top +Z), exactly as the .weapon.json, so the
                     grips and muzzle stay where the moves were made for.
"""
import json, math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "..", "war"))
import build_goods as G  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..")); OUT = os.path.join(ROOT, "assets", "models")
G.COLOURS.update({"web": ((0.30, 0.27, 0.19), 0.95, 0.0), "glass": ((0.05, 0.07, 0.08), 0.15, 0.6), "bar": ((0.62, 0.62, 0.60), 0.35, 0.9), "bottle": ((0.36, 0.37, 0.38), 0.45, 0.85),
                  "hose": ((0.05, 0.05, 0.05), 0.8, 0.0), "tube": ((0.07, 0.075, 0.065), 0.6, 0.35), "warhead": ((0.11, 0.12, 0.09), 0.6, 0.3), "haft": ((0.42, 0.32, 0.20), 0.8, 0.0),
                  "blade": ((0.05, 0.05, 0.055), 0.45, 0.7), "canvas": ((0.62, 0.55, 0.40), 0.95, 0.0), "grip": ((0.03, 0.03, 0.03), 0.7, 0.0), "cloth": ((0.80, 0.78, 0.72), 0.95, 0.0)})
LASERS = ["rifle", "gun", "marksman", "shortgun", "pistol"]
BOLT = {k: tuple(json.load(open(os.path.join(ROOT, "data", "battle", "planet.json"), encoding="utf-8"))["look"]["bolts"]["byWeapon"][k]) for k in LASERS}  # look.bolts.byWeapon
# triangles kept of each laser for the crowd (they are seen from tens of metres; the held view has its own full ones)
CROWD_TRIS = {"rifle": 560, "gun": 640, "marksman": 600, "shortgun": 520, "pistol": 380}


def binoculars(m):
    for z in (-.034, .034):
        m.cyl((-.06, 0, z), (.05, 0, z), .025, "iron", 12); m.cyl((.05, 0, z), (.075, 0, z), .029, "iron", 12); m.cyl((.074, 0, z), (.078, 0, z), .024, "glass", 12)
        m.cyl((-.085, 0, z), (-.06, 0, z), .018, "grip", 10); m.cyl((-.088, 0, z), (-.085, 0, z), .014, "glass", 10)
    m.box((-.01, .012, 0), (.07, .022, .05), "iron"); m.cyl((-.03, .03, 0), (.01, .03, 0), .008, "steel", 8)
    for z in (-.064, .064): m.box((-.04, .012, z), (.02, .016, .006), "web")


def rank_bar(m):
    m.box((0, 0, 0), (.022, .008, .066), "bar")
    for z in (-.026, .026): m.cyl((0, .004, z), (0, .007, z), .004, "steel", 6)


def bottle(m):
    m.lathe([(0, -.2), (.06, -.198), (.075, -.18), (.075, .14), (.06, .175), (.026, .195), (.026, .23), (0, .23)], (0, 0, 0), (0, 1, 0), "bottle", 16)
    m.cyl((0, .23, 0), (0, .25, 0), .036, "steel", 10); m.box((0, .245, .03), (.03, .02, .05), "steel")
    for y in (-.1, .09): m.lathe([(.078, -.018), (.078, .018)], (0, y, 0), (0, 1, 0), "web", 16)
    m.cyl((0, .25, .04), (0, .27, .1), .013, "hose", 6)


def tube(m):
    L = 1.1; m.cyl((0, -L / 2, 0), (0, L / 2, 0), .045, "tube", 12)
    m.lathe([(.046, 0), (.065, .04), (.067, .16), (.04, .22), (0, .25)], (0, L / 2 - .02, 0), (0, 1, 0), "warhead", 12)
    m.lathe([(.05, 0), (.05, .08)], (0, -L / 2 + .02, 0), (0, 1, 0), "orange", 12); m.lathe([(.045, 0), (.056, .03)], (0, -L / 2 - .01, 0), (0, 1, 0), "tube", 12)
    m.box((0, .12, .065), (.012, .07, .04), "iron"); m.box((0, -.02, -.06), (.02, .03, .1), "grip"); m.box((0, .2, -.055), (.02, .03, .08), "grip")


def tool(m, folded=False):
    """The haft from 0 (his grip) to .45 along +Y, the blade on its end; folded: the blade turned back down along the haft."""
    m.cyl((0, 0, .0), (0, .45, 0), .015, "haft", 8); m.box((0, -.02, 0), (.034, .05, .034), "blade"); m.cyl((0, .44, 0), (0, .47, 0), .018, "blade", 8)
    if folded:
        m.box((0, .47 - .10, .022), (.012, .2, .16), "blade"); m.box((0, .45, .012), (.03, .03, .03), "steel")
    else:
        m.box((0, .47 + .10, 0), (.012, .2, .16), "blade"); m.box((0, .47 + .19, 0), (.014, .02, .16), "steel")


def tool_centred(m, folded):
    """As tool(), its origin moved to its middle (on the pack the crowd places the middle)."""
    tool(m, folded); m.bm.transform(Matrix.Translation((0, -(.28 if folded else .33), 0)))


def pick(m):
    m.cyl((0, -.25, 0), (0, .25, 0), .016, "haft", 8); m.box((0, .23, 0), (.035, .05, .05), "blade")
    m.lathe([(.018, 0), (.022, .02), (.014, .16), (0, .18)], (0, .23, .02), (0, 0, 1), "blade", 8); m.lathe([(.018, 0), (.024, .02), (.02, .13), (.004, .15)], (0, .23, -.02), (0, 0, -1), "blade", 8)


def cutters(m):
    m.box((0, -.03, 0), (.03, .19, .06), "web"); m.box((0, .1, 0), (.012, .08, .05), "blade")
    for z in (-.012, .012): m.box((0, -.15, z), (.014, .1, .014), "grip")


def sandbags(m):
    m.box((0, 0, 0), (.11, .11, .32), "canvas")
    for z in (-.09, .09): m.lathe([(.064, -.012), (.064, .012)], (0, 0, z), (0, 0, 1), "rope", 10)


def mine(m):
    """The land mine (tools/blender/war/build_defences.py land_mine_armed, without its earth), origin in its middle."""
    m.lathe([(0, -.04), (.15, -.04), (.165, -.025), (.165, .015), (.14, .035), (.05, .032), (0, .032)], (0, 0, 0), (0, 1, 0), "iron", 16)
    m.lathe([(.167, -.012), (.167, .006)], (0, 0, 0), (0, 1, 0), "orange", 16); m.cyl((0, .03, 0), (0, .052, 0), .038, "steel", 10)
    for a in (0, 2.094, 4.189): m.cyl((math.cos(a) * .018, .05, math.sin(a) * .018), (math.cos(a) * .02, .08, math.sin(a) * .02), .004, "steel", 4)


def flare_tube(m):
    """The signal flare tube along +Y, his grip at the origin: the mouth up (+Y), the striker cap down."""
    m.cyl((0, -.1, 0), (0, .2, 0), .02, "tube", 12); m.lathe([(.02, 0), (.022, .025)], (0, .14, 0), (0, 1, 0), "glass", 12)
    m.lathe([(.0215, 0), (.0215, .03)], (0, .1, 0), (0, 1, 0), "bar", 12); m.lathe([(.023, 0), (.023, .02)], (0, -.08, 0), (0, 1, 0), "orange", 12)
    m.cyl((0, -.13, 0), (0, -.1, 0), .023, "steel", 12)


def worn_medic(m):
    """Poles 0.2 behind his spine, from the belt to 2.22 m; the square 0.36 wide between them at 1.9 to 2.2 (a helmet's top is at 1.85)."""
    x = -.25
    for z in (-.19, .19): m.cyl((x, .98, z), (x, 2.23, z), .013, "haft", 6); m.cyl((x, 2.22, z), (x, 2.25, z), .017, "iron", 6)
    for y in (1.08, 1.4): m.box((x + .02, y, 0), (.02, .04, .42), "web")
    m.box((x, 2.04, 0), (.008, .32, .37), "cloth")
    for s in (-1, 1):  # the open hand, on both faces
        f = x + s * .006; m.box((f, 1.975, 0), (.006, .095, .1), "orange"); m.box((f, 2.0, .068), (.006, .035, .05), "orange")
        for i, (h, z) in enumerate(((.085, .038), (.105, .013), (.1, -.013), (.075, -.038))): m.box((f, 2.022 + h / 2, z), (.006, h, .018), "orange")


def worn_ammo(m):
    m.box((.2, 1.02, 0), (.1, .2, .3), "plate"); m.box((.2, 1.09, 0), (.104, .03, .304), "orange"); m.box((.255, 1.1, 0), (.012, .03, .06), "steel")
    m.box((-.29, 1.2, 0), (.17, .34, .36), "plate"); m.box((-.29, 1.33, 0), (.174, .035, .364), "orange")
    for z in (-.1, .1): m.box((-.38, 1.33, z), (.012, .05, .04), "steel")
    for z in (-.13, .13): m.cyl((.17, 1.1, z), (.1, 1.5, z), .012, "web", 5); m.cyl((.1, 1.5, z), (-.12, 1.52, z), .012, "web", 5); m.cyl((-.12, 1.52, z), (-.24, 1.36, z), .012, "web", 5)


def worn_wire(m):
    """The coil lies flat against his back (its axis ahead), four turns seen; stakes slant over it."""
    n = 14
    for r, x in ((.2, -.26), (.215, -.29), (.195, -.32), (.21, -.35)):
        p = [(x + .008 * math.sin(i * 3), 1.2 + r * math.cos(i * math.tau / n), r * math.sin(i * math.tau / n)) for i in range(n + 1)]
        for a, b in zip(p, p[1:]): m.cyl(a, b, .011, "steel", 4)
    for a in (.6, 2.7, 4.8): m.cyl((-.24, 1.2 + .205 * math.cos(a), .205 * math.sin(a)), (-.37, 1.2 + .205 * math.cos(a), .205 * math.sin(a)), .02, "web", 5)
    for i in range(5): o = (i - 2) * .028; m.cyl((-.395 - .014 * (i % 2), .95 + o, -.26 + o), (-.395 - .014 * (i % 2), 1.5 + o, .2 + o), .011, "haft", 5)
    m.box((-.395, 1.225, -.03), (.05, .12, .12), "web")


SIMPLE = {"worn_medic": (worn_medic, 2.25, .3), "worn_ammo": (worn_ammo, 1.5, .4), "worn_wire": (worn_wire, 1.5, .4), "held_binoculars": (binoculars, .1, .1), "held_rank_bar": (rank_bar, .05, .05), "held_bottle": (bottle, .25, .1), "held_tube": (tube, .7, .1), "held_tool": (lambda m: tool(m), .7, .1),
          "held_tool_folded": (lambda m: tool_centred(m, True), .4, .1), "kit_pick": (pick, .5, .2), "kit_cutters": (cutters, .25, .05), "kit_sandbags": (sandbags, .1, .2),
          "held_mine": (mine, .1, .17), "held_flare": (flare_tube, .35, .03)}


def mean_colour(png):
    img = bpy.data.images.load(png, check_existing=False); a = np.empty(img.size[0] * img.size[1] * 4, np.float32); img.pixels.foreach_get(a); a = a.reshape(-1, 4)
    bpy.data.images.remove(img); return tuple(float(x) for x in a[:, :3].mean(0))  # the stored values (8-bit images are not made linear here)


def laser(kind, out):
    """weapon_laser_<kind>.glb, cut to the crowd's size, its sets as plain paints. The glow set (cartridge window, sleeve holes) keeps its own paint: paint.glow_<weapon>."""
    src = os.path.join(ROOT, "assets", "models", f"weapon_laser_{kind}.glb"); bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
    obs = [o for o in bpy.context.scene.objects if o.type == "MESH"]; bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    if len(obs) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active; ob.parent = None
    for slot in ob.material_slots:
        old = slot.material; set_ = old.name.split(".", 1)[1] if "." in old.name else old.name; folder = os.path.join(ROOT, "assets", "textures", "models", f"weapon_laser_{kind}", set_)
        rgb = tuple(((c + .055) / 1.055) ** 2.4 for c in mean_colour(os.path.join(folder, "Diffuse.png")))
        if set_ == "glow": rgb = tuple(c * .3 for c in BOLT[kind])  # the window and holes unlit, in the bolt's colour (the crowd lights them: paint.glow, CrowdPart Weapon)
        arm = mean_colour(os.path.join(folder, "arm.png")); metal = arm[2] > .4
        new = bpy.data.materials.new(("paint." + "glow_" + kind) if set_ == "glow" else (("metal." if metal else "paint.") + set_)); new.use_nodes = True; b = new.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = arm[1]; b.inputs["Metallic"].default_value = arm[2]; slot.material = new
    ob.name = "laser_source"; total = max(1, sum(len(p.vertices) - 2 for p in ob.data.polygons)); lods = []  # the weapon's own node is "LOD0": free the name
    for level, want in enumerate((CROWD_TRIS[kind], CROWD_TRIS[kind] // 5, 24)):  # the crowd picks a level by size on screen (CrowdKind levels LOD0..2)
        o = ob.copy(); o.data = ob.data.copy(); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o
        mod = o.modifiers.new("cut", "DECIMATE"); mod.ratio = min(1.0, want / total); bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.ops.object.modifier_apply(modifier=mod.name)
        for p in o.data.polygons: p.use_smooth = False
        o.name = f"LOD{level}"; lods.append(o)
    bpy.data.objects.remove(ob)
    name = f"held_laser_{kind}"; path = os.path.join(out, name + ".glb"); bpy.ops.object.select_all(action="DESELECT")
    for o in lods: o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_apply=True, export_yup=True, export_materials="EXPORT", export_texcoords=False)
    tris = [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in lods]
    json.dump({"_": "Written by tools/blender/humans/build_held.py from weapon_laser_" + kind + ".glb: the crowd's laser, in the Rifle joint's frame (bore +Y, top +Z). CrowdPart draws it on the Rifle joint.",
               "height": 0.3, "radius": 0.6, "acts": {}, "looks": {}, "glow": [0, 0, 0]}, open(os.path.join(out, name + ".body.json"), "w", encoding="utf-8"), indent=1)
    print("held:", path, tris, "triangles", flush=True)


def finish(path):
    """The asset rules (tools/blender/check_assets.py): the nodes are levels (LOD0..), and every vertex has a texture place (zero: these wear library paints)."""
    import numpy as np
    sys.path.insert(0, HERE); import menglb as M
    m = M.load(path)
    if len(m["lod_names"]) == 1: m["lod_names"] = ["LOD0"]
    for n, prims in zip(m["js"]["nodes"], [None] * len(m["js"]["nodes"])):
        if "mesh" in n and len(m["lod_names"]) == 1: n["name"] = "LOD0"
    for prims in m["lods"]:
        for p in prims:
            if "TEXCOORD_0" not in p["attr"]: p["attr"]["TEXCOORD_0"] = np.zeros((len(p["attr"]["POSITION"]), 2), np.float32)
    M.save(m, path, "Dirtside build_held.py")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else OUT
    every = list(SIMPLE) + [f"held_laser_{k}" for k in LASERS]; names = [a for a in argv if a in every] or every; os.makedirs(out, exist_ok=True)
    for n in names:
        if n.startswith("held_laser_"):
            laser(n[len("held_laser_"):], out); finish(os.path.join(out, n + ".glb")); continue
        bpy.ops.wm.read_factory_settings(use_empty=True); make, h, r = SIMPLE[n]; m = G.Maker(n); make(m); m.write(out, h, r); finish(os.path.join(out, n + ".glb"))
        js = os.path.join(out, n + ".body.json"); d = json.load(open(js, encoding="utf-8")); d["_"] = "Written by tools/blender/humans/build_held.py. What a man holds or carries on a joint (CrowdPart Props)."; json.dump(d, open(js, "w", encoding="utf-8"), indent=1)
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__": main()
