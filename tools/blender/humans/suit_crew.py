"""v0.3.10: the dress of the air and hangar crews (suit.py jobs "flyer" and "hangar"). Register: GAME_BIBLE 8.58, "The men".

soldier_flyer   pilot, gunner, door gunner: no plate. The soldier's box helmet in thin iron over a leather curtain from ear to ear, the quilted coat cut off at the hip, its collar turned up, a broad harness
                with an iron ring on the chest (it hooks the door gunner to his rail), the orange shoulder as a cloth patch on his left.
worker_hangar   the labourer with the hangar's things on: sacking mitts to the elbow, quilted pads strapped on his knees, a big square in the army's accent sewn on the smock, front and back; the smock tucked up to the hip, out of the way of his knees.

Blender space as in suit.py: x forward, y to his left, z up.
"""
import math
import bpy, bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

import common, build_soldier_1944 as S
V = Vector; deg = math.radians


def rays_out(bvh, c, d, most=.16):
    """How far from a point inside a limb its cloth is, that way."""
    h = bvh.ray_cast(V(c), V(d).normalized(), most); return h[3] if h[0] else None


def quilt_flat(obj, y0, pitch):
    """Diamond stitching for a pad that faces ahead (suit_paint's quilt reads the two attributes)."""
    me = obj.data
    for n in ("loc", "round"): me.attributes.new(n, "FLOAT_VECTOR", "CORNER")
    a, c = me.attributes["loc"], me.attributes["round"]
    for l in me.loops:
        p = me.vertices[l.vertex_index].co; t = 2 * math.pi * max(-.49, min(.49, (p.y - y0) / (pitch * 5))); a.data[l.index].vector = (math.cos(t), math.sin(t), p.z); c.data[l.index].vector = (5, pitch, 0)


def S_(a, b, x): x = max(0, min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x)


def rise(ahead, z_hem):
    """How much higher the short coat's hem is, by how far ahead of him that side lies (1 in front, -1 behind)."""
    return (.907 - z_hem) * S_(.15, .95, ahead)


def no_scraps(jacket):
    """The shipped coat carries two loose ends of an old chinstrap, which hang under the ears of a man without cheek plates."""
    S.delete_faces(jacket, lambda c, dom, zs: min(zs) > 1.545); S.finish(jacket)


def with_hips(w, z):
    """At the belt the men's layers go a third with the thighs: a bent man's belt then climbs to a peak on his spine and sinks at his sides. Here that share goes to the hips, from a little below the belt up."""
    f = S_(.88, .965, z); m = {k: x * (1 - f if "UpLeg" in k else 1) for k, x in w.items()}; m["Hips"] = m.get("Hips", 0) + sum(w.values()) - sum(m.values()); return m


def steady(src, jacket):
    """The weights everything at these men's waists is hung by, and their jacket's own, with_hips."""
    out = object.__new__(S.WeightSource); out.items = [(c, with_hips(w, c.z) if max(w, key=w.get) not in S.ARM_BONES else w) for c, w in src.items]; out.torso = [(c, with_hips(w, c.z)) for c, w in src.torso]; out.kd_all, out.kd_torso = src.kd_all, src.kd_torso
    S.set_weights(jacket, [w if max(w, key=w.get) in S.ARM_BONES else with_hips(w, v.co.z) for v, w in zip(jacket.data.vertices, S.group_weights(jacket))]); return out


def on_cloth(cloth):
    """Weights for a thing sewn on a cloth: those of the very spot of the triangle under each point, so it keeps to the cloth's own flat facets when that bends."""
    vs = [v.co.copy() for v in cloth.data.vertices]; ws = S.group_weights(cloth); tri = [tuple(p.vertices[i] for i in (0, k, k + 1)) for p in cloth.data.polygons for k in range(1, len(p.vertices) - 1)]; tree = BVHTree.FromPolygons(vs, tri)

    def give(o):
        out = []
        for v in o.data.vertices:
            at, _, i, _ = tree.find_nearest(v.co); t = tri[i]; a, b, c = (vs[k] for k in t); n = (b - a).cross(c - a); k = n.length_squared or 1; u = [max(0, n.dot((c - b).cross(at - b)) / k), max(0, n.dot((a - c).cross(at - c)) / k), max(0, n.dot((b - a).cross(at - a)) / k)]; m = {}
            for q, x in zip(t, u):
                for name, y in ws[q].items(): m[name] = m.get(name, 0) + x * y
            out.append(m)
        S.set_weights(o, out)
    return give


