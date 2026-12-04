"""The colony's soldiers: soldier_rifle and soldier_gunner (docs/BODIES.md), over the repository's own soldier body and skeleton.

    blender -b --factory-startup --python tools/blender/humans/build_soldiers.py -- [--models a,b] [--no-bake] [--size 2048] [--out DIR]

Kept from the shipped body (decimated): jacket, trousers, gloves, boots, face, neck scarf. New: brimmed helmet with a lamp, riveted
breastplate, collar, narrow flat shoulder plates (the left one safety orange), waxed thigh-length coat, forearm and knee plates,
belt with pouches and tools, pack with a spade (rifle) or an ammunition box (gunner), and the gun, weighted to the joint Rifle.
Textures are baked on the processor (Cycles) from layered materials: paint, worn edges, rust, grime, rivets. One set `own.body` a kind.
Diffuse alpha is 0 everywhere (nothing here takes a shell colour). Clips come from make_clips.py (run it first).
"""
import copy, math, os, struct, sys, time
import bpy, bmesh, numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
import common, export_body as E  # noqa: E402
import build_soldier_1944 as S  # noqa: E402
import build_weapons_1944 as W  # noqa: E402
W.SHARP_DEG = 50.0; V = Vector; deg = math.radians; OUT = r"E:\Dirtside-data\out\humans"; BUDGET = (8000, 1800, 250)
G2B = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))  # game (Y up) to Blender (Z up)

# part group -> (kind, sRGB colour); kinds are in material()
LOOK = {
    "coat": ("wax", (94, 84, 64)), "skirt": ("wax", (92, 81, 60)), "trousers": ("cloth", (62, 56, 48)), "scarf": ("cloth", (112, 92, 66)),
    "gloves": ("leather", (70, 50, 36)), "boots": ("leather", (48, 38, 31)), "face": ("skin", (186, 138, 108)), "eyes": ("leather", (26, 22, 20)),
    "iron": ("iron", (122, 110, 95)), "helmet": ("iron", (126, 113, 97)), "orange": ("iron", (222, 96, 14)), "belt": ("leather", (54, 40, 29)),
    "kit": ("cloth", (96, 82, 58)), "steel": ("steel", (98, 95, 91)), "gun": ("steel", (76, 73, 70)), "wood": ("wood", (124, 80, 44)),
    "brass": ("steel", (182, 138, 66)), "lamp": ("glow", (255, 226, 170)), "lining": ("cloth", (42, 36, 30))}
RIVETED = ("breast", "backplate", "shoulderL", "shoulderR", "kneeLeft", "kneeRight", "bracerLeft", "bracerRight", "tasset1", "tasset-1", "ammobox")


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


# ------------------------------------------------------------------------------------------------ geometry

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


def outward(obj):
    """Consistent faces pointing out of each closed shell."""
    bm = bmesh.new(); bm.from_mesh(obj.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data); bm.free(); obj.data.normals_split_custom_set(S._loop_face_normals(obj.data)); return obj


def plate(b, m, w0, w1, h, thick=0.014, curve=0.0, cols=3, bevel=0.012, corner=0.0):
    """A plate lying on the body in the frame m (x across, y outward, z up): width w0 at the top to w1 at the bottom, bent round z with
    radius `curve`, a chamfer of `bevel` all round; `corner` cuts the corners. No back: it lies on cloth."""
    mat = common.own_material(S.SET); grid = []
    for z, r in ((h / 2, 0), (h / 2 - bevel, 1), (-h / 2 + bevel, 1), (-h / 2, 0)):
        half = (w0 + (w1 - w0) * (0.5 - z / h)) / 2 - (0 if r else corner); line = []
        us = [-half] + [-half + bevel + (2 * half - 2 * bevel) * i / (cols - 1) for i in range(cols)] + [half]
        for i, x in enumerate(us):
            y = thick if r and 0 < i < len(us) - 1 else 0.0
            p = V(((curve + y) * math.sin(x / curve), (curve + y) * math.cos(x / curve) - curve, z)) if curve else V((x, y, z))
            line.append(b.vertex(m @ p, (0, 0, 1), (0, 0)))
        grid.append(line)
    # x across is to the wearer's left when y is out and z is up, so this winding faces out
    for i in range(3):
        for k in range(len(grid[0]) - 1):
            q = [grid[i][k], grid[i][k + 1], grid[i + 1][k + 1], grid[i + 1][k]]
            a, c, d = (V(b.verts[j]) for j in (q[0], q[1], q[3])); out = (m.to_3x3() @ V((0, 1, 0)))
            b.face(q if (c - a).cross(d - a).dot(out) > 0 else q[::-1], mat)


def sheet(b, frame, profile, halves, thick, edge=0.010):
    """A bent plate: `profile` points (y, z) in the frame, half width along x at each; both sides, chamfered long edges."""
    mat = common.own_material(S.SET); n = len(profile); rows = []
    for i, ((y, z), h) in enumerate(zip(profile, halves)):
        a, c = V(profile[max(i - 1, 0)]), V(profile[min(i + 1, n - 1)]); t = (c - a).normalized(); q = V((t.y, -t.x)); q = q if q.x > 0 else -q; o = V((y, z)); f = o + q * thick
        pts = [(-h, o), (-h + edge, f), (h - edge, f), (h, o), (h - edge, o - q * 0.002), (-h + edge, o - q * 0.002)]
        rows.append([b.vertex(frame @ V((x, p.x, p.y)), (0, 0, 1), (0, 0)) for x, p in pts])
    for i in range(n - 1):
        for k in range(6):
            b.face([rows[i][k], rows[i][(k + 1) % 6], rows[i + 1][(k + 1) % 6], rows[i + 1][k]], mat)
    b.face(rows[0][::-1], mat); b.face(rows[-1], mat)


