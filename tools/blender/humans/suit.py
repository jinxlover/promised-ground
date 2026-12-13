"""The shapes of the colony's infantry (build_soldiers.py): slabs of flat plate with real edges, the box helmet, the coat tails, the guns.

After art/concept/73_infantry.jpg and docs/design/ARMS_AND_ARMOUR.md. Blender space: x forward, y to the soldier's left, z up.
Never: a round dome, a brim, a smooth breastplate, big round shoulders, a mask or hose.
"""
import math, os, sys
import bpy, bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
import common  # noqa: E402
import build_soldier_1944 as S  # noqa: E402
import build_weapons_1944 as W  # noqa: E402
import suit_crew as C  # noqa: E402  (v0.3.10: the flyers' and the hangar crew's pieces)
W.SHARP_DEG = 50.0; V = Vector; deg = math.radians
RIVETS = {}  # part -> rivet centres, filled while a soldier is built


def set_weights(obj, per_vertex):
    """S.set_weights, but the gun may hang on the joint Rifle."""
    if any("Rifle" in w for w in per_vertex):
        obj.vertex_groups.clear(); obj.vertex_groups.new(name="Rifle").add(list(range(len(per_vertex))), 1.0, "REPLACE")
    else:
        S.set_weights(obj, per_vertex)


def frame_at(bvh, z, theta, out=0.0):
    """S.frame_at, trying close by when the ray slips between two faces."""
    n = V((math.cos(theta), math.sin(theta), 0))
    for d in (0, .03, -.03, .08, -.08, .15, -.15):
        p = S.surface_at(bvh, z, theta + d)[0]
        if p is not None:
            m = Matrix((V((0, 0, 1)).cross(n), n, V((0, 0, 1)))).transposed().to_4x4(); m.translation = n * (math.hypot(p.x, p.y) + out) + V((0, 0, z)); return m
    raise RuntimeError(f"no surface at {z} {theta}")


def decimate(obj, tris):
    n = common.triangle_count(obj)
    if n > tris:
        m = obj.modifiers.new("d", "DECIMATE"); m.ratio = tris / n; m.use_collapse_triangulate = True; obj.hide_viewport = False
        bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = obj; obj.select_set(True); bpy.ops.object.modifier_apply(modifier="d")
    return obj


def weld(obj, dist):
    """Joins vertices closer than dist: loose scraps otherwise stop the decimator."""
    bm = bmesh.new(); bm.from_mesh(obj.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=dist); bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges); bm.to_mesh(obj.data); bm.free()


def made(b, name, coll, flat=True):
    return S.finish(S.new_obj(b, name, coll), flat=flat)


def drop_scraps(obj, share):
    """Removes loose pieces (old pockets, patches) smaller than a share of the whole."""
    bm = bmesh.new(); bm.from_mesh(obj.data); seen, dead = set(), []; total = sum(f.calc_area() for f in bm.faces)
    for f in bm.faces:
        if f in seen:
            continue
        stack, isle = [f], []; seen.add(f)
        while stack:
            g = stack.pop(); isle.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h not in seen:
                        seen.add(h); stack.append(h)
        if sum(g.calc_area() for g in isle) < share * total:
            dead += isle
    bmesh.ops.delete(bm, geom=dead, context="FACES"); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bm.to_mesh(obj.data); bm.free()


def lump(coll, name, fn, src, anchor=None, bone=None):
    g = W.Geo([S.SET]); fn(g); o = g.finish(name)
    for c in list(o.users_collection):
        c.objects.unlink(o)
    coll.objects.link(o)
    if bone:
        set_weights(o, [{bone: 1.0}] * len(o.data.vertices))
    else:
        S.weights_rigid(o, src, anchor)
    return o


def bent(b, rows, thick, bevel=.004, key=None, side=1, rivet=.016, every=.10, back=False):
    """A slab of flat plate bent along its grid lines: `rows` is a grid of points on the body, the slab stands `thick` outwards with real
    edges and a chamfer. (next column) x (next row) * side points out. `key` puts rivets round its rim; `back` closes it behind (slabs that stand off the body)."""
    mat = common.own_material(S.SET); m, n = len(rows), len(rows[0]); P = [[V(p) for p in r] for r in rows]; N = []
    for i in range(m):
        N.append([])
        for j in range(n):
            u = P[i][min(j + 1, n - 1)] - P[i][max(j - 1, 0)]; v = P[min(i + 1, m - 1)][j] - P[max(i - 1, 0)][j]; N[i].append((u.cross(v) * side).normalized())

    def inward(i, j, d):
        q = V((0, 0, 0))
        if j in (0, n - 1):
            q += (P[i][1 if j == 0 else n - 2] - P[i][j]).normalized() * d
        if i in (0, m - 1):
            q += (P[1 if i == 0 else m - 2][j] - P[i][j]).normalized() * d
        return q
    top = [[b.vertex(P[i][j] + N[i][j] * thick + inward(i, j, bevel), (0, 0, 1), (0, 0)) for j in range(n)] for i in range(m)]
    rim = [(0, j) for j in range(n)] + [(i, n - 1) for i in range(1, m)] + [(m - 1, j) for j in range(n - 2, -1, -1)] + [(i, 0) for i in range(m - 2, 0, -1)]
    mid = {r: b.vertex(P[r[0]][r[1]] + N[r[0]][r[1]] * (thick - bevel), (0, 0, 1), (0, 0)) for r in rim}; low = {r: b.vertex(P[r[0]][r[1]] - N[r[0]][r[1]] * .004, (0, 0, 1), (0, 0)) for r in rim}

    def f(q):
        b.face(q if side > 0 else q[::-1], mat)
    for i in range(m - 1):
        for j in range(n - 1):
            f([top[i][j], top[i][j + 1], top[i + 1][j + 1], top[i + 1][j]])
    for r, s in zip(rim, rim[1:] + rim[:1]):
        f([mid[r], mid[s], top[s[0]][s[1]], top[r[0]][r[1]]]); f([low[r], low[s], mid[s], mid[r]])
    if back:
        und = [[low.get((i, j)) or b.vertex(P[i][j] - N[i][j] * .004, (0, 0, 1), (0, 0)) for j in range(n)] for i in range(m)]
        for i in range(m - 1):
            for j in range(n - 1):
                f([und[i][j], und[i + 1][j], und[i + 1][j + 1], und[i][j + 1]])
    if key:
        out = RIVETS.setdefault(key, []); last = None
        for i, j in rim:
            p = P[i][j] + N[i][j] * thick + inward(i, j, rivet)
            if last is None or (p - last).length > every * .55:
                out.append(p); last = p


