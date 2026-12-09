"""v0.1.5 (v015-fp): the first-person hands' own skin sheet (plain Python: numpy and Pillow, a few seconds).

A hand's length from the eye his bare hands wore a corner of his body's sheet, stretched over them: one flat tone, no knuckle, crease or nail, so open
fingers read as sticks. This paints a sheet for them alone, laid out as fp_hands.sheet_place lays the hands on it: 4 x 2 tiles (wrist, the hand, thumb, index,
middle, ring, little), each tile "round" the limb across (the back of it, where the nail is, in the middle; the seam on the palm's side) and "along" it down
(from the knuckle to the tip; a finger bends a third and two thirds of the way). What makes skin read close up: the back sun-darkened and the palm paler and
pinker, redder over the knuckles and at the finger ends, folds over every joint on the back and a crease under it, nails with a paler half-moon and a dirty
edge, grime in the folds (he is at war), pores. Diffuse.png (sRGB), arm.png (occlusion, roughness, metal), nor_gl.png (the folds' and nails' relief, in the
tangent frame fp_hands._tangents gives: green along the sheet's rows). Ours, made here; nothing of another game's.

    python tools/blender/humans/fp_skin.py [--out assets/textures/models/fp_hands/skin]
"""
import os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
COLS, ROWS, TW, TH = 4, 2, 256, 512  # fp_hands.SHEET; a tile is round x along
# Per tile: (round, along) in centimetres, for noise and folds of the same size everywhere; a finger's joints (share of along); its nail (from, to, half width round).
SIZE = {0: (15, 7), 1: (17, 9), 2: (6.4, 7), 3: (5.6, 9), 4: (5.9, 9.6), 5: (5.6, 9), 6: (4.9, 7.2)}
FINGERS = (2, 3, 4, 5, 6)
# v0.1.6 (fp, round 13): millimetres of relief a unit of the painted height. It was 0.1: a crease 0.06 mm deep and a nail 0.03 mm proud, so the normal map was flat
# (its spread 0.003) and the hands read in the game as flat pale skin. Skin is about this: a finger's crease 0.3 mm deep, a nail's edge 0.15 mm, pores a hundredth.
RELIEF = 0.5


def _hash(ix, iy, seed):
    h = (ix * 374761393 + iy * 668265263 + seed * 2147483647) & 0xFFFFFFFF; h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF; return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0


def noise(x, y, seed):
    """Smooth value noise, 0..1, one cell a unit."""
    ix, iy = np.floor(x).astype(np.int64), np.floor(y).astype(np.int64); fx, fy = x - ix, y - iy; fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b, c, d = _hash(ix, iy, seed), _hash(ix + 1, iy, seed), _hash(ix, iy + 1, seed), _hash(ix + 1, iy + 1, seed)
    return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy


def fbm(x, y, seed, octaves=4):
    s, amp, tot = 0.0, 1.0, 0.0
    for o in range(octaves):
        s = s + noise(x * 2 ** o, y * 2 ** o, seed + o * 17) * amp; tot += amp; amp *= 0.5
    return s / tot


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


def srgb(c):
    return (np.asarray(c, float) / 255.0) ** 2.2


