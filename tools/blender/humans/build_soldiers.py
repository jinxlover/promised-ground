"""The colony's soldiers (docs/BODIES.md), after art/concept/73_infantry.jpg and docs/design/ARMS_AND_ARMOUR.md, on the shipped skeleton.

    blender -b --factory-startup --disable-autoexec --python tools/blender/humans/build_soldiers.py -- [--models a,b] [--no-bake] [--size 2048] [--out DIR]

soldier_rifle, soldier_gunner, soldier_flame, soldier_sergeant: one suit, one working object each. suit.py is the shapes, suit_paint.py the
textures and the paint masks, this file the levels of detail and the export. All processor work, a few minutes a kind.
The face is the CC0 base body the shipped soldier was made from (assets/CREDITS.md). Clips come from make_clips.py. Colours are data/paint/schemes.json.
"""
import copy, math, os, struct, sys
import bpy, bmesh, numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
import common, export_body as E  # noqa: E402
import build_soldier_1944 as S  # noqa: E402
import suit, suit_paint  # noqa: E402
from suit import decimate, set_weights, weld  # noqa: E402
V = Vector; OUT = r"E:\Dirtside-data\out\soldier"; BUDGET = (8000, 1800, 250)
BASE = r"E:\Dirtside-data\downloads\human-base\unpacked\human-base-meshes-bundle-v1.4.1\human_base_meshes_bundle.blend"
G2B = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))  # game (Y up) to Blender (Z up)

# LOD1: what is kept, and about how many triangles of it.
MIDDLE = {"jacket": 300, "trousers": 110, "boots": 110, "hands": 110, "face": 90, "coat": 190, "helmet": 100, "browband": 14, "chestL": 34, "chestR": 34, "band1": 36, "band2": 28, "back": 48, "collar": 28, "shoulderL": 40, "shoulderR": 40, "stripL": 14, "stripR": 14,
          "kneeLeft": 24, "kneeRight": 24, "shinLeft": 26, "shinRight": 26, "belly": 28, "pouches": 44, "bag": 12, "roll": 30, "drum": 50, "flask": 44, "apron": 46, "visor": 24, "board": 12, "staff": 8, "cleaver": 10, "gun": 120, "stock": 56, "sleeve": 22, "bayonet": 10, "gunbelt": 60, "extra0": 12, "extra1": 12, "bracer": 14, "belt": 24, "strap1": 12, "strap-1": 12,
          "mitts": 190, "cuffL": 64, "cuffR": 64, "wristL": 60, "wristR": 60, "padLeft": 62, "padRight": 62, "markF": 30, "markB": 30, "flaps": 20, "chestpad": 20, "ring": 40, "thighLeft": 60, "thighRight": 60,  # v0.3.10: the hangar crew, the flyers
          "smock": 300, "cap": 140, "tool": 30, "toolstraps": 12,
          "bars": 24, "comb": 12, "binos": 40, "binostrap": 16, "mapcase": 12, "holster": 12}  # v0.1.2 humans: the officer  # Build 4: the worker


def join(objs, name, root):
    cs = []
    for o in objs:
        c = o.copy(); c.data = o.data.copy(); root.objects.link(c); cs.append(c)
    bpy.ops.object.select_all(action="DESELECT")
    for c in cs:
        c.hide_viewport = False; c.select_set(True)
    bpy.context.view_layer.objects.active = cs[0]
    if len(cs) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name; return o