def slab(b, outline, n, thick, bevel=.004, key=None, rivet=.015):
    """A flat slab: a convex polygon of points on a plane, standing out along n, with a chamfer. key: a rivet inside each corner."""
    mat = common.own_material(S.SET); n = V(n).normalized(); P = [V(p) for p in outline]; k = len(P); c = sum(P, V((0, 0, 0))) / k
    if sum(((P[i] - c).cross(P[(i + 1) % k] - c)).dot(n) for i in range(k)) < 0:
        P.reverse()

    def inset(i, d):
        a, o, z = P[i - 1], P[i], P[(i + 1) % k]; e, f = (a - o).normalized(), (z - o).normalized(); return o + (e + f).normalized() * d / max(.3, math.sqrt(max(1e-6, (1 - e.dot(f)) / 2)))
    low = [b.vertex(p - n * .004, (0, 0, 1), (0, 0)) for p in P]; mid = [b.vertex(p + n * (thick - bevel), (0, 0, 1), (0, 0)) for p in P]; top = [b.vertex(inset(i, bevel) + n * thick, (0, 0, 1), (0, 0)) for i in range(k)]; b.face(top, mat)
    for i in range(k):
        j = (i + 1) % k; b.face([low[i], low[j], mid[j], mid[i]], mat); b.face([mid[i], mid[j], top[j], top[i]], mat)
    if key:
        RIVETS.setdefault(key, []).extend(inset(i, rivet) + n * thick for i in range(k))


def ray_x(bvh, y, z, sign=1):
    """The body's surface in front of (or behind) a point of the (y, z) plane."""
    h = bvh.ray_cast(V((.8 * sign, y, z)), V((-sign, 0, 0)), .8); return h[0].x if h[0] else None


def leg_ring(bvh, c, z0, z1, off, n=9):
    """A strap round one leg whose middle is c = (x, y)."""
    b = common.MeshBuilder(); rings = []
    for z, o in ((z0, -.003), (z0, off), (z1, off), (z1, -.003)):
        line = []
        for k in range(n):
            a = 2 * math.pi * k / n; d = V((math.cos(a), math.sin(a), 0)); h = bvh.ray_cast(V((c[0], c[1], z)) + d * .13, -d, .13); r = .13 - h[3] if h[0] else .055; line.append(b.vertex(V((c[0], c[1], z)) + d * (r + o), d, (0, 0)))
        rings.append(line)
    S.grid_faces(b, rings, common.own_material(S.SET)); return b


# The helmet from above: eight sides.
PLAN = [(.181, .074), (.124, .121), (-.034, .121), (-.093, .074), (-.093, -.074), (-.034, -.121), (.124, -.121), (.181, -.074)]


def helmet(coll, name):
    """Straight sides, crown sloping in to a small flat top, lower at the back, cheek plates, open face. Returns plates, lining, the white brow band."""
    mat = common.own_material(S.SET); cx = .045; low = [1.694, 1.694, 1.612, 1.598, 1.598, 1.612, 1.694, 1.694]

    def shell(b, k, dz, sign):
        def ring(z, s):
            return [b.vertex(V((cx + (x - cx) * s * k, y * s * k, low[i] if z is None else z + dz)), (0, 0, 1), (0, 0)) for i, (x, y) in enumerate(PLAN)]
        R = [ring(None, 1), ring(1.776, 1), ring(1.850, .66)]; S.grid_faces(b, R, mat, flip=sign < 0); b.face(R[-1] if sign > 0 else R[-1][::-1], mat)
    b, i, w = common.MeshBuilder(), common.MeshBuilder(), common.MeshBuilder(); shell(b, 1, 0, 1); shell(i, .90, -.012, -1)
    rim = [[b.vertex(V((cx + (x - cx) * k, y * k, low[j])), (0, 0, -1), (0, 0)) for j, (x, y) in enumerate(PLAN)] for k in (.90, 1)]; S.grid_faces(b, rim, mat)

    def grow(q, o):
        return cx + (q[0] - cx) * (1 + o / .13), q[1] * (1 + o / .13)
    front = [PLAN[6], PLAN[7], PLAN[0], PLAN[1]]; short = [tuple(a + (c - a) * .45 for a, c in zip(PLAN[7], PLAN[6])), PLAN[7], PLAN[0], tuple(a + (c - a) * .45 for a, c in zip(PLAN[0], PLAN[1]))]
    bent(b, [[V((*grow(q, .001), z)) for q in front] for z in (1.686, 1.716)], .017, .005)  # the thick lip over the eyes
    bent(w, [[V((*grow(q, .001), z)) for q in short] for z in (1.722, 1.768)], .010, .003, key="browband", rivet=.012, every=.11)
    for s in (1, -1):
        slab(b, [V((x, y * s, z)) for x, y, z in ((.028, .113, 1.716), (.122, .115, 1.700), (.120, .106, 1.632), (.092, .094, 1.562), (.052, .094, 1.560), (.026, .106, 1.630))], (0, s, .12), .013, .004, "helmet")
        slab(b, [V((x, .119 * s, z)) for x, z in ((-.034, 1.610), (.030, 1.622), (.030, 1.735), (.018, 1.752), (-.034, 1.752))], (0, s, 0), .012, .004)
    return made(b, name + ".helmet", coll), made(i, name + ".helmetin", coll, flat=False), made(w, name + ".browband", coll)


def coat_tails(coll, name, bvh, z_top, z_hem):
    """The coat below the belt: two bent sheets, split behind, the fronts cut away round the thighs. Each rides on its own leg."""
    o_, i_ = common.MeshBuilder(), common.MeshBuilder(); mat = common.own_material(S.SET); zs = [z_top, .90, .82, .74, .66, .58, z_hem]; nA = 8; top = S.smooth_circular([r or .15 for r in S.ring_profile(bvh, z_top, 36)], 2); radii = []; prev = None
    for z in zs:
        body = S.ring_profile(bvh, z, 36); r = [max(top[k] * (1 + .34 * (z_top - z)) + .016, (body[k] + .016) if body[k] else 0) for k in range(36)]; r = S.smooth_circular(r, 3); r = [max(a, c) for a, c in zip(r, prev)] if prev else r; radii.append(r); prev = r
    for s in (1, -1):
        O, I = [], []
        for z, r in zip(zs, radii):
            t = max(0, (.79 - z) / (.79 - z_hem)); a0 = 1.5 + 62 * t ** 1.5; a1 = 179.2 - 6.5 * max(0, (.76 - z) / .3); ro, ri = [], []
            for k in range(nA + 1):
                a = a0 + (a1 - a0) * k / nA; j = int(a / 10); f = a / 10 - j; rr = r[j % 36] * (1 - f) + r[(j + 1) % 36] * f; zz = z - .035 * t * max(0, (a - 60) / 120); d = V((math.cos(deg(a)), s * math.sin(deg(a)), 0))
                ro.append(o_.vertex(d * rr + V((0, 0, zz)), d, (0, 0))); ri.append(i_.vertex(d * (rr - .014) + V((0, 0, zz)), -d, (0, 0)))
            O.append(ro); I.append(ri)
        S.grid_faces(o_, O, mat, closed=False, flip=s > 0); S.grid_faces(i_, I, mat, closed=False, flip=s < 0)
        edge = [(i, 0) for i in range(len(zs))] + [(len(zs) - 1, k) for k in range(1, nA + 1)] + [(i, nA) for i in range(len(zs) - 2, -1, -1)]
        rows = [[o_.vertex(V(B.verts[R[i][k]]), (0, 0, -1), (0, 0)) for i, k in edge] for B, R in ((o_, O), (i_, I))]; S.grid_faces(o_, rows, mat, closed=False, flip=s < 0)
    return S.finish(S.new_obj(o_, name + ".coat", coll), flat=False), S.finish(S.new_obj(i_, name + ".coatin", coll), flat=False)


