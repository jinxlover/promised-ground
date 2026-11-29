"""Seeded branching growth shared by the tree and bush builders: a skeleton of tapered branches, meshed as
tubes, plus alpha-tested twig cards at the fine tips."""
import math
import random

from mathutils import Matrix, Vector

import common

UP = Vector((0, 0, 1))


class Branch:
    def __init__(self, level, points, radii):
        self.level = level
        self.points = points
        self.radii = radii
        self.children = []

    def length(self):
        return sum((self.points[i + 1] - self.points[i]).length for i in range(len(self.points) - 1))

    def sample(self, t):
        """Point, direction and radius at fraction t of the length."""
        total = self.length()
        target = t * total
        run = 0.0
        for i in range(len(self.points) - 1):
            seg = (self.points[i + 1] - self.points[i]).length
            if run + seg >= target or i == len(self.points) - 2:
                f = 0.0 if seg < 1e-9 else min(max((target - run) / seg, 0.0), 1.0)
                p = self.points[i].lerp(self.points[i + 1], f)
                d = (self.points[i + 1] - self.points[i]).normalized()
                r = self.radii[i] + (self.radii[i + 1] - self.radii[i]) * f
                return p, d, r
            run += seg
        return self.points[-1], (self.points[-1] - self.points[-2]).normalized(), self.radii[-1]

    def walk(self):
        yield self
        for c in self.children:
            yield from c.walk()


def perpendicular(d):
    a = UP if abs(d.z) < 0.95 else Vector((1, 0, 0))
    return d.cross(a).normalized()


def rotate_away(d, angle, azimuth):
    """Direction at `angle` from d, turned `azimuth` round it."""
    p = perpendicular(d)
    p = Matrix.Rotation(azimuth, 3, d) @ p
    return (d * math.cos(angle) + p * math.sin(angle)).normalized()


class Style:
    """Growth parameters per level (lists indexed by level)."""

    def __init__(self, **kw):
        self.levels = 4
        self.seg_len = [0.45, 0.4, 0.34, 0.28, 0.12]
        self.wander = [0.05, 0.12, 0.2, 0.28, 0.3]
        self.upward = [0.03, 0.06, 0.03, 0.0, 0.0]
        self.droop = [0.0, 0.0, 0.04, 0.08, 0.1]
        self.children = [26, 9, 7, 0]
        self.child_start = [0.3, 0.12, 0.1, 0.1]
        self.angle = [(0.75, 1.1), (0.55, 0.95), (0.5, 0.9), (0.5, 0.9)]
        self.length_ratio = [0.42, 0.45, 0.45, 0.4]
        self.radius_ratio = [0.55, 0.55, 0.55, 0.55]
        self.min_radius = [0.02, 0.008, 0.005, 0.0035, 0.0025]
        self.taper = [0.9, 0.95, 0.95, 0.95]
        self.sides = [12, 8, 5, 3, 3]
        self.crown = "ellipse"
        self.length_scale = [8.0, 3.0, 1.2, 0.5]
        for k, v in kw.items():
            setattr(self, k, v)


def grow(rng, style, origin, direction, length, radius, level=0):
    segs = max(2, int(math.ceil(length / style.seg_len[level])))
    pts = [origin.copy()]
    d = direction.normalized()
    for i in range(1, segs + 1):
        t = i / segs
        jitter = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1))) * style.wander[level]
        d = (d + jitter + UP * style.upward[level] - UP * style.droop[level] * t).normalized()
        pts.append(pts[-1] + d * (length / segs))
    radii = []
    for i in range(len(pts)):
        t = i / (len(pts) - 1)
        r = radius * (1.0 - style.taper[level] * t) ** 1.2
        radii.append(max(r, style.min_radius[level + 1] if level + 1 < len(style.min_radius) else 0.002))
    branch = Branch(level, pts, radii)

    if level + 1 < style.levels and style.children[level] > 0:
        count = max(1, int(round(style.children[level] * min(1.6, 0.5 + length / max(style.length_scale[level], 0.1)))))
        start = style.child_start[level]
        az = rng.uniform(0, math.tau)
        for k in range(count):
            t = start + (1.0 - start) * (k + rng.uniform(0.15, 0.85)) / count
            p, pd, pr = branch.sample(t)
            u = (t - start) / max(1.0 - start, 1e-6)
            lo, hi = style.angle[level]
            angle = rng.uniform(lo, hi) * (1.0 - 0.35 * u)
            az += math.radians(137.5) + rng.uniform(-0.3, 0.3)
            cd = rotate_away(pd, angle, az)
            if level == 0:
                shape = crown_shape(style.crown, u)
            else:
                shape = (1.0 - 0.75 * u) * rng.uniform(0.75, 1.15)
            clen = length * style.length_ratio[level] * shape
            if clen < 0.08:
                continue
            crad = max(pr * style.radius_ratio[level] * (0.8 + 0.3 * shape), style.min_radius[level + 1])
            child = grow(rng, style, p - pd * pr * 0.3, cd, clen, crad, level + 1)
            branch.children.append(child)
    return branch