def helmet(coll, name):
    """A miner's brimmed steel helmet: high dome, wide brim dipping a little front and back, raised comb."""
    cx, crown, n, foot = 0.048, 1.835, 22, 1.708; mat = common.own_material(S.SET); b, lin_, comb = common.MeshBuilder(), common.MeshBuilder(), common.MeshBuilder()

    def pt(ph, u):  # u 0 crown .. 1 foot of the dome, 1 .. 2 brim
        a, c = math.cos(ph), math.sin(ph); r = 0.128 + 0.016 * a * a
        if u <= 1:
            e = math.sin(u * math.pi / 2) ** 0.82; return V((cx + r * e * a, r * e * c, foot + (crown - foot) * max(0.0, math.cos(u * math.pi / 2)) ** 0.85))
        w = (u - 1) * (0.062 + 0.014 * a * a); return V((cx + (r + w) * a, (r + w) * c, foot - 0.004 - 0.026 * (u - 1) ** 1.2 - 0.012 * a * a * (u - 1)))
    ph = [2 * math.pi * k / n for k in range(n)]; low = V((0, 0, -0.007))
    rings = [[b.vertex(pt(p, u), (0, 0, 1), (0, 0)) for p in ph] for u in (0.22, 0.48, 0.74, 0.93, 1.0, 1.12, 1.9, 2.0)]; top = b.vertex(V((cx, 0, crown)), (0, 0, 1), (0, 0))
    for k in range(n):
        b.face([top, rings[0][k], rings[0][(k + 1) % n]], mat)
    S.grid_faces(b, rings, mat, flip=True); S.grid_faces(b, [rings[-1], [b.vertex(pt(p, 2.0) + low, (0, 0, -1), (0, 0)) for p in ph]], mat, flip=True)
    ins = [[lin_.vertex(pt(p, u) + low * (1 if u > 1 else 1.4), (0, 0, -1), (0, 0)) for p in ph] for u in (2.0, 1.12, 0.93, 0.5)]; lt = lin_.vertex(V((cx, 0, crown - 0.02)), (0, 0, -1), (0, 0))
    S.grid_faces(lin_, ins, mat, flip=True)
    for k in range(n):
        lin_.face([lt, ins[-1][(k + 1) % n], ins[-1][k]], mat)
    rows = []
    for i in range(9):
        t = -1 + i / 4; p = pt(0 if t < 0 else math.pi, abs(t) * 0.97); q = (p - V((cx, 0, 1.70))).normalized(); w = 0.024
        rows.append([comb.vertex(p + V((0, y, 0)) + q * h, (0, 0, 1), (0, 0)) for y, h in ((w + .006, -.003), (w, .009), (-w, .009), (-w - .006, -.003))])
    for i in range(8):
        for k in range(4):
            comb.face([rows[i][k], rows[i][(k + 1) % 4], rows[i + 1][(k + 1) % 4], rows[i + 1][k]], mat)
    comb.face(rows[0][::-1], mat); comb.face(rows[-1], mat)
    return made(b, name + ".helmet", coll, flat=False), made(lin_, name + ".helmetin", coll, flat=False), outward(made(comb, name + ".comb", coll))


def skirt_weights(obj, z_top, z_hem):
    """The coat rides on the thighs: hips at the belt, almost all thigh at the hem, the two sides blending over the middle."""
    out = []
    for v in obj.data.vertices:
        t = min(1.0, max(0.0, (z_top - v.co.z) / (z_top - z_hem))); leg = .95 * t ** .75; s = min(1.0, max(0.0, (v.co.y + .085) / .17)); s = s * s * (3 - 2 * s); out.append({k: x for k, x in (("Hips", 1 - leg), ("LeftUpLeg", leg * s), ("RightUpLeg", leg * (1 - s))) if x > 1e-4})
    S.set_weights(obj, out)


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


# The guns, in the Rifle joint's frame: bore +Y, top +Z, right +X; right grip near the origin, left hand at y 0.22, butt at y -0.37.

def rifle(g):
    """A squat, square-shouldered trench rifle: slab receiver, flat pan magazine under it, slotted jacket round a fat barrel."""
    s = S.SET
    g.box((-.026, -.07, -.030), (.026, .27, .052), s); g.box((-.020, -.05, .052), (.020, .20, .064), s)
    g.lathe([(0, 0), (.066, 0), (.072, .006), (.072, .046), (.066, .052), (0, .052)], (0, .135, -.083), (0, 0, 1), s, n=14); g.box((-.024, .060, -.045), (.024, .205, -.028), s)
    g.lathe([(0, 0), (.029, 0), (.031, .01), (.031, .20), (.026, .21), (.026, .225), (.018, .225), (.018, .30), (.030, .30), (.032, .31), (.032, .372), (.028, .38), (.015, .38), (.013, .33), (0, .33)], (0, .27, .020), (0, 1, 0), s, n=10)
    g.box((-.006, .40, .046), (.006, .425, .082), s); g.box((-.014, .04, .062), (.014, .07, .084), s); g.box((.026, .02, .008), (.050, .038, .026), s)


def rifle_wood(g):
    s = S.SET
    g.loft_y([(-.372, -.078, .046, .024, 4), (-.33, -.076, .046, .026, 4), (-.17, -.046, .038, .024, 4), (-.068, -.030, .040, .025, 4)], s, n=8)
    g.loft_z([(-.026, .004, .019, .030, 3), (-.072, -.018, .017, .025, 3), (-.118, -.034, .018, .026, 3)], s, n=8)
    g.loft_y([(.205, -.050, -.004, .033, 4), (.30, -.052, -.002, .035, 4), (.40, -.044, -.004, .032, 4)], s, n=8)


def heavy(g):
    """A belt-fed heavy machine gun: finned barrel block, side plates, its box on the left, feed across the top, folded legs."""
    s = S.SET
    g.box((-.042, -.14, -.036), (.042, .30, .062), s); g.box((-.036, -.06, .062), (.036, .22, .086), s); g.box((-.030, -.33, -.034), (.030, -.14, .030), s)
    for i in range(7):
        g.lathe([(.020, 0), (.052, 0), (.052, .016), (.020, .016)], (0, .315 + .042 * i, .018), (0, 1, 0), s, n=10)
    g.lathe([(0, 0), (.026, 0), (.026, .50), (.040, .50), (.044, .52), (.044, .58), (.036, .60), (.018, .60), (.016, .55), (0, .55)], (0, .28, .018), (0, 1, 0), s, n=10)
    g.box((-.010, .62, .040), (.010, .65, .088), s); g.pipe([(-.030, .02, .086), (-.030, .04, .140), (-.030, .20, .140), (-.030, .22, .086)], .009, s, n=5)
    for x in (-.030, .030):
        g.pipe([(x, .60, -.028), (x * 1.6, .40, -.060), (x * 1.6, .30, -.050)], .008, s, n=5)


