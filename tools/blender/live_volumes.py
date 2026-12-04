"""Big explosions for the live battle: a fireball that boils up inside black smoke, rolls over into a cap and hangs
for fourteen seconds. Three different ones from three seeds. Runs inside Blender (its numpy), no graphics card:

    E:\\Blender\\4.2\\blender.exe -b --factory-startup --python-exit-code 1 --python tools/blender/live_volumes.py -- <1|2|3> [--out PATH]

Writes assets/volumes/burst_<n>.wlvol (about 250 MB, not in git, 5 to 15 minutes each; run all three at once).
Built from the same lumps as procedural_volume.py. New here:
- frames are not evenly spaced: 40 a second in the flash, one every 0.4 s at the end (frame_time; LiveVolumes.FrameAt in
  the game is its inverse), so fourteen seconds cost no more than four did;
- the cap is a smoke ring that turns over itself, and the fire stays longest on its inner side, so it glows through the gaps;
- no thrown earth: the particles do that far sharper than voxels can.
"""
import math
import os
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import export_wlvol  # noqa: E402
from procedural_volume import Billow, Grid, T_MAX, ease, make_noise, script_args, unit  # noqa: E402

PROJECT = os.path.abspath(os.path.join(HERE, "..", ".."))
WORK = r"E:\Dirtside-data\volumes"
DIMS, VOXEL, FRAMES = (96, 144, 96), 0.205, 96


def frame_time(f):
    """Seconds after the burst of frame f (keep LiveVolumes.FrameAt in step)."""
    return (f + 0.6) / 40.0 + 11.6 * (f / 95.0) ** 3


class Lump:
    """A lump of the rolling cap or the stem, placed by a function of time."""

    def __init__(self, rng, place, r0, r1, grow, heat, cool, dens, kids, rough, t0=0.0, late=1.0):
        self.place, self.r0, self.r1, self.grow, self.heat, self.cool = place, r0, r1, grow, heat, cool
        self.dens, self.rough, self.t0, self.late = dens, rough, t0, late
        self.seed = tuple(rng.uniform(0, 64, 3))
        self.axis = unit(rng.uniform(0, 6.28), rng.uniform(-0.5, 0.5))
        self.roll = rng.uniform(0.5, 1.3) * rng.choice([-1, 1])
        self.kids = []
        for _ in range(kids):
            o = rng.normal(size=3)
            o /= np.linalg.norm(o)
            self.kids.append((o, rng.uniform(0.38, 0.68), rng.uniform(0.8, 1.05), tuple(rng.uniform(0, 64, 3))))

    def draw(self, g, t, fade, erode):
        tau = t - self.t0
        if tau <= 0:
            return
        c, inner = self.place(t)
        r = (self.r0 + (self.r1 - self.r0) * (1 - math.exp(-tau / 0.5)) + self.grow * tau) * (0.4 + 0.6 * ease(0.0, 0.08, tau))
        c = np.array(c, float)
        c[1] = max(c[1], r * 0.5)
        temp = self.heat * math.exp(-tau / self.cool) * (0.45 + 0.55 * inner) if self.heat else 0.0
        hot = min(temp / T_MAX, 1.0)
        dens = self.dens * (1 - 0.5 * hot) * (1 - fade * self.late)
        g.splat(c, r, dens, temp, self.seed, rough=self.rough, erode=erode * self.late, edge=0.13)
        ang = self.roll * (1 - math.exp(-tau / 2.5)) * 2.5
        ca, sa, ax = math.cos(ang), math.sin(ang), self.axis
        for o, kr, kd, seed in self.kids:
            v = o * ca + np.cross(ax, o) * sa + ax * np.dot(ax, o) * (1 - ca)
            kc = c + v * r * kd
            kc[1] = max(kc[1], r * kr * 0.5)
            g.splat(kc, r * kr, dens, temp * 0.9, seed, rough=self.rough, erode=erode * self.late, edge=0.15)


