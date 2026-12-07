"""v0.1.2 (kills W3, B7 2.5 C): what two kill moves leave on a man, small real models the crowd draws on him (src/Dirtside/Crowd/CrowdKills.cs, Marks).

    blender -b --factory-startup --python tools/blender/kills/build_marks.py -- [--out DIR]

Writes <out>/resin_boots.glb, paste_gob.glb and their .body.json (default out: this repo's assets/models). Our own shapes, plain colours, faces +X (the man's front).
  resin_boots   the Glue bug's resin round a man's boots: an amber, glassy, lumpy pool with two raised collars where his boots stand, strings drawn up the shins.
                Origin on the ground between his feet.
  paste_gob     the Builder bug's grey paste pressed over a man's head and chest: a thick lumpy slab, trowel-smoothed on top, with drips at its edges.
                Origin at the middle of his chest (the crowd hangs it on his upper back joint).
Register row: GAME_BIBLE 8.22 "Kill marks". Nothing here holds game numbers.
"""
import json, math, os, random, sys
import bpy, bmesh
from mathutils import Vector, Matrix, noise

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..")); OUT = os.path.join(ROOT, "assets", "models")
COLOURS = {"resin": ((0.62, 0.30, 0.04), 0.12, 0.0), "resin_dark": ((0.32, 0.12, 0.02), 0.2, 0.0), "paste": ((0.40, 0.39, 0.36), 0.92, 0.0), "paste_wet": ((0.30, 0.29, 0.27), 0.55, 0.0)}


class Maker:
    def __init__(s, name): s.name = name; s.bm = bmesh.new(); s.slots = []

    def slot(s, layer):
        if layer not in s.slots: s.slots.append(layer)
        return s.slots.index(layer)

    def blob(s, c, r, layer, lump=0.25, seed=0, sub=3, squash=(1, 1, 1), flat_below=None):
        """A lumpy ball at c with radii r (game axes), its surface pushed by noise; cut flat below a height if asked (a pool on the ground)."""
        m = bmesh.new(); bmesh.ops.create_icosphere(m, subdivisions=sub, radius=1.0); k = s.slot(layer); off = Vector((seed * 3.1, seed * 1.7, seed * 5.3))
        for v in m.verts:
            n = v.co.normalized(); d = 1 + lump * noise.noise(n * 2.2 + off) + lump * 0.5 * noise.noise(n * 5.0 + off)
            p = Vector((n.x * r[0] * d * squash[0], n.y * r[1] * d * squash[1], n.z * r[2] * d * squash[2])) + Vector(c)
            if flat_below is not None and p.y < flat_below: p.y = flat_below
            v.co = p
        s._take(m, k)

    def tube(s, pts, radii, layer, n=7, seed=0):
        """A lumpy string through points with radii (a drip, a strand)."""
        m = bmesh.new(); k = s.slot(layer); rings = []
        for i, (p, r) in enumerate(zip(pts, radii)):
            p = Vector(p); a = (Vector(pts[min(i + 1, len(pts) - 1)]) - Vector(pts[max(i - 1, 0)])).normalized(); u = a.orthogonal().normalized(); w = a.cross(u)
            ring = []
            for j in range(n):
                t = 2 * math.pi * j / n; rr = r * (1 + 0.25 * noise.noise(Vector((i * 0.7, j * 0.9, seed))))
                ring.append(m.verts.new(p + (u * math.cos(t) + w * math.sin(t)) * rr))
            rings.append(ring)
        for a, b in zip(rings, rings[1:]):
            for j in range(n): m.faces.new([a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]])
        for ring, flip in ((rings[0], True), (rings[-1], False)):
            c = m.verts.new(sum((v.co for v in ring), Vector()) / n)
            for j in range(n): f = [ring[j], ring[(j + 1) % n], c]; m.faces.new(f[::-1] if flip else f)
        s._take(m, k)

    def _take(s, m, k):
        for f in m.faces: f.material_index = k
        me = bpy.data.meshes.new("tmp"); m.to_mesh(me); m.free(); s.bm.from_mesh(me); bpy.data.meshes.remove(me)

    def write(s, out, height, radius, note):
        bmesh.ops.remove_doubles(s.bm, verts=s.bm.verts, dist=1e-5); bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces)
        me = bpy.data.meshes.new(s.name); s.bm.transform(Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))); s.bm.to_mesh(me); s.bm.free()  # game (x, y, z) -> Blender (x, -z, y)
        ob = bpy.data.objects.new(s.name, me); bpy.context.scene.collection.objects.link(ob)
        for layer in s.slots:
            rgb, rough, metal = COLOURS[layer]; mat = bpy.data.materials.new("paint." + layer); mat.use_nodes = True; b = mat.node_tree.nodes["Principled BSDF"]
            b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal; me.materials.append(mat)
        for p in me.polygons: p.use_smooth = True
        bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
        path = os.path.join(out, s.name + ".glb"); bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_apply=True, export_yup=True, export_materials="EXPORT", export_texcoords=False)
        bpy.data.objects.remove(ob); tris = sum(len(p.vertices) - 2 for p in me.polygons)
        json.dump({"_": "Written by tools/blender/kills/build_marks.py. " + note, "height": round(height, 3), "radius": round(radius, 3), "acts": {}, "looks": {}, "glow": [0, 0, 0]},
                  open(os.path.join(out, s.name + ".body.json"), "w", encoding="utf-8"), indent=1)
        print("marks:", path, tris, "triangles", flush=True)