def heavy_box(g):
    g.box((-.175, .00, -.150), (-.048, .22, .016), S.SET); g.box((-.180, -.005, .016), (-.044, .225, .030), S.SET); g.box((-.120, .035, .030), (-.036, .185, .074), S.SET)


def heavy_belt(g):
    for i in range(6):
        x, z = -.118 + i * .018, .082 + .010 * math.sin(i / 5 * math.pi); g.cyl((x, .055, z), (x, .170, z), .0085, S.SET, n=5)


def heavy_wood(g):
    s = S.SET; g.loft_z([(-.034, .004, .020, .030, 3), (-.118, -.034, .019, .027, 3)], s, n=8); g.loft_z([(-.030, .225, .022, .024, 3), (-.115, .225, .020, .022, 3)], s, n=8)
    g.box((-.026, -.372, -.070), (.026, -.33, .046), s)


def build(model, shell_parts, src, root, gunmat):
    gunner = model.endswith("gunner"); coll = bpy.data.collections.new(model + "_parts"); root.children.link(coll); P = {}; mat = common.own_material(S.SET)

    def add(key, look, obj):
        obj["look"] = look; P[key] = obj; return obj

    def keep(part, look, tris):
        o = shell_parts[part].copy(); o.data = shell_parts[part].data.copy(); o.name = f"{model}.{part}"; o.hide_viewport = o.hide_render = False; coll.objects.link(o)
        weld(o, .012 if part == "headover" else .0004)
        return add(part, look, decimate(o, tris))
    jacket = keep("jacket", "coat", 1500); S.smooth_torso(jacket); S.inflate(jacket, 0.013, 0.008)
    trousers = keep("trousers", "trousers", 700); drop_scraps(trousers, .12)
    for part, look, tris in (("gloves", "gloves", 620), ("boots", "boots", 560), ("face", "face", 560), ("eyes", "eyes", 40), ("headover", "scarf", 320)):
        keep(part, look, tris)
    z_top, z_hem = 0.975, 0.60
    S.delete_faces(jacket, lambda c, dom, zs: max(zs) < z_top - 0.03 and not any(d in S.ARM_BONES for d in dom)); S.delete_faces(trousers, lambda c, dom, zs: max(zs) > z_hem + 0.06)
    S.delete_faces(P["headover"], lambda c, dom, zs: min(zs) > 1.66)
    for o in P.values():
        S.finish(o)
    body = S.bvh_of([jacket, trousers, P["boots"]]); sk, sk_in = S.skirt(model + ".skirt", coll, body, z_top, z_hem, 0.42, clear=0.016, n_ang=22, n_rings=5)
    skirt_weights(sk, z_top, z_hem); skirt_weights(sk_in, z_top, z_hem); add("skirt", "skirt", sk); add("skirtin", "lining", sk_in); coat = S.bvh_of([jacket, sk])
    for o, k, l in zip(helmet(coll, model), ("helmet", "helmetin", "comb"), ("helmet", "lining", "orange")):
        o.data.transform(Matrix.Translation((.048, 0, 1.70)) @ Matrix.Rotation(deg(-9), 4, "Y") @ Matrix.Translation((-.048 - .012, 0, -1.70 + .006))); S.weights_bone(o, "Head"); add(k, l, o)
    add("lampcase", "steel", lump(coll, model + ".lampcase", lambda g: (g.cyl((.10, .128, 1.748), (.172, .140, 1.748), .027, S.SET, n=8), g.box((.085, .105, 1.728), (.125, .135, 1.768), S.SET)), src, bone="Head"))
    add("lamp", "lamp", lump(coll, model + ".lamp", lambda g: g.lathe([(.021, 0), (.015, .006), (0, .008)], (.1715, .140, 1.748), (1, .167, 0), S.SET, n=8), src, bone="Head"))

    # Breastplate: flat facets, turned-in edge, a scoop for the neck. Collar that stands up.
    b = common.MeshBuilder(); rows = []; flat = {66: .168, 62: .176, 34: .182, 12: .186}
    for j, z in enumerate((1.085, 1.10, 1.22, 1.33, 1.415, 1.43)):
        line = []
        for th in (-66, -62, -34, -12, 12, 34, 62, 66):
            p, _ = S.surface_at(coat, z, deg(th)); r = math.hypot(p.x, p.y) if p else .13; edge = j in (0, 5) or abs(th) == 66; top = max(0, (z - 1.33) / .1)
            a = deg(th) * (1 - .34 * top - .10 * max(0, (1.2 - z) / .11)); want = flat[abs(th)] * (1 - .16 * top) * (.97 if z < 1.11 else 1) - (.022 if edge else 0); rr = max(r + (.004 if edge else .012), want)
            line.append(b.vertex(V((rr * math.cos(a), rr * math.sin(a), z - (.028 * (1 - abs(th) / 66) ** 2 if j >= 4 else 0))), (0, 0, 1), (0, 0)))
        rows.append(line)
    S.grid_faces(b, rows, mat, closed=False); o = made(b, model + ".breast", coll); S.weights_nearest(o, src); add("breast", "iron", o)
    col = S.band(model + ".collar", coll, S.bvh_of([jacket, P["headover"]]), 1.445, 1.535, 0.014, cx=0.012, flare_top=0.030, n_ang=18, rings=2); S.weights_nearest(col, src); add("collar", "iron", col)
    if not gunner:
        b = common.MeshBuilder(); plate(b, frame_at(coat, 1.22, deg(178.7), .012), .25, .22, .27, cols=2); o = made(b, model + ".backplate", coll); S.weights_nearest(o, src); add("backplate", "iron", o)

    # Shoulders: narrow, flat, bent over the arm. Left is orange (STYLE_ANCHOR). Forearm, knee and shin plates.
    for side, look, key in ((1, "orange", "shoulderL"), (-1, "iron", "shoulderR")):
        name = "Left" if side > 0 else "Right"; joint = V((-.004, .166 * side, 1.407)); a = (V((0, .309 * side, 1.145)) - joint).normalized(); out = V((0, side, 0)); out = (out - a * out.dot(a)).normalized()
        m = Matrix((V((1, 0, 0)), out, a)).transposed().to_4x4(); m.translation = joint
        b = common.MeshBuilder(); sheet(b, m, [(.040, -.098), (.083, -.058), (.098, .004), (.100, .085), (.088, .158)], [.066, .080, .090, .086, .064], .011); o = outward(made(b, f"{model}.{key}", coll))
        S.set_weights(o, [{name + "Arm": .62, name + "Shoulder": .38} if (v.co - joint).dot(a) > -.03 else {name + "Arm": .45, name + "Shoulder": .55} for v in o.data.vertices]); add(key, look, o)
        fj, fh = V((0, .309 * side, 1.145)), V((.067, .395 * side, .926)); d = (fh - fj).normalized(); q = V((-.45, side, .25)); q = (q - d * q.dot(d)).normalized()
        m = Matrix((d.cross(q), q, -d)).transposed().to_4x4(); m.translation = fj.lerp(fh, .52) + q * .050
        b = common.MeshBuilder(); plate(b, m, .094, .078, .155, curve=.060, thick=.010); o = made(b, f"{model}.bracer{name}", coll); S.weights_bone(o, name + "ForeArm"); add("bracer" + name, "iron", o)
        kn = V((-.018, .146 * side, .47)); m = Matrix((V((0, 1, 0)), V((1, 0, 0)), V((0, 0, 1)))).transposed().to_4x4(); m.translation = kn + V((.072, .004 * side, .005))
        b = common.MeshBuilder(); plate(b, m, .118, .100, .150, curve=.085, corner=.02); m2 = m.copy(); m2.translation = kn + V((.030, .016 * side, -.185)); plate(b, m2, .104, .082, .20, curve=.072, thick=.010)
        o = made(b, f"{model}.knee{name}", coll); S.weights_bone(o, name + "Leg"); add("knee" + name, "iron", o)

    z_b = .985; belt = S.band(model + ".belt", coll, coat, z_b - .032, z_b + .032, .008, rings=1, n_ang=22, inner=False); S.weights_nearest(belt, src); add("belt", "belt", belt); bv = S.bvh_of([belt], skip_arms=False)

    def kit(key, look, boxes, anchor):
        bb = common.MeshBuilder()
        for m, size, c, bev in boxes:
            S.kit_box(bb, m, size, c, bev)
        o = made(bb, f"{model}.{key}", coll); S.weights_rigid(o, src, anchor); return add(key, look, o)
    front, back = (.1, 0, z_b), (-.14, 0, 1.28)
    kit("pouches", "kit", [(frame_at(bv, z_b, deg(t), .026), (.078, .046, .100), (0, 0, -.018), .008) for t in ((-64, -40, 40, 64) if not gunner else (-60, 60))], front)
    kit("buckle", "steel", [(frame_at(bv, z_b, 0, .006), (.074, .014, .060), (0, 0, 0), .004)], front)
    kit("bag", "kit", [(frame_at(coat, z_b - .10, deg(-118), .040), (.20, .075, .19), (0, 0, 0), .016)], (-.06, -.15, z_b - .06))
    add("bottle", "steel", lump(coll, model + ".bottle", lambda g: g.lathe([(0, 0), (.044, 0), (.050, .012), (.050, .15), (.030, .175), (.018, .18), (.018, .20), (0, .20)], (-.115, .172, .775), (0, 0, 1), S.SET, n=8), src, anchor=(-.06, .15, z_b - .06)))
    add("tools", "steel", lump(coll, model + ".tools", lambda g: (g.box((.02, .205, .735), (.050, .222, .955), S.SET), g.box((.004, .200, .70), (.066, .227, .745), S.SET), g.pipe([(-.03, -.215, .95), (-.03, -.232, .80), (-.005, -.235, .765), (.02, -.232, .79)], .009, S.SET, n=5)), src, anchor=(0, .16, z_b - .04)))
    chest = S.bvh_of([jacket, P["breast"]])
    for side in (1, -1):
        s = S.strap(f"{model}.strap{side}", coll, chest, [(.125, .088 * side, z_b + .03), (.16, .098 * side, 1.20), (.135, .105 * side, 1.38), (.03, .125 * side, 1.50), (-.08, .11 * side, 1.43)], .036, offset=.007, step=.07); S.weights_nearest(s, src); add(f"strap{side}", "belt", s)
    if not gunner:
        hv = frame_at(coat, 1.27, deg(178.7), .075); p = hv.translation; q = p.x - .125
        kit("pack", "kit", [(hv, (.30, .125, .31), (0, 0, 0), .022), (hv, (.115, .05, .13), (-.075, .078, -.075), .012), (hv, (.115, .05, .13), (.075, .078, -.075), .012)], back)
        kit("packstripe", "orange", [(hv, (.062, .012, .17), (-.06, .065, .072), .003), (hv, (.062, .126, .012), (-.06, 0, .158), .003)], back)
        add("roll", "scarf", lump(coll, model + ".roll", lambda g: g.cyl((p.x, -.185, 1.475), (p.x, .185, 1.475), .052, S.SET, n=8), src, anchor=back))
        add("spadewood", "wood", lump(coll, model + ".spadewood", lambda g: (g.cyl((q, -.075, 1.08), (q + .01, -.075, 1.48), .015, S.SET, n=6), g.cyl((q + .01, -.125, 1.545), (q + .01, -.025, 1.545), .014, S.SET, n=6)), src, anchor=back))

        def spade(g):
            for s in (-1, 1):
                g.pipe([(q + .01, -.075, 1.465), (q + .01, -.075 + s * .042, 1.505), (q + .01, -.075 + s * .042, 1.55)], .008, S.SET, n=5)
            f = [V((q - .010 + .24 * x * x, -.075 + x, 1.10 + z)) for x, z in ((-.075, 0), (.075, 0), (.078, -.12), (.045, -.19), (0, -.225), (-.045, -.19), (-.078, -.12))]; g.rings([f, [v + V((-.010, 0, 0)) for v in f]], S.SET)
        add("spade", "steel", lump(coll, model + ".spade", spade, src, anchor=back))
    else:
        hv = frame_at(coat, 1.25, deg(178.7), .105); p = hv.translation
        kit("ammobox", "iron", [(hv, (.36, .19, .40), (0, 0, 0), .020), (hv, (.39, .22, .05), (0, 0, .185), .010), (hv, (.39, .22, .04), (0, 0, -.14), .010)], back); kit("boxstripe", "orange", [(hv, (.20, .012, .15), (0, .098, .03), .004)], back)
        add("beltdrum", "brass", lump(coll, model + ".beltdrum", lambda g: [g.cyl((p.x - .05, -.17 + .034 * i, 1.478 + .016 * (i % 2)), (p.x + .05, -.17 + .034 * i, 1.478 + .016 * (i % 2)), .0125, S.SET, n=5) for i in range(11)], src, anchor=back))
        skv = S.bvh_of([sk], skip_arms=False)
        for side in (1, -1):
            b = common.MeshBuilder(); plate(b, frame_at(skv, .80, deg(24 * side), .004), .17, .145, .25, curve=.22, thick=.012, corner=.018); o = made(b, f"{model}.tasset{side}", coll); skirt_weights(o, z_top, z_hem); add(f"tasset{side}", "iron", o)
    guns = (("gun", "gun", rifle), ("stock", "wood", rifle_wood)) if not gunner else (("gun", "gun", heavy), ("gunbox", "iron", heavy_box), ("gunbelt", "brass", heavy_belt), ("stock", "wood", heavy_wood))
    for key, look, fn in guns:
        o = lump(coll, f"{model}.{key}", fn, src, bone="Rifle"); o.data.transform(gunmat); o.data.update(); add(key, look, o)
    return P