def closed_coat(U, coll, name, bvh, z_top, z_hem):
    """The coat below the belt, cut off at the hip and higher in front, so it doesn't lie in his lap: one closed skirt, a little wider at its hem, the left front lapped over the right."""
    n, mat = 40, common.own_material(S.SET); o, i = common.MeshBuilder(), common.MeshBuilder(); zs = [z_top + .022, z_top - .02, z_top - .02 - (z_top - z_hem - .032) * .36, z_top - .02 - (z_top - z_hem - .032) * .70, z_hem + .012, z_hem]; top = S.smooth_circular([r or .15 for r in S.ring_profile(bvh, z_top, n)], 2); O, I = [], []; prev = None
    for q, z in enumerate(zs):
        body = S.ring_profile(bvh, z, n); r = S.smooth_circular([max(top[k] + .012 + .20 * (z_top - z), (body[k] or 0) + .014) for k in range(n)], 2); r = [max(a, (b or 0) + .012) for a, b in zip(r, body)]; r = [max(a, b) for a, b in zip(r, prev)] if prev else r; prev = r; ro, ri = [], []
        for k in range(n):
            a = 2 * math.pi * k / n; d = V((math.cos(a), math.sin(a), 0)); rr = r[k] + (.007 if k in (0, 1, 2, n - 1) else 0) - (.005 if q == len(zs) - 1 else 0); up = rise(d.x, z_hem) * (zs[0] - z) / (zs[0] - z_hem); ro.append(o.vertex(d * rr + V((0, 0, z + up)), d, (0, 0))); ri.append(i.vertex(d * (rr - .013) + V((0, 0, z + up)), -d, (0, 0)))
        O.append(ro); I.append(ri)
    S.grid_faces(o, O, mat, flip=True); S.grid_faces(i, I, mat); S.grid_faces(o, [[o.vertex(V(o.verts[k]), (0, 0, -1), (0, 0)) for k in O[-1]], [o.vertex(V(i.verts[k]), (0, 0, -1), (0, 0)) for k in I[-1]]], mat, flip=True)
    out, lining = S.finish(S.new_obj(o, name + ".coat", coll)), S.finish(S.new_obj(i, name + ".coatin", coll)); kd = KDTree(len(zs) * n + n); places = []
    for q, b, R in [(q, o, O[q]) for q in range(len(zs))] + [(len(zs) - 1, i, I[-1])]:
        for k, v in enumerate(R): kd.insert(V(b.verts[v]), len(places)); places.append(1 + q * 100 + k)
    kd.balance(); a = out.data.attributes.new("knit", "INT", "POINT")  # for the middle level (build_soldiers.py, fewer): each point's row and column
    for v in out.data.vertices: a.data[v.index].value = places[kd.find(v.co)[1]]
    return out, lining


def thin_helmet(U, coll, name):
    """The same eight sides as the soldier's, in one thin sheet: no lip, no cheek plates; its rim is only rolled. Under it a leather curtain from ear to ear."""
    mat = common.own_material(S.SET); cx = .045; k0 = .965; low = [1.700, 1.700, 1.640, 1.628, 1.628, 1.640, 1.700, 1.700]

    def shell(b, k, dz, sign):
        def ring(z, s): return [b.vertex(V((cx + (x - cx) * s * k, y * s * k, low[i] if z is None else z + dz)), (0, 0, 1), (0, 0)) for i, (x, y) in enumerate(U.PLAN)]
        R = [ring(None, 1), ring(1.776, 1), ring(1.842, .68)]; S.grid_faces(b, R, mat, flip=sign < 0); b.face(R[-1] if sign > 0 else R[-1][::-1], mat)
    b, i, w = common.MeshBuilder(), common.MeshBuilder(), common.MeshBuilder(); shell(b, k0, 0, 1); shell(i, k0 - .045, -.006, -1)
    rim = [[b.vertex(V((cx + (x - cx) * k, y * k, low[j] + z)), (0, 0, -1), (0, 0)) for j, (x, y) in enumerate(U.PLAN)] for k, z in ((k0 - .045, 0), (k0 + .035, -.004), (k0 + .035, .008), (k0 - .002, .012))]; S.grid_faces(b, rim, mat)  # the rolled rim

    def grow(q, o): return cx + (q[0] - cx) * (k0 + o / .13), q[1] * (k0 + o / .13)
    short = [tuple(a + (c - a) * .45 for a, c in zip(U.PLAN[7], U.PLAN[6])), U.PLAN[7], U.PLAN[0], tuple(a + (c - a) * .45 for a, c in zip(U.PLAN[0], U.PLAN[1]))]
    U.bent(w, [[V((*grow(q, .001), z)) for q in short] for z in (1.726, 1.764)], .004, .0015)
    f = common.MeshBuilder(); way = [(.078, .098), (.050, .102), (.010, .104), (-.030, .100), (-.062, .070), (-.072, .030), (-.072, -.030), (-.062, -.070), (-.030, -.100), (.010, -.104), (.050, -.102), (.078, -.098)]  # the curtain: from ear to ear round the nape
    tall = [1.640, 1.574, 1.562, 1.556, 1.548, 1.545, 1.545, 1.548, 1.556, 1.562, 1.574, 1.640]; tuck = lambda z: 1 - max(0, 1.66 - z) * .95
    U.bent(f, [[V((.02 + (x - .02) * (tuck(z) if x < .02 else 1), y * tuck(z), z)) for (x, y), z in zip(way, [1.690 - (1.690 - t) * q for t in tall])] for q in (0, .35, .7, 1)], .007, .003, side=-1, back=True)
    return U.made(b, name + ".helmet", coll), U.made(i, name + ".helmetin", coll, flat=False), U.made(w, name + ".browband", coll), U.made(f, name + ".flaps", coll)


