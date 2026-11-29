"""Procedural 3D explosion and smoke volumes for Winter Line (task 7 rework). Runs inside Blender (bundled numpy):

    blender -b --factory-startup --python tools/blender/procedural_volume.py -- <blast|smoke> [--frames N] [--out PATH]

Why procedural: the Mantaflow bakes (bake_blast.py, kept as the simulation route) gave soft, uniform smoke and thin
stick-like dirt trails. The reference blasts are dense, hard-edged, lumpy clusters with thick dirt sprays and a hot
base showing through gaps, so this builds them directly as true 3D, time-varying fields:

- Billows: spheres that launch outward with drag, then rise with buoyancy and roll; each carries child lumps on its
  surface and its outline is eroded by "billow" noise sampled in the billow's own coordinates (scaled by its radius),
  which gives self-similar cauliflower lumps with creases. Edges are a narrow smoothstep: hard, opaque silhouettes.
- Fire: early billows and a flattened ground layer start hot (up to 4500 K) and cool exponentially; while hot they are
  thinner, then turn into dense dark smoke. Temperature is weighted by the hot material's share of the density, so cold
  smoke in front of fire cools those voxels and the hot base shows through the gaps between dark lumps.
- Dirt jets: each jet is ~24 clumps thrown along one direction with a spread of speeds (fast tip, slow base), with drag
  and gravity. Early on the clumps overlap into a thick tapered spike; as the speeds separate them it breaks into clumps
  that grow, puff out, fall and fade.
The result goes through export_wlvol.write_checked (same .wlvol format, same empty/clipping gate, check.png, stats).

Coordinates: game axes (X, Y up, Z), metres, arrays indexed [Z, Y, X]; the box's bottom face is the ground and the
pivot (blast origin) is the centre of that face.
"""
import math
import os
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import export_wlvol  # noqa: E402

PROJECT = os.path.abspath(os.path.join(HERE, "..", ".."))
VOLUMES = r"E:\WinterLine-data\volumes"
T_MAX = 4500.0  # kelvin at byte 255 (white-yellow; ~2000 K reads orange, ~1000 K dull red)

PRESETS = {
    "blast": dict(dims=(96, 128, 96), voxel=0.1875, frames=90, fps=24, out="blast_ground", seed=7),
    "smoke": dict(dims=(96, 64, 96), voxel=20.0 / 96.0, frames=90, fps=24, out="smoke_white", seed=23),
}


def script_args():
    argv = sys.argv
    return argv[argv.index("--") + 1:] if "--" in argv else []


# ----------------------------------------------------------------------------------------------------- noise
def make_noise(size=64, octaves=4, seed=0):
    """Tileable 3D 'billow' noise (sum of |2*value_noise-1| octaves), values roughly 0..1, mean ~0.5."""
    rng = np.random.default_rng(seed)
    total = np.zeros((size, size, size), np.float32)
    amp, norm = 1.0, 0.0
    for o in range(octaves):
        cells = 4 * 2 ** o
        lat = rng.random((cells, cells, cells)).astype(np.float32)
        c = np.arange(size) * cells / size
        i0 = np.floor(c).astype(np.int64)
        f = (c - i0).astype(np.float32)
        f = f * f * (3 - 2 * f)
        i1 = (i0 + 1) % cells
        a = lat[i0] * (1 - f)[:, None, None] + lat[i1] * f[:, None, None]
        a = a[:, i0] * (1 - f)[None, :, None] + a[:, i1] * f[None, :, None]
        a = a[:, :, i0] * (1 - f)[None, None, :] + a[:, :, i1] * f[None, None, :]
        total += amp * np.abs(2 * a - 1)
        norm += amp
        amp *= 0.5
    total /= norm
    total = (total - total.min()) / (total.max() - total.min())
    return total


def sample(tex, x, y, z):
    """Trilinear, wrapping lookup; x, y, z broadcastable arrays in texels."""
    s = tex.shape[0]
    x0 = np.floor(x)
    y0 = np.floor(y)
    z0 = np.floor(z)
    fx, fy, fz = (x - x0).astype(np.float32), (y - y0).astype(np.float32), (z - z0).astype(np.float32)
    x0 = x0.astype(np.int64) % s
    y0 = y0.astype(np.int64) % s
    z0 = z0.astype(np.int64) % s
    x1, y1, z1 = (x0 + 1) % s, (y0 + 1) % s, (z0 + 1) % s
    c00 = tex[z0, y0, x0] * (1 - fx) + tex[z0, y0, x1] * fx
    c01 = tex[z0, y1, x0] * (1 - fx) + tex[z0, y1, x1] * fx
    c10 = tex[z1, y0, x0] * (1 - fx) + tex[z1, y0, x1] * fx
    c11 = tex[z1, y1, x0] * (1 - fx) + tex[z1, y1, x1] * fx
    return (c00 * (1 - fy) + c01 * fy) * (1 - fz) + (c10 * (1 - fy) + c11 * fy) * fz