def tail_weights(obj, z_top, z_hem, most=.95):
    """Hips at the belt, its own thigh further down."""
    out = []
    for v in obj.data.vertices:
        t = min(1.0, max(0.0, (z_top - v.co.z) / (z_top - z_hem))); leg = most * t ** .75; s = min(1.0, abs(v.co.y) / .085 + 1.6 * t * (most > .9)); s = .5 + .5 * s * s * (3 - 2 * s); s = s if v.co.y > 0 else 1 - s
        out.append({k: x for k, x in (("Hips", 1 - leg), ("LeftUpLeg", leg * s), ("RightUpLeg", leg * (1 - s))) if x > 1e-4})
    S.set_weights(obj, out)


def like_smooth(obj, fine):
    """Gives a thinned surface the normals of the fine one it came from."""
    me = fine.data; bv = BVHTree.FromPolygons([v.co for v in me.vertices], [p.vertices[:] for p in me.polygons]); vn = [V(n.vector) for n in me.vertex_normals]; out = []
    for v in obj.data.vertices:
        i = bv.find_nearest(v.co)[2]; q = me.polygons[i]; w = [1 / ((me.vertices[k].co - v.co).length + 1e-5) for k in q.vertices]; out.append(sum((vn[k] * x for k, x in zip(q.vertices, w)), V((0, 0, 0))).normalized())
    obj.data.normals_split_custom_set_from_vertices(out); return obj


def smooth_arms(obj, iters=8):
    """Takes the muscles out of the sleeves: a quilted sleeve is a tube."""
    ws = S.group_weights(obj); arm = [sum(x for k, x in w.items() if k in S.ARM_BONES) / (sum(w.values()) or 1) for w in ws]; bm = bmesh.new(); bm.from_mesh(obj.data); bm.verts.ensure_lookup_table(); sel = [v for v in bm.verts if arm[v.index] > .05 and not v.is_boundary and v.link_edges]
    for _ in range(iters):
        new = {v: v.co.lerp(sum((e.other_vert(v).co for e in v.link_edges), V((0, 0, 0))) / len(v.link_edges), .5 * arm[v.index]) for v in sel}
        for v, c in new.items():
            v.co = c
    bm.to_mesh(obj.data); bm.free(); obj.data.update()


ARM = {s: [V((-.006, .166 * s, 1.407)), V((0, .309 * s, 1.145)), V((.067, .395 * s, .926))] for s in (1, -1)}


def quilt_frame(obj):
    """For the diamond stitching: each point in the frame of the limb it covers (two across, one along), and how many diamonds go round it."""
    ws = S.group_weights(obj); me = obj.data; arm = [sum(x for k, x in w.items() if k in S.ARM_BONES and "Shoulder" not in k) / (sum(w.values()) or 1) for w in ws]
    for n in ("loc", "round"):
        me.attributes.new(n, "FLOAT_VECTOR", "CORNER")
    a, c = me.attributes["loc"], me.attributes["round"]
    for p in me.polygons:  # a whole face belongs to one limb, so the pattern never smears between two
        on_arm = sum(arm[i] for i in p.vertices) / len(p.vertices) > .5; j = ARM[1 if p.center.y > 0 else -1]; up = (p.center - j[1]).dot((j[2] - j[0]).normalized()) < 0; q, z = (j[0], j[1]) if up else (j[1], j[2]); d = (z - q).normalized(); e = V((1, 0, 0)); e = (e - d * e.dot(d)).normalized(); f = d.cross(e)
        for l in p.loop_indices:
            co = me.vertices[me.loops[l].vertex_index].co; k = co - q; a.data[l].vector = (k.dot(e), k.dot(f), k.dot(d) + (0 if up else (j[1] - j[0]).length)) if on_arm else co; c.data[l].vector = (6, .062, 0) if on_arm else (18, .074, 0)


# The guns, in the Rifle joint's frame: bore +Y, top +Z, right +X; right grip near the origin, left hand at y 0.22, butt at y -0.37.
SLEEVE = {"soldier_rifle": (.205, .54, .027, .018), "soldier_gunner": (.245, .68, .036, .018), "soldier_flame": (.62, .80, .026, .012), "soldier_sergeant": (.205, .36, .024, .018), "soldier_officer": (.205, .36, .024, .018)}  # from, to, radius, height


def sleeve(model):
    def fn(g):
        a, z, r, h = SLEEVE[model]; g.lathe([(r - .006, 0), (r, .006), (r, z - a - .006), (r - .006, z - a)], (0, a, h), (0, 1, 0), S.SET, n=12)
    return fn


def rifle(g):
    s = S.SET; g.box((-.027, -.085, -.034), (.027, .205, .050), s); g.box((-.019, -.07, .050), (.019, .15, .066), s); g.box((.027, .03, .004), (.033, .12, .038), s); g.box((.033, .10, .016), (.052, .114, .030), s)
    R = Matrix.Rotation(deg(12), 3, "X"); g.box((-.021, .062, -.180), (.021, .156, -.030), s, rot=R, pivot=(0, .10, -.03))
    for x in (-.023, .023):  # the pressed cross that stiffens the magazine
        for t in (33, -33):
            g.box((x - .002, .104, -.168), (x + .002, .113, -.046), s, rot=R @ Matrix.Rotation(deg(t), 3, "X"), pivot=(0, .109, -.105))
    g.lathe([(0, 0), (.015, 0), (.015, .06), (.022, .064), (.022, .115), (.014, .122), (0, .11)], (0, .535, .018), (0, 1, 0), s, n=8)
    g.box((-.005, .50, .044), (.005, .515, .076), s); g.box((-.013, -.02, .064), (.013, .0, .080), s); g.pipe([(0, .060, -.032), (0, .050, -.062), (0, .002, -.062), (0, -.012, -.030)], .004, s, n=4)


def rifle_wood(g):
    s = S.SET; g.loft_y([(-.375, -.090, .044, .021, 5), (-.35, -.092, .045, .024, 5), (-.18, -.052, .036, .022, 5), (-.080, -.034, .040, .024, 5)], s, n=8); g.loft_z([(-.028, -.012, .018, .028, 4), (-.075, -.034, .017, .024, 4), (-.120, -.052, .018, .026, 4)], s, n=8)
    g.loft_y([(.185, -.040, .004, .029, 5), (.36, -.036, .000, .027, 5), (.375, -.030, -.004, .020, 5)], s, n=8); g.loft_y([(.415, -.044, -.016, .012, 4), (.515, -.042, -.018, .011, 4)], s, n=6)


def bayonet(g):
    s = S.SET; g.box((-.006, .513, -.052), (.006, .524, .004), s); g.rings([[V((x, y, z)) for x, z in ((-.004, c), (0, c + h), (.004, c), (0, c - h))] for y, c, h in ((.522, -.030, .014), (.74, -.030, .014), (.81, -.034, .002))], s)