def hang_coat(P, src, z_hem):
    """The short coat's skirt: how it follows him; and what it hides of the jacket and the trousers, cut away."""
    bm = bmesh.new(); bm.from_mesh(P["jacket"].data); fs = [f for f in bm.faces if all(abs(v.co.y) < .26 for v in f.verts) and f.calc_center_median().z < 1.06]; dom = S.dominant(P["jacket"]); fs = [f for f in fs if not all(dom[v.index] in S.ARM_BONES for v in f.verts)]
    bmesh.ops.bisect_plane(bm, geom=fs + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts}), dist=1e-5, plane_co=(0, 0, .962), plane_no=(0, 0, -1), clear_outer=True); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bm.to_mesh(P["jacket"].data); bm.free(); S.finish(P["jacket"])
    legs = S.WeightSource([P["trousers"]])
    for o in (P["coat"], P["coatin"]):  # under the belt the skirt goes with the jacket's back; below that each point goes with the trousers right under it, so cloth and thigh move together however he bends
        mix = []
        for v in o.data.vertices:
            t = S_(.0, .060, .985 - v.co.z); m = {}
            for q, part in ((legs.sample(v.co, True), t), (src.sample(v.co, True), 1 - t)):
                n = sum(q.values())
                for k, x in q.items(): m[k] = m.get(k, 0) + x / n * part
            mix.append(with_hips(m, v.co.z))
        next_to = [[] for _ in mix]
        for e in o.data.edges: a, b = e.vertices; next_to[a].append(b); next_to[b].append(a)
        for _ in range(3):  # cloth, not skin: its folds are wide
            out = []
            for k, w in enumerate(mix):
                m = {}
                for q, f in [(w, .5)] + [(mix[i], .5 / len(next_to[k])) for i in next_to[k]]:
                    n = sum(q.values())
                    for b, x in q.items(): m[b] = m.get(b, 0) + x / n * f
                out.append(m)
            mix = out
        S.set_weights(o, mix)
    # The trousers under the skirt, seen by nobody, would come through it: only two fingers' breadth above the hem stays. Cut along the hem, not face by face.
    bm = bmesh.new(); bm.from_mesh(P["trousers"].data); over = {}
    for v in bm.verts: over[v] = v.co.z - (z_hem + rise(v.co.x / (math.hypot(v.co.x, v.co.y) + 1e-9), z_hem) + .045)
    cut = [e for e in bm.edges if over[e.verts[0]] * over[e.verts[1]] < 0 and min(abs(over[v]) for v in e.verts) > 1e-4]; at = {e: over[e.verts[0]] / (over[e.verts[0]] - over[e.verts[1]]) for e in cut}; new = []
    for e in cut: new.append(bmesh.utils.edge_split(e, e.verts[0], at[e])[1])
    fresh = set(new)
    for f in list(bm.faces):
        vs = [v for v in f.verts if v in fresh]
        if len(vs) == 2: bmesh.utils.face_split(f, vs[0], vs[1])
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if sum(0 if v in fresh else over[v] for v in f.verts) > 0], context="FACES"); bm.normal_update()
    for v, no in [(v, v.normal.copy()) for v in bm.verts if v.link_faces]: v.co -= no * .016 * S_(-.075, 0, 0 if v in fresh else over[v])  # drawn in a little there, clear of the skirt's folds
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bm.to_mesh(P["trousers"].data); bm.free(); S.finish(P["trousers"])