def smooth(x):
    x = np.clip(x, 0.0, 1.0)
    return x * x * (3 - 2 * x)


def ease(a, b, x):
    return float(smooth((x - a) / (b - a)))


# ----------------------------------------------------------------------------------------------------- grid
class Grid:
    def __init__(self, dims, voxel, noise):
        self.nx, self.ny, self.nz = dims
        self.v = voxel
        self.half_x = self.nx * voxel / 2
        self.half_z = self.nz * voxel / 2
        self.noise = noise
        self.D = np.zeros((self.nz, self.ny, self.nx), np.float32)    # density (max of elements)
        self.H = np.zeros_like(self.D)                                  # max of temperature * element density

    def clear(self):
        self.D.fill(0.0)
        self.H.fill(0.0)

    def splat(self, c, r, dens, temp=0.0, seed=(0.0, 0.0, 0.0), rough=0.5, edge=0.16, freq=11.0, sy=1.0,
              erode=0.0, detail=0.14):
        """One lumpy sphere at c (metres, game axes) with radius r. Its surface is pushed in and out by billow noise
        sampled in its own frame (so lumps scale with it and travel with it). sy flattens it vertically.
        erode > 0 eats it away from the creases inward (used to thin and break things up at the end)."""
        if r <= 0.02 or dens <= 1e-3:
            return
        v = self.v
        ext = r * (1 + rough) + v
        cx, cy, cz = c
        i0 = max(0, int((cx - ext + self.half_x) / v))
        i1 = min(self.nx, int((cx + ext + self.half_x) / v) + 2)
        j0 = max(0, int((cy - ext * sy) / v))
        j1 = min(self.ny, int((cy + ext * sy) / v) + 2)
        k0 = max(0, int((cz - ext + self.half_z) / v))
        k1 = min(self.nz, int((cz + ext + self.half_z) / v) + 2)
        if i0 >= i1 or j0 >= j1 or k0 >= k1:
            return
        xs = ((np.arange(i0, i1) + 0.5) * v - self.half_x - cx)[None, None, :].astype(np.float32)
        ys = ((np.arange(j0, j1) + 0.5) * v - cy)[None, :, None].astype(np.float32) / sy
        zs = ((np.arange(k0, k1) + 0.5) * v - self.half_z - cz)[:, None, None].astype(np.float32)
        q = np.sqrt(xs * xs + ys * ys + zs * zs) / r
        k = freq / 1.0
        n = sample(self.noise, xs / r * k + seed[0], ys / r * k + seed[1], zs / r * k + seed[2])
        # Small lumps on the big ones: the same noise at ~3x the frequency, cut into the surface.
        k2 = k * 3.1
        n2 = sample(self.noise, xs / r * k2 + seed[2], ys / r * k2 + seed[0], zs / r * k2 + seed[1])
        s = 1.0 - q / (1.0 + rough * (2.0 * n - 1.0)) - detail * (1.0 - n2) - erode * (1.0 - n)
        d = dens * smooth(s / edge)
        sl = (slice(k0, k1), slice(j0, j1), slice(i0, i1))
        np.maximum(self.D[sl], d, out=self.D[sl])
        if temp > 0:
            h = d * temp * (0.6 + 0.4 * n)  # hotter at the lump peaks, cooler in the creases
            np.maximum(self.H[sl], h, out=self.H[sl])

    def result(self):
        """Density, and temperature = hot material's share: cold smoke over a hot voxel cools it."""
        t = self.H / np.maximum(self.D, 1e-4)
        t[self.D < 1e-3] = 0.0
        t[t < 700.0] = 0.0  # below ~700 K nothing visibly glows; byte 0 must mean no emission
        return self.D.copy(), np.clip(t, 0.0, T_MAX)


# ----------------------------------------------------------------------------------------------------- elements
def unit(az, el):
    return np.array([math.cos(el) * math.cos(az), math.sin(el), math.cos(el) * math.sin(az)])