def sewn_flat(P, cloth, patches, root, tris):
    """v0.3.10, the middle level: a cloth and the patches sewn on it (suit_crew.sewn) thinned as ONE sheet, the patch's border kept as a line of it. Two sheets 6 mm apart, thinned each for itself, cross."""
    cs = []
    for k, n in enumerate([cloth] + patches):
        c = P[n].copy(); c.data = P[n].data.copy(); root.objects.link(c); cs.append(c); a = c.data.attributes.new("patch", "INT", "FACE")
        for x in a.data: x.value = k
        if k:
            bm = bmesh.new(); bm.from_mesh(c.data); flat, rim = bm.verts.layers.float_vector["flat"], bm.verts.layers.int["rim"]; bmesh.ops.delete(bm, geom=[v for v in bm.verts if v[rim]], context="VERTS")
            for v in bm.verts: v.co = v[flat]
            bm.to_mesh(c.data); bm.free()
    o = join(cs, cloth + ".sewn", root)
    for c in cs: bpy.data.objects.remove(c)
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-4); at = bm.faces.layers.int["patch"]
    border = lambda: [e for e in bm.edges if len({f[at] for f in e.link_faces}) > 1]; line = {}
    for e in border():
        for v in e.verts: line.setdefault(v, []).append(e.other_vert(v))
    assert line and all(len(q) == 2 for q in line.values()), (cloth, "the patch's border is not closed"); seen, to = set(), {}
    for v in line:
        if v in seen: continue
        ring, last = [v], None; seen.add(v)
        while True:
            q = next((x for x in line[ring[-1]] if x not in seen), None)
            if q is None: break
            ring.append(q); seen.add(q)
        n = len(ring); turn = [(ring[k].co - ring[k - 3].co).angle(ring[(k + 3) % n].co - ring[k].co) for k in range(n)]; keep = []
        for k in sorted(range(n), key=lambda k: -turn[k]):  # the corners first, then points between them
            if turn[k] > .45 and all((ring[k].co - ring[i].co).length > .035 for i in keep): keep.append(k)
        for k in range(n):
            if all((ring[k].co - ring[i].co).length > .065 for i in keep): keep.append(k)
        run = lambda a, b: min(sum((ring[(a + i) % n].co - ring[(a + i + 1) % n].co).length for i in range((b - a) % n)), sum((ring[(b + i) % n].co - ring[(b + i + 1) % n].co).length for i in range((a - b) % n)))
        for k in range(n):
            if k not in keep: to[ring[k]] = ring[min(keep, key=lambda i: run(k, i))]
    held = [v for v in line if v not in to]
    for v in bm.verts:  # points that lie close by the line go into it, or its straight stretches would fold over them
        if v not in line:
            b = min(held, key=lambda h: (h.co - v.co).length_squared)
            if (b.co - v.co).length < .012: to[v] = b
    bm.normal_update(); out = KDTree(len(bm.verts)); no = [v.normal.copy() for v in bm.verts]
    for k, v in enumerate(bm.verts): out.insert(v.co, k)
    out.balance(); bmesh.ops.weld_verts(bm, targetmap=to); bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges); twice = {}; line = {v for e in border() for v in e.verts}
    for f in bm.faces: twice.setdefault(frozenset(f.verts), []).append(f)
    bmesh.ops.delete(bm, geom=[f for q in twice.values() for f in q[1:]], context="FACES"); folded = []
    for _ in range(40):  # where the straightened line has gone past a point of the cloth, the point moves back to its own side
        bm.normal_update(); folded = [f for f in bm.faces if any(e.other_vert(v) in line for v in f.verts for e in v.link_edges) and f.normal.dot(no[out.find(f.calc_center_median())[1]]) < .3]; loose = {v for f in folded for v in f.verts if v not in line and not v.is_boundary}
        if not loose: break
        for v in loose: v.co = v.co.lerp(sum((e.other_vert(v).co for e in v.link_edges), V((0, 0, 0))) / len(v.link_edges), .6)
    bm.verts.index_update(); S.log(cloth, "faces folded over:", len(folded)); hold = {v.index for e in border() for v in e.verts}
    bm.to_mesh(o.data); bm.free(); g = o.vertex_groups.new(name="free"); g.add([v.index for v in o.data.vertices if v.index not in hold], 1.0, "REPLACE"); n = common.triangle_count(o)
    if n > tris:
        m = o.modifiers.new("d", "DECIMATE"); m.vertex_group = "free"; m.vertex_group_factor = 1.0; m.ratio = tris / n; m.use_collapse_triangulate = True; bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.modifier_apply(modifier="d")
    o.vertex_groups.remove(o.vertex_groups["free"]); S.log(cloth, "with", patches, n, "->", common.triangle_count(o), "border", len(hold)); return o