def flyer(U, coll, model, P, add, near, on, src, jacket, trousers, z_hem):
    """The harness: two broad straps over the shoulders, down the back to the belt, a leather plate on the chest with the ring on it, a loop round each thigh."""
    own = common.own_material(S.SET); j = U.ARM[1]; a = (j[1] - j[0]).normalized(); out = V((0, 1, 0)); out = (out - a * out.dot(a)).normalized(); x = V((1, 0, 0)); at = lambda u, w: j[0] + x * u + a * w  # his left shoulder: across, and down the arm
    edges = [(at(-.086, 0), x), (at(.086, 0), x), (at(0, -.052), a), (at(0, .112), a), (at(.086, .070), (x + a).normalized()), (at(-.086, .070), (a - x).normalized()), (at(.086, -.022), (x - a).normalized()), (at(-.086, -.022), (x + a).normalized())]
    mid = at(0, .03); add("shoulderL", "patch", sewn(coll, model + ".shoulderL", jacket, edges, lambda c: (c - j[0]).dot(out) > .02 and all((c - V(q)).dot(V(no)) * (mid - V(q)).dot(V(no)) > 0 for q, no in edges), .006, mid + out * .06, .13))  # the orange shoulder, in cloth
    js = S.bvh_of([jacket]); tb = S.bvh_of([trousers]); hang_coat(P, src, z_hem)
    for side in (1, -1):
        s = S.strap(f"{model}.strap{side}", coll, js, [(.19, .050 * side, 1.02), (.21, .052 * side, 1.16), (.21, .058 * side, 1.30), (.185, .078 * side, 1.410), (.125, .094 * side, 1.450), (.03, .100 * side, 1.505), (-.08, .098 * side, 1.47), (-.155, .080 * side, 1.40), (-.17, .050 * side, 1.27), (-.15, .040 * side, 1.13), (-.13, .060 * side, 1.02)], .060, thick=.008, offset=.006, step=.035)
        S.weights_nearest(s, src); add(f"strap{side}", "harness", s)
    front = S.bvh_of([jacket, P["strap1"], P["strap-1"]]); zc = 1.285; far = lambda y, z: max(U.ray_x(front, y + e, z) or 0 for e in (-.012, 0, .012))
    b = common.MeshBuilder(); U.bent(b, [[V((max(far(q, z) for q in (-.07, -.05, 0, .05, .07)) + .002 - 1.1 * y * y, y, z)) for y in (-w, -w * .5, 0, w * .5, w)] for z, w in ((zc - .060, .070), (zc - .045, .088), (zc, .094), (zc + .045, .088), (zc + .060, .070))], .008, .003); near("chestpad", "pouch", b)
    xr = max(far(y, zc) for y in (-.03, 0, .03)) + .011
    add("ring", "steel", U.lump(coll, model + ".ring", lambda g: (g.pipe([(xr + .007 + .0035 * math.cos(2 * math.pi * k / 18), .036 * math.sin(2 * math.pi * k / 18), zc - .012 + .036 * math.cos(2 * math.pi * k / 18)) for k in range(18)], .0065, S.SET, n=6, closed=True),
                                                                  g.box((xr - .004, -.020, zc + .010), (xr + .017, .020, zc + .040), S.SET)), src, anchor=(.1, 0, zc)))
    tv = [v.co.copy() for v in trousers.data.vertices]
    for side, name in ((1, "Left"), (-1, "Right")):
        rings, b = [], common.MeshBuilder(); at = []
        for z in (.716, .758):
            vs = [c for c in tv if abs(c.z - z) < .035 and c.y * side > .01]; at.append(V((sum(v.x for v in vs) / len(vs), sum(v.y for v in vs) / len(vs), 0)))
        for z, o, c in ((.716, -.003, at[0]), (.716, .015, at[0]), (.758, .015, at[1]), (.758, -.003, at[1])):
            row, last = [], .085
            for k in range(20):
                a = 2 * math.pi * k / 20; d = V((math.cos(a), math.sin(a), 0)); r = max([q for q in (rays_out(tb, (c.x, c.y, z + g), d) for g in (-.014, 0, .014)) if q] or [last]); last = r; row.append(b.vertex(V((c.x, c.y, z)) + d * (r + o), d, (0, 0)))
            rings.append(row)
        S.grid_faces(b, rings, own); near("thigh" + name, "harness", b)
    # The collar turned up: high at the nape, open and low under the chin. Cuffs of knitted wool hold the sleeves' ends.
    c, mat = common.MeshBuilder(), own; n = 24; rows = []
    for t, q in ((0, .108), (0, .124), (.5, .123), (.94, .131), (1, .127), (.94, .119), (.5, .111)):
        row = []
        for k in range(n):
            a = math.radians(20) + (2 * math.pi - math.radians(40)) * k / (n - 1); d = V((math.cos(a), math.sin(a), 0)); back = (1 - math.cos(a)) / 2; row.append(c.vertex(V((.020, 0, 1.440 + t * (.066 + .048 * back))) + V((d.x * q, d.y * q * .98, 0)), d, (0, 0)))
        rows.append(row)
    S.grid_faces(c, rows + rows[:1], mat, closed=False)
    for k in (0, n - 1): c.face([r_[k] for r_ in (rows if k else rows[::-1])], mat)
    near("collar", "coat", c, flat=False)
    for side, name in ((1, "Left"), (-1, "Right")): cuff(U, coll, model, P, add, near, src, side, name, [(.66, .005), (.69, .012), (.74, .012), (.80, .006), (.92, .005), (1.07, .005)], "knit", "wrist", limbs=(jacket, P["hands"]), bare=.76)


