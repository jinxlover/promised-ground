"""v0.1.2 (economy W1, B1 2.8): the goods a labourer carries, one small model a good, drawn on him by the crowd (src/Dirtside/Crowd/CrowdPart.cs, loads by good).

    blender -b --factory-startup --python tools/blender/war/build_goods.py -- [good ...] [--out DIR]

Writes <out>/goods_<good>.glb and goods_<good>.body.json (default out: this repo's assets/models). Our own shapes, plain colours (no textures), faces +X (the
man's front), origin at the middle of the load. Register row: GAME_BIBLE 8.16 "Carried goods". What each is:
  iron_ore, coal, food   a filled sack, tied at the neck (on the shoulder): rust-dusted, coal-black, pale burlap
  iron, copper, steel    a bundle of bars in two iron straps (held at the chest): dark iron, copper-red, bright steel
  cartridges             a box of laser cartridges: dark plate, an orange band, a handle
  shells                 two shells in a wooden carry frame
  rockets                two rockets lashed together, orange noses
  stone                  three cut grey blocks lashed with rope (v0.3.4)
  howitzer, mortar       the gun lashed on two poles, the poles on the shoulders of its team (carry.howitzerTeam; one man for a mortar)
Nothing here holds game numbers.
"""
import json, math, os, sys
import bpy, bmesh
from mathutils import Vector, Matrix

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..")); OUT = os.path.join(ROOT, "assets", "models")
COLOURS = {"burlap": ((0.42, 0.33, 0.20), 0.95, 0.0), "rust_sack": ((0.36, 0.20, 0.12), 0.95, 0.0), "coal_sack": ((0.07, 0.07, 0.075), 0.9, 0.0), "iron": ((0.10, 0.10, 0.11), 0.5, 0.8),
           "copper": ((0.55, 0.25, 0.12), 0.45, 0.9), "steel": ((0.55, 0.57, 0.60), 0.35, 0.9), "plate": ((0.06, 0.06, 0.065), 0.6, 0.4), "orange": ((0.85, 0.36, 0.05), 0.6, 0.0),
           "wood": ((0.30, 0.20, 0.11), 0.85, 0.0), "brass": ((0.55, 0.42, 0.16), 0.4, 0.9), "rope": ((0.50, 0.42, 0.28), 0.95, 0.0), "gun": ((0.16, 0.17, 0.16), 0.55, 0.6), "stone": ((0.30, 0.29, 0.27), 0.95, 0.0)}


class Maker:
    """Faces into one bmesh, each with a material slot; game axes (X front, Y up, Z right) turned to Blender's on writing."""

    def __init__(self, name):
        self.name = name; self.bm = bmesh.new(); self.slots = []

    def slot(self, layer):
        if layer not in self.slots: self.slots.append(layer)
        return self.slots.index(layer)

    def _put(self, verts, faces, layer, m):
        s = self.slot(layer); vs = [self.bm.verts.new(m @ Vector(v)) for v in verts]
        for f in faces: face = self.bm.faces.new([vs[i] for i in f]); face.material_index = s

    def box(self, c, size, layer, m=Matrix.Identity(4)):
        hx, hy, hz = (v / 2 for v in size); cx, cy, cz = c
        v = [(cx + sx * hx, cy + sy * hy, cz + sz * hz) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
        self._put(v, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], layer, m)

    def lathe(self, profile, origin, axis, layer, n=10, m=Matrix.Identity(4)):
        """profile: (radius, along); turned about axis through origin."""
        o = Vector(origin); a = Vector(axis).normalized(); u = a.orthogonal().normalized(); w = a.cross(u); verts = []; rows = len(profile)
        for r, t in profile:
            for i in range(n): ang = 2 * math.pi * i / n; verts.append(o + a * t + (u * math.cos(ang) + w * math.sin(ang)) * r)
        faces = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(rows - 1) for i in range(n)]
        self._put(verts, faces, layer, m)

    def cyl(self, a, b, r, layer, n=10, m=Matrix.Identity(4)):
        a, b = Vector(a), Vector(b); self.lathe([(0, 0), (r, 0), (r, (b - a).length), (0, (b - a).length)], a, b - a, layer, n, m)

    def write(self, out, height, radius):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5); bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        me = bpy.data.meshes.new(self.name); self.bm.transform(Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))); self.bm.to_mesh(me); self.bm.free()  # game (x, y, z) -> Blender (x, -z, y)
        ob = bpy.data.objects.new(self.name, me); bpy.context.scene.collection.objects.link(ob)
        for layer in self.slots:
            rgb, rough, metal = COLOURS[layer]; mat = bpy.data.materials.new(("metal" if metal > 0.3 else "paint") + "." + layer); mat.use_nodes = True; b = mat.node_tree.nodes["Principled BSDF"]
            b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal; me.materials.append(mat)
        for p in me.polygons: p.use_smooth = False
        bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
        path = os.path.join(out, self.name + ".glb"); bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_apply=True, export_yup=True, export_materials="EXPORT", export_texcoords=False)
        bpy.data.objects.remove(ob)
        json.dump({"_": "Written by tools/blender/war/build_goods.py. Faces +X, origin at the middle of the load. What a labourer carries (CrowdPart: loads by good).", "height": round(height, 3), "radius": round(radius, 3), "acts": {}, "looks": {}, "glow": [0, 0, 0]},
                  open(os.path.join(out, self.name + ".body.json"), "w", encoding="utf-8"), indent=1)
        print("goods:", path, flush=True)