def build(seed, height, ring, lean, cap_lumps):
    rng = np.random.default_rng(seed)
    lumps, low = [], []
    lx, lz = math.cos(lean), math.sin(lean)

    def centre(t):
        """Middle of the rising cap: fast at first, then slower and slower."""
        y = 1.6 + height * (1 - math.exp(-t / 1.9)) + 0.22 * t
        s = 0.07 * (y - 1.6)
        return np.array([lx * s, y, lz * s])

    def ring_place(az, tube, th0, wob, vshift):
        def f(t):
            big = ring * (0.25 + 0.75 * (1 - math.exp(-t / 1.3))) + 0.07 * t
            a = tube * (0.5 + 0.5 * (1 - math.exp(-t / 1.0))) + 0.03 * t
            th = th0 - 3.4 * (1 - math.exp(-t / 2.0)) - 0.08 * t    # up through the middle, out over the top, down outside
            rad = big + math.cos(th) * a
            c = centre(t)
            return ((c[0] + math.cos(az) * rad * wob, c[1] + vshift * min(t, 2.0) + math.sin(th) * a, c[2] + math.sin(az) * rad * wob),
                    0.5 - 0.5 * math.cos(th))
        return f

    # The first flash: hot lumps thrown out all round, gone to soot within a second.
    for _ in range(18):
        d = unit(rng.uniform(0, 2 * math.pi), math.radians(rng.uniform(5, 85)))
        low.append(Billow(rng, t0=rng.uniform(0, 0.03), start=d * rng.uniform(0.2, 0.7) + [0, 0.6, 0], direction=d, v0=rng.uniform(18, 30),
                          drag=4.2, rise=rng.uniform(0.15, 0.6), r0=rng.uniform(0.7, 1.0), r1=rng.uniform(1.6, 2.4), grow=0.1,
                          heat=T_MAX * rng.uniform(0.8, 1.0), cool=rng.uniform(0.5, 1.1), dens=1.2, children=rng.integers(3, 5),
                          rough=0.55, reach=rng.uniform(2.6, 5.4), roll=rng.uniform(0.6, 1.4)))
    # The cap: a ring of lumps turning over itself; a good half still burn when they reach the top.
    for i in range(cap_lumps):
        az = 2 * math.pi * (i + rng.uniform(-0.4, 0.4)) / cap_lumps * 3.0
        burns = rng.random() < 0.6
        lumps.append(Lump(rng, ring_place(az, rng.uniform(0.9, 2.1), rng.uniform(0, 6.28), rng.uniform(0.75, 1.15), rng.uniform(-0.5, 0.7)),
                          rng.uniform(0.7, 1.0), rng.uniform(1.2, 2.1), rng.uniform(0.09, 0.16),
                          T_MAX * rng.uniform(0.85, 1.0) if burns else 0.0, rng.uniform(1.2, 2.8), 1.45 if burns else 1.15, int(rng.integers(3, 6)),
                          rng.uniform(0.48, 0.62), t0=rng.uniform(0.0, 0.25) if burns else rng.uniform(0.08, 0.5)))
    # The stem, dragged up behind the cap.
    for i in range(34):
        f = (i + rng.uniform(0, 1)) / 34
        ox, oz = rng.normal() * 0.8, rng.normal() * 0.8

        def stem(t, f=f, ox=ox, oz=oz):
            c = centre(t)
            y = 0.8 + (c[1] - 1.6) * f ** 1.3
            w = 1.0 + 0.10 * t + 0.5 * abs(2 * f - 1)
            return (c[0] * f + ox * w, y, c[2] * f + oz * w), 0.7
        lumps.append(Lump(rng, stem, 0.7, rng.uniform(1.1, 1.8), rng.uniform(0.07, 0.13), T_MAX * rng.uniform(0.6, 0.95) if rng.random() < 0.5 else 0.0,
                          rng.uniform(0.6, 1.6), 1.2, int(rng.integers(2, 5)), rng.uniform(0.5, 0.62), t0=0.1 + 0.5 * f, late=1.1))
    # Earth and dust thrown low all round: sinks and thins first.
    for _ in range(30):
        d = unit(rng.uniform(0, 2 * math.pi), math.radians(rng.uniform(2, 34)))
        low.append(Billow(rng, t0=rng.uniform(0.04, 0.3), start=d * rng.uniform(0.5, 1.4) + [0, 0.3, 0], direction=d, v0=rng.uniform(9, 19),
                          drag=rng.uniform(2.4, 3.4), rise=rng.uniform(0.05, 0.35), r0=rng.uniform(0.4, 0.7), r1=rng.uniform(0.8, 1.6),
                          grow=rng.uniform(0.05, 0.1), heat=0.0, cool=1.0, dens=1.1, children=rng.integers(3, 6), rough=rng.uniform(0.5, 0.62),
                          reach=rng.uniform(3.2, 6.0), roll=rng.uniform(0.3, 0.8)))
    base = [(rng.uniform(0, 6.28), rng.uniform(0.8, 3.4), tuple(rng.uniform(0, 64, 3)), rng.uniform(0.7, 1.4)) for _ in range(14)]

    def frame(g, t):
        hot = math.exp(-t / 0.75)
        if hot > 0.03:
            spread = 1 - math.exp(-t / 0.12)
            for az, dist, seed, rr in base:
                dd = dist * (0.3 + 0.7 * spread)
                g.splat((math.cos(az) * dd, 0.7, math.sin(az) * dd), rr * (0.5 + 0.5 * spread), 0.7 * (1 - ease(0.6, 1.5, t)), T_MAX * hot,
                        seed, rough=0.62, freq=9.0, sy=0.75)
        for b in low:
            b.draw(g, t, 0.7 * ease(4.0, 12.0, t), 0.3 * ease(3.0, 12.0, t))
        for b in lumps:
            b.draw(g, t, 0.45 * ease(6.0, 14.0, t), 0.3 * ease(4.0, 14.0, t))

    return frame


KINDS = {"1": dict(seed=101, height=8.6, ring=2.6, lean=0.6, cap_lumps=48),
         "2": dict(seed=202, height=6.4, ring=3.0, lean=2.9, cap_lumps=52),
         "3": dict(seed=303, height=11.0, ring=2.1, lean=4.4, cap_lumps=44)}


def main():
    args = script_args()
    n = args[0]
    out = args[args.index("--out") + 1] if "--out" in args else os.path.join(PROJECT, "assets", "volumes", f"burst_{n}.wlvol")
    root = os.path.join(WORK, f"burst_{n}")
    os.makedirs(root, exist_ok=True)
    export_wlvol.remove_stale(out, root)
    g = Grid(DIMS, VOXEL, make_noise(64, 4, seed=KINDS[n]["seed"]))
    frame = build(**KINDS[n])
    dens, temp, t0 = [], [], time.time()
    for f in range(FRAMES):
        g.clear()
        frame(g, frame_time(f))
        d, k = g.result()
        dens.append(d)
        temp.append(k)
        if f % 8 == 0:
            print(f"[burst {n}] frame {f} t={frame_time(f):.2f} max T {k.max():.0f} ({time.time() - t0:.0f} s)", flush=True)
    export_wlvol.write_checked(out, root, dens, temp, 40.0, VOXEL, T_MAX, density_max=1.25, extra=dict(source="live_volumes.py", kind=n))


if __name__ == "__main__":
    main()
