"""v0.3.7 (F32): what a bug carries on its back (the Basket bug's basket, a Mason's plate), one small model a good, in place of the coloured
stand-in boxes (CrowdKind.Heap). Drawn by the crowd (src/Dirtside/Crowd/CrowdPart.cs, Carry) by the good the rules say it holds.

    blender -b --factory-startup --python tools/blender/build_bugloads.py -- [load ...] [--out DIR]

Writes <out>/bugload_<load>.glb and bugload_<load>.body.json (default out: this repo's assets/models). Bug-side forms from the bug works' own
materials (tools/blender/bugworks: paste, sap, the "lumps" of a dig): nothing of ours, no crates or sacks. The bugs carry what they dig and
grow packed in their own paste. Plain colours (no textures), faces +X, origin at the middle of the load's foot, about as big as the heap it
replaces (0.9 m across, 0.5 m high before the crowd scales it to the bug). What each is:
  food       amber sap pods set in a cradle of pale paste (the gardens' crop)
  iron_ore   broken rust-brown ore packed in a paste cradle (a dig's lumps)
  iron       our iron, torn off wrecks and stripped ground, packed the same way: dark metal scraps
  copper     green copper ore lumps in paste
  coal       black coal lumps in paste
  lumps      grey broken stuff in paste: anything else a bug picks up
Nothing here holds game numbers.
"""
import json, math, os, random, sys
import bpy, bmesh
from mathutils import Vector, Matrix

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")); OUT = os.path.join(ROOT, "assets", "models")
# Linear colours, roughness, metal. Paste and sap match the bug works' layers (tools/blender/humans/make_materials.py "paste", "sap").
COLOURS = {"paste": ((0.52, 0.49, 0.41), 0.9, 0.0), "paste_dark": ((0.34, 0.31, 0.26), 0.92, 0.0), "sap": ((0.55, 0.31, 0.07), 0.12, 0.0),
           "iron_ore": ((0.24, 0.11, 0.06), 0.85, 0.0), "iron": ((0.10, 0.095, 0.10), 0.55, 0.8), "copper": ((0.10, 0.20, 0.13), 0.7, 0.1),
           "coal": ((0.025, 0.025, 0.03), 0.55, 0.0), "lumps": ((0.24, 0.23, 0.21), 0.9, 0.0)}


class Maker:
    """Faces into one bmesh, each with a material slot; game axes (X front, Y up, Z right) turned to Blender's on writing."""

    def __init__(self, name):
        self.name = name; self.bm = bmesh.new(); self.slots = []

    def slot(self, layer):
        if layer not in self.slots: self.slots.append(layer)
        return self.slots.index(layer)

    def put(self, verts, faces, layer):
        s = self.slot(layer); vs = [self.bm.verts.new(Vector(v)) for v in verts]
        for f in faces: face = self.bm.faces.new([vs[i] for i in f]); face.material_index = s

    def write(self, out, height, radius):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5); bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        me = bpy.data.meshes.new(self.name); self.bm.transform(Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))); self.bm.to_mesh(me); self.bm.free()  # game (x, y, z) -> Blender (x, -z, y)
        ob = bpy.data.objects.new("LOD0", me); bpy.context.scene.collection.objects.link(ob)
        for layer in self.slots:
            rgb, rough, metal = COLOURS[layer]; mat = bpy.data.materials.new(("metal" if metal > 0.3 else "paint") + "." + layer); mat.use_nodes = True; b = mat.node_tree.nodes["Principled BSDF"]
            b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal; me.materials.append(mat)
        for p in me.polygons: p.use_smooth = self.slots[p.material_index] in ("paste", "paste_dark", "sap")
        uv = me.uv_layers.new(name="UVMap")   # plain colours: every point reads the material's texture at one spot, so the tint is the colour
        for d in uv.data: d.uv = (0.5, 0.5)
        bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
        path = os.path.join(out, self.name + ".glb"); bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_apply=True, export_yup=True, export_materials="EXPORT", export_texcoords=True)
        tris = sum(len(p.vertices) - 2 for p in me.polygons); bpy.data.objects.remove(ob)
        json.dump({"_": "Written by tools/blender/build_bugloads.py (v0.3.7, F32). Faces +X, origin at the middle of the load's foot. What a bug carries on its back (CrowdPart: Carry).", "height": round(height, 3), "radius": round(radius, 3), "acts": {}, "looks": {}, "glow": [0, 0, 0]},
                  open(os.path.join(out, self.name + ".body.json"), "w", encoding="utf-8"), indent=1)
        print(f"bugload: {path} {tris} triangles", flush=True)