def mitts(U, coll, model, hands, src):
    """Sacking mitts: the hands grown and their fingers run together, so nothing of the hand is left to come through."""
    o = hands.copy(); o.data = hands.data.copy(); o.name = model + ".mitts"; coll.objects.link(o); kd = KDTree(len(hands.data.vertices)); ws = S.group_weights(hands)
    for k, v in enumerate(hands.data.vertices): kd.insert(v.co, k)
    kd.balance(); S.inflate(o, .0085, .0085); o.vertex_groups.clear(); bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = o; o.select_set(True)
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0005); bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0); bm.to_mesh(o.data); bm.free()
    m = o.modifiers.new("r", "REMESH"); m.mode, m.voxel_size, m.use_smooth_shade = "VOXEL", .0045, True; bpy.ops.object.modifier_apply(modifier="r"); m = o.modifiers.new("s", "SMOOTH"); m.iterations, m.factor = 4, .5; bpy.ops.object.modifier_apply(modifier="s")
    for a in list(o.data.attributes):
        if a.name == "sharp_face": o.data.attributes.remove(a)
    o.data.materials.clear(); o.data.materials.append(common.own_material(S.SET)); U.decimate(o, 660); out = []
    for v in o.data.vertices:
        acc = {}
        for _, k, d in kd.find_n(v.co, 4):
            f = 1 / (d + .004) ** 2
            for n, x in ws[k].items(): acc[n] = acc.get(n, 0) + f * x
        out.append(acc)
    S.set_weights(o, out); return S.finish(o)