# ------------------------------------------------------------------------------------------------ textures

def rivets(P):
    """Rivet centres (object space) set out near the corners of the plates' faces."""
    out = {}
    for k, o in P.items():
        if k in RIVETED:
            me = o.data; keep = []
            for p in me.polygons:
                if p.area < 0.0016 or len(p.vertices) != 4:
                    continue
                c = V(p.center); vs = [V(me.vertices[i].co) for i in p.vertices]
                for v in vs:
                    r = v.lerp(c, min(.45, .016 / max((v - c).length, .016)))
                    if all((r - q).length > .034 for q in keep):
                        keep.append(r)
            out[k] = keep[:30]
        if k == "helmet":
            out[k] = [V((0.048 + .147 * math.cos(a), .131 * math.sin(a), 1.724)) for a in [2 * math.pi * (i + .5) / 14 for i in range(14)]]
    return out


def lin(c):
    return tuple((x / 255) / 12.92 if x / 255 <= .04045 else ((x / 255 + .055) / 1.055) ** 2.4 for x in c) + (1.0,)


def material(key, look, riv):
    """A layered bake material: emission outputs COL and ARM, and NOR, a normal from bevel and bump."""
    kind, colour = LOOK[look]; m = bpy.data.materials.new("bake." + key); m.use_nodes = True; nt = m.node_tree; N, L = nt.nodes, nt.links; N.clear()

    def node(t, **kw):
        n = N.new(t)
        for a, v in kw.items():
            setattr(n, a, v)
        return n

    def put(sock, x):
        if isinstance(x, bpy.types.NodeSocket):
            L.new(x, sock)
        elif sock.type == "RGBA" and not isinstance(x, (tuple, list)):
            sock.default_value = (x, x, x, 1)
        else:
            sock.default_value = x

    def M(op, a, b=0.0):
        n = node("ShaderNodeMath", operation=op); put(n.inputs[0], a); put(n.inputs[1], b); return n.outputs[0]

    def sat(x):
        n = node("ShaderNodeMath", operation="ADD", use_clamp=True); put(n.inputs[0], x); n.inputs[1].default_value = 0; return n.outputs[0]

    def mix(f, a, b, blend="MIX"):
        n = node("ShaderNodeMix", data_type="RGBA", blend_type=blend); put(n.inputs[0], f); put(n.inputs[6], a); put(n.inputs[7], b); return n.outputs[2]

    def tint(*k):
        return mix(1.0, base, tuple(k) + (1,), "MULTIPLY")

    def ramp(x, a, b):
        n = node("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP"); put(n.inputs[0], x); n.inputs[1].default_value = a; n.inputs[2].default_value = b; return n.outputs[0]
    tc = node("ShaderNodeTexCoord").outputs["Object"]

    def noise(scale, detail=5, rough=.6, stretch=None):
        n = node("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail; n.inputs["Roughness"].default_value = rough; v = tc
        if stretch:
            mp = node("ShaderNodeMapping"); L.new(tc, mp.inputs[0]); mp.inputs["Scale"].default_value = stretch; v = mp.outputs[0]
        L.new(v, n.inputs["Vector"]); return n.outputs["Fac"]
    base = lin(colour); geo = node("ShaderNodeNewGeometry"); bev = node("ShaderNodeBevel", samples=6); bev.inputs["Radius"].default_value = {"iron": .006, "steel": .003, "wax": .004, "wood": .004}.get(kind, .003)
    dot = node("ShaderNodeVectorMath", operation="DOT_PRODUCT"); L.new(bev.outputs[0], dot.inputs[0]); L.new(geo.outputs["Normal"], dot.inputs[1]); edge = ramp(M("SUBTRACT", 1.0, dot.outputs["Value"]), .004, .10)
    ao = node("ShaderNodeAmbientOcclusion", samples=12); ao.inputs["Distance"].default_value = .10; A = ao.outputs["AO"]; cav = M("SUBTRACT", 1.0, ramp(A, .25, .95)); big, mid, fine = noise(5, 4), noise(22, 6), noise(140, 3)
    sep = node("ShaderNodeSeparateXYZ"); L.new(tc, sep.inputs[0]); low = ramp(sep.outputs[2], .62, .08); height = M("MULTIPLY", fine, .0006); metal = M("ADD", 0.0, 0.0); dome = ring = None
    if riv:
        d = None
        for p in riv:
            v = node("ShaderNodeVectorMath", operation="DISTANCE"); L.new(tc, v.inputs[0]); v.inputs[1].default_value = p; d = v.outputs["Value"] if d is None else M("MINIMUM", d, v.outputs["Value"])
        dome = M("SQRT", M("MAXIMUM", M("SUBTRACT", 1.0, M("POWER", M("DIVIDE", d, .0085), 2.0)), 0.0)); ring = M("MULTIPLY", ramp(d, .0145, .0088), ramp(d, .0078, .0088)); height = M("ADD", height, M("MULTIPLY", dome, .0048))
    if kind == "iron":
        chips = ramp(M("ADD", mid, M("MULTIPLY", edge, .60)), .70, .82); scr = ramp(noise(9, 3, .7, (30, 4, 3)), .74, .79); bare = M("MAXIMUM", chips, M("MULTIPLY", scr, .55)); rust = M("MULTIPLY", ramp(M("ADD", big, M("MULTIPLY", cav, .35)), .55, .85), .75)
        if dome:
            bare = M("MAXIMUM", bare, M("MULTIPLY", ramp(mid, .42, .6), ramp(dome, .3, .8)))
        col = mix(ramp(big, .3, .7), tint(.78, .78, .80), tint(1.16, 1.14, 1.10)); col = mix(M("MULTIPLY", rust, .40 if look == "orange" else .7), col, lin((92, 50, 28))); col = mix(bare, col, lin((172, 164, 150)))
        height = M("SUBTRACT", height, M("MULTIPLY", bare, .0008)); metal = M("MULTIPLY", bare, .85); rough = M("SUBTRACT", M("ADD", .50, M("MULTIPLY", rust, .35)), M("MULTIPLY", bare, .16))
        if ring:
            col = mix(M("MULTIPLY", ring, .6), col, lin((34, 25, 19)))
    elif kind == "steel":
        bare = ramp(M("ADD", mid, M("MULTIPLY", edge, .5)), .66, .80); col = mix(ramp(big, .35, .7), tint(.72, .72, .74), base); col = mix(bare, col, tint(1.9, 1.9, 1.88)); col = mix(M("MULTIPLY", cav, .6), col, lin((40, 28, 20)))
        metal = M("ADD", .80, 0.0); rough = M("SUBTRACT", M("ADD", .40, M("MULTIPLY", mid, .22)), M("MULTIPLY", bare, .14))
    elif kind in ("wax", "cloth"):
        folds = noise(7, 3, .5, (1.6, 1.6, .55)); crease = ramp(M("ABSOLUTE", M("SUBTRACT", folds, .5)), .045, .0); height = M("ADD", height, M("MULTIPLY", folds, .011 if kind == "wax" else .007)); col = mix(ramp(folds, .32, .68), tint(.66, .66, .66), tint(1.28, 1.26, 1.2))
        if kind == "wax":
            col = mix(M("MULTIPLY", crease, .35), col, tint(1.75, 1.7, 1.55)); rough = M("ADD", .48, M("MULTIPLY", mid, .24))
        else:
            height = M("ADD", height, M("MULTIPLY", noise(420, 1), .0010)); rough = M("ADD", .82, M("MULTIPLY", mid, .12))
        col = mix(M("MULTIPLY", edge, .5), col, tint(1.9, 1.8, 1.65))
    elif kind == "leather":
        col = mix(mid, tint(.62, .62, .62), tint(1.4, 1.35, 1.3)); col = mix(M("MULTIPLY", edge, .6), col, tint(2.1, 1.9, 1.7)); height = M("ADD", height, M("MULTIPLY", mid, .003)); rough = M("ADD", .42, M("MULTIPLY", mid, .3))
    elif kind == "wood":
        g = noise(14, 5, .6, (9, 9, 1.2)); col = mix(g, tint(.45, .42, .4), tint(1.35, 1.35, 1.3)); rough = M("ADD", .42, M("MULTIPLY", g, .25))
    elif kind == "skin":
        col = mix(M("MULTIPLY", ramp(mid, .4, .75), .5), base, lin((120, 74, 54))); col = mix(M("MULTIPLY", ramp(big, .45, .7), .35), col, lin((74, 58, 46))); rough = M("ADD", .55, 0.0)
    else:
        col = mix(0.0, base, base); rough = M("ADD", .25, 0.0)
    if kind != "glow":
        mud = sat(M("MULTIPLY", M("ADD", M("MULTIPLY", low, 1.1), M("MULTIPLY", cav, .30)), ramp(mid, .30, .62))); col = mix(M("MULTIPLY", mud, .72), col, lin((86, 70, 52))); rough = M("ADD", rough, M("MULTIPLY", mud, .22)); metal = M("MULTIPLY", metal, M("SUBTRACT", 1.0, mud)); col = mix(M("MULTIPLY", cav, .60), col, (.010, .008, .006, 1))
    arm = node("ShaderNodeCombineColor"); L.new(ramp(A, .0, .85), arm.inputs[0]); L.new(rough, arm.inputs[1]); L.new(metal, arm.inputs[2]); node("ShaderNodeEmission", name="EM"); L.new(col, node("NodeReroute", name="COL").inputs[0]); L.new(arm.outputs[0], node("NodeReroute", name="ARM").inputs[0])
    bump = node("ShaderNodeBump"); bump.inputs["Distance"].default_value = 1.0; L.new(height, bump.inputs["Height"]); L.new(bev.outputs[0], bump.inputs["Normal"]); L.new(bump.outputs[0], node("ShaderNodeBsdfDiffuse", name="NOR").inputs["Normal"])
    node("ShaderNodeOutputMaterial", name="OUT"); N.active = node("ShaderNodeTexImage", name="TARGET"); return m


def bake(obj, mats, model, size):
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.use_denoising = False; sc.render.bake.margin = 12; sc.render.bake.use_selected_to_active = False; sc.render.threads_mode = "FIXED"; sc.render.threads = 8
    folder = common.own_set_dir(model, S.SET); os.makedirs(folder, exist_ok=True); bpy.ops.object.select_all(action="DESELECT"); obj.hide_render = obj.hide_viewport = False; obj.select_set(True); bpy.context.view_layer.objects.active = obj
    for name, kind, samples in (("Diffuse", "COL", 6), ("arm", "ARM", 6), ("nor_gl", "NOR", 10)):
        t0 = time.time(); img = bpy.data.images.new(f"{model}.{name}", size, size, alpha=True); img.colorspace_settings.name = "sRGB" if name == "Diffuse" else "Non-Color"; sc.cycles.samples = samples
        for m in mats:
            nt = m.node_tree; nt.nodes["TARGET"].image = img; nt.nodes.active = nt.nodes["TARGET"]; out = nt.nodes["OUT"].inputs[0]
            if kind == "NOR":
                nt.links.new(nt.nodes["NOR"].outputs[0], out)
            else:
                nt.links.new(nt.nodes[kind].outputs[0], nt.nodes["EM"].inputs[0]); nt.links.new(nt.nodes["EM"].outputs[0], out)
        bpy.ops.object.bake(type="NORMAL" if kind == "NOR" else "EMIT"); a = np.empty(size * size * 4, np.float32); img.pixels.foreach_get(a)
        a = (np.clip(a.reshape(size, size, 4)[::-1], 0, 1) * 255 + .5).astype(np.uint8); a[..., 3] = 0 if name == "Diffuse" else 255; S.write_png_array(os.path.join(folder, name + ".png"), a); S.log(f"{model} {name} {time.time() - t0:.0f}s")


# ------------------------------------------------------------------------------------------------ levels, export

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


def far_body(model, P, lod0, root):
    """LOD2: a few hulls that keep the outline: hat, head, chest, coat, pack, arms, legs, gun. Each face takes one texel of the body."""
    objs = []; src = S.WeightSource([lod0])

    def hull(name, pts, tris, w):
        bm = bmesh.new()
        for p in pts:
            bm.verts.new(p)
        r = bmesh.ops.convex_hull(bm, input=bm.verts); bmesh.ops.delete(bm, geom=[g for g in r["geom_interior"] if isinstance(g, bmesh.types.BMVert)], context="VERTS"); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new(name, me); root.objects.link(o); me.materials.append(common.own_material(S.SET)); decimate(o, tris); set_weights(o, [w(v.co) for v in o.data.vertices]); objs.append(o)

    def like(key):
        obj = P[key]; ws = S.group_weights(obj); return lambda p: ws[min(range(len(ws)), key=lambda i: (obj.data.vertices[i].co - p).length_squared)]
    for name, tris, keys, w in (("helmet", 34, ["helmet"], lambda p: {"Head": 1.0}), ("head", 12, ["face", "headover"], lambda p: {"Head": 1.0}), ("chest", 26, ["jacket"], lambda p: src.sample(p, True, 4)), ("skirt", 28, ["skirt"], like("skirt")), ("pack", 12, ["pack", "ammobox"], None),
                                ("gun", 18, ["gun", "gunbox"], lambda p: {"Rifle": 1.0}), ("stock", 8, ["stock"], lambda p: {"Rifle": 1.0}), ("shoulderL", 8, ["shoulderL"], like("shoulderL")), ("shoulderR", 8, ["shoulderR"], like("shoulderR"))):
        keys = [k for k in keys if k in P]; pts = []
        for k in keys:
            arm = [any(x in S.ARM_BONES and y > .4 for x, y in w_.items()) for w_ in S.group_weights(P[k])] if k == "jacket" else None
            pts += [V(v.co) for v in P[k].data.vertices if not arm or not arm[v.index]]
        hull("far." + name, pts, tris, w or like(keys[0]))
    J = {"s": (-.006, .166, 1.407), "e": (0, .309, 1.145), "h": (.085, .41, .88), "k": (.0, .125, .66), "f": (-.067, .181, .02)}
    for s, side in ((1, "Left"), (-1, "Right")):
        for a, b, ra, rb, bone in (("s", "e", .075, .06, "Arm"), ("e", "h", .062, .052, "ForeArm"), ("k", "f", .095, .075, "Leg")):
            A, B = (V((J[n][0], J[n][1] * s, J[n][2])) for n in (a, b)); d = (B - A).normalized(); u = d.cross(V((1, 0, 0))).normalized(); q = d.cross(u)
            pts = [c + (u * math.cos(t) + q * math.sin(t)) * r for c, r in ((A, ra), (B, rb)) for t in (0, 2.1, 4.2)] + ([B + V((.14, .02 * s, .005)), B + V((.14, -.03 * s, .005))] if bone == "Leg" else [])
            hull(f"far.{side}{bone}", pts, 12, lambda p, n=side + bone, sd=side: {n: 1.0} if p.z < .55 or "Leg" not in n else {sd + "UpLeg": 1.0})
    o = join(objs, "LOD2", root)
    for x in objs:
        bpy.data.objects.remove(x)
    uv0 = lod0.data.uv_layers.active.data; kd = KDTree(len(lod0.data.polygons))
    for p in lod0.data.polygons:
        kd.insert(V(p.center) + p.normal * .05, p.index)
    kd.balance(); img = bpy.data.images.load(os.path.join(common.own_set_dir(model, S.SET), "Diffuse.png"), check_existing=False); n = img.size[0]; px = np.empty(n * n * 4, np.float32); img.pixels.foreach_get(px); px = px.reshape(n, n, 4)
    mid = lambda i: sum((V(uv0[l].uv) for l in lod0.data.polygons[i].loop_indices), V((0, 0))) / len(lod0.data.polygons[i].loop_indices)
    bright = lambda i: float(px[min(n - 1, int(mid(i).y * n)), min(n - 1, int(mid(i).x * n)), :3].sum()); uvl = o.data.uv_layers.active or o.data.uv_layers.new(name="UVMap")
    for p in o.data.polygons:
        near = sorted((i for _, i, _ in kd.find_n(V(p.center) + p.normal * .07, 9)), key=bright); c = mid(near[4]); p.use_smooth = False  # the middling one: no lone chip or rivet
        for n, l in enumerate(p.loop_indices):
            uvl.data[l].uv = c + V(((.002, 0), (0, .002), (-.002, 0), (0, -.002))[n % 4])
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


# ------------------------------------------------------------------------------------------------ pictures

def review_mat(model):
    m = bpy.data.materials.new("review." + model); m.use_nodes = True; nt = m.node_tree; bs = nt.nodes["Principled BSDF"]; d = common.own_set_dir(model, S.SET)

    def tex(n, cs):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(d, n + ".png"), check_existing=False); t.image.colorspace_settings.name = cs; t.image.alpha_mode = "NONE"; return t
    nt.links.new(tex("Diffuse", "sRGB").outputs[0], bs.inputs["Base Color"]); sp = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(tex("arm", "Non-Color").outputs[0], sp.inputs[0]); nt.links.new(sp.outputs[1], bs.inputs["Roughness"]); nt.links.new(sp.outputs[2], bs.inputs["Metallic"])
    nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(tex("nor_gl", "Non-Color").outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], bs.inputs["Normal"]); return m