def fewer(o):
    """v0.3.10, the middle level of the short coat's skirt: every second column, four rows. Thinned freely, its long triangles lie across both thighs and tear when he bends."""
    bm = bmesh.new(); bm.from_mesh(o.data); at = bm.verts.layers.int["knit"]; rows = max((v[at] - 1) // 100 for v in bm.verts); to = {0: 0, 1: 0, rows - 1: rows}; here = {}
    for v in bm.verts: here.setdefault(v[at], v)
    target = {}
    for v in bm.verts:
        q, k = divmod(v[at] - 1, 100); t = here[1 + to.get(q, q) * 100 + k // 2 * 2]
        if t is not v: target[v] = t
    bmesh.ops.weld_verts(bm, targetmap=target); bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges); bm.to_mesh(o.data); bm.free(); return o


def fewer_pad(o):
    """The middle level of a knee pad: the rows over the knee's bend all stay, or its long triangles cut straight through the bent knee; every other column goes, and the underside."""
    bm = bmesh.new(); bm.from_mesh(o.data); at = bm.verts.layers.int["cell"]; cell = {v: (v[at] // 10000, v[at] // 100 % 100, v[at] % 100) for v in bm.verts}; here = {c: v for v, c in cell.items()}; row, col = {1: 0, 6: 7}, {1: 0, 4: 5}
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(cell[v][0] > 1 for v in f.verts)], context="FACES_ONLY"); target = {}
    for v, (q, i, k) in cell.items():  # 0 top, 1 its chamfer (into the top), 2 the edge on the cloth, 3 underside
        t = here.get((0 if q == 1 else q, row.get(i, i), col.get(k, k)))
        if v.is_valid and t is not None and t is not v and q < 3: target[v] = t
    bmesh.ops.weld_verts(bm, targetmap=target); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges); bm.to_mesh(o.data); bm.free(); return o


def middle(P, order, root):
    """LOD1's pieces."""
    few = []; sewn = {}; pads = [k for k in ("padLeft", "padRight") if k in P]
    for n in order:
        if P[n].get("sewn_on"): sewn.setdefault(P[n]["sewn_on"], []).append(n)
    for n in order:
        if n in sewn: few.append(sewn_flat(P, n, sewn[n], root, int(.78 * (MIDDLE[n] + sum(MIDDLE[k] for k in sewn[n]))))); continue
        if n in MIDDLE and not P[n].get("sewn_on"):
            c = P[n].copy(); c.data = P[n].data.copy(); root.objects.link(c)
            if "knit" in c.data.attributes: few.append(fewer(c)); continue
            if "under" in c.data.attributes:  # the coat's strip inside the smock's edges lies deeper here: thinned, two sheets 12 mm apart would cross
                for v, a, no in zip(c.data.vertices, c.data.attributes["under"].data, [q.vector.copy() for q in c.data.vertex_normals]): v.co -= no * min(a.value, .014)
            if pads and n == "trousers":  # the knee lies deeper under its pad, for the same reason
                tree = S.bvh_of([P[k] for k in pads], skip_arms=False)
                for v, no in zip(c.data.vertices, [q.vector.copy() for q in c.data.vertex_normals]): v.co -= no * .016 * (tree.find_nearest(v.co)[3] < .018)
            if n in pads: few.append(fewer_pad(c)); continue
            own = ({"belt": 72, "jacket": 245, "trousers": 140, "cap": 116, "mitts": 180} if pads else {"strap1": 56, "strap-1": 56, "browband": 36, "chestpad": 44, "belt": 72, "face": 140} if "flaps" in P else {}).get(n)  # v0.3.10: the hangar man's belt lies close on a pale smock; the flyer has no plates, so there is room for his harness
            if own and n.startswith("strap"):
                for v, no in zip(c.data.vertices, [q.vector.copy() for q in c.data.vertex_normals]): v.co += no * .004
            if n in ("chestpad", "ring") and "flaps" in P:
                for v in c.data.vertices: v.co.x += .006  # clear of the straps
            weld(c, .0015 if own and n in ("strap1", "strap-1", "browband", "chestpad") else .006 if n not in ("face", "hands") else .003); few.append(decimate(c, own or MIDDLE[n]))
    return few


