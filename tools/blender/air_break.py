"""Broken aircraft (v0.3.10, build_air.py): holes torn through real skin with leaves bent out of it and ribs and pipes behind, ragged breaks, burnt shells that bend with everything bolted
to them, thrown pieces that hold together. Blender metres, X the front, Y the craft's left, Z up."""
import math
import random

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import air_kit as ak
from air_kit import Part

BIG = 0.9        # a solid of more skin than this (m2) is a plate to be torn; less is something bolted on it


def solids(bm, weld=0.0):
    """The separate solids of a mesh, as lists of faces. weld: corners nearer than this count as one."""
    bm.faces.ensure_lookup_table()
    near = {}
    if weld:
        for v in bm.verts:
            near.setdefault(tuple(int(round(c / weld)) for c in v.co), []).append(v)
    seen, out = set(), []
    for f in bm.faces:
        if f.index in seen:
            continue
        stack, solid = [f], []
        seen.add(f.index)
        while stack:
            g = stack.pop()
            solid.append(g)
            for v in g.verts:
                for w in (near[tuple(int(round(c / weld)) for c in v.co)] if weld else (v,)):
                    for h in w.link_faces:
                        if h.index not in seen:
                            seen.add(h.index)
                            stack.append(h)
        out.append(solid)
    return out


def outline(r, seed, n=26):
    """A ragged round: angles and reaches, longer along the craft (a) than across it, with bites and tongues."""
    rng = random.Random(seed)
    p1, p2 = rng.uniform(0, 6.28), rng.uniform(0, 6.28)
    out = []
    for k in range(n):
        t = 2 * math.pi * (k + rng.uniform(-0.28, 0.28)) / n
        q = 0.78 + 0.13 * math.sin(2 * t + p1) + 0.09 * math.sin(3 * t + p2) + rng.uniform(-0.13, 0.13)
        out.append((t, r * q * (1.0 + 0.18 * abs(math.cos(t)))))
    return out


def leaf(p, u, v, out, n, long, rng, zone="iron", th=0.007):
    """One leaf of skin torn off along the edge u to v: bent twice, narrower and crooked at its end, as thick as the plate."""
    side = (v - u)
    skew = side * rng.uniform(-0.30, 0.30)
    lift = rng.uniform(0.45, 1.0)
    d1 = (out * 1.0 + n * lift).normalized()
    d2 = (out * rng.uniform(-0.1, 0.7) + n * rng.uniform(0.7, 1.2)).normalized()
    a, b = u - out * 0.012 - n * 0.006, v - out * 0.012 - n * 0.006
    m = (u + v) / 2 + d1 * long * 0.55 + skew * 0.4
    e = m + d2 * long * 0.45 + skew
    w1, w2 = side * rng.uniform(0.36, 0.50), side * rng.uniform(0.08, 0.30)
    n1, n2 = d1.cross(side).normalized() * th, d2.cross(side).normalized() * th * 0.6
    p.loft([[a, b, b + n1, a + n1], [m - w1, m + w1, m + w1 + n1, m - w1 + n1], [e - w2, e + w2, e + w2 + n2, e - w2 + n2]], zone, "s")