def blob(m, c, r, layer, rng, rings=5, sides=9, lumpy=.12, turn=0.0):
    """A grown lump: an ellipsoid of radii r (x, y, z) about c, its surface pushed in and out a little (nothing grown is smooth)."""
    cx, cy, cz = c; rx, ry, rz = r; verts = [(cx, cy - ry, cz)]; bumps = [rng.uniform(1 - lumpy, 1 + lumpy) for _ in range(rings * sides)]
    for i in range(1, rings):
        a = math.pi * i / rings
        for j in range(sides):
            b = 2 * math.pi * j / sides + turn; k = bumps[(i - 1) * sides + j]
            verts.append((cx + rx * math.sin(a) * math.cos(b) * k, cy - ry * math.cos(a) * k, cz + rz * math.sin(a) * math.sin(b) * k))
    verts.append((cx, cy + ry, cz)); top = len(verts) - 1; faces = []
    for j in range(sides): faces.append((0, 1 + (j + 1) % sides, 1 + j))
    for i in range(rings - 2):
        for j in range(sides): a0 = 1 + i * sides; a1 = a0 + sides; faces.append((a0 + j, a0 + (j + 1) % sides, a1 + (j + 1) % sides, a1 + j))
    last = 1 + (rings - 2) * sides
    for j in range(sides): faces.append((last + j, last + (j + 1) % sides, top))
    m.put(verts, faces, layer)


def rock(m, c, size, layer, rng):
    """A broken lump: an octahedron cut once more and pulled about, flat-faced (a dig's broken ore, or a torn scrap)."""
    cx, cy, cz = c; base = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)]
    tris = [(0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4), (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5)]
    verts = [Vector(v) for v in base]; faces = []; mid = {}

    def half(a, b):
        key = (min(a, b), max(a, b))
        if key not in mid: verts.append((verts[a] + verts[b]).normalized()); mid[key] = len(verts) - 1
        return mid[key]
    for a, b, d in tris:
        ab, bd, da = half(a, b), half(b, d), half(d, a); faces += [(a, ab, da), (ab, b, bd), (da, bd, d), (ab, bd, da)]
    sx, sy, sz = size * rng.uniform(.8, 1.25), size * rng.uniform(.55, .9), size * rng.uniform(.75, 1.2); turn = Matrix.Rotation(rng.uniform(0, 6.3), 3, "Y") @ Matrix.Rotation(rng.uniform(-.5, .5), 3, "X")
    out = []
    for v in verts:
        k = rng.uniform(.72, 1.15); p = turn @ Vector((v.x * sx * k, v.y * sy * k, v.z * sz * k)); out.append((cx + p.x, cy + p.y, cz + p.z))
    m.put(out, faces, layer)


def cradle(m, rng):
    """The paste cradle the load is packed into: a low, lumpy bowl, darker where it meets the back it sits on."""
    blob(m, (0, .1, 0), (.4, .13, .35), "paste", rng, rings=5, sides=11, lumpy=.10)
    blob(m, (0, .02, 0), (.3, .03, .27), "paste_dark", rng, rings=3, sides=9, lumpy=.06)


def set_in(m, rng, spots):
    """Gobs of paste pressed in between what is carried, setting it (as a Mason sets its courses)."""
    for x, y, z in spots: blob(m, (x, y, z), (.07, .05, .06), "paste", rng, rings=3, sides=7, lumpy=.15, turn=x * 9)


def lumps(layer):
    def make(m):
        rng = random.Random(sum(map(ord, layer)) + 7); cradle(m, rng)
        spots = [(0, .3, 0), (.19, .25, .1), (-.17, .25, .13), (.12, .25, -.18), (-.15, .27, -.12), (.03, .44, .08), (-.04, .42, -.08), (.23, .21, -.03)]
        for c in spots: rock(m, c, rng.uniform(.09, .14), layer, rng)
        set_in(m, rng, [(.1, .36, .02), (-.1, .36, .02), (0, .34, -.14), (.02, .33, .16)])
    return make


def sap(m):
    rng = random.Random(31); cradle(m, rng)
    for i, (x, z) in enumerate(((.12, .1), (-.13, .09), (.02, -.15), (.14, -.12), (-.12, -.11))):
        blob(m, (x, .28 + .03 * (i % 2), z), (.11, .15, .09), "sap", rng, rings=6, sides=8, lumpy=.05, turn=i * 1.3)
    blob(m, (0, .45, 0), (.08, .1, .07), "sap", rng, rings=5, sides=8, lumpy=.05)
    set_in(m, rng, [(0, .3, 0), (.0, .25, .17), (.16, .24, 0)])


LOADS = {"food": sap, "iron_ore": lumps("iron_ore"), "iron": lumps("iron"), "copper": lumps("copper"), "coal": lumps("coal"), "lumps": lumps("lumps")}


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else OUT
    names = [a for a in argv if a in LOADS] or list(LOADS); os.makedirs(out, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True)
    for n in names:
        m = Maker("bugload_" + n); LOADS[n](m); m.write(out, .5, .45)
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__": main()
