"""Builds the own-texture-set test models for `--inspect` (1944 task 1b). Run headless:

    E:\\Blender\\4.2\\blender.exe -b --factory-startup --python tests/WinterLine.Tests/fixtures/own/make_own_checker.py

Writes, next to this script (the layout the game expects: <root>/models/<model>.glb, <root>/textures/models/<model>/<set>):
- models/own_checker.glb: an upright 1.2 m panel (own.checker) turned to face the --inspect close camera.
- textures/models/own_checker/checker/{Diffuse,nor_gl,arm}.png, made correctly (what a texturer should deliver):
  a grey checker with a red "F" in the image's top-left corner (reads "F" the right way up and round on the panel),
  four raised domes in the normal map (OpenGL: green = up in the image; each lit on the sun's side, upper left in
  the close view), a gamma patch at the bottom right (left: 1-px black / white rows, right: solid sRGB 188; the
  same brightness when the albedo is decoded as sRGB) and a metal patch at the bottom left (arm B = 255, smooth).
- models/own_checker_wrong.glb + its set: the same panel with three deliberate texturer faults: the albedo and arm
  flipped upside down (the F upside down, metal patch at the top), the albedo stored linear in an sRGB file (darker,
  the gamma patch's halves no longer match), and a DirectX normal map (green inverted: domes lit from below, like dents).
"""
import math
import os
import struct
import sys
import zlib

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "..", "tools", "blender"))
import common  # noqa: E402

import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402

SIZE = 512
# The close camera of --inspect looks from yaw -106.5 deg; the panel's front (Blender -Y) is turned to face it.
FACING_DEG = -106.5


def write_png(path, rgba):
    """An 8-bit RGBA PNG from an (h, w, 4) uint8 array, row 0 at the top."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    h, w, _ = rgba.shape
    raw = b"".join(b"\0" + rgba[y].tobytes() for y in range(h))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    with open(path, "wb") as fh:
        fh.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
                 + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def maps():
    rows, cols = np.mgrid[0:SIZE, 0:SIZE]
    diffuse = np.zeros((SIZE, SIZE, 4), np.uint8)
    diffuse[..., 3] = 255
    light = ((rows // 64) + (cols // 64)) % 2 == 0
    diffuse[..., :3] = np.where(light[..., None], 200, 110)
    red = (200, 30, 30)
    diffuse[16:176, 16:48, :3] = red     # the F: upright stroke
    diffuse[16:48, 16:120, :3] = red     # top bar
    diffuse[80:108, 16:96, :3] = red     # middle bar
    diffuse[352:512, 0:160, :3] = 180    # under the metal patch
    stripes = (np.arange(400, 496) % 2 == 0)[:, None]
    diffuse[400:496, 336:416, :3] = np.where(stripes, 255, 0)[..., None]
    diffuse[400:496, 416:496, :3] = 188  # sRGB 188 = linear 0.5, the stripes' average

    # Raised domes; OpenGL normal: x right, y up in the image (up = toward row 0), z out.
    height = np.zeros((SIZE, SIZE))
    for cy in (192, 320):
        for cx in (192, 320):
            r2 = ((cols - cx) ** 2 + (rows - cy) ** 2) / 48.0 ** 2
            height = np.maximum(height, np.sqrt(np.clip(1 - r2, 0, 1)) * 24.0)
    d_row, d_col = np.gradient(height)
    n = np.stack([-d_col, d_row, np.ones_like(height)], axis=-1)  # -dh/dx, -dh/dup (up = -row), 1
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    normal = np.zeros((SIZE, SIZE, 4), np.uint8)
    normal[..., :3] = np.round((n * 0.5 + 0.5) * 255).astype(np.uint8)
    normal[..., 3] = 255

    arm = np.zeros((SIZE, SIZE, 4), np.uint8)
    arm[..., 0] = 255
    arm[..., 1] = round(0.7 * 255)
    arm[..., 3] = 255
    arm[352:512, 0:160, 1] = 60
    arm[352:512, 0:160, 2] = 255
    return diffuse, normal, arm


def srgb_to_linear(c):
    c = c / 255.0
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def write_sets(root):
    diffuse, normal, arm = maps()
    good = os.path.join(root, "textures", "models", "own_checker", "checker")
    write_png(os.path.join(good, "Diffuse.png"), diffuse)
    write_png(os.path.join(good, "nor_gl.png"), normal)
    write_png(os.path.join(good, "arm.png"), arm)

    wrong = os.path.join(root, "textures", "models", "own_checker_wrong", "checker")
    bad_diffuse = diffuse.copy()
    bad_diffuse[..., :3] = np.round(srgb_to_linear(diffuse[..., :3].astype(float)) * 255).astype(np.uint8)
    write_png(os.path.join(wrong, "Diffuse.png"), np.ascontiguousarray(bad_diffuse[::-1]))
    bad_normal = normal.copy()
    bad_normal[..., 1] = 255 - bad_normal[..., 1]
    write_png(os.path.join(wrong, "nor_gl.png"), bad_normal)
    write_png(os.path.join(wrong, "arm.png"), np.ascontiguousarray(arm[::-1]))


def panel():
    """1.2 m x 1.2 m x 6 cm panel standing on z = 0; the front (-Y) carries the whole image, upright."""
    b = common.MeshBuilder()
    mat = common.material("own.checker")
    w, t, h = 0.6, 0.03, 1.2
    c = (0.0, 0.0, 1.0, 1.0)  # no snow, no dirt, no cavity, no wear: the maps alone
    front = [b.vertex((-w, -t, 0), (0, -1, 0), (0, 0), c), b.vertex((w, -t, 0), (0, -1, 0), (1, 0), c),
             b.vertex((w, -t, h), (0, -1, 0), (1, 1), c), b.vertex((-w, -t, h), (0, -1, 0), (0, 1), c)]
    b.face(front, mat)
    # Back, sides, top, bottom: a small patch in the middle of the map (this fixture need not be a clean unwrap).
    def quad(corners, normal):
        uvs = [(0.45, 0.45), (0.55, 0.45), (0.55, 0.55), (0.45, 0.55)]
        b.face([b.vertex(p, normal, uv, c) for p, uv in zip(corners, uvs)], mat)
    quad([(w, t, 0), (-w, t, 0), (-w, t, h), (w, t, h)], (0, 1, 0))
    quad([(w, -t, 0), (w, t, 0), (w, t, h), (w, -t, h)], (1, 0, 0))
    quad([(-w, t, 0), (-w, -t, 0), (-w, -t, h), (-w, t, h)], (-1, 0, 0))
    quad([(-w, -t, h), (w, -t, h), (w, t, h), (-w, t, h)], (0, 0, 1))
    quad([(-w, t, 0), (w, t, 0), (w, -t, 0), (-w, -t, 0)], (0, 0, -1))
    obj = b.build("LOD0")
    obj.matrix_world = Matrix.Rotation(math.radians(FACING_DEG), 4, "Z")
    return obj


def main():
    write_sets(HERE)
    common.TEXTURES = os.path.join(HERE, "textures")  # texel density reads the fixture's maps
    for name in ("own_checker", "own_checker_wrong"):
        common.reset_scene()
        common.export_glb([panel()], os.path.join(HERE, "models", name + ".glb"), max_tris=100)


main()
