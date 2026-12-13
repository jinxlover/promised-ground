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


def closed_coat(U, coll, name, bvh, z_top, z_hem):
    """The coat below the belt, cut off at the hip and higher in front, so it doesn't lie in his lap: one closed skirt, a little wider at its hem, the left front lapped over the right."""
    n, mat = 40, common.own_material(S.SET); o, i = common.MeshBuilder(), common.MeshBuilder(); zs = [z_top + .022, z_top - .02, (z_top + z_hem) / 2, z_hem + .012, z_hem]; top = S.smooth_circular([r or .15 for r in S.ring_profile(bvh, z_top, n)], 2); O, I = [], []; prev = None
    for q, z in enumerate(zs):
        body = S.ring_profile(bvh, z, n); r = S.smooth_circular([max(top[k] + .012 + .20 * (z_top - z), (body[k] or 0) + .014) for k in range(n)], 2); r = [max(a, (b or 0) + .012) for a, b in zip(r, body)]; r = [max(a, b) for a, b in zip(r, prev)] if prev else r; prev = r; ro, ri = [], []
        for k in range(n):
            a = 2 * math.pi * k / n; d = V((math.cos(a), math.sin(a), 0)); rr = r[k] + (.007 if k in (0, 1, 2, n - 1) else 0) - (.005 if q == len(zs) - 1 else 0); up = (.907 - z_hem) * S_(.15, .95, d.x) * (zs[0] - z) / (zs[0] - z_hem); ro.append(o.vertex(d * rr + V((0, 0, z + up)), d, (0, 0))); ri.append(i.vertex(d * (rr - .013) + V((0, 0, z + up)), -d, (0, 0)))
        O.append(ro); I.append(ri)
    S.grid_faces(o, O, mat, flip=True); S.grid_faces(i, I, mat); S.grid_faces(o, [[o.vertex(V(o.verts[k]), (0, 0, -1), (0, 0)) for k in O[-1]], [o.vertex(V(i.verts[k]), (0, 0, -1), (0, 0)) for k in I[-1]]], mat, flip=True)
    return S.finish(S.new_obj(o, name + ".coat", coll)), S.finish(S.new_obj(i, name + ".coatin", coll))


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


def hang_coat(P, src):
    """The short coat's skirt: how it follows him; and the jacket's own ragged lower edge, which a long coat hid, cut straight under the belt."""
    bm = bmesh.new(); bm.from_mesh(P["jacket"].data); fs = [f for f in bm.faces if all(abs(v.co.y) < .26 for v in f.verts) and f.calc_center_median().z < 1.06]; dom = S.dominant(P["jacket"]); fs = [f for f in fs if not all(dom[v.index] in S.ARM_BONES for v in f.verts)]
    bmesh.ops.bisect_plane(bm, geom=fs + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts}), dist=1e-5, plane_co=(0, 0, .962), plane_no=(0, 0, -1), clear_outer=True); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bm.to_mesh(P["jacket"].data); bm.free(); S.finish(P["jacket"])
    for o in (P["coat"], P["coatin"]):  # under the belt the skirt goes with the jacket's back, further down with the hips and thighs
        ws = S.group_weights(o); mix = []
        for v, w in zip(o.data.vertices, ws):
            t = S_(.0, .075, .990 - v.co.z); q = src.sample(v.co, True); n = sum(q.values()); m = {k: x * t for k, x in w.items()}
            for k, x in q.items(): m[k] = m.get(k, 0) + x / n * (1 - t)
            mix.append(m)
        S.set_weights(o, mix)