def hangar(U, coll, model, P, add, near, on, src, jacket, smock, legs, z_hem):
    own = common.own_material(S.SET); hands = P.pop("hands"); follow = on_cloth(P["trousers"]); lv = {sd: [v.co.copy() for v in P["trousers"].data.vertices if v.co.y * sd > .01] for sd in (1, -1)}; round_at = lambda sd, z: [c for c in lv[sd] if abs(c.z - z) < .03]; hang_coat(P, src, z_hem); add("mitts", "sack", mitts(U, coll, model, hands, src)); hands.hide_render = hands.hide_viewport = True; bpy.data.objects.remove(hands)
    for side, name in ((1, "Left"), (-1, "Right")):
        # The mitt's long cuff, from over the wrist to the elbow, wide open at its end, a band sewn round it.
        cuff(U, coll, model, P, add, near, src, side, name, [(.10, .014), (.16, .013), (.34, .012), (.60, .011), (.80, .010), (.82, .013), (.88, .013), (.90, .009), (1.07, .006)], "sack", "cuff", limbs=(jacket, P["mitts"]), bare=.80, end=.26)
        # The knee pad: a fat quilted cushion laid round the knee's front, its strap behind the knee above and below. It and the straps go with the trousers under them, so it folds with the knee.
        zs = (.395, .415, .450, .480, .510, .540, .566, .586); grid = []
        for z, w, x0 in zip(zs, (.75, .94, 1, 1, 1, 1, .94, .75), (-.004, 0, 0, 0, 0, 0, 0, -.004)):
            vs = round_at(side, z); cx, ky = sum(v.x for v in vs) / len(vs), sum(v.y for v in vs) / len(vs); row = []
            for a in (-64, -40, -14, 14, 40, 64):
                d = V((math.cos(deg(a * w)), math.sin(deg(a * w)), 0)); r = [q for q in (rays_out(legs, (cx, ky, z + g), d, .14) for g in (-.012, 0, .012)) if q]; row.append((V((cx, ky, z)), d, (max(r) if r else .075) + x0 + .003))
            grid.append(row)
        rr = [[q[2] for q in row] for row in grid]
        for _ in range(2): rr = [[(rr[max(i - 1, 0)][k] + 2 * rr[i][k] + rr[min(i + 1, len(rr) - 1)][k]) / 4 for k in range(6)] for i in range(len(rr))]  # a cushion has no creases
        ky = sum(q[0].y for row in grid for q in row) / 48; b = common.MeshBuilder(); U.bent(b, [[c + d * max(q, t - .004) for (c, d, t), q in zip(row, line)] for row, line in zip(grid, rr)], .024, .010, side=1, back=True); p = near("pad" + name, "pad", b, follow, flat=False); quilt_flat(p, ky, .040)
        m, n = len(zs), 6; rim = [(0, k) for k in range(n)] + [(i, n - 1) for i in range(1, m)] + [(m - 1, k) for k in range(n - 2, -1, -1)] + [(i, 0) for i in range(m - 2, 0, -1)]; cells = [(0, i, k) for i in range(m) for k in range(n)] + [(1, *q) for q in rim] + [(2, *q) for q in rim] + [(3, i, k) for i in range(m) for k in range(n) if (i, k) not in rim]
        assert len(cells) == len(p.data.vertices), ("pad", len(p.data.vertices)); p.data.attributes.new("cell", "INT", "POINT").data.foreach_set("value", [q * 10000 + i * 100 + k for q, i, k in cells])  # U.bent's own order, for the middle level (build_soldiers.py, fewer_pad)
        for q, z in ((0, .418), (1, .566)):
            vs = round_at(side, z); cc = (sum(v.x for v in vs) / len(vs), sum(v.y for v in vs) / len(vs)); near(f"padstrap{name}{q}", "web", U.leg_ring(legs, cc, z - .013, z + .013, .008, n=14), follow)
    # The square, front and back: cut out of the smock itself and sewn on again a little proud of it, so it bends as the smock does and nothing shows through it.
    under_smock(jacket, smock)
    planes = [((0, .142, 0), (0, 1, 0)), ((0, -.142, 0), (0, 1, 0)), ((0, 0, 1.130), (0, 0, 1)), ((0, 0, 1.414), (0, 0, 1))]
    for key, sign in (("markF", 1), ("markB", -1)): add(key, "mark", sewn(coll, f"{model}.{key}", smock, planes, lambda c, sign=sign: abs(c.y) < .142 and 1.130 < c.z < 1.414 and c.x * sign > .05, .006, (.16 * sign, 0, 1.272), .215))


