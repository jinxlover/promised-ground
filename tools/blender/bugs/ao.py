"""Blender: occlusion at every vertex of the fine surfaces, with the bug standing on the ground. Flesh is measured without the plates that can come off."""
import bpy, sys, os, json, numpy as np
work = sys.argv[sys.argv.index("--") + 1]; D = np.load(os.path.join(work, "ao_in.npz")); info = json.load(open(os.path.join(work, "ao_in.json"))); S = info["S"]
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = "CYCLES"
sc.cycles.device = "CPU"; sc.cycles.samples = 32; sc.render.threads_mode = "FIXED"; sc.render.threads = 8; sc.world = bpy.data.worlds.new("w"); sc.world.light_settings.distance = .45 * S
def mesh(name, items):
    V, Fc, at, sl = [], [], 0, {}
    for n, out in items:
        P = D[n]; a, b = P.shape[:2]; i = np.arange(a * b).reshape(a, b) + at; q = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4)
        if out < 0: q = q[:, ::-1]
        V.append(P.reshape(-1, 3)); Fc.append(q); sl[n] = (at, a, b); at += a * b
    V, Fc = np.concatenate(V), np.concatenate(Fc); me = bpy.data.meshes.new(name); me.vertices.add(len(V)); me.vertices.foreach_set("co", V.astype(np.float32).ravel()); me.loops.add(Fc.size); me.loops.foreach_set("vertex_index", Fc.astype(np.int32).ravel())
    me.polygons.add(len(Fc)); me.polygons.foreach_set("loop_start", np.arange(0, Fc.size, 4, dtype=np.int32)); me.polygons.foreach_set("loop_total", np.full(len(Fc), 4, np.int32)); me.update(calc_edges=True); me.polygons.foreach_set("use_smooth", np.ones(len(Fc), bool))
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); m = bpy.data.materials.new(name); m.use_nodes = True; me.materials.append(m); ca = me.color_attributes.new("ao", "FLOAT_COLOR", "POINT"); me.color_attributes.active_color = ca; me.attributes.render_color_index = 0
    return o, sl
g = {}
for n, kind, shared, part, out in info["names"]:
    key = "copy" if shared else "flesh" if kind in ("flesh", "gore") and not part else "plates" if part.startswith("plate") else "rest"; g.setdefault(key, []).append((n, out))
ob = {k: mesh(k, v) for k, v in g.items()}; gm = bpy.data.meshes.new("g"); s = 20 * S; gm.from_pydata([(-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0)], [], [(0, 1, 2, 3)]); go = bpy.data.objects.new("g", gm); sc.collection.objects.link(go)
sc.render.bake.target = "VERTEX_COLORS"; res = {}
for k in ("flesh", "plates", "rest"):
    if k not in ob: continue
    o, sl = ob[k]
    if "plates" in ob: ob["plates"][0].hide_render = k == "flesh"
    for x in sc.objects: x.select_set(False)
    o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.bake(type="AO")
    c = np.zeros(len(o.data.vertices) * 4, np.float32); o.data.color_attributes["ao"].data.foreach_get("color", c); c = c.reshape(-1, 4)[:, 0]
    for n, (at, a, b) in sl.items(): res[n] = c[at:at + a * b].reshape(a, b)
    print("AO", k, len(c), float(c.mean()))
np.savez(os.path.join(work, "ao_out.npz"), **res)