def far_body(P, root):
    """LOD2: a few hulls that keep the outline and the paint: square helmet, white band and chest, two shoulders, coat, arms, legs, gun,
    the job's object. Each wears one texel of the part it stands for, so it also keeps that part's paint zone."""
    objs = []; src = S.WeightSource([P["jacket"], P["trousers"], P["boots"]])

    def texel(key):
        me = P[key].data; uv = me.uv_layers.active.data

        def size(p):
            q = [uv[l].uv for l in p.loop_indices]; return abs(sum(q[i - 1].x * q[i].y - q[i].x * q[i - 1].y for i in range(len(q))))
        p = max(me.polygons, key=size); return sum((V(uv[l].uv) for l in p.loop_indices), V((0, 0))) / len(p.loop_indices)

    def plates(bm, marks):
        """v0.3.10: the hangar man's square, the thing he is seen by, is a flat side of the body's own hull, so nothing can cover a corner of it. Returns the corners of each."""
        out = []
        for key, sign in marks:
            z0, z1, w = 1.135, 1.405, .132; zc = (z0 + z1) / 2; lie = lambda b: max(v.co.x * sign - b * (v.co.z - zc) for v in bm.verts); b = min((k * .02 for k in range(-25, 26)), key=lie); a = lie(b) + .006; out.append((key, [V((sign * (a + b * (z - zc)), y, z)) for y in (-w, w) for z in (z0, z1)]))
        bmesh.ops.delete(bm, geom=bm.edges[:] + bm.faces[:], context="EDGES_FACES")  # the old sides would stay inside, and come through the new ones when he moves
        for _, q in out:
            for p in q: bm.verts.new(p)
        r = bmesh.ops.convex_hull(bm, input=bm.verts[:]); bmesh.ops.delete(bm, geom=[g for g in r["geom_interior"] if isinstance(g, bmesh.types.BMVert)], context="VERTS"); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); return out

    def hull(name, pts, tris, w, like, marks=()):
        bm = bmesh.new()
        for p in pts:
            bm.verts.new(p)
        r = bmesh.ops.convex_hull(bm, input=bm.verts); bmesh.ops.delete(bm, geom=[g for g in r["geom_interior"] if isinstance(g, bmesh.types.BMVert)], context="VERTS"); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new(name, me); root.objects.link(o); me.materials.append(common.own_material(S.SET)); decimate(o, tris); on = []
        if marks: bm = bmesh.new(); bm.from_mesh(me); on = plates(bm, marks); bm.to_mesh(me); bm.free()
        set_weights(o, [w(v.co) for v in o.data.vertices]); body = texel(like); uvl = o.data.uv_layers.new(name="UVMap")
        for p in o.data.polygons:
            p.use_smooth = False; c = next((texel(k) for k, q in on if all(min((me.vertices[i].co - x).length for x in q) < 1e-4 for i in p.vertices)), body)
            for n, l in enumerate(p.loop_indices):
                uvl.data[l].uv = c + V(((.0008, 0), (0, .0008), (-.0008, 0), (0, -.0008))[n % 4])
        objs.append(o)

    def like(key):
        obj = P[key]; ws = S.group_weights(obj); return lambda p: ws[min(range(len(ws)), key=lambda i: (obj.data.vertices[i].co - p).length_squared)]

    def verts(*keys):
        return [V(v.co) for k in keys if k in P for v in P[k].data.vertices]

    def one(bone):
        return lambda p: {bone: 1.0}

    def torso(p):
        return src.sample(p, True, 4)
    arm = [any(x in S.ARM_BONES and y > .4 for x, y in w.items()) for w in S.group_weights(P["jacket"])]
    if "helmet" in P:
        hull("far.helmet", [v for v in verts("helmet") if v.z > 1.60], 28, one("Head"), "helmet"); hull("far.band", verts("browband"), 12, one("Head"), "browband")
    else:  # the worker's round knit cap: his head is the first thing that tells him from a soldier
        hull("far.cap", verts("cap"), 24, one("Head"), "cap")
    hull("far.face", [v for v in verts("face") if v.x > .05 and 1.53 < v.z < 1.70], 8, one("Head"), "face")
    hull("far.torso", [V(v.co) for v, a in zip(P["jacket"].data.vertices, arm) if not a and v.co.z < 1.50] + verts("band1", "back", "smock"), 26, torso, "band1" if "band1" in P else "smock" if "smock" in P else "jacket", [(k, s) for k, s in (("markF", 1), ("markB", -1)) if k in P])
    if "chestL" in P:
        hull("far.chest", verts("chestL", "chestR"), 14, torso, "chestL")
    short = min(v.z for v in verts("coat")) > .70  # v0.3.10: a coat cut off at the hip is one skirt, and hides no thighs
    if short: hull("far.coat", verts("coat"), 24, like("coat"), "coat"); hull("far.neck", [v for v in verts("scarf", "collar")], 10, torso, "collar" if "collar" in P else "scarf")
    else: hull("far.coatL", [v for v in verts("coat") if v.y > -.01], 14, like("coat"), "coat"); hull("far.coatR", [v for v in verts("coat") if v.y < .01], 14, like("coat"), "coat")
    for k in ("shoulderL", "shoulderR"):
        if k in P: hull("far." + k, verts(k), 10, like(k), k)
    job = [k for k in ("drum", "flask", "roll", "tool", "mapcase") if k in P]  # v0.3.10: a flyer has none
    if job: hull("far.job", verts(job[0]), 14, like(job[0]), job[0])
    if "gun" in P:  # the worker has none
        hull("far.gun", verts("gun", "sleeve"), 14, one("Rifle"), "gun"); hull("far.stock", verts("stock"), 6, one("Rifle"), "stock")
    for k, n in (("board", 8), ("apron", 10)):
        if k in P:
            hull("far." + k, verts(k), n, like(k), k)
    J = {"s": (-.006, .166, 1.407), "e": (0, .309, 1.145), "h": (.085, .41, .88), "k": (.0, .125, .60), "f": (-.067, .181, .02)}
    for s, side in ((1, "Left"), (-1, "Right")):
        for a, b, ra, rb, bone, lk in (("s", "e", .075, .062, "Arm", "jacket"), ("e", "h", *((.078, .060) if "cuffL" in P else (.064, .046)), "ForeArm", "cuff" + side[0] if "cuffL" in P else "jacket"), ("k", "f", .095, .075, "Leg", "shin" + side if "shin" + side in P else "trousers")):
            A, B = (V((J[n][0], J[n][1] * s, J[n][2])) for n in (a, b)); d = (B - A).normalized(); u = d.cross(V((1, 0, 0))).normalized(); q = d.cross(u)
            pts = [c + (u * math.cos(t) + q * math.sin(t)) * r for c, r in ((A, ra), (B, rb)) for t in (0, 2.1, 4.2)] + ([B + V((.16, .02 * s, .005)), B + V((.16, -.03 * s, .005))] if bone == "Leg" else [])
            hull(f"far.{side}{bone}", pts, 10, lambda p, n=side + bone, sd=side: {n: 1.0} if p.z < .50 or "Leg" not in n else {sd + "UpLeg": 1.0}, lk)
        if short:
            hull(f"far.{side}UpLeg", [V((x, y * s, z)) for x, y, z in ((.08, .02, .87), (-.10, .02, .87), (.07, .15, .87), (-.09, .15, .87), (.09, .055, .57), (-.08, .055, .57), (.09, .19, .57), (-.08, .19, .57))], 10, one(side + "UpLeg"), "trousers")
    o = join(objs, "LOD2", root)
    for x in objs:
        bpy.data.objects.remove(x)
    return o