def sewn(coll, name, cloth, planes, inside, off, about, reach):
    """A patch sewn on: cut out of the cloth itself along planes and set `off` proud of it, with a turned edge. So it bends as the cloth does and nothing shows through it."""
    bm = bmesh.new(); bm.from_mesh(cloth.data)
    for co, no in planes:  # only the faces round the patch are cut
        fs = [f for f in bm.faces if any((v.co - V(about)).length < reach for v in f.verts)]; bmesh.ops.bisect_plane(bm, geom=fs + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts}), dist=1e-5, plane_co=co, plane_no=no)
    o = cloth.copy(); o.data = cloth.data.copy(); o.name = name; coll.objects.link(o); b = bm.copy(); keep = {f.index for f in b.faces if inside(f.calc_center_median())}; assert keep, name
    bmesh.ops.delete(b, geom=[f for f in b.faces if not inside(f.calc_center_median())], context="FACES"); bmesh.ops.delete(b, geom=[v for v in b.verts if not v.link_faces], context="VERTS"); b.normal_update()
    flat, rim_ = b.verts.layers.float_vector.new("flat"), b.verts.layers.int.new("rim")  # for the middle level (build_soldiers.py, sewn_flat): where the cloth itself lay, and which points are the turned edge
    for v in b.verts: v[flat] = v.co
    n = {v: v.normal.copy() for v in b.verts}; kd = KDTree(len(b.verts)); order = list(b.verts)
    for v in order: v.co += n[v] * off
    for k, v in enumerate(order): kd.insert(v.co, k)
    kd.balance(); rim = bmesh.ops.extrude_edge_only(b, edges=[e for e in b.edges if e.is_boundary])["geom"]
    for v in [g for g in rim if isinstance(g, bmesh.types.BMVert)]: v[rim_] = 1; v.co -= n[order[kd.find(v.co)[1]]] * (off + .003)
    bmesh.ops.recalc_face_normals(b, faces=b.faces[:]); b.to_mesh(o.data); b.free()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if inside(f.calc_center_median())], context="FACES"); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bm.to_mesh(cloth.data); bm.free(); S.finish(cloth); o["sewn_on"] = cloth.name.split(".")[-1]; return S.finish(o)



def cut_smock(sm, jacket):
    """A smock with clean edges: the jacket's body cut by planes at the armholes, the neck and the belt, not face by face. It has no sleeves: the inside of the arm is no part of it."""
    arm = lambda w: sum(x for k, x in w.items() if "Arm" in k or "Hand" in k); bm = bmesh.new(); bm.from_mesh(sm.data)
    for co, no in (((0, .150, 1.44), (0, .19, .05)), ((0, -.150, 1.44), (0, -.19, .05)), ((0, 0, 1.468), (.12, 0, 1)), ((0, 0, .962), (0, 0, -1))): bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-5, plane_co=co, plane_no=no, clear_outer=True)
    bm.to_mesh(sm.data); bm.free(); ws = S.group_weights(sm); bm = bmesh.new(); bm.from_mesh(sm.data); bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z < 1.31 and sum(arm(ws[v.index]) for v in f.verts) / len(f.verts) > .5], context="FACES"); left = set(bm.faces); isles = []  # the sleeve's inside below the armpit
    while left:
        isle, stack = [], [left.pop()]
        while stack:
            f = stack.pop(); isle.append(f)
            for h in {h for e in f.edges for h in e.link_faces} & left: left.discard(h); stack.append(h)
        isles.append(isle)
    bmesh.ops.delete(bm, geom=[f for isle in isles if len(isle) < max(map(len, isles)) for f in isle], context="FACES"); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    under = S.bvh_of([jacket], skip_arms=False); bm.normal_update()
    for _ in range(8):  # the armholes' edges, even, and kept clear of the coat
        new = {}
        for v in bm.verts:
            q = [e.other_vert(v).co for e in v.link_edges if e.is_boundary]
            if len(q) == 2 and abs(v.co.y) > .13 and 1.05 < v.co.z < 1.45: new[v] = v.co.lerp((q[0] + q[1]) / 2, .5)
        for v, c in new.items():
            at, no, _, _ = under.find_nearest(c); v.co = at + no * .013 if no.dot(v.normal) > .5 else c
    bm.to_mesh(sm.data); ws = []
    for v, w in zip(sm.data.vertices, S.group_weights(sm)):
        some = S_(1.16, 1.27, v.co.z); m = {k: x * (some if "Arm" in k or "Hand" in k else 1) for k, x in w.items()}; n = sum(m.values()); up = S_(1.18, 1.293, v.co.z); gone = max(0, 1 - n)  # round the armhole it goes with the coat under it; its sides below don't follow the arm
        for k, x in (("Spine2", up), ("Spine1", 1 - up)): m[k] = m.get(k, 0) + gone * x
        ws.append(m)
    bm.verts.ensure_lookup_table(); near = [[e.other_vert(v).index for e in v.link_edges] for v in bm.verts]; bm.free()
    for _ in range(3):
        out = []
        for k, w in enumerate(ws):
            m = {b: x * .5 for b, x in w.items()}
            for i in near[k]:
                for b, x in ws[i].items(): m[b] = m.get(b, 0) + x * .5 / len(near[k])
            out.append(m)
        ws = out
    S.set_weights(sm, ws); return sm