def perpendicular(d):
    a = np.cross(d, [0.0, 1.0, 0.0])
    if np.linalg.norm(a) < 1e-3:
        a = np.array([1.0, 0.0, 0.0])
    return a / np.linalg.norm(a)


def rotate(v, axis, ang):
    """Rodrigues rotation."""
    return v * math.cos(ang) + np.cross(axis, v) * math.sin(ang) + axis * np.dot(axis, v) * (1 - math.cos(ang))


class Billow:
    """A rising, rolling lump of smoke (with child lumps) that may start as fire."""

    def __init__(self, rng, *, t0, start, direction, v0, drag, rise, r0, r1, grow, heat, cool, dens, children,
                 rough, reach, roll):
        self.t0, self.start, self.dir = t0, np.asarray(start, float), np.asarray(direction, float)
        self.v0, self.k, self.rise, self.r0, self.r1, self.grow = v0, drag, rise, r0, r1, grow
        self.heat, self.cool, self.dens, self.rough, self.reach = heat, cool, dens, rough, reach
        self.seed = tuple(rng.uniform(0, 64, 3))
        self.axis = perpendicular(self.dir)
        self.roll = roll
        self.kids = []
        for _ in range(children):
            off = rng.normal(size=3)
            off[1] = abs(off[1]) * 0.8 + 0.1  # mostly on the upper and outer side
            off /= np.linalg.norm(off)
            self.kids.append((off, rng.uniform(0.45, 0.7), rng.uniform(0.75, 1.0), tuple(rng.uniform(0, 64, 3))))

    def state(self, t):
        tau = t - self.t0
        if tau <= 0:
            return None
        # Soft approach to this billow's own reach. (A hard min() with one reach per class stopped every low billow
        # at the same radius: a ring with flat vertical sides that cast ruler-straight shadows under a low sun.)
        free = self.v0 / self.k * (1 - math.exp(-self.k * tau))
        travel = self.reach * math.tanh(free / self.reach)
        tr = 0.6
        lift = self.rise * (tau - tr * (1 - math.exp(-tau / tr)))
        r = self.r0 + (self.r1 - self.r0) * (1 - math.exp(-tau / 0.45)) + self.grow * tau
        c = self.start + self.dir * travel + np.array([0.0, lift, 0.0])
        c[1] = max(c[1], r * 0.55)  # sits on the ground, never below it
        temp = self.heat * math.exp(-tau / self.cool) if self.heat else 0.0
        return tau, c, r, temp

    def draw(self, g, t, fade=0.0, erode=0.0):
        st = self.state(t)
        if st is None:
            return
        tau, c, r, temp = st
        # Hot gas is thinner; as it cools it becomes dense soot.
        hot = temp / self.heat if self.heat else 0.0
        dens = self.dens * (1.0 - 0.55 * hot) * (1.0 - fade)
        grow_in = ease(0.0, 0.08, tau)  # appears over ~2 frames instead of popping in
        r *= 0.4 + 0.6 * grow_in
        g.splat(c, r, dens, temp, self.seed, rough=self.rough, erode=erode)
        ang = self.roll * tau
        for off, kr, kd, kseed in self.kids:
            o = rotate(off, self.axis, ang)
            kc = c + o * r * kd
            kc[1] = max(kc[1], r * kr * 0.5)
            g.splat(kc, r * kr, dens, temp, kseed, rough=self.rough, erode=erode)


class Jet:
    """A thick dirt spray: clumps along one direction with a spread of speeds, drag and gravity."""

    def __init__(self, rng, *, direction, speed, clumps, drag, size, t0=0.0):
        self.dir = np.asarray(direction, float)
        self.t0, self.k = t0, drag
        side = perpendicular(self.dir)
        up2 = np.cross(self.dir, side)
        self.parts = []
        for j in range(clumps):
            f = 0.05 + 0.95 * ((j + rng.uniform(0, 1)) / clumps) ** 0.8  # speed fraction: slow base .. fast tip
            # (Round 2/3 tried tapered, ragged sprays with strays: they read as a scatter of rocks, not rays, so
            # the round 1 profile is kept: a continuous spike, thicker towards the fast end.)
            jitter = (side * rng.normal() + up2 * rng.normal()) * 0.06 * (1.2 - f)
            vel = (self.dir + jitter) * speed * f
            rad = size * (0.35 + 0.65 * f) * rng.uniform(0.8, 1.2)
            self.parts.append((vel, rad, f, tuple(rng.uniform(0, 64, 3))))

    def draw(self, g, t, fade_start, fade_len):
        tau = t - self.t0
        if tau <= 0:
            return
        k = self.k
        e = 1 - math.exp(-k * tau)
        grav = 9.81 * (tau / k - e / (k * k))
        for vel, rad, f, seed in self.parts:
            p = vel * e / k + np.array([0.0, 0.25 - grav, 0.0])
            r = rad * (0.45 + 0.55 * ease(0.0, 0.12, tau)) * (1 + 0.8 * tau)  # thickens and puffs out
            landed = p[1] < r * 0.4
            if landed:
                p[1] = r * 0.4
            fade = ease(fade_start, fade_start + fade_len, tau) + (0.5 if landed else 0.0)
            dens = 1.3 * max(0.0, 1.0 - fade)
            temp = 2800.0 * math.exp(-tau / 0.09) * (1.2 - f)  # the base of a spray is lit by the flash
            g.splat(p, r, dens, temp, seed, rough=0.25 + 0.25 * ease(0.2, 1.2, tau), edge=0.22, freq=6.0,
                    erode=0.6 * fade, detail=0.08)