def export(lods, arm, model):
    """All levels in one file that carries the shipped skeleton byte for byte, so the library's clips play."""
    for o in lods:
        for x in list(o.data.color_attributes):
            o.data.color_attributes.remove(x)
        c = o.data.color_attributes.new("Col", "FLOAT_COLOR", "CORNER"); o.data.color_attributes.active_color = c
        c.data.foreach_set("color", np.tile(np.array([0, 0, 1, 1], np.float32), len(o.data.loops)))  # dirt, cavity and wear are in the maps
        o.data.validate(); common.triangulate_ngons(o); bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.vertex_group_limit_total(limit=4); bpy.ops.object.vertex_group_normalize_all(lock_active=False); o.parent = arm; o.modifiers.new("Armature", "ARMATURE").object = arm
    raw = os.path.join(common.WORK, model + ".raw.glb"); os.makedirs(common.WORK, exist_ok=True); bpy.ops.object.select_all(action="DESELECT"); arm.select_set(True)
    for o in lods:
        o.select_set(True)
    bpy.context.view_layer.objects.active = lods[0]
    bpy.ops.export_scene.gltf(filepath=raw, export_format="GLB", use_selection=True, export_apply=False, export_yup=True, export_normals=True, export_texcoords=True, export_tangents=True, export_materials="EXPORT", export_image_format="NONE",
                              export_vertex_color="ACTIVE", export_all_vertex_colors=False, export_animations=False, export_skins=True, export_def_bones=False, export_rest_position_armature=True, export_influence_nb=4,
                              export_morph=False, export_cameras=False, export_lights=False, export_extras=False)
    bj, bb = E.read_glb(raw); sj, sb = E.read_glb(E.SHIPPED); ref, got = E.skin_facts(sj, sb), E.skin_facts(bj, bb); remap = [ref["names"].index(n) for n in got["names"]]; binary = bytearray(bb); done, keep, meshes = set(), [], []
    for lod in lods:
        node = next(n for n in bj["nodes"] if n.get("name") == lod.name and "mesh" in n); mesh = copy.deepcopy(bj["meshes"][node["mesh"]]); mesh["name"] = lod.name; meshes.append(mesh)
        for p in mesh["primitives"]:
            acc = p["attributes"]["JOINTS_0"]
            if acc not in done:
                done.add(acc); a, off, stride, fmt, size, n = E._view_span(bj, acc); st = struct.Struct("<" + fmt * n)
                for k in range(a["count"]):
                    st.pack_into(binary, off + k * stride, *[remap[v] for v in st.unpack_from(binary, off + k * stride)])
            keep += [x for x in dict.fromkeys(list(p["attributes"].values()) + [p["indices"]]) if x not in keep]
    acc, views, nb = E._compact(bj, bytes(binary), keep); index = {o: i for i, o in enumerate(keep)}
    for mesh in meshes:
        for p in mesh["primitives"]:
            p["attributes"] = {k: index[v] for k, v in p["attributes"].items()}; p["indices"] = index[p["indices"]]; p.pop("targets", None)
    s_i = sj["skins"][0]["inverseBindMatrices"]; a, off, stride, fmt, size, n = E._view_span(sj, s_i); nb += b"\0" * (-len(nb) % 4); ib = sb[off:off + a["count"] * size * n]; views.append({"buffer": 0, "byteOffset": len(nb), "byteLength": len(ib)}); nb += ib
    ia = {k: v for k, v in sj["accessors"][s_i].items() if k not in ("bufferView", "byteOffset")}; ia["bufferView"] = len(views) - 1; acc.append(ia)
    nodes = copy.deepcopy(sj["nodes"]); mi = next(i for i, x in enumerate(nodes) if "mesh" in x); nodes[mi]["mesh"] = 0; scenes = copy.deepcopy(sj["scenes"]); parent = next((x for x in nodes if mi in x.get("children", [])), None); kids = parent["children"] if parent else scenes[0]["nodes"]
    for k in range(1, len(meshes)):
        nodes.append({"name": lods[k].name, "mesh": k, "skin": 0}); kids.append(len(nodes) - 1)
    out = {"asset": {"version": "2.0", "generator": "Dirtside build_soldiers.py"}, "scene": 0, "scenes": scenes, "nodes": nodes, "meshes": meshes, "materials": bj["materials"], "skins": [dict(copy.deepcopy(sj["skins"][0]), inverseBindMatrices=len(acc) - 1)],
           "accessors": acc, "bufferViews": views, "buffers": [{"byteLength": len(nb)}]}
    path = os.path.join(common.MODELS, model + ".glb"); E.write_glb(path, out, nb); S.log(path, [common.triangle_count(o) for o in lods])