def flyer(U, coll, model, P, add, near, on, src, jacket, trousers, body):
    """The harness: two broad straps over the shoulders, down the back to the belt, a leather plate on the chest with the ring on it, a loop round each thigh."""
    own = common.own_material(S.SET); j = U.ARM[1]; a = (j[1] - j[0]).normalized(); out = V((0, 1, 0)); out = (out - a * out.dot(a)).normalized(); x = V((1, 0, 0)); at = lambda u, w: j[0] + x * u + a * w  # his left shoulder: across, and down the arm
    edges = [(at(-.086, 0), x), (at(.086, 0), x), (at(0, -.052), a), (at(0, .112), a), (at(.086, .070), (x + a).normalized()), (at(-.086, .070), (a - x).normalized()), (at(.086, -.022), (x - a).normalized()), (at(-.086, -.022), (x + a).normalized())]
    mid = at(0, .03); add("shoulderL", "patch", sewn(coll, model + ".shoulderL", jacket, edges, lambda c: (c - j[0]).dot(out) > .02 and all((c - V(q)).dot(V(no)) * (mid - V(q)).dot(V(no)) > 0 for q, no in edges), .006, mid + out * .06, .13))  # the orange shoulder, in cloth
    js = S.bvh_of([jacket])
    hang_coat(P, src)
    for side in (1, -1):
        s = S.strap(f"{model}.strap{side}", coll, js, [(.19, .050 * side, 1.02), (.21, .052 * side, 1.16), (.21, .058 * side, 1.30), (.185, .078 * side, 1.410), (.125, .094 * side, 1.450), (.03, .100 * side, 1.505), (-.08, .098 * side, 1.47), (-.155, .080 * side, 1.40), (-.17, .050 * side, 1.27), (-.15, .040 * side, 1.13), (-.13, .060 * side, 1.02)], .060, thick=.008, offset=.006, step=.035)
        S.weights_nearest(s, src); add(f"strap{side}", "harness", s)
    front = S.bvh_of([jacket, P["strap1"], P["strap-1"]]); zc = 1.285; far = lambda y, z: max(U.ray_x(front, y + e, z) or 0 for e in (-.012, 0, .012))
    b = common.MeshBuilder(); U.bent(b, [[V((max(far(q, z) for q in (-.07, -.05, 0, .05, .07)) + .002 - 1.1 * y * y, y, z)) for y in (-w, -w * .5, 0, w * .5, w)] for z, w in ((zc - .060, .070), (zc - .045, .088), (zc, .094), (zc + .045, .088), (zc + .060, .070))], .008, .003); near("chestpad", "pouch", b)
    xr = max(far(y, zc) for y in (-.03, 0, .03)) + .011
    add("ring", "steel", U.lump(coll, model + ".ring", lambda g: (g.pipe([(xr + .007 + .0035 * math.cos(2 * math.pi * k / 18), .036 * math.sin(2 * math.pi * k / 18), zc - .012 + .036 * math.cos(2 * math.pi * k / 18)) for k in range(18)], .0065, S.SET, n=6, closed=True),
                                                                  g.box((xr - .004, -.020, zc + .010), (xr + .017, .020, zc + .040), S.SET)), src, anchor=(.1, 0, zc)))
    tb = S.bvh_of([trousers])
    for side, name in ((1, "Left"), (-1, "Right")):
        rings, b = [], common.MeshBuilder(); at = []
        for z in (.716, .758):
            vs = [v.co for v in trousers.data.vertices if abs(v.co.z - z) < .035 and v.co.y * side > .01]; at.append(V((sum(v.x for v in vs) / len(vs), sum(v.y for v in vs) / len(vs), 0)))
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


def hangar(U, coll, model, P, add, near, on, src, jacket, smock, limb, legs):
    own = common.own_material(S.SET); hands = P.pop("hands"); hang_coat(P, src); add("mitts", "sack", mitts(U, coll, model, hands, src)); hands.hide_render = hands.hide_viewport = True; bpy.data.objects.remove(hands)
    for side, name in ((1, "Left"), (-1, "Right")):
        # The mitt's long cuff, from over the wrist to the elbow, wide open at its end, a band sewn round it.
        cuff(U, coll, model, P, add, near, src, side, name, [(.10, .014), (.16, .013), (.34, .012), (.60, .011), (.80, .010), (.82, .013), (.88, .013), (.90, .009), (1.07, .006)], "sack", "cuff", limbs=(jacket, P["mitts"]), bare=.80)
        # The knee pad: a fat quilted cushion, its strap behind the knee above and below.
        vs = [v.co for v in legs_verts(P["trousers"], side, .49)]; ky = sum(v.y for v in vs) / len(vs); grid = []
        for z, w, x0 in ((.395, .052, .012), (.415, .066, .004), (.455, .072, 0), (.505, .072, 0), (.545, .066, .004), (.565, .052, .012)):
            fx = max(U.ray_x(legs, ky + q, z) or -.1 for q in (-.03, 0, .03)) + .004; grid.append([V((fx - x0 - (y * w / .072) ** 2 * 7.5, ky + y * w / .072, z)) for y in (-.072, -.045, -.015, .015, .045, .072)])
        b = common.MeshBuilder(); U.bent(b, grid, .026, .010, side=1, back=True); p = near("pad" + name, "pad", b, on(name + "Leg"), flat=False); quilt_flat(p, ky, .040)
        for q, z in ((0, .425), (1, .585)):
            vs = [v.co for v in legs_verts(P["trousers"], side, z)]; cc = (sum(v.x for v in vs) / len(vs), sum(v.y for v in vs) / len(vs)); near(f"padstrap{name}{q}", "web", U.leg_ring(legs, cc, z - .013, z + .013, .009, n=14))
    # The square, front and back: cut out of the smock itself and sewn on again a little proud of it, so it bends as the smock does and nothing shows through it.
    S.delete_faces(jacket, lambda c, dom, zs: abs(c.y) < .115 and max(zs) < 1.41); S.finish(jacket)  # the coat under the smock, seen by nobody
    planes = [((0, .142, 0), (0, 1, 0)), ((0, -.142, 0), (0, 1, 0)), ((0, 0, 1.130), (0, 0, 1)), ((0, 0, 1.414), (0, 0, 1))]
    for key, sign in (("markF", 1), ("markB", -1)): add(key, "mark", sewn(coll, f"{model}.{key}", smock, planes, lambda c, sign=sign: abs(c.y) < .142 and 1.130 < c.z < 1.414 and c.x * sign > .05, .006, (.16 * sign, 0, 1.272), .215))


