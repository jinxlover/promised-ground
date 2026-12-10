"""v0.3.3 (v033-bomber, GAME_BIBLE 8.43): the Mourner's stone, a grey crusted lump the size of a man's head, the dig's spoil. One model for both places it is drawn: in the cradle
under a Mourner (Crowd/CrowdMourner.cs, a prop on its "cradle" point) and falling (Effects/FxRounds.cs, RoundKind.Stone).

    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/bugs/stone.py

Writes assets/models/held_stone.glb and held_stone.body.json. Plain library paints like the other held things (tools/blender/humans/build_held.py): a grey stone and a few
pale specks of lichen, no texture set. Game axes (X front, Y up, Z right), origin at its middle, about 0.30 m across, 320 triangles in its first level, 80 in its second.
"""
import json, math, os, random
import bpy, bmesh
from mathutils import Matrix, Vector, noise

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..")); OUT = os.path.join(ROOT, "assets", "models"); NAME = "held_stone"
PAINTS = {"stone": ((0.27, 0.26, 0.245), 0.92, 0.0), "crust": ((0.19, 0.175, 0.16), 0.97, 0.0), "lichen": ((0.42, 0.44, 0.36), 0.95, 0.0)}


def lump(subdiv, seed):
    """An ico sphere pushed in and out by noise, flattened a little on one side (it lay in the spoil heap), its faces painted stone, crust in the hollows, lichen in specks."""
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=0.15); rnd = random.Random(seed); off = Vector((rnd.uniform(0, 50), rnd.uniform(0, 50), rnd.uniform(0, 50)))
    for v in bm.verts:
        d = v.co.normalized(); k = 1 + 0.22 * noise.noise(d * 1.6 + off) + 0.09 * noise.noise(d * 4.2 + off * 2); k *= 1 - 0.18 * max(0.0, -d.y) ** 2
        v.co = Vector((d.x * 0.155, d.y * 0.13, d.z * 0.145)) * k
    slots = list(PAINTS)
    for f in bm.faces:
        c = f.calc_center_median(); hollow = c.length < 0.128; speck = noise.noise(c * 38 + off) > 0.42 and c.y > -0.02
        f.material_index = slots.index("lichen" if speck else "crust" if hollow else "stone")
    return bm


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True); mats = []
    for name, (rgb, rough, metal) in PAINTS.items():
        m = bpy.data.materials.new("paint." + name); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal; mats.append(m)
    obs = []; tris = []
    for level, sub in enumerate((3, 2)):                          # 320 and 80 triangles: the crowd and the rounds pick a level by size on screen
        bm = lump(sub, 7); bm.loops.layers.uv.new("UVMap")   # every point a texture place at nought (library paints: tools/blender/check_assets.py)
        bm.transform(Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1))))   # game (x, y, z) -> Blender (x, -z, y)
        me = bpy.data.meshes.new(f"LOD{level}"); bm.to_mesh(me); bm.free()
        for m in mats: me.materials.append(m)
        for p in me.polygons: p.use_smooth = False
        ob = bpy.data.objects.new(f"LOD{level}", me); bpy.context.scene.collection.objects.link(ob); obs.append(ob); tris.append(len(me.polygons))
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]; path = os.path.join(OUT, NAME + ".glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_apply=True, export_yup=True, export_materials="EXPORT", export_texcoords=True)
    json.dump({"_": "Written by tools/blender/bugs/stone.py (v0.3.3, v033-bomber). The Mourner's stone: in its cradle (CrowdMourner.cs) and falling (FxRounds.cs RoundKind.Stone). Origin at its middle.",
               "height": 0.26, "radius": 0.16, "acts": {}, "looks": {}, "glow": [0, 0, 0]}, open(os.path.join(OUT, NAME + ".body.json"), "w", encoding="utf-8"), indent=1)
    print("stone:", path, tris, "triangles", flush=True)


main()