def base_head(coll):
    """The face and neck of the CC0 base body, which the shipped soldier's shape came from: it fits to the last digit."""
    with bpy.data.libraries.load(BASE, link=False) as (_, z):
        z.objects = ["GEO-body_male_realistic"]
    o = z.objects[0]; co = [V((-v.co.y, v.co.x, v.co.z)) * 1.05 for v in o.data.vertices]; me = bpy.data.meshes.new("head")
    me.from_pydata(co, [], [tuple(p.vertices) for p in o.data.polygons if all(co[i].z > 1.47 and abs(co[i].y) < (.10 if co[i].z < 1.56 else .13) and co[i].z < 1.735 for i in p.vertices) and not all(1.56 < co[i].z < 1.606 and abs(co[i].y) < .030 and 0 < co[i].x < .137 for i in p.vertices)]); bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bm.to_mesh(me); bm.free()
    head = bpy.data.objects.new("head", me); coll.objects.link(head); bpy.data.objects.remove(o); share = [min(1, max(0, (v.co.z - 1.47) / .09)) for v in me.vertices]; S.set_weights(head, [{"Head": s, "Neck": 1 - s} if s < 1 else {"Head": 1.0} for s in share]); return head


def main():
    args = common.script_args(); get = lambda f, d: args[args.index(f) + 1] if f in args else d; S.watchdog(1150); models = get("--models", "soldier_rifle,soldier_gunner").split(","); size = int(get("--size", "2048")); out = get("--out", OUT); os.makedirs(out, exist_ok=True)
    arm, shell = S.import_shell(); root = bpy.context.scene.collection; pr = bpy.data.collections.new("shell_layers"); root.children.link(pr); shell_parts = {S.KEEP[m]: S.extract(shell, {m}, f"shell.{S.KEEP[m]}", pr) for m in S.KEEP}; src = S.WeightSource(list(shell_parts.values())); head = base_head(pr)
    js, b = E.read_glb(E.SHIPPED); f = E.skin_facts(js, b); gunmat = G2B @ Matrix(np.linalg.inv(np.array(f["ibm"][f["names"].index("Rifle")]).reshape(4, 4).T).tolist()); finals = {}
    for o in list(shell_parts.values()) + [head]:
        o.hide_render = True
    for model in models:
        P = suit.build(model, shell_parts, head, src, root, gunmat); order = sorted(P); parts = [P[n] for n in order]
        for o in parts:
            o.data.materials.clear(); o.data.materials.append(common.own_material(S.SET))
            for c in list(o.data.color_attributes):
                o.data.color_attributes.remove(c)
        S.log({n: common.triangle_count(P[n]) for n in order}, sum(common.triangle_count(o) for o in parts)); common.unwrap_own(parts, margin_px=8, size=size)
        for n, k in (("face", 2.0), ("eyes", 4.0), ("sleeve", 1.5)):  # what one looks at gets more of the map
            if n not in P: continue
            d = P[n].data.uv_layers.active.data; a = np.zeros(len(d) * 2, np.float32); d.foreach_get("uv", a); d.foreach_set("uv", a * k)
        S.repack(parts, [P[n] for n in order if n.endswith("in") or n.startswith("sole")], .3); lod0 = join(parts, "LOD0", root); common.texel_density([lod0], model, size=size)
        if common.triangle_count(lod0) > BUDGET[0]: raise RuntimeError(f"{model}: {common.triangle_count(lod0)} triangles, budget {BUDGET[0]}")  # v0.3.10: before its maps are painted over, or they fit the old file no more
        if "--no-bake" not in args:
            mats, tmp = [], []
            for n in order:
                c = P[n].copy(); c.data = P[n].data.copy(); c.data.materials.clear(); m = suit_paint.material(n, P[n]["look"], suit.RIVETS.get(n), model); c.data.materials.append(m); mats.append(m); root.objects.link(c); tmp.append(c)
            bo = join(tmp, "bake", root)
            for x in tmp:
                bpy.data.objects.remove(x)
            for o in bpy.data.objects:
                o.hide_render = o is not bo
            suit_paint.bake(bo, mats, model, size); bpy.data.objects.remove(bo)
        few = middle(P, order, root)
        lod1 = join(few, "LOD1", root); want = 1780
        for x in few:
            bpy.data.objects.remove(x)
        while common.triangle_count(lod1) > 1795 and want > 300:
            decimate(lod1, want); want -= 60
        lods = [lod0, lod1, far_body(P, root)]; S.log(model, [common.triangle_count(o) for o in lods])
        for o in P.values():
            o.hide_render = True
        for o, most in zip(lods, BUDGET):
            for x in [a.name for a in o.data.attributes if a.name in ("loc", "round", "flat", "rim", "patch", "knit", "cell", "under")]:
                o.data.attributes.remove(o.data.attributes[x])
            if common.triangle_count(o) > most:
                raise RuntimeError(f"{model} {o.name}: {common.triangle_count(o)} triangles, budget {most}")
        export(lods, arm, model); finals[model] = lods
        for i, o in enumerate(lods):
            o.name = f"{model}.{i}"
    if "--no-review" in args:
        sys.stdout.flush(); os._exit(0)
    arm.hide_render = shell.hide_render = True; suit_paint.review(arm, finals, out, ["rest", "pilot@0.2", "gun_seat@0.2", "door_gun@0.2", "door_gun_low@0.2", "idle@0.2"] if "soldier_flyer" in finals else ["rest", "bomb_hang@0.1", "bomb_hang@0.5", "trolley_push@0.2", "winch@0.1", "winch@0.6", "work@0.3"] if "worker_hangar" in finals else ["rest", "dig@0.0", "dig@0.2", "dig@0.6", "run@0.3", "idle@0.2", "cover@0.5", "die@1.0"] if "worker" in finals else ["rest", "aim@0.3", "run@0.3", "idle@0.2", "cover@0.5", "die@1.0"]); sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