def resin(m):
    """A pool of resin round both boots, thick at the collars, glassy; strands drawn up his shins as the bug pulled back."""
    m.blob((0.02, 0.015, 0), (0.30, 0.05, 0.34), "resin", lump=0.35, seed=1, sub=3, flat_below=0.0)            # the pool, flat on the ground
    for z, sd in ((-0.11, 2), (0.11, 3)):
        m.blob((0.04, 0.09, z), (0.12, 0.10, 0.10), "resin", lump=0.3, seed=sd, sub=2, flat_below=0.0)          # a collar round each boot
        m.blob((0.07, 0.16, z), (0.08, 0.05, 0.075), "resin_dark", lump=0.35, seed=sd + 5, sub=2)              # set darker where it is thickest
        m.tube([(0.06, 0.18, z), (0.05, 0.28, z * 1.05), (0.04, 0.40, z * 1.08)], [0.028, 0.018, 0.010], "resin", seed=sd)
    for a, sd in ((0.6, 7), (2.3, 8), (4.1, 9)):                                                                 # splashes round it
        m.blob((0.36 * math.cos(a), 0.008, 0.38 * math.sin(a)), (0.06, 0.012, 0.05), "resin", lump=0.4, seed=sd, sub=1, flat_below=0.0)


def paste(m):
    """A slab of paste pressed over his face and chest by a trowel: smoothed flat on the front, lumpy at the edges, drips running down."""
    m.blob((0.06, 0.05, 0), (0.10, 0.34, 0.22), "paste", lump=0.22, seed=11, sub=3, squash=(0.9, 1, 1))
    m.blob((0.12, 0.10, 0.0), (0.04, 0.26, 0.18), "paste_wet", lump=0.12, seed=12, sub=2)                         # the trowel's smoothed face
    for z, d, sd in ((-0.17, 0.22, 13), (0.05, 0.30, 14), (0.19, 0.18, 15)):
        m.tube([(0.09, -0.22, z), (0.10, -0.22 - d * 0.5, z * 1.02), (0.09, -0.22 - d, z * 1.04)], [0.035, 0.026, 0.018], "paste", seed=sd)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else OUT
    os.makedirs(out, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True)
    m = Maker("resin_boots"); resin(m); m.write(out, 0.4, 0.4, "Faces +X, origin on the ground between his feet. The Glue bug's resin round a man's boots (kills.json mark resin).")
    m = Maker("paste_gob"); paste(m); m.write(out, 0.7, 0.35, "Faces +X, origin at the middle of his chest. The Builder bug's paste over a man's head and chest (kills.json mark paste).")
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__": main()