def crown_shape(kind, u):
    if kind == "ellipse":
        return 0.35 + 0.75 * math.sin(math.pi * (0.2 + 0.8 * u)) * (1.0 - 0.25 * u)
    if kind == "cone":
        return 1.05 - 0.75 * u
    if kind == "vase":
        return 0.6 + 0.5 * u * (1.2 - u)
    return 1.0


def mesh_skeleton(builder, root, bark, max_level, sides, crown_centre, crown_radius, tile=0.3):
    """Tubes for every branch up to max_level. Vertex colour: r snow allowance (outer crown more), g dirt near
    the ground, b openness (cavity)."""
    def colour_for(level):
        def fn(co, d, t):
            outer = min(1.0, (Vector((co.x, co.y, co.z)) - crown_centre).length / max(crown_radius, 0.1))
            snow = 0.35 + 0.65 * outer if level > 0 else 0.3
            dirt = max(0.0, 1.0 - co.z / 0.9) * 0.7
            open_ = 0.55 + 0.45 * outer if level > 0 else 0.75 + 0.2 * min(co.z / 3.0, 1.0)
            return (snow, dirt, open_, 1.0)
        return fn
    for b in root.walk():
        if b.level > max_level:
            continue
        common.tube(builder, b.points, b.radii, bark, sides[b.level], uv_scale=1.0 / tile,
                    colour_fn=colour_for(b.level), cap_end=(b.level >= 1))


def twig_cards(builder, rng, root, card_mat, levels, per_metre, size, crown_centre, crown_radius, min_t=0.25,
               flat=0.75):
    """Twig cards along the branches of the given levels. Each card's +V runs out along the branch, its face
    mostly up (flat = 1 lies flat), and samples one of the 4 sprays in the 2 x 2 atlas."""
    count = 0
    for b in root.walk():
        if b.level not in levels:
            continue
        n = max(1, int(round(b.length() * per_metre * rng.uniform(0.7, 1.3))))
        for _ in range(n):
            t = rng.uniform(min_t, 1.0)
            p, d, r = b.sample(t)
            length = rng.uniform(size[0], size[1]) * (1.0 - 0.3 * t)
            width = length * rng.uniform(0.75, 0.95)
            # Out along the branch, bent a little toward horizontal and outward from the trunk.
            out = Vector((p.x - crown_centre.x, p.y - crown_centre.y, 0.0))
            out = out.normalized() if out.length > 1e-3 else perpendicular(d)
            v_axis = (d * 0.65 + out * 0.35 + Vector((0, 0, rng.uniform(-0.15, 0.25)))).normalized()
            u_axis = v_axis.cross(UP)
            if u_axis.length < 1e-3:
                u_axis = perpendicular(v_axis)
            u_axis.normalize()
            roll = rng.uniform(-1.0, 1.0) * (1.0 - flat) * math.pi
            u_axis = Matrix.Rotation(roll, 3, v_axis) @ u_axis
            normal = u_axis.cross(v_axis).normalized()
            if normal.z < 0:
                u_axis = -u_axis
                normal = -normal
            quad = rng.randrange(4)
            u0, v0 = (quad % 2) * 0.5, (quad // 2) * 0.5
            base = p - v_axis * 0.02
            corners = [base - u_axis * width / 2, base + u_axis * width / 2,
                       base + u_axis * width / 2 + v_axis * length, base - u_axis * width / 2 + v_axis * length]
            uvs = [(u0 + 0.004, v0 + 0.004), (u0 + 0.496, v0 + 0.004), (u0 + 0.496, v0 + 0.496), (u0 + 0.004, v0 + 0.496)]
            outer = min(1.0, (p - crown_centre).length / max(crown_radius, 0.1))
            colour = (0.0, 0.0, 0.6 + 0.4 * outer, 1.0)
            # Normals lean outward from the crown centre, so cards shade like a rounded mass, not flat sheets.
            bend = (p - crown_centre).normalized() if (p - crown_centre).length > 1e-3 else normal
            n_shade = (normal * 0.6 + bend * 0.4).normalized()
            ids = [builder.vertex(c, n_shade, uv, colour) for c, uv in zip(corners, uvs)]
            builder.face(ids, card_mat)
            count += 1
    return count