def review(arm, finals, out, clips):
    """One row a kind: each clip, then LOD1 and LOD2."""
    cam = S.render_setup(); bpy.data.objects["ground"].data.materials[0].node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.13, .11, .07, 1); sc = bpy.context.scene; sc.cycles.samples = 24
    for k, (model, lods) in enumerate(finals.items()):
        mat = review_mat(model)
        for o in lods:
            o.data.materials.clear(); o.data.materials.append(mat); o.hide_render = True
        for j, clip in enumerate(clips + ["LOD1", "LOD2"]):
            lod = lods[int(clip[3])] if clip.startswith("LOD") else lods[0]; rig = arm.copy(); sc.collection.objects.link(rig); v = lod.copy(); sc.collection.objects.link(v); v.hide_render = False; v.parent = rig; v.modifiers["Armature"].object = rig
            c, f = clip.split("@") if "@" in clip else ("aim", "0.5"); S.pose_rig(rig, S.clip_skin_matrices(f"{model}_{c}", float(f))); rig.location = (k * -1.9, -j * 1.35, 0)
    n = len(clips) + 2; mid = (-.9, -(n - 1) * .675, .8); bpy.context.view_layer.update()
    S.shoot(cam, os.path.join(out, "soldiers_front.png"), mid, 28, 14, 10.5 + n * .9, res=(1900, 900), lens=62); S.shoot(cam, os.path.join(out, "soldiers_back.png"), mid, 200, 20, 10.5 + n * .9, res=(1900, 900), lens=62)
    S.shoot(cam, os.path.join(out, "soldiers_close.png"), (0, 0, 1.0), 40, 8, 3.2, res=(900, 1100), lens=50); S.shoot(cam, os.path.join(out, "soldiers_close_back.png"), (0, 0, 1.0), 150, 12, 3.2, res=(900, 1100), lens=50)
    if len(finals) > 1:
        for r in [o for o in sc.objects if o.type == "MESH" and o.parent and o.parent.location.x > -1 and o.name != "ground"]:
            r.hide_render = True
        S.shoot(cam, os.path.join(out, "gunner_close.png"), (-1.9, 0, 1.0), 40, 8, 3.2, res=(900, 1100), lens=50)
        for r in [o for o in sc.objects if o.type == "MESH" and o.parent and o.modifiers and o.parent != arm]:
            r.hide_render = False
    S.shoot(cam, os.path.join(out, "soldiers_game.png"), mid, 200, 40, 42, res=(1280, 720), lens=50)