def pierce(obj, at, n, r, seed, deep=0.34, inside=True):
    """Tears a hole through the plates at this place: every big solid there is cut with a ragged cutter, what was bolted on it there goes with it, leaves of the skin stand out
    round the rim, ribs and pipes show behind. Returns the object and (place on the skin, its normal, r)."""
    rng = random.Random(seed * 7 + 3)
    n = Vector(n).normalized()
    at = Vector(at)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.normal_update()
    sol = solids(bm)
    size = [sum(f.calc_area() for f in s) for s in sol]
    of = {f.index: i for i, s in enumerate(sol) for f in s}
    tree = BVHTree.FromBMesh(bm)
    hit, want, p, gone = None, [], at + n * 0.6, 0.0
    while gone < 1.6:
        h = tree.ray_cast(p, -n, 2)
        if h[0] is None:
            break
        i = of[h[2]]
        if size[i] > BIG and h[1].dot(n) > 0.2:
            if hit is None:
                hit = (h[0].copy(), h[1].copy())
            if (hit[0] - h[0]).dot(n) > 0.12:
                break
            if i not in want:
                want.append(i)
        p = h[0] - n * 0.002
        gone = (at + n * 0.6 - p).dot(n)
    if hit is None:
        raise SystemExit(f"air_break.pierce: nothing to tear at {tuple(at)}")
    at, n = hit
    a = Vector((1, 0, 0)) - n * n.x
    a = (a if a.length > 0.3 else Vector((0, 0, 1)) - n * n.z).normalized()
    b = n.cross(a)
    drop = set()
    for i, s in enumerate(sol):
        if size[i] > BIG:
            continue
        c = sum((f.calc_center_median() for f in s), Vector()) / len(s)
        q = c - at
        if abs(q.dot(n)) < 0.16 and (q - n * q.dot(n)).length < r * 1.05 + 0.03:
            drop.add(i)
    far = tree.ray_cast(at - n * 0.004, -n, 4)
    thick = (far[0] - at).length if far[0] is not None else 9.0
    through = thick < deep + 0.02
    ring = outline(r, seed)
    big = {i: {f.index for f in sol[i]} for i in want}
    rest = {f.index for i, s in enumerate(sol) if i not in want and i not in drop for f in s}
    bm.free()

    def mesh(scale, d, zone=None):
        return [at + (a * math.cos(t) + b * math.sin(t)) * q * scale - n * d for t, q in ring]
    parts = [ak.keep_faces(ak.copy_of(obj, "rest"), lambda j, _: j in rest)]
    for i in want:
        one = ak.keep_faces(ak.copy_of(obj, "torn"), lambda j, _, m=big[i]: j in m)
        c = Part("cutter")
        lift = 0.25
        rows = [mesh(1.0, -lift), mesh(1.0, 0.012), mesh(1.07, 0.020), mesh(1.10, deep * 0.6), mesh(0.9, deep)]
        c.loft(rows, "dark", "s", zones=lambda k, _: "iron" if k < 1 else None)
        parts.append(ak.cut(one, [c]))
    bpy.data.objects.remove(obj)
    p = Part("leaves")

    def skin(q, way=1):
        """Where this point of the rim lies on the skin."""
        h = tree.ray_cast(q + n * 0.25 * way, -n * way, 0.6)
        return h[0] if h[0] is not None else q
    for way in (1, -1) if through else (1,):
        base = at if way > 0 else at - n * thick
        k, left = 0.0, 2 * math.pi
        while left > 0.12:
            w = min(rng.uniform(0.30, 0.72), left)
            t0, t1 = k, k + w
            k, left = k + w, left - w
            if rng.random() < (0.10 if way > 0 else 0.35):
                continue

            def rim(t):
                i = min(range(len(ring)), key=lambda j: abs((ring[j][0] - t + math.pi) % (2 * math.pi) - math.pi))
                return skin(base + (a * math.cos(t) + b * math.sin(t)) * ring[i][1] * 0.99, way)
            u, v = rim(t0 + 0.04), rim(t1 - 0.04)
            o = ((u + v) / 2 - base)
            o = (o - n * o.dot(n)).normalized()
            leaf(p, u, v, o, n * way, r * (0.13 + 0.46 * rng.random() ** 2.2) * (1 if way > 0 else 0.8), rng, "hot" if rng.random() < 0.3 else "iron")
    if inside and thick > 0.16:
        for dx, d, z in ((-0.40, 0.085, "iron"), (0.34, 0.095, "iron")):   # two frames across behind the skin, a stringer, a pipe broken open
            c = at + a * r * dx - n * d
            p.box(c, (0.045, 2.1 * r, 0.10), z, "s", Matrix((a, b, n)).transposed())
            p.box(c + n * 0.05, (0.085, 2.1 * r, 0.012), z, "s", Matrix((a, b, n)).transposed())
        c = at + b * r * 0.18 - n * 0.135
        p.box(c, (2.0 * r, 0.05, 0.05), "iron", "s", Matrix((a, b, n)).transposed())
        s = 1 if rng.random() < 0.5 else -1
        c = at - b * r * 0.38 - n * 0.125
        p.tube([c - a * s * r * 1.0, c - a * s * r * 0.3, c - a * s * r * 0.05 + n * 0.05, c + a * s * r * 0.12 + n * 0.11 - b * 0.03], 0.024, "brass", "s", 8)
        p.tube([c + a * s * r * 0.95 + b * 0.05, c + a * s * r * 0.5 + b * 0.08 + n * 0.03, c + a * s * r * 0.36 + b * 0.02 + n * 0.08], 0.011, "rubber", "s", 6)
    if r > 0.14:   # two long rents running off from the hole: bare, sprung open
        for k in range(2):
            t = rng.uniform(0, 6.28)
            o = a * math.cos(t) + b * math.sin(t)
            q0 = skin(at + o * r * 0.9)
            q1 = skin(at + o * r * rng.uniform(1.35, 1.6) + a.cross(n) * r * 0.1)
            if abs((q1 - q0).dot(n)) < 0.05:
                p.strip(q0, q1, n, 0.004, 0.012, "dark", "d")
    parts.append(p)
    return ak.join(parts, "pierced"), (at, n, r)