def heavy(g):
    s = S.SET; g.box((-.040, -.16, -.042), (.040, .245, .064), s); g.box((-.034, -.08, .064), (.034, .17, .086), s); g.box((-.052, .03, .006), (.052, .13, .052), s); g.box((-.030, -.06, -.066), (.030, .15, -.042), s)
    g.lathe([(0, 0), (.018, 0), (.018, .05), (.030, .058), (.034, .10), (.034, .13), (.022, .135), (.016, .12), (0, .12)], (0, .675, .018), (0, 1, 0), s, n=10)
    g.box((-.005, .625, .050), (.005, .645, .130), s); g.box((-.014, -.02, .086), (.014, .0, .112), s); g.pipe([(.0, .155, .070), (0, .165, .128), (0, .245, .128), (0, .255, .060)], .009, s, n=5); g.ring_band((0, .60, .018), (0, 1, 0), .034, .041, .03, s, n=10)
    for x in (-.026, .026):  # two legs, folded
        g.pipe([(x * .7, .60, -.020), (x, .42, -.050), (x * 1.2, .27, -.052)], .0075, s, n=5)


def heavy_wood(g):
    s = S.SET; g.loft_y([(-.375, -.080, .050, .022, 5), (-.34, -.082, .050, .026, 5), (-.16, -.036, .040, .026, 5)], s, n=8); g.loft_z([(-.034, -.012, .019, .028, 4), (-.120, -.052, .019, .027, 4)], s, n=8)


def belt_loop(pts, n):
    """A belt of rounds along a curve: each a short flat bar with a point, all the same way."""
    def fn(g):
        c = [V(p) for p in pts]; cum = [0]
        for a, b in zip(c, c[1:]):
            cum.append(cum[-1] + (b - a).length)
        for i in range(n):
            d = cum[-1] * (i + .5) / n; k = max(j for j in range(len(cum) - 1) if cum[j] <= d); t = (d - cum[k]) / (cum[k + 1] - cum[k]); p = c[k].lerp(c[k + 1], t); u = (c[k + 1] - c[k]).normalized(); w = V((0, 1, 0)); w = (w - u * w.dot(u)).normalized(); q = u.cross(w) * .0065; u = u * .0080
            g.rings([[p + w * y + (u * a + q * e) * r for a, e in ((-1, 0), (0, -1), (1, 0), (0, 1))] if r else [p + w * y] for y, r in ((-.042, 1), (.020, 1), (.044, 0))], S.SET)
    return fn


def flamer(g):
    s = S.SET; g.box((-.026, -.10, -.030), (.026, .16, .046), s); g.box((-.018, -.06, .046), (.018, .10, .062), s); g.lathe([(0, 0), (.020, 0), (.020, .18), (.015, .19), (.015, .48), (0, .48)], (0, .155, .012), (0, 1, 0), s, n=8)
    g.pipe([(.0, .20, -.022), (.0, .50, -.030), (0, .80, -.030), (0, .835, -.012)], .006, s, n=5); g.pipe([(0, -.09, -.02), (-.05, -.18, -.16), (-.06, -.26, -.30)], .014, s, n=6); g.lathe([(0, 0), (.024, 0), (.028, .02), (.020, .02), (0, .01)], (0, .795, .012), (0, 1, 0), s, n=8)


def flamer_wood(g):
    g.loft_z([(-.028, -.012, .018, .028, 4), (-.115, -.048, .018, .026, 4)], S.SET, n=8); g.loft_y([(.17, -.034, .0, .026, 5), (.29, -.034, .0, .026, 5)], S.SET, n=8)


def short_gun(g):
    s = S.SET; g.box((-.026, -.12, -.032), (.026, .205, .050), s); g.box((-.018, -.09, .050), (.018, .14, .062), s); g.box((-.018, .075, -.170), (.018, .125, -.03), s); g.lathe([(0, 0), (.013, 0), (.013, .05), (0, .05)], (0, .355, .018), (0, 1, 0), s, n=8)
    g.box((-.012, -.30, -.045), (.012, -.285, .045), s); g.pipe([(0, -.12, .02), (0, -.29, .02)], .008, s, n=5); g.pipe([(0, -.12, -.015), (0, -.29, -.03)], .008, s, n=5); g.box((-.005, .33, .04), (.005, .345, .07), s)


def short_wood(g):
    g.loft_z([(-.030, -.012, .018, .028, 4), (-.115, -.048, .018, .026, 4)], S.SET, n=8)


BELT = [(.045, .08, .03), (.085, .08, .035), (.115, .078, .00), (.125, .07, -.10), (.125, .04, -.22), (.12, -.02, -.31), (.11, -.10, -.33), (.10, -.17, -.28), (.09, -.21, -.20)]
GUNS = {"rifle": (("gun", "gun", rifle), ("stock", "wood", rifle_wood), ("bayonet", "steel", bayonet)), "gunner": (("gun", "gun", heavy), ("stock", "wood", heavy_wood), ("gunbelt", "brass", belt_loop(BELT, 26))),
        "flame": (("gun", "gun", flamer), ("stock", "wood", flamer_wood)), "sergeant": (("gun", "gun", short_gun), ("stock", "wood", short_wood)),
        "officer": (("gun", "gun", short_gun), ("stock", "wood", short_wood))}  # v0.1.2 humans: the officer's laser pistol is bound over it (tools/blender/humans/bind_weapons.py)