def main():
    args = common.script_args(); get = lambda f, d: args[args.index(f) + 1] if f in args else d; S.watchdog(1100); models = get("--models", "soldier_rifle,soldier_gunner").split(","); size = int(get("--size", "2048")); out = get("--out", OUT); os.makedirs(out, exist_ok=True)
    arm, shell = S.import_shell(); root = bpy.context.scene.collection; pr = bpy.data.collections.new("shell_layers"); root.children.link(pr); shell_parts = {S.KEEP[m]: S.extract(shell, {m}, f"shell.{S.KEEP[m]}", pr) for m in S.KEEP}; src = S.WeightSource(list(shell_parts.values()))
    js, b = E.read_glb(E.SHIPPED); f = E.skin_facts(js, b); gunmat = G2B @ Matrix(np.linalg.inv(np.array(f["ibm"][f["names"].index("Rifle")]).reshape(4, 4).T).tolist()); finals = {}
    for o in shell_parts.values():
        o.hide_render = True
    for model in models:
        P = build(model, shell_parts, src, root, gunmat); order = sorted(P); parts = [P[n] for n in order]
        for o in parts:
            o.data.materials.clear(); o.data.materials.append(common.own_material(S.SET))
            for c in list(o.data.color_attributes):
                o.data.color_attributes.remove(c)
        common.unwrap_own(parts, margin_px=6, size=size); S.repack(parts, [P[n] for n in order if n.endswith("in")], .3); S.log({n: common.triangle_count(P[n]) for n in order}); lod0 = join(parts, "LOD0", root); common.texel_density([lod0], model, size=size)
        if "--no-bake" not in args:
            riv = rivets(P); mats, tmp = [], []
            for n in order:
                c = P[n].copy(); c.data = P[n].data.copy(); c.data.materials.clear(); m = material(n, P[n]["look"], riv.get(n)); c.data.materials.append(m); mats.append(m); root.objects.link(c); tmp.append(c)
            bo = join(tmp, "bake", root)
            for x in tmp:
                bpy.data.objects.remove(x)
            for o in bpy.data.objects:
                o.hide_render = o is not bo
            bake(bo, mats, model, size); bpy.data.objects.remove(bo)
        drop = ("eyes", "helmetin", "skirtin", "strap1", "strap-1", "tools", "buckle", "lamp", "headover", "lampcase", "backplate", "gunbelt", "beltdrum"); lod1 = join([P[n] for n in order if n not in drop], "LOD1", root); want = 1760; weld(lod1, .007)
        while common.triangle_count(lod1) > 1790 and want > 300:
            decimate(lod1, want); want -= 120
        lod2 = far_body(model, P, lod0, root); lods = [lod0, lod1, lod2]
        for o in P.values():
            o.hide_render = True
        for o, most in zip(lods, BUDGET):
            if common.triangle_count(o) > most:
                raise RuntimeError(f"{model} {o.name}: {common.triangle_count(o)} triangles, budget {most}")
        export(lods, arm, model); finals[model] = lods
        for i, o in enumerate(lods):
            o.name = f"{model}.{i}"
    arm.hide_render = shell.hide_render = True; review(arm, finals, out, ["aim@0.3", "run@0.3", "idle@0.2", "cover@0.5", "die@0.35", "die@1.0", "die_face@1.0"]); sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
