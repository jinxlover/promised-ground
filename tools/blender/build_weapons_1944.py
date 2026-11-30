"""Builds the 1944 weapons (plan 2026-11-30, Task 5, builder W): M1 rifle, Kar98k, RPzB 54 launcher with shield,
its rocket in flight, and a pair of rockets in a back-carried frame for the loader.

Run: E:\\Blender\\4.2\\blender.exe -b --factory-startup --python tools/blender/build_weapons_1944.py [-- name ...]
     names: m1 kar98k rpzb54 rocket pair (default all). Writes assets/models/weapon_*.glb, a sidecar
     assets/models/weapon_*.weapon.json per model, and flat placeholder own sets (never overwrites the texturer's maps).

Frames. Each .glb's own (glTF) node space IS the frame the weapon is modelled in, so the game can use the vertices
as they are:
- Held weapons (m1, kar98k, rpzb54): the soldier's Rifle joint frame (glTF joint local of soldier_skinned.glb):
  metres, bore +Y, top +Z, right +X; right grip (0, 0, -0.05), left hand on the handguard (0, 0.22, -0.012), stock
  end near (0, -0.37, 0.02) (E:/WinterLine-data/motion/retarget/rifle_points.json). An optional hold offset in the
  sidecar is applied as joint @ hold @ vertex.
- Rocket in flight: nose +Y, top +Z, origin at the nozzle exit.
- Rocket pair: the soldier's model space at rest (front +X, up +Y, right +Z), origin on the wearer's back.
Blender's exporter turns (x, y, z) into (x, z, -y); TO_BLENDER undoes that, so we model in the target frame directly.

Real dimensions (public figures, small details changed, no maker marks or text):
- M1 rifle: 1.103 m, 0.61 m barrel; drop at heel reduced about 3 cm so the butt meets the clips' shoulder point.
- Kar98k: 1.11 m, 0.60 m barrel; same drop change.
- RPzB 54: 1.64 m tube, 88 mm bore (93 mm outside), shield about 0.36 x 0.47 m with a sight window, sights on the
  left, trigger grip with magneto housing, front grip, shoulder rest, rear wire guard ring, contact box at the rear.
- Rocket (88 mm HEAT): 0.65 m, ring tail with four fins.
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common  # noqa: E402

V = Vector
TO_BLENDER = Matrix.Rotation(math.radians(90.0), 4, "X")
DENSITY_TARGET = 1100.0   # px/m we aim for (check_assets floor for weapons is 1024)
SHARP_DEG = 32.0


# ------------------------------------------------------------------------------------------------ geometry

def _basis(axis):
    a = V(axis).normalized()
    ref = V((0, 0, 1)) if abs(a.z) < 0.9 else V((1, 0, 0))
    u = ref.cross(a).normalized()
    w = a.cross(u).normalized()
    return a, u, w


class Geo:
    """One bmesh per model; every part is a closed shell; material index = own set."""

    def __init__(self, sets):
        self.bm = bmesh.new()
        self.sets = list(sets)

    def _f(self, verts, s):
        f = self.bm.faces.new(verts)
        f.material_index = self.sets.index(s)
        return f

    def rings(self, rings, s, cap0=True, cap1=True, closed=False):
        """Quads between consecutive rings (lists of Vectors, same length, closed loops); a ring of one point is a
        pole (triangles). closed: the last ring joins the first (torus)."""
        vs = [[self.bm.verts.new(p) for p in r] for r in rings]
        pairs = list(zip(vs, vs[1:])) + ([(vs[-1], vs[0])] if closed else [])
        for a, b in pairs:
            n = max(len(a), len(b))
            for k in range(n):
                if len(a) == 1:
                    self._f([a[0], b[(k + 1) % n], b[k]], s)
                elif len(b) == 1:
                    self._f([a[k], a[(k + 1) % n], b[0]], s)
                else:
                    self._f([a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]], s)
        if not closed:
            if cap0 and len(vs[0]) > 2:
                self._f(list(reversed(vs[0])), s)
            if cap1 and len(vs[-1]) > 2:
                self._f(vs[-1], s)

    def loft_y(self, sections, s, n=14, x0=0.0, splits=()):
        """Stock-like loft along +Y. sections: (y, z_bottom, z_top, half_width, exponent); exponent 2 = ellipse,
        larger = squarer. splits: section indices where the shell is cut (open, not capped) so the unwrap makes
        shorter islands (a long stock as one island caps the texel density)."""
        rings = []
        for y, zb, zt, hw, e in sections:
            zc, hh = (zb + zt) / 2, (zt - zb) / 2
            ring = []
            for k in range(n):
                a = 2 * math.pi * k / n
                c, sn = math.cos(a), math.sin(a)
                x = hw * math.copysign(abs(c) ** (2 / e), c)
                z = hh * math.copysign(abs(sn) ** (2 / e), sn)
                ring.append(V((x0 + x, y, zc + z)))
            rings.append(ring)
        cuts = [0] + sorted(splits) + [len(rings) - 1]
        for a, b in zip(cuts, cuts[1:]):
            self.rings(rings[a:b + 1], s, cap0=a == 0, cap1=b == len(rings) - 1)

    def loft_z(self, sections, s, n=12):
        """Grip-like loft along -Z. sections: (z, centre_y, half_width_x, half_depth_y, exponent)."""
        rings = []
        for z, cy, hw, hd, e in sections:
            ring = []
            for k in range(n):
                a = 2 * math.pi * k / n
                c, sn = math.cos(a), math.sin(a)
                ring.append(V((hw * math.copysign(abs(c) ** (2 / e), c), cy + hd * math.copysign(abs(sn) ** (2 / e), sn), z)))
            rings.append(ring)
        self.rings(rings, s)

    def lathe(self, profile, origin, axis, s, n=16):
        """Surface of revolution: profile [(radius, along)], radius 0 = pole on the axis."""
        a, u, w = _basis(axis)
        rings = []
        for r, t in profile:
            c = V(origin) + a * t
            if r <= 1e-6:
                rings.append([c])
            else:
                rings.append([c + (u * math.cos(2 * math.pi * k / n) + w * math.sin(2 * math.pi * k / n)) * r
                              for k in range(n)])
        self.rings(rings, s, cap0=len(rings[0]) > 1, cap1=len(rings[-1]) > 1)

    def cyl(self, p0, p1, r, s, n=10, r1=None):
        p0, p1 = V(p0), V(p1)
        d = p1 - p0
        self.lathe([(0, 0), (r, 0), (r1 if r1 is not None else r, d.length), (0, d.length)], p0, d, s, n)

    def ring_band(self, centre, axis, r_in, r_out, length, s, n=16):
        """A closed annular band (collar, clamp)."""
        a = V(axis).normalized()
        o = V(centre) - a * (length / 2)
        a_, u, w = _basis(a)

        def ring(r, t):
            return [o + a * t + (u * math.cos(2 * math.pi * k / n) + w * math.sin(2 * math.pi * k / n)) * r for k in range(n)]
        self.rings([ring(r_out, 0), ring(r_out, length), ring(r_in, length), ring(r_in, 0)], s, closed=True)

    def pipe(self, points, r, s, n=6, closed=False):
        """A round wire through points (parallel-transport frames)."""
        pts = [V(p) for p in points]
        m = len(pts)
        tang = []
        for i in range(m):
            if closed:
                t = pts[(i + 1) % m] - pts[i - 1]
            else:
                t = pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]
            tang.append(t.normalized())
        _, nrm, _ = _basis(tang[0])
        rings = []
        for i in range(m):
            if i > 0:
                ax = tang[i - 1].cross(tang[i])
                if ax.length > 1e-8:
                    nrm = Matrix.Rotation(tang[i - 1].angle(tang[i]), 3, ax.normalized()) @ nrm
            bi = tang[i].cross(nrm).normalized()
            rings.append([pts[i] + (nrm * math.cos(2 * math.pi * k / n) + bi * math.sin(2 * math.pi * k / n)) * r
                          for k in range(n)])
        self.rings(rings, s, closed=closed)

    def box(self, lo, hi, s, rot=None, pivot=None):
        lo, hi = V(lo), V(hi)
        c = [V((x, y, z)) for x in (lo.x, hi.x) for y in (lo.y, hi.y) for z in (lo.z, hi.z)]
        if rot is not None:
            p = V(pivot) if pivot is not None else (lo + hi) / 2
            c = [p + rot @ (q - p) for q in c]
        v = [self.bm.verts.new(q) for q in c]
        for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
            self._f([v[i] for i in f], s)

    def sphere(self, c, r, s, n=10, rings=6):
        prof = [(r * math.sin(math.pi * i / rings), -r * math.cos(math.pi * i / rings)) for i in range(rings + 1)]
        self.lathe(prof, c, (0, 0, 1), s, n)

    def plate(self, outline, holes_fn, y0, thick, s, samples=56):
        """A flat plate in the XZ plane between y0 - thick/2 and y0 + thick/2: the region between a convex outline
        (list of (x, z), counter-clockwise) and a circular hole (cx, cz, r) inside it, as radial quads."""
        cx, cz, hr = holes_fn
        angs = [2 * math.pi * k / samples for k in range(samples)]
        angs += [math.atan2(z - cz, x - cx) % (2 * math.pi) for x, z in outline]
        angs = sorted(set(round(a, 6) for a in angs))
        outer, inner = [], []
        for a in angs:
            d = V((math.cos(a), math.sin(a)))
            best = None
            for i in range(len(outline)):
                p, q = V(outline[i]), V(outline[(i + 1) % len(outline)])
                e = q - p
                den = d.x * e.y - d.y * e.x
                if abs(den) < 1e-12:
                    continue
                o = p - V((cx, cz))
                t = (o.x * e.y - o.y * e.x) / den
                u = (o.x * d.y - o.y * d.x) / den
                if t > 0 and -1e-9 <= u <= 1 + 1e-9 and (best is None or t < best):
                    best = t
            outer.append((cx + d.x * best, cz + d.y * best))
            inner.append((cx + d.x * hr, cz + d.y * hr))
        yf, yb = y0 + thick / 2, y0 - thick / 2
        ring = lambda pts, y: [V((x, y, z)) for x, z in pts]  # noqa: E731
        # Torus-like closed loop of four rings: outer front, inner front, inner back, outer back.
        self.rings([ring(outer, yf), ring(inner, yf), ring(inner, yb), ring(outer, yb)], s, closed=True)

    def finish(self, name):
        bm = self.bm
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        ngons = [f for f in bm.faces if len(f.verts) > 4]
        if ngons:
            bmesh.ops.triangulate(bm, faces=ngons)
        for f in bm.faces:
            f.smooth = True
        for e in bm.edges:
            if len(e.link_faces) == 2:
                e.smooth = e.calc_face_angle(0.0) < math.radians(SHARP_DEG)
        mesh = bpy.data.meshes.new(name)
        bm.to_mesh(mesh)
        bm.free()
        for s in self.sets:
            mesh.materials.append(common.own_material(s))
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


# ------------------------------------------------------------------------------------------------ M1 rifle

def build_m1():
    g = Geo(["wood", "metal"])
    BZ = 0.022
    g.loft_y([(-0.357, -0.088, 0.033, 0.0205, 3.2), (-0.30, -0.086, 0.031, 0.021, 3.0),
              (-0.20, -0.079, 0.022, 0.0195, 2.6), (-0.11, -0.074, 0.010, 0.0175, 2.4),
              (-0.045, -0.074, -0.013, 0.0160, 2.2), (-0.005, -0.068, -0.006, 0.0170, 2.2),
              (0.03, -0.049, 0.012, 0.0215, 2.6), (0.12, -0.041, 0.014, 0.0235, 2.8),
              (0.24, -0.034, 0.013, 0.0215, 2.8), (0.40, -0.030, 0.013, 0.0195, 2.6),
              (0.533, -0.027, 0.011, 0.0175, 2.4)], "wood", n=16, splits=(3, 8))
    # Handguards above the barrel (rear and front, split by a band).
    g.loft_y([(0.252, BZ - 0.006, BZ + 0.022, 0.0150, 2.2), (0.36, BZ - 0.006, BZ + 0.024, 0.0160, 2.2)], "wood", n=12)
    g.loft_y([(0.376, BZ - 0.006, BZ + 0.024, 0.0160, 2.2), (0.528, BZ - 0.006, BZ + 0.022, 0.0150, 2.2)], "wood", n=12)
    # Butt plate.
    g.loft_y([(-0.3635, -0.0875, 0.032, 0.020, 3.2), (-0.3565, -0.0885, 0.0335, 0.0208, 3.2)], "metal", n=16)
    # Bands: rear handguard band, lower band.
    g.loft_y([(0.36, BZ - 0.010, BZ + 0.027, 0.0175, 2.4), (0.376, BZ - 0.010, BZ + 0.027, 0.0175, 2.4)], "metal")
    g.loft_y([(0.528, -0.029, BZ + 0.025, 0.0195, 2.6), (0.548, -0.029, BZ + 0.025, 0.0195, 2.6)], "metal")
    # Receiver, its front ring, rear sight.
    g.loft_y([(-0.022, 0.0, 0.028, 0.0115, 2.4), (0.01, 0.002, 0.044, 0.0165, 2.8), (0.20, 0.002, 0.046, 0.017, 3.0),
              (0.25, 0.004, 0.040, 0.0155, 2.4)], "metal", n=14)
    g.box((-0.009, 0.035, 0.044), (0.009, 0.125, 0.051), "metal")                     # bolt top
    g.box((-0.017, -0.002, 0.040), (0.017, 0.028, 0.056), "metal")                    # sight base
    g.box((-0.009, 0.008, 0.056), (0.009, 0.020, 0.077), "metal")                     # aperture housing
    g.cyl((-0.025, 0.014, 0.050), (0.025, 0.014, 0.050), 0.0075, "metal", n=10)       # windage / elevation knobs
    # Barrel (visible part), gas cylinder and its tube, front sight, bayonet lug.
    g.cyl((0, 0.52, BZ), (0, 0.752, BZ), 0.0105, "metal", n=12, r1=0.0095)
    g.cyl((0, 0.53, BZ - 0.019), (0, 0.66, BZ - 0.019), 0.0085, "metal", n=10)
    g.loft_y([(0.655, BZ - 0.033, BZ + 0.0125, 0.0128, 2.3), (0.748, BZ - 0.031, BZ + 0.0115, 0.0122, 2.3)], "metal")
    g.box((-0.0016, 0.728, BZ + 0.010), (0.0016, 0.742, BZ + 0.038), "metal")         # front sight blade
    for sx in (-1, 1):
        g.box((sx * 0.0085 - 0.0015, 0.726, BZ + 0.008), (sx * 0.0085 + 0.0015, 0.744, BZ + 0.034), "metal")
    g.box((-0.004, 0.70, BZ - 0.044), (0.004, 0.735, BZ - 0.031), "metal")            # bayonet lug
    # Operating rod along the right side, its handle.
    g.cyl((0.0175, 0.125, BZ - 0.003), (0.0175, 0.53, BZ - 0.003), 0.0042, "metal", n=8)
    g.box((0.016, 0.195, BZ - 0.007), (0.034, 0.212, BZ + 0.007), "metal")
    g.cyl((0.034, 0.2035, BZ), (0.041, 0.2035, BZ), 0.0065, "metal", n=10)
    # Trigger housing, guard, trigger, safety.
    g.box((-0.0115, 0.03, -0.052), (0.0115, 0.135, -0.040), "metal")
    g.pipe([(0, 0.038, -0.050), (0, 0.035, -0.068), (0, 0.052, -0.082), (0, 0.095, -0.081), (0, 0.122, -0.064),
            (0, 0.126, -0.050)], 0.0042, "metal", n=6)
    g.box((-0.0028, 0.072, -0.071), (0.0028, 0.080, -0.050), "metal", rot=Matrix.Rotation(-0.25, 3, "X"))
    g.box((-0.004, 0.124, -0.058), (0.004, 0.132, -0.046), "metal")
    # Sling swivels.
    g.pipe(_loop((0, 0.53, -0.040), 0.010, "x"), 0.0022, "metal", n=5, closed=True)
    g.pipe(_loop((0, -0.22, -0.092), 0.010, "x"), 0.0022, "metal", n=5, closed=True)
    obj = g.finish("LOD0")
    points = {"muzzle": [0.0, 0.752, BZ], "muzzle_dir": [0.0, 1.0, 0.0], "grip_right": [0.0, 0.0, -0.05],
              "grip_left": [0.0, 0.22, -0.012], "stock_end": [0.0, -0.364, -0.027],
              "sight_rear": [0.0, 0.014, 0.077], "sight_front": [0.0, 0.735, BZ + 0.038],
              "eject": [0.0, 0.08, 0.052], "eject_dir": [0.35, 0.0, 0.94]}
    return obj, points, {"mass_kg": 4.3, "calibre": ".30-06", "real_length_m": 1.103}


def _loop(c, r, axis, n=10):
    """A small closed loop (sling swivel) round `axis` ('x' or 'y' or 'z') through centre c."""
    c = V(c)
    out = []
    for k in range(n):
        a = 2 * math.pi * k / n
        d = {"x": V((0, math.cos(a), math.sin(a))), "y": V((math.cos(a), 0, math.sin(a))),
             "z": V((math.cos(a), math.sin(a), 0))}[axis]
        out.append(c + d * r)
    return out


# ------------------------------------------------------------------------------------------------ Kar98k

def build_kar98k():
    g = Geo(["wood", "metal"])
    BZ = 0.026
    g.loft_y([(-0.357, -0.092, 0.030, 0.0205, 3.2), (-0.30, -0.089, 0.028, 0.021, 3.0),
              (-0.20, -0.079, 0.017, 0.0195, 2.6), (-0.11, -0.073, 0.004, 0.0172, 2.4),
              (-0.06, -0.080, -0.010, 0.0163, 2.2), (-0.028, -0.087, -0.007, 0.0168, 2.2),
              (0.004, -0.070, 0.004, 0.0188, 2.4), (0.03, -0.045, 0.012, 0.0210, 2.6),
              (0.13, -0.040, 0.016, 0.0220, 2.8), (0.24, -0.032, 0.018, 0.0190, 2.8),
              (0.42, -0.024, 0.021, 0.0165, 2.6), (0.62, -0.017, 0.020, 0.0145, 2.4)], "wood", n=16, splits=(3, 9))
    g.loft_y([(0.268, BZ - 0.004, BZ + 0.017, 0.0135, 2.2), (0.447, BZ - 0.004, BZ + 0.016, 0.0130, 2.2)], "wood", n=12)
    g.loft_y([(-0.3635, -0.0915, 0.029, 0.0198, 3.2), (-0.3565, -0.0925, 0.0305, 0.0208, 3.2)], "metal", n=16)
    g.loft_y([(0.445, -0.0265, BZ + 0.0195, 0.0180, 2.6), (0.466, -0.0265, BZ + 0.0195, 0.0180, 2.6)], "metal")
    g.loft_y([(0.612, -0.0205, BZ + 0.0125, 0.0158, 2.4), (0.664, -0.0185, BZ + 0.0120, 0.0150, 2.4)], "metal")
    g.box((-0.0045, 0.625, -0.030), (0.0045, 0.672, -0.0175), "metal")                # bayonet lug
    g.pipe(_loop((-0.021, 0.4555, 0.005), 0.009, "y"), 0.0021, "metal", n=5, closed=True)  # swivel, left
    # Receiver, bolt, shroud, safety, cocking piece, handle.
    g.cyl((0, -0.006, BZ + 0.004), (0, 0.155, BZ + 0.004), 0.0160, "metal", n=14)
    g.cyl((0, 0.150, BZ + 0.004), (0, 0.205, BZ + 0.004), 0.0178, "metal", n=14)
    g.box((-0.0095, -0.03, BZ - 0.016), (0.0095, 0.0, BZ + 0.008), "metal")           # rear tang
    g.cyl((0, -0.062, BZ + 0.004), (0, 0.01, BZ + 0.004), 0.0105, "metal", n=12)
    g.cyl((0, -0.080, BZ + 0.004), (0, -0.055, BZ + 0.004), 0.0118, "metal", n=12)
    g.box((-0.006, -0.078, BZ + 0.012), (0.006, -0.066, BZ + 0.026), "metal")          # flag safety
    g.cyl((0, -0.094, BZ + 0.002), (0, -0.080, BZ + 0.002), 0.0078, "metal", n=10)
    g.pipe([(0.006, -0.024, BZ + 0.004), (0.022, -0.024, BZ - 0.002), (0.036, -0.028, BZ - 0.020),
            (0.044, -0.031, BZ - 0.034)], 0.0045, "metal", n=8)
    g.sphere((0.046, -0.032, BZ - 0.040), 0.0095, "metal")
    # Barrel (visible pieces), rear sight, front sight, cleaning rod.
    g.cyl((0, 0.205, BZ), (0, 0.27, BZ), 0.0125, "metal", n=12, r1=0.0115)
    g.cyl((0, 0.462, BZ), (0, 0.755, BZ), 0.0092, "metal", n=12, r1=0.0082)
    g.box((-0.0125, 0.262, BZ + 0.006), (0.0125, 0.315, BZ + 0.020), "metal")           # sight base
    g.box((-0.0095, 0.268, BZ + 0.020), (0.0095, 0.335, BZ + 0.026), "metal")           # leaf
    g.box((-0.011, 0.300, BZ + 0.019), (0.011, 0.312, BZ + 0.031), "metal")             # slider / notch
    g.cyl((0, 0.722, BZ), (0, 0.748, BZ), 0.0115, "metal", n=12)                        # front sight base
    g.box((-0.0014, 0.728, BZ + 0.010), (0.0014, 0.742, BZ + 0.026), "metal")
    for sx in (-1, 1):
        g.box((sx * 0.0085 - 0.0018, 0.724, BZ + 0.006), (sx * 0.0085 + 0.0018, 0.746, BZ + 0.027), "metal")
    g.cyl((0, 0.664, BZ - 0.0165), (0, 0.748, BZ - 0.0165), 0.003, "metal", n=6)
    g.cyl((0, 0.748, BZ - 0.0165), (0, 0.756, BZ - 0.0165), 0.0048, "metal", n=8)
    # Floor plate, trigger guard, trigger, butt disc.
    g.box((-0.0115, 0.032, -0.050), (0.0115, 0.13, -0.040), "metal")
    g.pipe([(0, 0.034, -0.048), (0, 0.032, -0.066), (0, 0.012, -0.077), (0, -0.010, -0.070), (0, -0.016, -0.058),
            (0, -0.012, -0.050)], 0.0042, "metal", n=6)
    g.box((-0.0028, 0.010, -0.066), (0.0028, 0.018, -0.046), "metal", rot=Matrix.Rotation(0.3, 3, "X"))
    g.cyl((0.0195, -0.23, -0.03), (0.0225, -0.23, -0.03), 0.012, "metal", n=12)
    g.pipe(_loop((0, -0.19, -0.088), 0.009, "x"), 0.0021, "metal", n=5, closed=True)    # rear sling bar
    obj = g.finish("LOD0")
    points = {"muzzle": [0.0, 0.756, BZ], "muzzle_dir": [0.0, 1.0, 0.0], "grip_right": [0.0, 0.0, -0.05],
              "grip_left": [0.0, 0.22, -0.012], "stock_end": [0.0, -0.364, -0.031],
              "sight_rear": [0.0, 0.306, BZ + 0.031], "sight_front": [0.0, 0.735, BZ + 0.026],
              "eject": [0.0, 0.08, BZ + 0.02], "eject_dir": [0.7, 0.0, 0.7], "bolt_handle": [0.046, -0.032, BZ - 0.040]}
    return obj, points, {"mass_kg": 3.9, "calibre": "7.92x57", "real_length_m": 1.11}


# ------------------------------------------------------------------------------------------------ RPzB 54

TZ, TR = 0.064, 0.0465      # tube axis height and outside radius in the Rifle joint frame (grips under it)
TUBE_Y0, TUBE_Y1 = -0.60, 1.04
SHIELD_Y = 0.42


def build_rpzb54():
    g = Geo(["tube", "shield", "parts"])
    o = V((0, 0, TZ))
    # Tube: one lathe from the rear bore bottom, round the outside (bands, collar) to the front bore bottom.
    prof = [(0.0, -0.52), (0.0440, -0.52), (0.0440, -0.60), (0.0505, -0.60), (0.0505, -0.575), (TR, -0.575),
            (TR, -0.065), (0.0500, -0.065), (0.0500, -0.040), (TR, -0.040), (TR, 0.395), (0.0540, 0.395),
            (0.0540, 0.445), (TR, 0.445), (TR, 1.015), (0.0505, 1.015), (0.0505, 1.04), (0.0440, 1.04),
            (0.0440, 0.96), (0.0, 0.96)]
    g.lathe(prof, o, (0, 1, 0), "tube", n=20)
    # Shield: plate with the collar through it, sight window left of the tube, two braces.
    sx0, sx1, sz0, sz1 = -0.245, 0.115, TZ - 0.17, TZ + 0.30
    outline = [(sx0 + 0.02, sz0), (sx1 - 0.02, sz0), (sx1, sz0 + 0.02), (sx1, sz1 - 0.04), (sx1 - 0.04, sz1),
               (sx0 + 0.04, sz1), (sx0, sz1 - 0.04), (sx0, sz0 + 0.02)]
    g.plate(outline, (0.0, TZ, 0.0545), SHIELD_Y, 0.004, "shield")
    wx0, wx1, wz0, wz1 = -0.118, -0.042, TZ + 0.035, TZ + 0.095
    g.box((wx0 - 0.006, SHIELD_Y - 0.0035, wz0 - 0.006), (wx1 + 0.006, SHIELD_Y + 0.0035, wz1 + 0.006), "shield")  # frame
    g.box((wx0, SHIELD_Y - 0.0045, wz0), (wx1, SHIELD_Y + 0.0045, wz1), "shield")      # window pane
    for bx in (-0.03, 0.03):
        g.box((bx - 0.003, SHIELD_Y - 0.06, TZ + TR - 0.004), (bx + 0.003, SHIELD_Y - 0.002, TZ + TR + 0.004), "parts",
              rot=Matrix.Rotation(math.radians(-25), 3, "X"), pivot=(bx, SHIELD_Y, TZ + TR))
    g.box((-0.012, SHIELD_Y - 0.002, sz1 - 0.012), (0.012, SHIELD_Y + 0.010, sz1), "shield")   # top lip / handle stub
    # Trigger group: magneto housing under the tube, pistol grip, guard, trigger, cocking lever.
    g.box((-0.024, -0.075, 0.000), (0.024, 0.090, TZ - TR + 0.012), "parts")
    g.loft_z([(0.004, 0.002, 0.0155, 0.0215, 2.6), (-0.050, -0.003, 0.0150, 0.0225, 2.4),
              (-0.100, -0.010, 0.0145, 0.0215, 2.4), (-0.112, -0.012, 0.0138, 0.0200, 2.6)], "parts")
    g.pipe([(0, 0.020, 0.002), (0, 0.022, -0.038), (0, 0.040, -0.050), (0, 0.062, -0.040), (0, 0.066, 0.002)],
           0.0035, "parts", n=6)
    g.box((-0.003, 0.034, -0.032), (0.003, 0.042, 0.002), "parts", rot=Matrix.Rotation(-0.2, 3, "X"))
    g.box((-0.006, 0.085, 0.004), (0.006, 0.175, 0.012), "parts")                     # cocking lever
    g.box((-0.011, 0.165, -0.008), (0.011, 0.180, 0.012), "parts")
    # Front grip on a clamp band.
    g.ring_band((0, 0.22, TZ), (0, 1, 0), TR - 0.001, TR + 0.0035, 0.03, "parts")
    g.loft_z([(TZ - TR + 0.004, 0.220, 0.0125, 0.0140, 2.4), (-0.030, 0.218, 0.0135, 0.0150, 2.2),
              (-0.075, 0.212, 0.0130, 0.0145, 2.4), (-0.082, 0.211, 0.0120, 0.0130, 2.6)], "parts")
    # Shoulder rest: two clamp bands, struts, curved pad.
    for y in (-0.385, -0.165):
        g.ring_band((0, y, TZ), (0, 1, 0), TR - 0.001, TR + 0.0035, 0.025, "parts")
        g.box((-0.006, y - 0.010, -0.002), (0.006, y + 0.010, TZ - TR + 0.004), "parts")
    g.loft_y([(-0.405, -0.012, 0.002, 0.026, 2.6), (-0.39, -0.014, 0.004, 0.031, 2.8),
              (-0.17, -0.010, 0.004, 0.030, 2.8), (-0.15, -0.006, 0.003, 0.024, 2.6)], "parts", n=12)
    # Sights on the left side: rear leaf behind the grip, front frame ahead of the shield.
    g.box((-0.074, -0.112, TZ - 0.006), (-0.042, -0.094, TZ + 0.010), "parts")        # rear bracket
    g.box((-0.086, -0.105, TZ + 0.000), (-0.056, -0.100, TZ + 0.062), "parts")        # rear leaf
    g.box((-0.074, 0.610, TZ - 0.006), (-0.042, 0.630, TZ + 0.010), "parts")          # front bracket
    g.box((-0.086, 0.617, TZ + 0.000), (-0.082, 0.623, TZ + 0.064), "parts")          # front frame posts
    g.box((-0.060, 0.617, TZ + 0.000), (-0.056, 0.623, TZ + 0.064), "parts")
    g.box((-0.086, 0.617, TZ + 0.060), (-0.056, 0.623, TZ + 0.064), "parts")
    g.box((-0.0725, 0.618, TZ + 0.000), (-0.0695, 0.622, TZ + 0.040), "parts")        # post
    # Contact box at the rear (the rocket's ignition wire plugs in), with a spring latch.
    g.box((-0.014, -0.535, TZ + TR - 0.006), (0.022, -0.470, TZ + TR + 0.020), "parts")
    g.pipe([(0.022, -0.53, TZ + TR + 0.012), (0.034, -0.50, TZ + TR + 0.014), (0.022, -0.475, TZ + TR + 0.012)],
           0.0022, "parts", n=5)
    # Rear wire guard ring and its three struts.
    rc = V((0, -0.628, TZ))
    ring = [rc + V((math.cos(a), 0, math.sin(a))) * 0.078 for a in [2 * math.pi * k / 24 for k in range(24)]]
    g.pipe(ring, 0.0036, "parts", n=6, closed=True)
    for a in (math.radians(90), math.radians(210), math.radians(330)):
        d = V((math.cos(a), 0, math.sin(a)))
        g.pipe([V((0, -0.58, TZ)) + d * 0.050, rc + d * 0.078], 0.0032, "parts", n=5)
    # Sling swivels on the left.
    for y in (-0.30, 0.80):
        g.pipe(_loop((-TR - 0.009, y, TZ), 0.011, "y"), 0.0024, "parts", n=5, closed=True)
    g.ring_band((0, 0.80, TZ), (0, 1, 0), TR - 0.001, TR + 0.003, 0.02, "parts")
    obj = g.finish("LOD0")
    points = {"muzzle": [0.0, TUBE_Y1, TZ], "muzzle_dir": [0.0, 1.0, 0.0], "breech": [0.0, TUBE_Y0, TZ],
              "backblast_dir": [0.0, -1.0, 0.0], "grip_right": [0.0, 0.0, -0.05], "grip_left": [0.0, 0.22, -0.012],
              "shoulder_rest": [0.0, -0.28, -0.012], "sight_rear": [-0.071, -0.1025, TZ + 0.06],
              "sight_front": [-0.071, 0.62, TZ + 0.04], "window": [(wx0 + wx1) / 2, SHIELD_Y, (wz0 + wz1) / 2],
              "rocket_seat": [0.0, 0.32, TZ], "contact_box": [0.004, -0.50, TZ + TR + 0.02]}
    return obj, points, {"mass_kg": 11.0, "calibre": "88 mm", "real_length_m": 1.64,
                         "rocket_model": "weapon_rpzb54_rocket.glb"}


# ------------------------------------------------------------------------------------------------ rocket

ROCKET_LEN = 0.652


def rocket_into(g, s, base=V((0, 0, 0)), axis=V((0, 1, 0)), n=16, wire_plug=False):
    """The 88 mm rocket with its tail at `base`, nose along `axis`."""
    axis = V(axis).normalized()
    prof = [(0.0, 0.014), (0.0105, 0.014), (0.0130, 0.0), (0.0210, 0.0), (0.0210, 0.355), (0.032, 0.385),
            (0.044, 0.418), (0.044, 0.520), (0.041, 0.556), (0.031, 0.598), (0.017, 0.632), (0.006, 0.648),
            (0.0, ROCKET_LEN)]
    g.lathe(prof, base, axis, s, n)
    _, u, w = _basis(axis)
    # Ring tail and four fins.
    g.ring_band(base + axis * 0.045, axis, 0.0405, 0.0440, 0.07, s, n=n)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        d = u * math.cos(a) + w * math.sin(a)
        side = axis.cross(d).normalized()
        # A thin flat fin (a box) between the motor tube and the ring.
        p = base + axis * 0.010 + d * 0.0200
        quad = [p - side * 0.001, p + side * 0.001, p + side * 0.001 + d * 0.0210, p - side * 0.001 + d * 0.0210]
        g.rings([quad, [q + axis * 0.068 for q in quad]], s)
    if wire_plug:
        # The ignition wire's wooden plug, taped along the motor tube while carried.
        c = base + axis * 0.20 + u * 0.027
        lo = c - axis * 0.03 - u * 0.006 - w * 0.008
        hi = c + axis * 0.03 + u * 0.006 + w * 0.008
        g.box(lo, hi, s)


def build_rocket():
    g = Geo(["rocket"])
    rocket_into(g, "rocket", n=18)
    obj = g.finish("LOD0")
    points = {"nose": [0.0, ROCKET_LEN, 0.0], "nozzle": [0.0, 0.0, 0.0], "flame_dir": [0.0, -1.0, 0.0],
              "centre_of_mass": [0.0, 0.40, 0.0]}
    return obj, points, {"mass_kg": 3.3, "calibre": "88 mm", "real_length_m": 0.65,
                         "speed_mps": 110, "motor_burn_m": 2.0}


# ------------------------------------------------------------------------------------------------ carried pair

def build_pair():
    """Two rockets standing nose up in a wooden back frame (soldier model space: front +X, up +Y, right +Z;
    origin on the wearer's back, the frame hangs behind, toward -X)."""
    g = Geo(["rockets", "frame"])
    up = V((0, 1, 0))
    for z in (-0.051, 0.051):
        rocket_into(g, "rockets", base=V((-0.062, -0.30, z)), axis=up, n=16, wire_plug=True)
    g.box((-0.014, -0.33, -0.115), (0.0, 0.30, 0.115), "frame")                        # back board
    for y in (-0.255, 0.14):
        g.box((-0.112, y, -0.115), (-0.014, y + 0.018, 0.115), "frame")                # cradles
        g.box((-0.112, y - 0.012, -0.117), (-0.104, y + 0.030, 0.117), "frame")        # canvas strap over the front
    g.box((-0.030, -0.345, -0.10), (0.0, -0.33, 0.10), "frame")                        # foot ledge
    for z in (-0.085, 0.085):                                                          # strap loops at the top
        g.pipe(_loop((-0.002, 0.30, z), 0.02, "z"), 0.004, "frame", n=5, closed=True)
    obj = g.finish("LOD0")
    points = {"anchor": [0.0, 0.0, 0.0], "rocket_left_nose": [-0.062, -0.30 + ROCKET_LEN, -0.051],
              "rocket_right_nose": [-0.062, -0.30 + ROCKET_LEN, 0.051]}
    extra = {"attach_joint": "Spine2",
             "attach_point_model_rest": [-0.17, 1.27, 0.0],
             "attach_note": "Place the pack in soldier model space at rest with its origin at attach_point_model_rest "
                            "(a point on the back of the shipped shell; refine on the loader body), then move it with "
                            "the Spine2 skin matrix (posed joint @ inverse bind).",
             "mass_kg": 6.6 + 1.5}
    return obj, points, extra


# ------------------------------------------------------------------------------------------------ masks, sets, export

def masks(obj, up=V((0, 0, 1))):
    """COLOR_0: r snow allowance on faces turned up, g dirt (more underneath), b cavity (baked), a 1."""
    mesh = obj.data
    col = mesh.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
    mesh.color_attributes.active_color = col
    nsum = [V() for _ in mesh.vertices]
    for p in mesh.polygons:
        for vi in p.vertices:
            nsum[vi] += p.normal * p.area
    for v in mesh.vertices:
        n = nsum[v.index].normalized() if nsum[v.index].length > 0 else V((0, 0, 1))
        d = n.dot(up)
        col.data[v.index].color = (max(0.0, min(1.0, (d - 0.25) / 0.6)) * 0.8, 0.25 + 0.3 * max(0.0, -d), 1.0, 1.0)
    common.bake_cavity(obj, rays=10, distance=0.04)


def choose_sizes(obj, model):
    """Unwraps at 1024, then picks the smallest map side per set that still gives DENSITY_TARGET px/m."""
    common.unwrap_own([obj], margin_px=8, size=1024)
    mesh = obj.data
    uv = mesh.uv_layers.active.data
    acc = {}
    for poly in mesh.polygons:
        s = common.own_set(mesh.materials[poly.material_index].name)
        uvs = [uv[i].uv for i in poly.loop_indices]
        a_uv = abs(sum(uvs[i].x * uvs[(i + 1) % len(uvs)].y - uvs[(i + 1) % len(uvs)].x * uvs[i].y
                       for i in range(len(uvs)))) / 2
        a = acc.setdefault(s, [0.0, 0.0])
        a[0] += a_uv
        a[1] += poly.area
    sizes = {}
    for s, (a_uv, area) in acc.items():
        d = math.sqrt(a_uv * 1024 * 1024 / area)
        print(f"  {model} own.{s}: UV area {a_uv:.2f}, surface {area:.3f} m2, {d:.0f} px/m at 1024")
        size = 1024
        for cand in (256, 512):
            if d * cand / 1024 >= DENSITY_TARGET:
                size = cand
                break
        sizes[s] = size
    return sizes


PLACEHOLDER = {"wood": ((112, 74, 42), 0.65, 0.0), "metal": ((52, 54, 56), 0.45, 1.0),
               "tube": ((78, 80, 52), 0.6, 0.0), "shield": ((80, 82, 54), 0.6, 0.0), "parts": ((74, 76, 50), 0.6, 0.0),
               "rocket": ((70, 72, 54), 0.55, 0.0), "rockets": ((70, 72, 54), 0.55, 0.0),
               "frame": ((120, 96, 64), 0.8, 0.0)}


def bounds(obj):
    xs = [v.co for v in obj.data.vertices]
    lo = V((min(c.x for c in xs), min(c.y for c in xs), min(c.z for c in xs)))
    hi = V((max(c.x for c in xs), max(c.y for c in xs), max(c.z for c in xs)))
    return lo, hi


def r5(v):
    return [round(float(c), 5) for c in v]


BUILDS = {
    "m1": ("weapon_m1", build_m1, "rifle", V((0, 0, 1))),
    "kar98k": ("weapon_kar98k", build_kar98k, "rifle", V((0, 0, 1))),
    "rpzb54": ("weapon_rpzb54", build_rpzb54, "launcher", V((0, 0, 1))),
    "rocket": ("weapon_rpzb54_rocket", build_rocket, "projectile", V((0, 0, 1))),
    "pair": ("weapon_rpzb54_rocket_pair", build_pair, "carried", V((0, 1, 0))),
}
HOLD = {"rpzb54": {"translation": [0.06, 0.0, 0.0], "rotation_xyz_deg": [0.0, 0.0, 0.0],
                   "note": "moves the tube 6 cm right of the clips' rifle line (onto the right shoulder; the gunner "
                           "sights along the left side), so the grips sit 6 cm right of the clip hands. Clears the "
                           "shipped head in idle_ready, crouch_walk and run; kneel_aim needs about 11 cm and kneel_fire "
                           "about 16 cm, so aiming needs the pzs_aim static pose (plan, Task 2) or a larger offset",
                   "aim_needs_static_pose": True}}
FRAMES = {"rifle": "Rifle joint local (glTF) of soldier_skinned.glb: metres, bore +Y, top +Z, right +X",
          "launcher": "Rifle joint local (glTF) of soldier_skinned.glb: metres, bore +Y, top +Z, right +X",
          "projectile": "rocket local: metres, nose +Y, top +Z, origin at the nozzle exit",
          "carried": "soldier model space at rest: metres, front +X, up +Y, right +Z, origin on the wearer's back"}


def build(key):
    model, fn, kind, up = BUILDS[key]
    common.reset_scene()
    obj, points, extra = fn()
    masks(obj, up)
    sizes = choose_sizes(obj, model)
    common.unwrap_own([obj], margin_px=8, size=max(sizes.values()))
    for s, size in sizes.items():
        alb, rough, metal = PLACEHOLDER[s]
        common.write_flat_set(model, s, size, alb, rough, metal)
    dens = common.texel_density([obj], model)
    lo, hi = bounds(obj)
    tris = common.triangle_count(obj)
    obj.matrix_world = TO_BLENDER
    path = os.path.join(common.MODELS, model + ".glb")
    common.export_glb([obj], path, max_tris=6000)
    centre, half = (lo + hi) / 2, (hi - lo) / 2
    data = {
        "id": key, "model": model + ".glb", "kind": kind, "frame": FRAMES[kind],
        "attach": "Rifle" if kind in ("rifle", "launcher") else (extra.get("attach_joint") if kind == "carried" else None),
        "hold_offset": HOLD.get(key, {"translation": [0.0, 0.0, 0.0], "rotation_xyz_deg": [0.0, 0.0, 0.0]}),
        "points": {k: r5(v) for k, v in points.items()},
        "ragdoll_box": {"centre": r5(centre), "half_extents": r5(half),
                        "note": "box in the model frame (before the hold offset)"},
        "dimensions": {"length_m": round(float(max(hi - lo)), 4), "bounds_min": r5(lo), "bounds_max": r5(hi)},
        "triangles": tris,
        "own_sets": {s: {"size": sizes[s], "px_per_m": round(dens.get(s) or 0)} for s in sorted(sizes)},
        "research": "public figures, small details changed, unchecked this session unless noted in ww2-roster-1944.md",
    }
    data.update({k: v for k, v in extra.items() if k != "attach_joint"})
    common.write_json(model + ".weapon.json", data)
    print(f"[weapons] {model}: {tris} tris, sets {sizes}, length {data['dimensions']['length_m']} m")
    return data


def main():
    args = common.script_args()
    keys = [a for a in args if a in BUILDS] or list(BUILDS)
    for k in keys:
        build(k)


if __name__ == "__main__":
    main()