# ----------------------------------------------------------------------------------------------------- scenes
def build_blast(rng):
    billows = []
    # Fireball: inner billows, very hot, launched first.
    for i in range(14):
        az = rng.uniform(0, 2 * math.pi)
        el = math.radians(rng.uniform(10, 80))
        d = unit(az, el)
        billows.append(Billow(rng, t0=rng.uniform(0.0, 0.05), start=d * rng.uniform(0.2, 0.8) + [0, 0.6, 0],
                              direction=d, v0=rng.uniform(10, 16), drag=3.2, rise=rng.uniform(1.8, 3.2),
                              r0=rng.uniform(0.8, 1.1), r1=rng.uniform(1.9, 2.6), grow=0.12,
                              heat=T_MAX * rng.uniform(0.9, 1.0), cool=rng.uniform(0.5, 0.8), dens=1.1,
                              children=rng.integers(3, 6), rough=0.5, reach=5.2, roll=rng.uniform(0.6, 1.4)))
    # Smoke billows: dirt-laden, thrown out and up, some warm at first.
    for i in range(56):
        az = rng.uniform(0, 2 * math.pi)
        el = math.radians(90 * rng.uniform(0.05, 0.95) ** 1.1)
        d = unit(az, el)
        low = el < math.radians(30)
        billows.append(Billow(rng, t0=rng.uniform(0.15, 0.5), start=d * rng.uniform(0.5, 1.5) + [0, 0.4, 0],
                              direction=d, v0=rng.uniform(7, 15), drag=rng.uniform(2.2, 3.0),
                              rise=rng.uniform(0.3, 0.9) if low else rng.uniform(1.2, 3.4),
                              r0=rng.uniform(0.5, 1.0), r1=rng.uniform(1.2, 2.4) if low else rng.uniform(1.3, 3.0),
                              grow=rng.uniform(0.1, 0.25),
                              heat=T_MAX * rng.uniform(0.55, 0.8) if rng.random() < 0.35 else 0.0,
                              cool=rng.uniform(0.2, 0.35), dens=1.2, children=rng.integers(3, 7),
                              rough=rng.uniform(0.45, 0.6), reach=5.6 if low else 4.6,
                              roll=rng.uniform(0.4, 1.2) * (1 if rng.random() < 0.5 else -1)))
    # Every billow gets its own reach (from a separate generator, so the rest of the blast keeps its random draws).
    reach_rng = np.random.default_rng(9173)
    for b in billows:
        b.reach *= reach_rng.uniform(0.6, 1.05)
    jets = []
    n_jets = 18
    for i in range(n_jets):
        az = 2 * math.pi * (i + rng.uniform(-0.3, 0.3)) / n_jets
        el = math.radians(rng.uniform(35, 86))
        speed = rng.uniform(40, 55)
        drag = max(3.0, speed * math.cos(el) / 6.0)  # horizontal reach v*cos(el)/drag stays within ~6 m
        jets.append(Jet(rng, direction=unit(az, el), speed=speed, clumps=40, drag=drag,
                        size=rng.uniform(0.3, 0.42), t0=rng.uniform(0.0, 0.04)))
    base_seed = tuple(rng.uniform(0, 64, 3))
    base_lumps = [(rng.uniform(0, 2 * math.pi), rng.uniform(1.0, 3.6), tuple(rng.uniform(0, 64, 3)),
                   rng.uniform(0.8, 1.5)) for _ in range(12)]

    def frame(g, t):
        # Hot ground layer: a flattened white-yellow base that spreads and cools within ~1.3 s.
        # Hot base: lumpy fire close to the ground that spreads out ~4 m and cools within ~1.2 s (shows through the
        # gaps between the dark lumps above it).
        base_t = math.exp(-t / 0.5)
        if base_t > 0.03:
            spread = 1 - math.exp(-t / 0.2)
            dens = 0.6 * (1 - ease(0.5, 1.3, t))
            g.splat((0.0, 0.9, 0.0), 1.6 + 1.0 * spread, dens, T_MAX * base_t, base_seed, rough=0.6, freq=9.0, sy=0.8)
            for az, dist, seed, rr in base_lumps:
                c = (math.cos(az) * dist * (0.35 + 0.65 * spread), 0.7, math.sin(az) * dist * (0.35 + 0.65 * spread))
                g.splat(c, rr * (0.6 + 0.4 * spread), dens, T_MAX * base_t, seed, rough=0.6, freq=9.0, sy=0.75)
        fade = 0.35 * ease(2.6, 3.75, t)
        erode = 0.35 * ease(2.2, 3.75, t)
        for b in billows:
            b.draw(g, t, fade, erode)
        for j in jets:
            j.draw(g, t, fade_start=1.0, fade_len=1.6)

    return frame