def sewn(coll, name, cloth, planes, inside, off, about, reach):
    """A patch sewn on: cut out of the cloth itself along planes and set `off` proud of it, with a turned edge. So it bends as the cloth does and nothing shows through it."""
    bm = bmesh.new(); bm.from_mesh(cloth.data)
    for co, no in planes:  # only the faces round the patch are cut
        fs = [f for f in bm.faces if any((v.co - V(about)).length < reach for v in f.verts)]; bmesh.ops.bisect_plane(bm, geom=fs + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts}), dist=1e-5, plane_co=co, plane_no=no)
    o = cloth.copy(); o.data = cloth.data.copy(); o.name = name; coll.objects.link(o); b = bm.copy(); keep = {f.index for f in b.faces if inside(f.calc_center_median())}; assert keep, name
    bmesh.ops.delete(b, geom=[f for f in b.faces if not inside(f.calc_center_median())], context="FACES"); bmesh.ops.delete(b, geom=[v for v in b.verts if not v.link_faces], context="VERTS"); b.normal_update()
    n = {v: v.normal.copy() for v in b.verts}; kd = KDTree(len(b.verts)); order = list(b.verts)
    for v in order: v.co += n[v] * off
    for k, v in enumerate(order): kd.insert(v.co, k)
    kd.balance(); rim = bmesh.ops.extrude_edge_only(b, edges=[e for e in b.edges if e.is_boundary])["geom"]
    for v in [g for g in rim if isinstance(g, bmesh.types.BMVert)]: v.co -= n[order[kd.find(v.co)[1]]] * (off + .003)
    bmesh.ops.recalc_face_normals(b, faces=b.faces[:]); b.to_mesh(o.data); b.free()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if inside(f.calc_center_median())], context="FACES"); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bm.to_mesh(cloth.data); bm.free(); S.finish(cloth); return S.finish(o)

def cut_smock(sm):
    """A smock with clean edges: the jacket's body cut by planes at the armholes, the neck and the belt, not face by face."""
    bm = bmesh.new(); bm.from_mesh(sm.data)
    for co, no in (((0, .150, 1.44), (0, .19, .05)), ((0, -.150, 1.44), (0, -.19, .05)), ((0, 0, 1.468), (.12, 0, 1)), ((0, 0, .962), (0, 0, -1))): bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-5, plane_co=co, plane_no=no, clear_outer=True)
    bm.to_mesh(sm.data); bm.free(); return sm


def cuff(U, coll, model, P, add, near, src, side, name, line, look, key, limbs, bare):
    """A cuff round the end of a sleeve: line = (how far down the forearm, how far off the sleeve or the hand). The sleeve itself ends inside it, at `bare`."""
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
    bm = bmesh.new(); bm.from_mesh(jacket.data); g = [v for v in bm.verts if v.co.y * side > .22]; s_ = set(g); m = a + d * (L * bare)
    bmesh.ops.bisect_plane(bm, geom=g + [x for x in bm.edges if all(v in s_ for v in x.verts)] + [x for x in bm.faces if all(v in s_ for v in x.verts)], dist=1e-5, plane_co=m, plane_no=d, clear_outer=True); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bm.to_mesh(jacket.data); bm.free(); S.finish(jacket)

def legs_verts(o, side, z, reach=.03): return [v for v in o.data.vertices if abs(v.co.z - z) < reach and v.co.y * side > .01]