def sack(m, layer):
    m.lathe([(0, -.34), (.13, -.33), (.2, -.2), (.22, 0), (.2, .2), (.12, .32), (.05, .36), (.06, .42), (0, .44)], (0, 0, 0), (0, 0, 1), layer, 10)
    m.cyl((0, 0, .34), (0, 0, .38), .065, "rope", 8)


def bundle(m, layer):
    for i in range(6): m.box((0, (i // 3 - .5) * .1, (i % 3 - 1) * .1), (.9, .09, .09), layer)
    for x in (-.28, .28): m.box((x, 0, 0), (.04, .24, .36), "iron")


def box(m):
    m.box((0, 0, 0), (.32, .26, .5), "plate"); m.box((0, .02, 0), (.33, .05, .51), "orange"); m.cyl((0, .13, -.12), (0, .13, .12), .02, "iron", 6)


def shells(m):
    m.box((0, -.12, 0), (.62, .04, .34), "wood")
    for z in (-.09, .09): m.lathe([(0, 0), (.065, 0), (.065, .36), (.05, .46), (0, .56)], (-.28, 0, z), (1, 0, 0), "steel", 10); m.cyl((-.33, 0, z), (-.28, 0, z), .07, "brass", 10)


def rockets(m):
    for z in (-.075, .075): m.cyl((-.55, 0, z), (.4, 0, z), .06, "iron", 8); m.lathe([(.06, 0), (.035, .13), (0, .18)], (.4, 0, z), (1, 0, 0), "orange", 8)
    for x in (-.3, .15): m.box((x, 0, 0), (.05, .14, .3), "rope")


def stone(m):
    """v0.3.4 (v034-stores): three cut blocks lashed with two ropes (held at the chest)."""
    for i, (y, z) in enumerate(((-.11, -.13), (-.11, .13), (.11, 0))): m.box((0, y, z), (.34, .2, .25), "stone", Matrix.Rotation(math.radians((i - 1) * 4), 4, "Y"))
    for x in (-.1, .1): m.box((x, 0, 0), (.035, .46, .55), "rope")


def poles(m, L, W):
    for z in (-W / 2, W / 2): m.cyl((-L / 2, 0, z), (L / 2, 0, z), .045, "wood", 8)
    for x in (-L / 2 + .3, L / 2 - .3): m.box((x, -.02, 0), (.08, .06, W), "wood")


def howitzer(m):
    """The 155 mm gun lashed on its poles, barrel forward and laid flat, wheels off: what four men carry."""
    poles(m, 3.4, 1.3)
    m.cyl((-1.1, .25, 0), (2.4, .25, 0), .1, "gun", 12); m.cyl((-1.4, .25, 0), (-1.1, .25, 0), .2, "gun", 12)    # the barrel, the breech
    m.box((-.9, .1, 0), (.9, .3, .6), "gun"); m.box((-.4, .3, 0), (.35, .4, 1.0), "gun")                        # the cradle, the shield
    for z in (-.35, .35): m.box((-1.6, .02, z), (1.6, .1, .14), "gun")                                             # the trails folded
    for x in (-1.2, .9): m.box((x, .1, 0), (.06, .3, 1.35), "rope")                                               # the lashings
    m.box((-.25, .52, .25), (.25, .06, .3), "orange")


def mortar(m):
    """The mortar's tube and base plate on a short pole: what one man carries on his shoulder."""
    m.cyl((-.7, 0, 0), (.7, 0, 0), .04, "wood", 8); m.cyl((-.55, .1, 0), (.6, .1, 0), .055, "gun", 10); m.box((-.65, .02, 0), (.12, .4, .4), "gun"); m.box((.1, .06, 0), (.04, .12, .14), "rope")


GOODS = {"iron_ore": lambda m: sack(m, "rust_sack"), "coal": lambda m: sack(m, "coal_sack"), "food": lambda m: sack(m, "burlap"), "iron": lambda m: bundle(m, "iron"), "copper": lambda m: bundle(m, "copper"),
         "steel": lambda m: bundle(m, "steel"), "stone": stone, "cartridges": box, "shells": shells, "rockets": rockets, "howitzer": howitzer, "mortar": mortar}
SIZES = {"howitzer": (.8, 1.8), "mortar": (.4, .8)}


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else OUT
    names = [a for a in argv if a in GOODS] or list(GOODS); os.makedirs(out, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True)
    for n in names:
        m = Maker("goods_" + n); GOODS[n](m); h, r = SIZES.get(n, (.5, .5)); m.write(out, h, r)
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__": main()