def build_smoke(rng):
    billows = []
    for i in range(48):
        az = rng.uniform(0, 2 * math.pi)
        rr = 2.6 * math.sqrt(rng.uniform(0, 1))
        start = np.array([math.cos(az) * rr, 0.6, math.sin(az) * rr])
        out = rng.uniform(0.3, 1.0)
        d = np.array([math.cos(az) * out, rng.uniform(0.1, 0.4), math.sin(az) * out])
        d /= np.linalg.norm(d)
        t0 = 0.0 if i < 3 else 2.1 * rng.uniform(0, 1) ** 1.3  # a first puff from frame 0
        billows.append(Billow(rng, t0=t0, start=start, direction=d,
                              v0=rng.uniform(1.5, 3.5), drag=1.2, rise=rng.uniform(0.35, 1.1),
                              r0=rng.uniform(0.6, 0.9), r1=rng.uniform(1.5, 2.3), grow=rng.uniform(0.12, 0.25),
                              heat=0.0, cool=1.0, dens=1.2, children=rng.integers(4, 7),
                              rough=rng.uniform(0.38, 0.48), reach=3.2, roll=rng.uniform(0.3, 0.8)))
    reach_rng = np.random.default_rng(9174)  # own reach per billow, as in build_blast
    for b in billows:
        b.reach *= reach_rng.uniform(0.65, 1.1)

    def frame(g, t):
        fade = 0.25 * ease(3.0, 3.75, t)
        erode = 0.2 * ease(2.9, 3.75, t)
        for b in billows:
            b.draw(g, t, fade, erode)

    return frame


def generate(preset, frames=None):
    p = PRESETS[preset]
    rng = np.random.default_rng(p["seed"])
    noise = make_noise(64, 4, seed=p["seed"])
    g = Grid(p["dims"], p["voxel"], noise)
    frame = {"blast": build_blast, "smoke": build_smoke}[preset](rng)
    n = frames or p["frames"]
    dens, temp = [], []
    t_all = time.time()
    for f in range(n):
        t = (f + 1) / p["fps"]
        g.clear()
        frame(g, t)
        d, k = g.result()
        dens.append(d)
        temp.append(k)
        if f % 10 == 0:
            print(f"[proc] {preset} frame {f} t={t:.2f}s max density {d.max():.2f} max T {k.max():.0f} "
                  f"({time.time() - t_all:.0f} s so far)", flush=True)
    print(f"[proc] {preset}: {n} frames in {time.time() - t_all:.0f} s", flush=True)
    return dens, temp


def main():
    args = script_args()
    preset = args[0]
    p = PRESETS[preset]
    frames = int(args[args.index("--frames") + 1]) if "--frames" in args else None
    out = args[args.index("--out") + 1] if "--out" in args else os.path.join(PROJECT, "assets", "volumes", p["out"] + ".wlvol")
    root = os.path.join(VOLUMES, preset)
    os.makedirs(root, exist_ok=True)
    export_wlvol.remove_stale(out, root)
    dens, temp = generate(preset, frames)
    export_wlvol.write_checked(out, root, dens, temp, p["fps"], p["voxel"], T_MAX, density_max=1.25,
                               extra=dict(source="procedural_volume.py", preset=preset))


if __name__ == "__main__":
    main()