def paint():
    W, H = COLS * TW, ROWS * TH; col = np.zeros((H, W, 3)); height = np.zeros((H, W)); rough = np.zeros((H, W)); occ = np.ones((H, W))
    py, px = np.mgrid[0:TH, 0:TW].astype(float)
    for tile, (cr, cl) in SIZE.items():
        u = ((px + 0.5) / TW - 0.03) / 0.94; v = ((py + 0.5) / TH - 0.03) / 0.94  # sheet_place's inverse: round, along
        x, y = u * cr, v * cl  # centimetres
        back = smooth(0.30, 0.12, np.abs(u - 0.5))  # 1 on the back of the limb, 0 on the palm's side
        seed = 101 * (tile + 1)
        mott = fbm(x * 0.9, y * 0.9, seed); blot = fbm(x * 2.6, y * 2.6, seed + 5); pores = noise(x * 60, y * 60, seed + 9) - 0.5
        # Base: the back tanned and darker, the palm paler and pinker; blotches of red and of yellow; pores.
        dorsal, palmar = srgb((162, 116, 92)), srgb((190, 144, 122))
        c = palmar[None, None] * (1 - back[..., None]) + dorsal[None, None] * back[..., None]
        c = c * (0.90 + 0.20 * mott[..., None]); red = srgb((178, 96, 82)); yel = srgb((176, 132, 88))
        c = c + (red - c) * (0.22 * smooth(0.45, 0.8, blot))[..., None] + (yel - c) * (0.15 * smooth(0.55, 0.85, 1 - blot))[..., None]
        h = 0.03 * pores + 0.05 * (mott - 0.5); r = 0.50 - 0.08 * (1 - back) + 0.06 * (blot - 0.5); o = np.ones_like(u)
        grime = smooth(0.60, 0.85, fbm(x * 1.7, y * 1.7, seed + 33)) * 0.35  # smudges of dirt
        if tile in FINGERS:
            joints = (1 / 3, 2 / 3)
            for k, jv in enumerate(joints):
                d = (v - jv) * cl  # cm from the joint along the finger
                # On the back: a knot of folds over the joint, redder; under it: one deep crease and a fainter second.
                wav = (noise(x * 1.4, np.full_like(x, k * 3.1), seed + 41 + k) - 0.5) * 0.12
                band = np.exp(-((d + wav) / (0.32 - 0.06 * k)) ** 2) * back
                folds = np.sin((d + wav) * 2 * np.pi / 0.085) * 0.5 + 0.5
                height -= 0
                h = h - band * (folds ** 3) * 0.35 + band * 0.25
                c = c + (srgb((170, 92, 80)) - c) * (band * 0.45)[..., None]; c = c * (1 - 0.30 * band * (folds ** 4))[..., None]; o = o * (1 - 0.25 * band * folds ** 4)
                crease = np.exp(-((d - 0.02) / 0.035) ** 2) * (1 - back) + 0.5 * np.exp(-((d + 0.12) / 0.03) ** 2) * (1 - back)
                h = h - crease * 0.6; c = c * (1 - 0.45 * crease)[..., None]; o = o * (1 - 0.5 * crease); grime = grime + crease * 0.5 + band * folds ** 4 * 0.4
            # The finger end, pinker, and the nail on its back.
            tip = smooth(0.70, 0.98, v); c = c + (srgb((206, 128, 110)) - c) * (0.35 * tip)[..., None]
            n0, n1, nw = 0.735, 0.975, 0.115 if tile != 2 else 0.135
            ru = (u - 0.5) / nw; rv = (v - n0) / (n1 - n0); inside = (np.abs(ru) < 1) & (rv > 0) & (rv < 1)
            shape = np.abs(ru) ** 2.4 + np.where(rv < 0.5, np.abs(rv - 0.5) * 2, 0) ** 2.2 + np.where(rv >= 0.5, np.abs(rv - 0.5) * 2, 0) ** 6  # round at the cuticle, square at the tip
            nail = smooth(1.0, 0.82, shape) * inside
            nailc = (c * 0.55 + srgb((200, 160, 150)) * 0.45) * (0.94 + 0.08 * noise(x * 30, y * 4, seed + 7))[..., None]
            moon = smooth(0.30, 0.16, rv) * smooth(0.9, 0.5, np.abs(ru)); nailc = nailc + (srgb((214, 190, 180)) - nailc) * (0.5 * moon)[..., None]
            free = smooth(0.80, 0.92, rv); nailc = nailc + (srgb((150, 130, 104)) - nailc) * (0.75 * free)[..., None]  # the free edge, grey with dirt
            c = c * (1 - nail[..., None]) + nailc * nail[..., None]
            ridge = (np.sin(ru * 22) * 0.5 + 0.5) * 0.04
            h = h + nail * (0.30 + ridge) - (1 - nail) * inside * 0.0; r = r * (1 - nail) + 0.30 * nail
            rim = np.abs(shape - 1.0); fold = np.exp(-(rim / 0.12) ** 2) * (rv < 0.9) * (rv > -0.1)  # the skin fold round it
            h = h - fold * 0.25; c = c * (1 - 0.35 * fold)[..., None]; o = o * (1 - 0.35 * fold); grime = grime + fold * 0.6
        elif tile == 1:
            # The hand: on its back faint tendons and a blue vein; across the palm three long lines.
            ten = np.exp(-((np.sin((u - 0.5) * 2 * np.pi * 4.2 + fbm(x, y, seed + 3) * 2.5)) / 0.35) ** 2) * back * smooth(0.05, 0.4, v)
            h = h + ten * 0.18; vein = np.exp(-((np.sin((u - 0.5) * 9 + y * 0.9 + fbm(x * 0.6, y * 0.6, seed + 8) * 4)) / 0.12) ** 2) * back * 0.35
            c = c + (srgb((132, 120, 132)) - c) * (vein * 0.45)[..., None]; h = h + vein * 0.12
            for k, (a0, a1) in enumerate(((0.25, 0.10), (0.55, -0.12), (0.75, 0.05))):
                line = np.exp(-(((v - a0 - a1 * (u - 0.85)) * cl + (noise(x * 0.8, np.full_like(x, k), seed + 61 + k) - 0.5) * 0.25) / 0.05) ** 2) * (1 - back)
                h = h - line * 0.5; c = c * (1 - 0.35 * line)[..., None]; o = o * (1 - 0.4 * line); grime = grime + line * 0.4
        else:
            ten = np.exp(-((np.sin((u - 0.5) * 2 * np.pi * 3 + fbm(x, y, seed) * 2)) / 0.4) ** 2) * (1 - back) * 0.6
            h = h + ten * 0.12
        dirt = srgb((84, 66, 50)); gr = np.clip(grime, 0, 0.85)
        c = c + (dirt - c) * gr[..., None] * 0.55; r = r + 0.18 * gr; o = o * (1 - 0.15 * gr)
        tx, ty = tile % COLS, tile // COLS
        col[ty * TH:(ty + 1) * TH, tx * TW:(tx + 1) * TW] = c; height[ty * TH:(ty + 1) * TH, tx * TW:(tx + 1) * TW] = h * RELIEF  # mm
        rough[ty * TH:(ty + 1) * TH, tx * TW:(tx + 1) * TW] = np.clip(r, 0.25, 0.85); occ[ty * TH:(ty + 1) * TH, tx * TW:(tx + 1) * TW] = np.clip(o, 0.2, 1)
    # Normals from the relief: mm over each tile's own pixel size (taken from the middle finger's; the hand's are a little larger).
    mm_x, mm_y = SIZE[4][0] * 10 / (TW * 0.94), SIZE[4][1] * 10 / (TH * 0.94)
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / (2 * mm_x); gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / (2 * mm_y)
    nrm = np.dstack([-gx, -gy, np.ones_like(gx)]); nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
    return col, nrm, rough, occ


def write(out):
    from PIL import Image
    col, nrm, rough, occ = paint(); os.makedirs(out, exist_ok=True)
    b = lambda a: (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)  # noqa: E731
    a255 = np.full(col.shape[:2], 255, np.uint8)
    Image.fromarray(np.dstack([b(col ** (1 / 2.2)), a255])).save(os.path.join(out, "Diffuse.png"))
    Image.fromarray(np.dstack([b(occ), b(rough), np.zeros_like(a255), a255])).save(os.path.join(out, "arm.png"))
    Image.fromarray(np.dstack([b(nrm * 0.5 + 0.5), a255])).save(os.path.join(out, "nor_gl.png"))
    print("wrote", out)


if __name__ == "__main__":
    a = sys.argv[1:]; write(a[a.index("--out") + 1] if "--out" in a else os.path.join(ROOT, "assets", "textures", "models", "fp_hands", "skin"))