def under_smock(jacket, smock):
    """The coat under the smock: seen by nobody but for a strip inside the smock's edges. The rest is cut away, and the strip goes with the smock over it, so nothing of it comes through."""
    vs = [v.co.copy() for v in smock.data.vertices]; tree = BVHTree.FromPolygons(vs, [tuple(p.vertices) for p in smock.data.polygons]); bm = bmesh.new(); bm.from_mesh(smock.data); rim = KDTree(sum(9 for e in bm.edges if e.is_boundary)); k = 0
    for e in bm.edges:
        if e.is_boundary:
            for q in range(9): rim.insert(e.verts[0].co.lerp(e.verts[1].co, q / 8), k); k += 1
    bm.free(); rim.balance(); inside = []  # how far inside the smock's edge each point of the coat lies; 0: not under it
    for v in jacket.data.vertices:
        at, no, _, d = tree.find_nearest(v.co); e = rim.find(at)[2]; inside.append(e if d < .035 and e > .003 and no.dot(v.normal) > .4 else 0)  # the inside of the arm looks the other way
    give = on_cloth(smock); tmp = jacket.copy(); tmp.data = jacket.data.copy(); give(tmp); S.set_weights(jacket, [n if d else o for o, n, d in zip(S.group_weights(jacket), S.group_weights(tmp), inside)]); jacket.data.attributes.new("under", "FLOAT", "POINT").data.foreach_set("value", inside); bpy.data.objects.remove(tmp); bm = bmesh.new(); bm.from_mesh(jacket.data); bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(inside[v.index] > .022 for v in f.verts)], context="FACES"); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bm.to_mesh(jacket.data); bm.free(); S.finish(jacket)


def cuff(U, coll, model, P, add, near, src, side, name, line, look, key, limbs, bare, end=None):
    """A cuff round the end of a sleeve: line = (how far down the forearm, how far off the sleeve or the hand). The sleeve itself ends inside it: at `bare`, or sooner, at `end`, where a wide cuff would let it show when the elbow bends."""
    own = common.own_material(S.SET); jacket, hand = limbs; j = U.ARM[side]; a, c = j[1], j[2]; d = (c - a).normalized(); L = (c - a).length; e = V((1, 0, 0)); e = (e - d * e.dot(d)).normalized(); f = d.cross(e); n = 16; sl, hd = S.bvh_of([jacket], skip_arms=False), S.bvh_of([hand], skip_arms=False); rows = []
    way = [e * math.cos(2 * math.pi * k / n) + f * math.sin(2 * math.pi * k / n) for k in range(n)]
    def round_(tree, t, most):
        r = [rays_out(tree, a + d * (L * t), q, most) for q in way]; known = [x for x in r if x]; assert len(known) > n // 2, (key, name, t, len(known)); return S.smooth_circular([x or sum(known) / len(known) for x in r], 2)
    last, wrist = round_(sl, bare - .03, .11), round_(hd, 1.08, .09)
    for t, o in line:
        q = S_(bare - .03, bare + .20, t); rows.append((t, o, round_(sl, t, .11) if t < bare - .03 else [x * (1 - q) + y * q for x, y in zip(last, wrist)]))
    b = common.MeshBuilder()
    def ring(t, rr, off): return [b.vertex(a + d * (L * t) + way[k] * (rr[k] + off), d, (0, 0)) for k in range(n)]
    R = [ring(rows[2][0], rows[2][2], -.005), ring(rows[0][0], rows[0][2], rows[0][1] - .006)] + [ring(t, rr, o) for t, o, rr in rows] + [ring(rows[-1][0] + .01, wrist, .001), ring(rows[-1][0] - .04, wrist, -.007)]  # turned in at both ends, down to the sleeve and the hand
    S.grid_faces(b, R, own); near(key + name[0], look, b, lambda o: S.weights_nearest(o, src, torso=False), flat=False)
    bm = bmesh.new(); bm.from_mesh(jacket.data); g = [v for v in bm.verts if v.co.y * side > .22]; s_ = set(g); m = a + d * (L * (end or bare))
    bmesh.ops.bisect_plane(bm, geom=g + [x for x in bm.edges if all(v in s_ for v in x.verts)] + [x for x in bm.faces if all(v in s_ for v in x.verts)], dist=1e-5, plane_co=m, plane_no=d, clear_outer=True); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bm.to_mesh(jacket.data); bm.free(); S.finish(jacket)