def pierce_all(obj, holes, seed):
    """holes: [(place, way out, radius)]. Returns the object and what the painter needs."""
    obj = obj.finish() if isinstance(obj, Part) else obj
    hits = []
    for k, (at, n, r) in enumerate(holes):
        obj, h = pierce(obj, at, n, r, seed + k)
        hits.append(h)
    return obj, hits


def both(obj):
    """This left side and its right, each with skin of its own (a hurt craft is not hurt the same on both sides)."""
    obj = obj.finish() if isinstance(obj, Part) else obj
    return ak.join([obj, ak.mirrored(obj, "right")], "both")


def jag(at, way, up, wide, high, amp, seed, long=8.0, step=0.11):
    """A cutter that takes off everything past a ragged line: its near face is a broken one. way: toward what goes."""
    way, up = Vector(way).normalized(), Vector(up).normalized()
    side = up.cross(way)
    at = Vector(at)
    nu, nv = max(2, int(wide / step)), max(2, int(high / step))
    pts = np.array([[(u / nu - 0.5) * wide, (v / nv - 0.5) * high, seed] for u in range(nu + 1) for v in range(nv + 1)], np.float32)
    h = (ak.fbm(pts * (1 / step / 2.2) + seed, 3) - 0.5) * 2.6 + (ak.fbm(pts * 2.0 + seed + 9, 2) - 0.5) * 1.5
    p = Part("jag")
    v = [p.bm.verts.new(at + side * float(q[0]) + up * float(q[1]) + way * float(x) * amp) for q, x in zip(pts, h)]

    def i(a, b):
        return a * (nv + 1) + b
    mi = p.mat("iron", "s")
    far = [p.bm.verts.new(at + side * a * wide / 2 + up * b * high / 2 + way * long) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    fs = []
    for a in range(nu):
        for b in range(nv):
            fs.append([v[i(a, b)], v[i(a + 1, b)], v[i(a + 1, b + 1)]])
            fs.append([v[i(a, b)], v[i(a + 1, b + 1)], v[i(a, b + 1)]])
    fs.append([v[i(a, 0)] for a in range(nu + 1)] + [far[1], far[0]])
    fs.append([v[i(nu, b)] for b in range(nv + 1)] + [far[2], far[1]])
    fs.append([v[i(a, nv)] for a in range(nu, -1, -1)] + [far[3], far[2]])
    fs.append([v[i(0, b)] for b in range(nv, -1, -1)] + [far[0], far[3]])
    fs.append(far)
    made = [p.bm.faces.new(f) for f in fs]
    u0, v0, u1, v1 = ak.swatch_box("iron")
    for f in made:
        f.material_index = mi
        for lp in f.loops:   # on the iron's swatch from the start: a shell already laid out can be cut too
            c = lp.vert.co
            lp[p.uv].uv = ((u0 + u1) / 2 + (u1 - u0) * 0.42 * math.sin(c.x * 2.1 + c.y * 3), (v0 + v1) / 2 + (v1 - v0) * 0.42 * math.sin(c.z * 3.7 - c.x))
    bmesh.ops.recalc_face_normals(p.bm, faces=made)
    return p


def cut_big(obj, cutter, gone):
    """Cuts the big solids of a joined object one by one; the small ones whose middle gone(place) says go."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    sol = solids(bm)
    size = [sum(f.calc_area() for f in s) for s in sol]
    mid = [sum((f.calc_center_median() for f in s), Vector()) / len(s) for s in sol]
    reach = [any(gone(v.co) for f in s for v in f.verts) for s in sol]
    big = [{f.index for f in s} for i, s in enumerate(sol) if size[i] > 0.25 and reach[i]]
    rest = {f.index for i, s in enumerate(sol) if not (size[i] > 0.25 and reach[i]) and not gone(mid[i]) for f in s}
    bm.free()
    parts = [ak.keep_faces(ak.copy_of(obj, "rest"), lambda j, _: j in rest)] if rest else []
    for m in big:
        c = cutter()
        one = ak.cut(ak.keep_faces(ak.copy_of(obj, "one"), lambda j, _, m=m: j in m), [c])
        if len(one.data.polygons):
            parts.append(one)
    bpy.data.objects.remove(obj)
    return ak.join(parts, "cut")


def biggest(obj):
    """The solid with the most skin, and all the others."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    sol = solids(bm)
    top = {f.index for f in max(sol, key=lambda s: sum(f.calc_area() for f in s))}
    bm.free()
    a, b = ak.keep_faces(ak.copy_of(obj, "big"), lambda j, _: j in top), ak.keep_faces(ak.copy_of(obj, "small"), lambda j, _: j not in top)
    bpy.data.objects.remove(obj)
    return a, b


def soften(obj, long=0.95):
    """Big faces are cut into pieces no longer than this, so that a burnt shell bends with the small things bolted to it and nothing is left hanging in the air."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if any(e.calc_length() > long for e in f.edges)], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    for _ in range(6):
        es = [e for e in bm.edges if e.calc_length() > long]
        if not es:
            break
        bmesh.ops.subdivide_edges(bm, edges=es, cuts=1, use_grid_fill=True)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(obj.data)
    bm.free()
    return obj


def sag(obj, at, reach, deep, above):
    """What the fire has softened hangs down: everything over a height, within reach (x, y) of a place."""
    at = Vector(at)
    for v in obj.data.vertices:
        q = math.hypot((v.co.x - at.x) / reach[0], (v.co.y - at.y) / reach[1])
        if q < 1:
            k = (1 - q * q) ** 2 * min(max((v.co.z - above) / 0.5, 0), 1)
            v.co.z -= deep * k
    obj.data.update()
    return obj


class Solid:
    def __init__(self, faces, corners, co, polys, area):
        self.faces, self.corners, self.polys, self.area = faces, corners, polys, area
        self.put(co)

    def put(self, co):
        self.co = co
        self.tree = BVHTree.FromPolygons(co, self.polys)
        self.lo, self.hi = [[f(p[k] for p in co) for k in range(3)] for f in (min, max)]


def groups_of(obj, weld=0.0006):
    """The separate solids of an object with their trees."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    out = []
    for s in solids(bm, weld):
        vi = sorted({v.index for f in s for v in f.verts})
        at = {v: k for k, v in enumerate(vi)}
        out.append(Solid([f.index for f in s], vi, [bm.verts[v].co.copy() for v in vi], [[at[v.index] for v in f.verts] for f in s], sum(f.calc_area() for f in s)))
    bm.free()
    return out


def touches(g, h, d=0.008):
    if any(g.lo[k] > h.hi[k] + d or h.lo[k] > g.hi[k] + d for k in range(3)):
        return False
    if g.tree.overlap(h.tree):
        return True
    for a, b in ((g, h), (h, g)):
        for p in a.co:
            if all(b.lo[k] - d <= p[k] <= b.hi[k] + d for k in range(3)) and b.tree.find_nearest(p, d)[0] is not None:
                return True
    return False


def held(gs, ground=0.03):
    """The solids that hold together with the biggest one, or lie on the ground (ground None: it doesn't count)."""
    ok = {max(range(len(gs)), key=lambda i: gs[i].area)} | ({i for i, g in enumerate(gs) if g.lo[2] < ground} if ground is not None else set())
    return spread(gs, ok, set(range(len(gs))) - ok)


def spread(gs, ok, left, d=0.008):
    ok, todo = set(ok), list(ok)
    left = set(range(len(gs))) - ok if left is None else left
    while todo:
        i = todo.pop()
        for j in [j for j in left if touches(gs[i], gs[j], d)]:
            left.discard(j)
            ok.add(j)
            todo.append(j)
    return ok


def settle(obj, near=0.45, ground=0.03):
    """After a shell is bent: what has come away from it is brought back against it, or falls to the ground. Nothing hangs in the air."""
    gs = groups_of(obj)
    moved = fell = 0
    for _ in range(6):
        ok = held(gs, ground)
        left = set(range(len(gs))) - ok
        if not left:
            break
        polys, co = [], []
        for i in ok:
            polys += [[len(co) + k for k in q] for q in gs[i].polys]
            co += gs[i].co
        shell = BVHTree.FromPolygons(co, polys)
        while left:
            one = spread(gs, {left.pop()}, left)   # what holds on to it comes along
            best = None
            for i in one:
                for p in gs[i].co:
                    h = shell.find_nearest(p, near if best is None else best.length)
                    if h[0] is not None and (best is None or h[3] < best.length):
                        best = h[0] - p
            if best is not None:
                v = best + (best.normalized() if best.length > 1e-4 else Vector((0, 0, -1))) * 0.010
                moved += 1
            else:
                v = Vector((0, 0, -0.07 - min(gs[i].lo[2] for i in one)))
                fell += 1
            for i in one:
                gs[i].put([p + v for p in gs[i].co])
                for w, p in zip(gs[i].corners, gs[i].co):
                    obj.data.vertices[w].co = p
    obj.data.update()
    print(f"  settled: {moved} brought back to the shell, {fell} fell to the ground, {len(gs)} solids")
    return obj


def one_body(obj, d=None):
    """Only what holds together with the biggest solid: a thrown piece has nothing flying beside it."""
    gs = groups_of(obj)
    ok = held(gs, None) if d is None else spread(gs, {max(range(len(gs)), key=lambda i: gs[i].area)}, None, d)
    keep = {f for i in ok for f in gs[i].faces}
    n = len(gs) - len(ok)
    if n:
        print(f"  {obj.name}: {n} loose bits left out")
    return ak.keep_faces(obj, lambda j, _: j in keep)


def heal(obj, seed, thick=0.028, ragged=0.07):
    """A piece broken out of a shell: its open edges are made ragged and bent, and its skin gets a thickness, so that a break is torn plate and not cut card."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    bm.normal_update()
    rng = random.Random(seed)
    keep = bm.faces.layers.int.new("torn")
    torn = [s for s in solids(bm) if sum(f.calc_area() for f in s) > 0.4 and sum(e.calc_length() for f in s for e in f.edges if len(e.link_faces) == 1) > 0.5]   # not the small things that only lost a hidden face
    if not torn:
        bm.free()
        return obj
    for s in torn:
        for f in s:
            f[keep] = 1

    def open_edges(long=0.0):
        return [e for e in bm.edges if len(e.link_faces) == 1 and e.link_faces[0][keep] and e.calc_length() > long]
    long = open_edges(0.14)
    for _ in range(3):
        if not long:
            break
        bmesh.ops.subdivide_edges(bm, edges=long, cuts=1)
        long = open_edges(0.14)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bm.normal_update()
    for v in {v for e in open_edges() for v in e.verts}:
        back = sum((f.calc_center_median() for f in v.link_faces), Vector()) / len(v.link_faces) - v.co
        if back.length > 1e-4:
            v.co += back.normalized() * ragged * rng.uniform(-0.5, 1.0) * min(1.0, back.length / 0.06) + v.normal * ragged * rng.uniform(-0.6, 0.6)
    bm.normal_update()
    bm.to_mesh(obj.data)
    bm.free()
    mark = np.zeros(len(obj.data.polygons), np.int32)
    obj.data.attributes["torn"].data.foreach_get("value", mark)
    obj.data.attributes.remove(obj.data.attributes["torn"])
    if mark.all():
        return ak.apply_mod(obj, "SOLIDIFY", thickness=thick, offset=-1.0, use_rim=True, use_even_offset=False)
    a, b = ak.keep_faces(ak.copy_of(obj, "torn"), lambda j, _: mark[j]), ak.keep_faces(ak.copy_of(obj, "rest"), lambda j, _: not mark[j])
    name = obj.name
    bpy.data.objects.remove(obj)
    ak.apply_mod(a, "SOLIDIFY", thickness=thick, offset=-1.0, use_rim=True, use_even_offset=False)
    return ak.join([a, b], name)