def build(model, shell_parts, head, src, root, gunmat):
    """One soldier in pieces: {part: object}, each with its look (build_soldiers.LOOK) and its weights."""
    job = model.split("_")[1] if "_" in model else model; hangar = job == "hangar"; flyer = job == "flyer"; worker = job == "worker" or hangar; bare = worker or flyer; coll = bpy.data.collections.new(model + "_parts"); root.children.link(coll); P = {}; RIVETS.clear(); mat = common.own_material(S.SET); z_top, z_hem = .975, .845 if flyer else .790 if hangar else .485  # v0.3.10: the flyer's coat is cut off at the hip, the hangar man's smock tucked up there

    def add(key, look, obj):
        obj["look"] = look; P[key] = obj; return obj

    def keep(part, look, tris, key=None):
        o = shell_parts[part].copy(); o.data = shell_parts[part].data.copy(); o.name = f"{model}.{part}"; o.hide_viewport = o.hide_render = False; coll.objects.link(o); weld(o, .0004); return add(key or part, look, decimate(o, tris))

    # Under the plates: sleeves and body of the coat, trousers, boots, bare hands, an open face.
    jacket = keep("jacket", "coat", 1500 if flyer else 1150); S.smooth_torso(jacket); smooth_arms(jacket); S.inflate(jacket, .014, .030); trousers = keep("trousers", "trousers", 560); drop_scraps(trousers, .12); boots = keep("boots", "boots", 460); S.delete_faces(boots, lambda c, dom, zs: min(zs) > .225)
    if hangar or flyer: C.no_scraps(jacket); src = C.steady(src, jacket)
    for v in boots.data.vertices:  # a blunt working boot: the toe comes down
        v.co.z = .045 + (v.co.z - .045) * (.76 if v.co.x > .02 else .76 + .24 * min(1, (.02 - v.co.x) / .07)) if v.co.z > .045 and v.co.z < .16 else v.co.z
    hands = keep("gloves", "gloves" if job == "flame" or flyer else "skin", 560 if job == "rifle" else 420, "hands")
    if job != "flame" and not flyer:
        S.inflate(hands, -.0035, -.0035)
    S.delete_faces(jacket, lambda c, dom, zs: max(zs) < z_top - .03 and not any(d in S.ARM_BONES for d in dom)); S.delete_faces(trousers, (lambda c, dom, zs: min(zs) > .985) if flyer or hangar else (lambda c, dom, zs: max(zs) > .93))
    for o in list(P.values()):
        S.finish(o)
    h = head.copy(); h.data = head.data.copy(); h.name = model + ".face"; h.hide_render = h.hide_viewport = False; coll.objects.link(h)
    if not hangar:  # v0.3.10: base_head now gives whole ears; under a helmet only what lies inside it stays, as before
        bm = bmesh.new(); bm.from_mesh(h.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if abs(v.co.y) >= .10], context="VERTS"); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS"); bm.to_mesh(h.data); bm.free()
    if hangar or flyer:  # v0.3.10: the neck's lower end, inside the coat's collar, cut off and drawn in, so it doesn't come through the coat's back when he bends
        S.delete_faces(h, lambda c, dom, zs: max(zs) < 1.522)
        for v in h.data.vertices:
            t = min(1, max(0, (1.525 - v.co.z) / .03)) * .020; n = math.hypot(v.co.x - .014, v.co.y); v.co.x -= (v.co.x - .014) / n * t; v.co.y -= v.co.y / n * t
    add("face", "skin", like_smooth(S.finish(decimate(h, 1200 if job == "rifle" else 950)), head)); add("eyes", "eyes", lump(coll, model + ".eyes", lambda g: [g.sphere((.1062, y, 1.6535), .0126, S.SET, n=8, rings=5) for y in (-.0325, .0325)], src, bone="Head"))
    body = S.bvh_of([jacket, trousers, P["boots"]]); legs = S.bvh_of([trousers, P["boots"]]); limb = S.bvh_of([jacket], skip_arms=False); tails, tails_in = (C.closed_coat(sys.modules[__name__], coll, model, S.bvh_of([jacket, trousers]), z_top, z_hem) if flyer or hangar else coat_tails(coll, model, S.bvh_of([jacket, trousers]), z_top, z_hem))
    for o, k, l in ((tails, "coat", "smock" if worker else "coat"), (tails_in, "coatin", "smock" if worker else "lining")):
        tail_weights(o, z_top, z_hem); add(k, l, o)
    coat = S.bvh_of([jacket, tails])
    if worker:  # Build 4 (items 11, 12): no helmet but a close knit cap; a pale canvas smock over the coat, front and back (its own paint zone); the sleeves stay the coat's
        sm = jacket.copy(); sm.data = jacket.data.copy(); sm.name = model + ".smock"; coll.objects.link(sm); hangar or S.delete_faces(sm, lambda c, dom, zs: all(d in S.ARM_BONES for d in dom) or min(zs) > 1.47)
        S.inflate(sm, .012, .012 if hangar else .006); hangar and C.cut_smock(sm, jacket); add("smock", "smock", S.finish(sm))
        top = [v.co for v in h.data.vertices if 1.66 < v.co.z < 1.735]; cx = sum(v.x for v in top) / len(top); R = max(math.hypot(v.x - cx, v.y) for v in top) + .010; S.log("cap", round(cx, 3), round(R, 3))
        add("cap", "knit", lump(coll, model + ".cap", lambda g: (g.lathe([(R + .004, 0), (R + .007, .05), (R * .99, .08), (R * .91, .118), (R * .72, .150), (R * .40, .171), (0, .178)], (cx, 0, 1.662), (-.22, 0, 1), S.SET, n=16),
                                                              g.ring_band((cx - .005, 0, 1.684), (-.22, 0, 1), R + .004, R + .010, .044, S.SET, n=16)), src, bone="Head"))
    else:
        for o, k, l in zip(C.thin_helmet(sys.modules[__name__], coll, model) if flyer else helmet(coll, model), ("helmet", "helmetin", "browband", "flaps"), ("plate", "lining", "band", "gloves")):
            S.weights_bone(o, "Head"); add(k, l, o)
        add("chinstrap", "web", lump(coll, model + ".chinstrap", lambda g: g.pipe([(x, y * s, z) for x, y, z, s in ((.068, .087, 1.592, 1), (.088, .058, 1.546, 1), (.098, 0, 1.530, 1), (.088, .058, 1.546, -1), (.068, .087, 1.592, -1))] if flyer else [(.072, .097, 1.585), (.090, .060, 1.545), (.098, 0, 1.532), (.090, -.060, 1.545), (.072, -.097, 1.585)], .005, S.SET, n=4), src, bone="Head"))

    def near(key, look, b, weights=None, flat=True):
        o = made(b, f"{model}.{key}", coll, flat=flat); (weights or (lambda q: S.weights_nearest(q, src)))(o); return add(key, look, o)

    def on(bone):
        return lambda o: S.weights_bone(o, bone)

    # Chest: two white slabs, his left one lapped over the other; two dark bands below that wrap the ribs.
    def top_x(y, z, o):
        return max(.204 - max(0, abs(y) - .085) * .42 - max(0, z - 1.35) ** 1.25 * 1.15 - max(0, 1.29 - z) * .10, (ray_x(body, y, z) or 0) + .006) + o
    rows = ((1.232, .006, .118), (1.266, .003, .168), (1.335, .003, .172), (1.392, .003, .156), (1.426, .040, .134))
    for s, key, lap in (((1, "chestL", .006), (-1, "chestR", 0)) if not bare else ()):
        b = common.MeshBuilder(); bent(b, [[V((top_x(y * s, z, lap), y * s, z)) for y in (y0 - (.012 if s > 0 and y0 < .01 else 0), y0 + (.088 - y0) * .9, max(y1 - .030, .092), y1)] for z, y0, y1 in rows], .019, .005, key, side=s, every=.14); near(key, "panel", b)
    for key, z0, z1, a, o in ((("band1", 1.150, 1.246, 80, .010), ("band2", 1.066, 1.166, 76, .005)) if not bare else ()):
        b = common.MeshBuilder(); grid = []
        for z in (z0, (z0 + z1) / 2, z1):
            line = []
            for th in (-a, -52, -22, 22, 52, a):
                p = S.surface_at(body, z, deg(th))[0]; r = math.hypot(p.x, p.y) if p else .2; line.append(V((math.cos(deg(th)), math.sin(deg(th)), 0)) * max(r + .006, {22: .212, 52: .214}.get(abs(th), .200)) * (.992 + o) + V((0, 0, z)))
            grid.append(line)
        bent(b, grid, .014, .004, key, every=.14); near(key, "plate", b)
    if not bare:
        col = S.band(model + ".collar", coll, S.bvh_of([jacket]), 1.448, 1.512, .016, cx=.012, flare_top=.022, n_ang=14, rings=1, thick=.011); S.weights_nearest(col, src); add("collar", "plate", S.finish(col, flat=True))
    nk = common.MeshBuilder(); rings = [[nk.vertex(V((.026 + r * math.cos(a), r * .92 * math.sin(a), z - .012 * math.cos(a) * (1 if z < 1.5 else .6))), (0, 0, 1), (0, 0)) for a in [2 * math.pi * k / 14 for k in range(14)]] for z, r in ((1.470, .096), (1.512, .094), (1.540, .088), (1.556, .078), (1.550, .066))]
    S.grid_faces(nk, rings, mat); near("scarf", "scarf", nk, flat=False)

    # Back: one dark plate, a smaller one over the spine.
    def bx(y, z):
        return min(-.150 + max(0, abs(y) - .09) * .35 + max(0, z - 1.36) * .30, (ray_x(body, y, z, -1) or 0) - .004)
    if not bare:
        b = common.MeshBuilder(); bent(b, [[V((bx(y, z), y, z)) for y in (-w, -.092, .092, w)] for z, w in ((1.092, .120), (1.13, .150), (1.28, .160), (1.39, .150), (1.425, .126))], .011, .004, "back", side=-1, every=.15)
        x = min(bx(y, z) for y in (-.08, .08) for z in (1.17, 1.28, 1.38)) - .009; slab(b, [V((x, y, z)) for y, z in ((-.084, 1.185), (-.062, 1.163), (.062, 1.163), (.084, 1.185), (.084, 1.362), (.062, 1.384), (-.062, 1.384), (-.084, 1.362))], (-1, 0, 0), .012, .004, "back"); near("back", "plate", b)

    for side, name in ((1, "Left"), (-1, "Right")):
        # Shoulders: slabs bent once, a white strip below each. Both are the accent zone: the game colours his own left and gives the right to the plates.
        j = ARM[side]; a = (j[1] - j[0]).normalized(); out = V((0, side, 0)); out = (out - a * out.dot(a)).normalized(); m = Matrix((V((1, 0, 0)), out, a)).transposed().to_4x4(); m.translation = j[0]; key = "shoulder" + name[0]

        def wt(o, j=j, a=a, name=name):
            S.set_weights(o, [{name + "Arm": .50, name + "Shoulder": .50} if (v.co - j[0]).dot(a) > -.03 else {name + "Arm": .28, name + "Shoulder": .52, "Spine2": .20} for v in o.data.vertices])

        def lie(z, h, y, off, m=m):  # how far out a row must stand to lie on the sleeve
            hit = [limb.ray_cast(m @ V((x * h, .35, z)), m.to_3x3() @ V((0, -1, 0)), .35) for x in (-.6, 0, .6)]; far = [.35 - q[3] for q in hit if q[0]]; return (max(far) if far else y) + off
        wide = max(lie(z, .11, .09, .006) for z in (-.03, .004, .074))
        if not flyer: b = common.MeshBuilder(); bent(b, [[m @ V((x * h, y, z)) for x in (-1, -.55, .55, 1)] for y, z, h in ((lie(-.124, .078, .046, .006), -.124, .078), (wide - .008, -.060, .112), (wide, .004, .118), (wide, .074, .110), (wide - .006, .096, .080))], .018, .005, key, side=side, every=.12, back=True); near(key, "plate" if hangar and side < 0 else "accent", b, wt)  # v0.3.10: the hangar man's square is in the accent on both halves (body.json "machine"), so his other shoulder is plate itself
        if not bare:
            b = common.MeshBuilder(); bent(b, [[m @ V((x * h, lie(z, h, y, .001), z)) for x in (-1, -.5, .5, 1)] for y, z, h in ((.082, .060, .098), (.082, .120, .094), (.077, .140, .074))], .013, .004, side=side, back=True); near("strip" + name[0], "panel", b, wt)
        if job == "sergeant" and side > 0:
            for q, (z0, z1) in enumerate(((.128, .205), (.195, .265))):
                b = common.MeshBuilder(); bent(b, [[m @ V((x * h, y, z)) for x in (-1, -.5, .5, 1)] for y, z, h in ((lie(z0, .08, .08, .004), z0, .086), (lie(z1, .08, .08, .004), z1 - .02, .084), (lie(z1, .08, .08, .001), z1, .064))], .014, .004, f"extra{q}", side=side, back=True); near(f"extra{q}", "plate", b, on("LeftArm"))
            d = (j[2] - j[1]).normalized(); q = V((-.45, side, .25)); q = (q - d * q.dot(d)).normalized(); m2 = Matrix((d.cross(q), q, -d)).transposed().to_4x4(); m2.translation = j[1].lerp(j[2], .60) + q * .052
            b = common.MeshBuilder(); bent(b, [[m2 @ V((x, y, z)) for x, y in ((-.056, -.030), (-.028, 0), (.028, 0), (.056, -.030))] for z in (-.085, .085)], .013, .004, "bracer", side=-1); near("bracer", "plate", b, on("LeftForeArm"))
        if job == "officer" and side > 0:  # v0.1.2 humans (B4 stand-in 4): his rank, four metal bars on the front edge of the orange shoulder (ARMS_AND_ARMOUR: fingers read them in the dark)
            b = common.MeshBuilder()
            for q in range(4):
                z0 = -.020 + q * .026; bent(b, [[m @ V((x * .118, wide + .026, z)) for x in (.50, .70, .88)] for z in (z0, z0 + .012)], .007, .002, None, side=side, back=True)
            near("bars", "steel", b, on("LeftArm"))
        # Square knees, tall flat shins, straps behind.
        if not bare:  # no plates on his legs: a lighter man
            ky = .146 * side; kx = (ray_x(legs, ky, .475) or .05) + .004; b = common.MeshBuilder(); bent(b, [[V((kx - d, ky + y, z)) for y, d in ((-.066, .045), (-.038, 0), (.038, 0), (.066, .045))] for z in (.408, .432, .520, .546)], .020, .005, "knee" + name, every=.2)
            slab(b, [V((kx + .016, ky + y, z)) for y, z in ((-.030, .436), (.030, .436), (.036, .450), (.036, .505), (.030, .518), (-.030, .518), (-.036, .505), (-.036, .450))], (1, 0, 0), .012, .004); near("knee" + name, "plate", b, on(name + "Leg")); grid = []
            for z, w, f in ((.128, .044, 0), (.160, .052, 0), (.300, .060, 0), (.375, .064, .010), (.398, .058, .016)):
                y = (.146 + .035 * (.47 - z) / .403) * side; fx = min(max([ray_x(legs, y + q, z) or -.1 for q in (-.03, 0, .03)]) + .010 + f, .072); grid.append([V((fx - d, y + q * w, z)) for q, d in ((-1, .050), (-.56, 0), (.56, 0), (1, .050))])
            b = common.MeshBuilder(); bent(b, grid, .014, .004, "shin" + name, every=.16); near("shin" + name, "plate", b, on(name + "Leg"))
            for q, z in enumerate((.185, .335)):
                t = (.47 - z) / .403; near(f"legstrap{name}{q}", "web", leg_ring(legs, (-.018 - .049 * t, (.146 + .035 * t) * side), z - .014, z + .014, .007), on(name + "Leg"))
        # A thick sole: the outline of the boot, stood out a little.
        pts = [V((v.co.x, v.co.y)) for v in P["boots"].data.vertices if v.co.z < .075 and v.co.y * side > 0]; c = sum(pts, V((0, 0))) / len(pts); ring = []
        for k in range(10):
            d = V((math.cos(2 * math.pi * k / 10), math.sin(2 * math.pi * k / 10))); ring.append(c + (max(pts, key=lambda p: (p - c).dot(d)) - c) * 1.05)
        b = common.MeshBuilder(); lo, hi = ([b.vertex(V((p.x, p.y, z)), (0, 0, 1), (0, 0)) for p in ring] for z in (.002, .042)); S.grid_faces(b, [lo, hi], mat); b.face(lo[::-1], mat); b.face(hi, mat); near("sole" + name, "sole", b, lambda o, c=c: S.weights_rigid(o, src, (c.x - .03, c.y, .05)))

    # Belly: a band and a hanging plate with cut corners, below the belt.
    if not bare:
        fx = max(ray_x(coat, y, z) or 0 for y in (-.08, 0, .08) for z in (.78, .86, .93)) + .004; b = common.MeshBuilder(); bent(b, [[V((fx - d, y, z)) for y, d in ((-w, .030), (-w * .62, 0), (w * .62, 0), (w, .030))] for z, w in ((.868, .128), (.948, .134))], .012, .004, "belly", every=.2)
        slab(b, [V((fx - .006, y, z)) for y, z in ((-.066, .742), (.066, .742), (.104, .785), (.108, .880), (-.108, .880), (-.104, .785))], (1, 0, 0), .012, .004, "belly"); near("belly", "plate", b, lambda o: tail_weights(o, z_top, z_hem, .55))
    z_b = 1.005; belt = S.band(model + ".belt", coll, S.bvh_of([jacket, tails, P["smock"]]) if hangar else coat, z_b - .030, z_b + .030, .016 if hangar or flyer else .010, rings=1, n_ang=40 if hangar or flyer else 20, inner=False); S.weights_nearest(belt, src); add("belt", "web", belt); bv = S.bvh_of([belt], skip_arms=False)

    def kit(key, look, boxes, anchor):
        bb = common.MeshBuilder()
        for m, size, c, bev in boxes:
            S.kit_box(bb, m, size, c, bev)
        o = made(bb, f"{model}.{key}", coll); S.weights_rigid(o, src, anchor); return add(key, look, o)
    front_, back_, hi_ = (.1, 0, z_b), (-.14, 0, 1.12), (-.12, 0, 1.36)
    if not bare: kit("pouches", "pouch", [x for t in ((-58, -36, 36, 58) if job != "gunner" else (-54, 54)) for x in ((frame_at(bv, z_b, deg(t), .028), (.080, .050, .112), (0, 0, -.022), .007), (frame_at(bv, z_b, deg(t), .030), (.084, .056, .040), (0, 0, .020), .005))], front_)
    kit("buckle", "steel", [(frame_at(bv, z_b, 0, .006), (.072, .012, .054), (0, 0, 0), .004)], front_)
    if not bare: kit("bag", "pouch", [(frame_at(coat, z_b - .12, deg(-112), .044), (.19, .085, .19), (0, 0, 0), .014), (frame_at(coat, z_b - .12, deg(-112), .050), (.195, .090, .07), (0, 0, .065), .010)], (-.06, -.15, z_b - .06))
    if not flyer: add("bottle", "blanket", lump(coll, model + ".bottle", lambda g: g.lathe([(0, 0), (.046, 0), (.054, .014), (.054, .13), (.034, .165), (.020, .17), (.020, .195), (0, .195)], (-.130, .178, .800), (0, 0, 1), S.SET, n=8), src, anchor=(-.06, .15, .915 if hangar else z_b - .06)))
    torso = S.bvh_of([jacket] + [P[k] for k in ("chestL", "chestR", "back") if k in P])
    for side in ((1, -1) if not bare else ()):
        s = S.strap(f"{model}.strap{side}", coll, torso, [(.212, .088 * side, 1.378), (.185, .089 * side, 1.418), (.125, .094 * side, 1.450), (.03, .100 * side, 1.505), (-.08, .098 * side, 1.47), (-.145, .092 * side, 1.415)], .046, thick=.010, offset=.009, step=.04); S.weights_nearest(s, src); add(f"strap{side}", "web", s)
    px = min(ray_x(body, y, 1.08, -1) or 0 for y in (-.1, 0, .1)) - .066; bx0 = min(v.co.x for v in P["back"].data.vertices) if "back" in P else 0
    if worker:  # the tool roll on his right hip (canvas round his small tools), two straps
        add("tool", "blanket", lump(coll, model + ".tool", lambda g: g.lathe([(0, 0), (.040, 0), (.047, .012), (.047, .248), (.040, .26), (0, .26)], (-.13, -.235, .915), (1, 0, 0), S.SET, n=10), src, anchor=(0, -.17, .915 if hangar else .95)))
        add("toolstraps", "web", lump(coll, model + ".toolstraps", lambda g: [g.ring_band((x, -.235, .915), (1, 0, 0), .046, .052, .024, S.SET, n=10) for x in (-.06, .07)], src, anchor=(0, -.17, .915 if hangar else .95)))
    elif job != "flame" and not flyer:  # the blanket roll with his pick under it
        add("roll", "blanket", lump(coll, model + ".roll", lambda g: g.lathe([(0, 0), (.045, 0), (.060, .012), (.060, .358), (.045, .37), (0, .37)], (px, -.185, 1.065), (0, 1, 0), S.SET, n=10), src, anchor=back_))
    if job in ("rifle", "sergeant"):
        add("rollstraps", "web", lump(coll, model + ".rollstraps", lambda g: [g.ring_band((px, y, 1.065), (0, 1, 0), .058, .065, .030, S.SET, n=10) for y in (-.10, .10)], src, anchor=back_))
        add("pickwood", "wood", lump(coll, model + ".pickwood", lambda g: g.cyl((px - .005, -.16, .985), (px - .005, .10, .985), .015, S.SET, n=6), src, anchor=back_)); add("pick", "steel", lump(coll, model + ".pick", lambda g: g.cyl((px - .005, .098, .985), (px - .005, .150, .985), .020, S.SET, n=6, r1=.010), src, anchor=back_))
    if job == "gunner":  # the drum across his back and its frame
        dx, dz = bx0 - .135, 1.405; add("drum", "gun", lump(coll, model + ".drum", lambda g: g.lathe([(0, 0), (.095, 0), (.098, .010), (.128, .012), (.134, .020), (.134, .050), (.126, .054), (.126, .396), (.134, .400), (.134, .430), (.128, .438), (.098, .440), (.095, .450), (0, .450)], (dx, -.225, dz), (0, 1, 0), S.SET, n=14), src, anchor=hi_))
        add("drumstraps", "web", lump(coll, model + ".drumstraps", lambda g: ([g.ring_band((dx, y, dz), (0, 1, 0), .124, .134, .032, S.SET, n=10) for y in (-.09, .09)], [g.box((dx + .09, y - .02, 1.14), (bx0 + .004, y + .02, 1.50), S.SET) for y in (-.09, .09)]), src, anchor=hi_))
    if job == "flame":  # one upright bottle, a raised visor, the hide apron
        bxx = bx0 - .100; add("flask", "steel", lump(coll, model + ".flask", lambda g: (g.lathe([(0, 0), (.060, .008), (.092, .040), (.092, .47), (.070, .53), (.026, .555), (.026, .60), (0, .60)], (bxx, -.02, 1.08), (0, 0, 1), S.SET, n=14), g.pipe([(bxx, -.02, 1.675), (bxx, -.02, 1.715), (bxx + .02, -.10, 1.715), (bxx + .03, -.17, 1.60), (bxx + .06, -.20, 1.30), (bxx + .10, -.24, 1.02)], .014, S.SET, n=6)), src, anchor=hi_))
        add("flaskstraps", "web", lump(coll, model + ".flaskstraps", lambda g: [g.ring_band((bxx, -.02, z), (0, 0, 1), .090, .098, .032, S.SET, n=14) for z in (1.20, 1.46)], src, anchor=hi_))
        vm = Matrix.Translation((.040, 0, 1.725)) @ Matrix.Rotation(deg(-72), 4, "Y"); b = common.MeshBuilder(); bent(b, [[vm @ V((.175 * math.cos(deg(a)), .165 * math.sin(deg(a)), z)) for a in (-75, -50, -25, 0, 25, 50, 75)] for z in (-.11, .0, .07)], .008, .003); near("visor", "plate", b, on("Head"))
        av = S.bvh_of([P[k] for k in ("coat", "belly", "chestL", "chestR", "band1", "band2", "belt", "pouches")], skip_arms=False); grid = []
        for z, w in ((1.40, .10), (1.30, .145), (1.235, .155), (1.17, .165), (1.115, .175), (1.06, .185), (.95, .20), (.82, .205), (.66, .205), (.50, .205), (.36, .20)):
            xs = [max([ray_x(av, y * w + q, z) or 0 for q in (-.02, 0, .02)] + [.12]) + (.014 if z > .95 else .028) for y in (-1, -.5, 0, .5, 1)]; m0 = max(xs); grid.append([V((max(f, m0 - .10 * abs(y)), y * w, z)) for f, y in zip(xs, (-1, -.5, 0, .5, 1))])

        def apron(o):
            out = []
            for v in o.data.vertices:
                t = .9 * min(1, max(0, (.97 - v.co.z) / .45)); s = min(1, max(0, v.co.y / .24 + .5)); out.append(src.sample(v.co, True) if v.co.z > .97 else {"Hips": 1 - t, "LeftUpLeg": t * s, "RightUpLeg": t * (1 - s)})
            S.set_weights(o, out)
        b = common.MeshBuilder(); bent(b, grid, .006, .002, side=-1); near("apron", "hide", b, apron)
    if job == "officer":  # v0.1.2 humans (B4 stand-in 4): his own marks. A raised comb along the helmet's crown (the army's accent), binoculars on a strap at the chest, a map case on the left hip,
        # the pistol's holster on the right. No peaked cap, nothing borrowed.
        top = max(v.co.z for v in P["helmet"].data.vertices); hx = [v.co.x for v in P["helmet"].data.vertices if v.co.z > top - .012]; cx0, cx1 = min(hx), max(hx)
        add("comb", "accent", lump(coll, model + ".comb", lambda g: g.box((cx0 - .006, -.012, top - .006), (cx1 + .006, .012, top + .026), S.SET), src, bone="Head"))
        bz = 1.285; bxf = max(top_x(y, bz, .006) for y in (-.05, 0, .05)) + .045  # in front of the chest slabs
        add("binos", "gun", lump(coll, model + ".binos", lambda g: ([g.cyl((bxf - .020, y, bz - .045), (bxf + .010, y, bz + .060), .025, S.SET, n=10, r1=.021) for y in (-.034, .034)], g.box((bxf - .018, -.012, bz + .004), (bxf + .004, .012, bz + .040), S.SET),
                                                                   [g.cyl((bxf - .022, y, bz - .049), (bxf - .019, y, bz - .044), .023, S.SET, n=10) for y in (-.034, .034)]), src, anchor=(.1, 0, 1.30)))
        add("binostrap", "web", lump(coll, model + ".binostrap", lambda g: [g.pipe([(bxf - .004, .056 * s, bz + .050), (bxf - .02, .080 * s, 1.36), (.11, .094 * s, 1.43), (.035, .102 * s, 1.50), (-.05, .090 * s, 1.49)], .0055, S.SET, n=4) for s in (1, -1)], src, anchor=(.1, 0, 1.30)))
        hipL, hipR = (-.02, .175, z_b - .10), (.0, -.175, z_b - .07)
        add("mapcase", "pouch", lump(coll, model + ".mapcase", lambda g: (g.box((-.11, .225, z_b - .27), (.12, .262, z_b - .045), S.SET), g.box((-.115, .222, z_b - .10), (.125, .266, z_b - .045), S.SET)), src, anchor=hipL))
        add("holster", "pouch", lump(coll, model + ".holster", lambda g: (g.box((.01, -.262, z_b - .25), (.085, -.222, z_b - .035), S.SET), g.box((.005, -.266, z_b - .085), (.09, -.218, z_b - .035), S.SET)), src, anchor=hipR))
    if job == "sergeant":  # the number board on its staff, the cleaver at his hip
        sx, sy = bx0 - .03, .17; add("staff", "gun", lump(coll, model + ".staff", lambda g: (g.cyl((sx, sy, 1.14), (sx, sy, 2.02), .011, S.SET, n=6), g.box((sx - .02, sy - .03, 1.20), (bx0 + .004, sy + .03, 1.24), S.SET), g.box((sx - .02, sy - .03, 1.38), (bx0 + .004, sy + .03, 1.42), S.SET)), src, bone="Spine2")); b = common.MeshBuilder()  # v0.1.5: stiff on his back (fix_staff.py), not swung by the neck
        for n in (-1, 1):
            slab(b, [V((sx - .012, sy + y, z)) for y, z in ((-.15, 2.0), (.15, 2.0), (.15, 2.20), (.13, 2.22), (-.13, 2.22), (-.15, 2.20))], (n, 0, 0), .010, .003, "board")
        near("board", "accent", b, on("Spine2")); hip = (0, .16, z_b - .04)
        add("cleaver", "steel", lump(coll, model + ".cleaver", lambda g: g.rings([[V((x, .272 + e, z)) for x, z in ((-.045, .60), (.05, .60), (.055, .86), (-.02, .88))] for e in (0, .006)], S.SET), src, anchor=hip)); add("cleaverwood", "wood", lump(coll, model + ".cleaverwood", lambda g: g.cyl((.015, .275, .865), (.02, .275, .995), .014, S.SET, n=6), src, anchor=hip))
    for key, look, fn in (GUNS[job] + (("sleeve", "sleeve", sleeve(model)),) if not bare else ()):  # the worker carries no weapon
        o = lump(coll, f"{model}.{key}", fn, src, bone="Rifle"); at = o.data.attributes.new("loc", "FLOAT_VECTOR", "POINT")
        for v in o.data.vertices:
            at.data[v.index].vector = v.co
        o.data.transform(gunmat); o.data.update(); add(key, look, o)
    if flyer: C.flyer(sys.modules[__name__], coll, model, P, add, near, on, src, jacket, trousers, z_hem)
    if hangar: C.hangar(sys.modules[__name__], coll, model, P, add, near, on, src, jacket, P["smock"], legs, z_hem)
    for k in ("jacket", "coat") + (("collar",) if flyer else ()):
        quilt_frame(P[k])
    return P
