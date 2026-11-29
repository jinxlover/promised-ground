"""Frosted bare trees and bushes for the winter look test.

Run: blender -b --factory-startup --python tools/blender/build_trees.py [-- --preview] [-- --only NAME]
Writes:
- assets/textures/twig_card/{Diffuse,nor_gl,arm}.png: a 2 x 2 atlas of snow-laden twig sprays, rendered here
  from real twig geometry (top view, emission only, so it is pure albedo / tangent normals).
- assets/models/tree_*.glb (LOD0 <= 60k triangles, LOD1 <= 20k), bush_*.glb.
Work files go to E:\\WinterLine-data\\blender; previews to E:\\WinterLine-data\\blender\\previews.
"""
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(__file__))
import branching  # noqa: E402
import common  # noqa: E402

ARGS = common.script_args()
PREVIEW = "--preview" in ARGS
ONLY = ARGS[ARGS.index("--only") + 1] if "--only" in ARGS else None

TREE_BUDGET = 60000
TREE_LOD1_BUDGET = 20000
BUSH_BUDGET = 8000
BUSH_LOD1_BUDGET = 3000


# ---------------------------------------------------------------------------------------------- twig atlas

def spray_geometry(seed):
    """One spray of thin twigs in the unit square (base at y = 0.02, growing to y ~ 0.97), lying roughly in the
    XY plane, with snow ridges and small clumps on top. Returns (twig builder, snow builder)."""
    rng = random.Random(seed)
    twigs = common.MeshBuilder()
    snow = common.MeshBuilder()
    bark = common.material("bark")
    white = common.material("snow")

    def twig(p, d, length, radius, depth):
        segs = max(3, int(length / 0.03))
        pts = [p]
        dd = d.copy()
        for i in range(segs):
            dd = (dd + Vector((rng.gauss(0, 0.2), rng.gauss(0, 0.2), rng.gauss(0, 0.05)))).normalized()
            dd.z *= 0.5
            dd.normalize()
            pts.append(pts[-1] + dd * (length / segs))
        radii = [max(radius * (1 - 0.8 * i / segs), 0.0018) for i in range(segs + 1)]
        common.tube(twigs, pts, radii, bark, 5, uv_scale=0)
        # Snow along the top: a flattened tube sitting on the twig, broken into lengths.
        run = []
        for i, (q, r) in enumerate(zip(pts, radii)):
            if rng.random() < 0.7 and i < segs:
                run.append((q + Vector((0, 0, r * 0.8)), r * rng.uniform(0.45, 0.7)))
            elif len(run) >= 2:
                common.tube(snow, [a for a, _ in run], [b for _, b in run], white, 6, uv_scale=0)
                run = []
            else:
                run = []
        if len(run) >= 2:
            common.tube(snow, [a for a, _ in run], [b for _, b in run], white, 6, uv_scale=0)
        if depth < 3:
            # Side twigs at irregular spacing and angles, sometimes paired, sometimes skipped (not a fern frond).
            n = int(length / (0.05 if depth < 2 else 0.04))
            for k in range(n):
                if rng.random() < 0.3:
                    continue
                t = 0.12 + 0.82 * (k + rng.random()) / max(n, 1)
                i = min(int(t * segs), segs - 1)
                q = pts[i]
                pd = (pts[i + 1] - pts[i]).normalized()
                side = 1 if rng.random() < 0.5 else -1
                ang = math.radians(rng.uniform(18, 72)) * side
                cd = Vector((pd.x * math.cos(ang) - pd.y * math.sin(ang), pd.x * math.sin(ang) + pd.y * math.cos(ang),
                             rng.uniform(-0.1, 0.15))).normalized()
                cl = length * rng.uniform(0.18, 0.6) * (1.0 - 0.5 * t)
                twig(q, cd, cl, radii[i] * rng.uniform(0.55, 0.8), depth + 1)
                # A clump of snow caught in the fork.
                if rng.random() < 0.12:
                    s = radii[i] * rng.uniform(1.4, 2.2)
                    common.box(snow, (q.x, q.y, q.z + radii[i]), (s * 2, s * 2, s), white, bevel=s * 0.45)
        # The tip often ends in a small fork.
        if depth >= 1 and rng.random() < 0.6 and length > 0.06:
            p_end = pts[-1]
            d_end = (pts[-1] - pts[-2]).normalized()
            for sgn in (-1, 1):
                ang = math.radians(rng.uniform(15, 40)) * sgn
                cd = Vector((d_end.x * math.cos(ang) - d_end.y * math.sin(ang),
                             d_end.x * math.sin(ang) + d_end.y * math.cos(ang), 0)).normalized()
                q2 = p_end + cd * length * rng.uniform(0.12, 0.25)
                common.tube(twigs, [p_end, q2], [radii[-1], 0.0016], bark, 4, uv_scale=0)

    twig(Vector((0.5 + rng.uniform(-0.05, 0.05), 0.02, 0.0)), Vector((rng.uniform(-0.15, 0.15), 1, 0)).normalized(),
         0.95, 0.011, 0)
    # Fit the spray inside its square (base stays at the bottom, centred), so nothing is cut off at the edges.
    xs = [v[0] for v in twigs.verts + snow.verts]
    ys = [v[1] for v in twigs.verts + snow.verts]
    scale = min(0.92 / (max(xs) - min(xs)), 0.95 / (max(ys) - min(ys)), 1.0)
    cx = (max(xs) + min(xs)) / 2
    for b in (twigs, snow):
        b.verts = [((x - cx) * scale + 0.5, (y - min(ys)) * scale + 0.02, z * scale) for x, y, z in b.verts]
    return twigs, snow


def render_twig_atlas():
    common.reset_scene()
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 16
    scene.cycles.use_denoising = False
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = 512
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"
    world = bpy.data.worlds.new("none")
    scene.world = world

    cam_data = bpy.data.cameras.new("cam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = 1.0
    cam = bpy.data.objects.new("cam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (0.5, 0.5, 2.0)
    scene.camera = cam

    # Emission materials: albedo pass and tangent-space normal pass (camera axes = card axes).
    def emit(name, colour=None, normal=False, snow_mask=False):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        em = nt.nodes.new("ShaderNodeEmission")
        nt.links.new(em.outputs[0], out.inputs[0])
        if normal:
            geo = nt.nodes.new("ShaderNodeNewGeometry")
            ma = nt.nodes.new("ShaderNodeVectorMath")
            ma.operation = "MULTIPLY_ADD"
            ma.inputs[1].default_value = (0.5, 0.5, 0.5)
            ma.inputs[2].default_value = (0.5, 0.5, 0.5)
            nt.links.new(geo.outputs["Normal"], ma.inputs[0])
            nt.links.new(ma.outputs[0], em.inputs[0])
        else:
            em.inputs[0].default_value = colour
        return m

    albedo = {"bark": emit("a_bark", (0.02, 0.016, 0.013, 1)), "snow": emit("a_snow", (0.72, 0.75, 0.8, 1))}
    normals = emit("n_all", normal=True)
    tmp = os.path.join(common.WORK, "twig_tmp")
    os.makedirs(tmp, exist_ok=True)

    tiles = {}
    for q in range(4):
        for o in list(scene.collection.objects):
            if o.type == "MESH":
                bpy.data.objects.remove(o)
        twigs, snow = spray_geometry(100 + q * 17)
        objs = [twigs.build("twigs"), snow.build("snow")]
        for pass_name in ("albedo", "normal"):
            for o in objs:
                o.data.materials.clear()
                if pass_name == "albedo":
                    o.data.materials.append(albedo["bark" if o.name.startswith("twigs") else "snow"])
                else:
                    o.data.materials.append(normals)
            scene.view_settings.view_transform = "Standard" if pass_name == "albedo" else "Raw"
            path = os.path.join(tmp, f"spray{q}_{pass_name}.png")
            scene.render.filepath = path
            bpy.ops.render.render(write_still=True)
            img = bpy.data.images.load(path)
            img.colorspace_settings.name = "Non-Color"
            arr = np.array(img.pixels[:], dtype=np.float32).reshape(512, 512, 4)
            bpy.data.images.remove(img)
            tiles[(q, pass_name)] = arr

    atlas_c = np.zeros((1024, 1024, 4), np.float32)
    atlas_n = np.zeros((1024, 1024, 3), np.float32)
    for q in range(4):
        x0, y0 = (q % 2) * 512, (q // 2) * 512  # Blender rows run bottom-up: quadrant v0 = 0 at the bottom
        atlas_c[y0:y0 + 512, x0:x0 + 512] = tiles[(q, "albedo")]
        atlas_n[y0:y0 + 512, x0:x0 + 512] = tiles[(q, "normal")][..., :3]
    alpha = atlas_c[..., 3].copy()
    # Un-premultiply, then bleed colours outward so mip levels do not darken the edges.
    rgb = atlas_c[..., :3] / np.maximum(alpha[..., None], 1e-4)
    rgb, nrm = bleed(rgb, atlas_n, alpha > 0.02)
    nrm = np.where((alpha > 0.02)[..., None], nrm, np.array([0.5, 0.5, 1.0]))
    # Roughness: snow 0.7, bark 0.85 (snow is the bright part).
    lum = rgb.mean(axis=-1)
    rough = np.where(lum > 0.45, 0.7, 0.86)
    arm = np.stack([np.ones_like(lum), rough, np.zeros_like(lum)], axis=-1)

    save_png("twig_card", "Diffuse", rgb, alpha)
    save_png("twig_card", "nor_gl", nrm)
    save_png("twig_card", "arm", arm)
    # Preview: the atlas on a mid grey backdrop.
    show = rgb * alpha[..., None] + 0.35 * (1 - alpha[..., None])
    save_png(None, os.path.join(common.PREVIEWS, "twig_card_atlas.png"), show)


def bleed(rgb, nrm, mask, steps=24):
    rgb = rgb.copy()
    nrm = nrm.copy()
    filled = mask.copy()
    for _ in range(steps):
        acc_c = np.zeros_like(rgb)
        acc_n = np.zeros_like(nrm)
        cnt = np.zeros(mask.shape, np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            f = np.roll(np.roll(filled, dy, 0), dx, 1)
            acc_c += np.roll(np.roll(rgb, dy, 0), dx, 1) * f[..., None]
            acc_n += np.roll(np.roll(nrm, dy, 0), dx, 1) * f[..., None]
            cnt += f
        grow = (~filled) & (cnt > 0)
        rgb[grow] = acc_c[grow] / cnt[grow][:, None]
        nrm[grow] = acc_n[grow] / cnt[grow][:, None]
        filled = filled | grow
    return rgb, nrm


def save_png(material_name, kind_or_path, rgb, alpha=None):
    n_h, n_w = rgb.shape[:2]
    path = kind_or_path if material_name is None else os.path.join(common.TEXTURES, material_name, kind_or_path + ".png")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img = bpy.data.images.new("out", n_w, n_h, alpha=True)
    img.colorspace_settings.name = "Non-Color"
    a = np.ones((n_h, n_w, 1)) if alpha is None else alpha[..., None]
    img.pixels.foreach_set(np.concatenate([np.clip(rgb, 0, 1), a], -1).astype(np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    print("  wrote", path)


# ---------------------------------------------------------------------------------------------- trees

TREES = {
    # name: (seed, height, trunk radius, style overrides)
    "tree_broad_a": (1, 11.0, 0.22, dict(crown="ellipse", children=[20, 9, 4, 0], length_ratio=[0.5, 0.45, 0.36, 0.4],
                                          angle=[(0.85, 1.25), (0.55, 0.95), (0.5, 0.9), (0.5, 0.9)])),
    "tree_broad_b": (2, 12.5, 0.26, dict(crown="vase", children=[20, 9, 4, 0], child_start=[0.25, 0.12, 0.1, 0.1],
                                          length_ratio=[0.55, 0.45, 0.38, 0.4],
                                          angle=[(0.8, 1.2), (0.55, 0.95), (0.5, 0.9), (0.5, 0.9)])),
    "tree_tall": (3, 14.0, 0.2, dict(crown="cone", children=[26, 8, 6, 0], child_start=[0.22, 0.12, 0.1, 0.1],
                                     droop=[0.0, 0.02, 0.1, 0.16, 0.1], length_ratio=[0.32, 0.45, 0.48, 0.4])),
    "tree_young": (4, 7.5, 0.12, dict(crown="ellipse", children=[16, 8, 5, 0], length_ratio=[0.45, 0.5, 0.45, 0.4],
                                      child_start=[0.28, 0.12, 0.1, 0.1])),
}


def build_tree(name, seed, height, radius, overrides):
    common.reset_scene()
    rng = random.Random(seed * 7717)
    style = branching.Style(**overrides)
    style.length_scale = [height, height * 0.4, height * 0.18, 0.6]
    lean = branching.Vector((rng.uniform(-0.06, 0.06), rng.uniform(-0.06, 0.06), 1.0)).normalized()
    root = branching.grow(rng, style, branching.Vector((0, 0, -0.35)), lean, height + 0.35, radius, 0)
    # Root flare: widen the trunk's lowest metre.
    for i, p in enumerate(root.points):
        root.radii[i] *= 1.0 + 0.55 * math.exp(-max(p.z, 0.0) / 0.35)

    tips = [b.points[-1] for b in root.walk() if b.level >= 2]
    centre = sum(tips, Vector()) / len(tips)
    crown_r = max((Vector((t.x - centre.x, t.y - centre.y, (t.z - centre.z) * 0.8))).length for t in tips) * 0.85

    bark = common.material("bark")
    card = common.material("twig_card")
    rng_cards = random.Random(seed * 31)
    lod0 = common.MeshBuilder()
    branching.mesh_skeleton(lod0, root, bark, 3, [12, 8, 5, 3, 3], centre, crown_r)
    cards = common.MeshBuilder()
    n0 = branching.twig_cards(cards, rng_cards, root, card, {3}, 4.2, (0.6, 1.0), centre, crown_r)
    n1 = branching.twig_cards(cards, rng_cards, root, card, {2}, 0.45, (0.55, 0.85), centre, crown_r, min_t=0.55)
    lod0.append(cards)
    lod1 = common.MeshBuilder()
    branching.mesh_skeleton(lod1, root, bark, 2, [8, 5, 3, 3, 3], centre, crown_r)
    # Far level: no fine branches, so fewer and larger cards along the secondaries carry the twig mass.
    branching.twig_cards(lod1, random.Random(seed * 37), root, card, {2}, 1.8, (0.85, 1.25), centre, crown_r,
                         min_t=0.2)
    print(f"{name}: {n0 + n1} twig cards, LOD0 {lod0.triangle_count()} tris, LOD1 {lod1.triangle_count()} tris")
    return finish(name, lod0, lod1, TREE_BUDGET, TREE_LOD1_BUDGET, height)


# ---------------------------------------------------------------------------------------------- bushes

def build_shrub(name, seed, height, stems, spread):
    common.reset_scene()
    rng = random.Random(seed * 991)
    style = branching.Style(levels=3, children=[6, 5, 0], seg_len=[0.25, 0.18, 0.12, 0.1],
                            child_start=[0.25, 0.2, 0.1], angle=[(0.5, 0.9), (0.5, 0.9), (0.5, 0.9)],
                            length_ratio=[0.5, 0.5, 0.4], radius_ratio=[0.6, 0.6, 0.6],
                            min_radius=[0.006, 0.004, 0.003, 0.0025], wander=[0.12, 0.2, 0.25, 0.3],
                            upward=[0.05, 0.05, 0.02, 0.0], droop=[0.0, 0.03, 0.06, 0.0],
                            length_scale=[height, height * 0.5, 0.3], crown="cone")
    bark = common.material("bark")
    card = common.material("twig_card")
    root = branching.Branch(-1, [Vector((0, 0, 0)), Vector((0, 0, 0.01))], [0.01, 0.01])
    for s in range(stems):
        a = rng.uniform(0, math.tau)
        tilt = rng.uniform(0.15, spread)
        d = Vector((math.cos(a) * math.sin(tilt), math.sin(a) * math.sin(tilt), math.cos(tilt)))
        base = Vector((math.cos(a), math.sin(a), 0)) * rng.uniform(0.0, 0.12) + Vector((0, 0, -0.08))
        stem = branching.grow(rng, style, base, d, height * rng.uniform(0.7, 1.1), rng.uniform(0.012, 0.02), 0)
        root.children.append(stem)
    tips = [b.points[-1] for b in root.walk() if b.level >= 1]
    centre = sum(tips, Vector()) / len(tips)
    crown_r = max((t - centre).length for t in tips)

    lod0 = common.MeshBuilder()
    lod1 = common.MeshBuilder()
    for stem in root.children:
        branching.mesh_skeleton(lod0, stem, bark, 2, [6, 4, 3], centre, crown_r)
        branching.mesh_skeleton(lod1, stem, bark, 1, [4, 3, 3], centre, crown_r)
    cards = common.MeshBuilder()
    for stem in root.children:
        branching.twig_cards(cards, rng, stem, card, {1, 2}, 2.2, (0.28, 0.45), centre, crown_r, min_t=0.3, flat=0.4)
    lod0.append(cards)
    lod1.append(cards)
    print(f"{name}: LOD0 {lod0.triangle_count()} tris, LOD1 {lod1.triangle_count()} tris")
    return finish(name, lod0, lod1, BUSH_BUDGET, BUSH_LOD1_BUDGET, height)


def build_grass_tuft(name, seed):
    """A clump of dry grass blades heavy with frost: pale spiky fans like the frosted tufts in the field."""
    common.reset_scene()
    rng = random.Random(seed * 577)
    straw = common.material("snow")
    lod0 = common.MeshBuilder()
    blades = 70
    for _ in range(blades):
        a = rng.uniform(0, math.tau)
        lean = rng.uniform(0.15, 1.05)
        length = rng.uniform(0.35, 0.8) * (1.15 - 0.4 * lean)
        base = Vector((math.cos(a), math.sin(a), 0)) * rng.uniform(0, 0.09) + Vector((0, 0, -0.04))
        d = Vector((math.cos(a) * math.sin(lean), math.sin(a) * math.sin(lean), math.cos(lean)))
        pts = [base]
        segs = 5
        for i in range(segs):
            d = (d + Vector((0, 0, -0.07 * lean))).normalized()
            pts.append(pts[-1] + d * length / segs)
        radii = [0.006 * (1 - i / segs) + 0.0008 for i in range(segs + 1)]

        def col(co, nrm, t):
            # g: dirt / straw showing at the base; r: frost may settle everywhere (the material is snow).
            return (1.0, max(0.0, 0.7 - t * 1.4), 0.55 + 0.45 * t, 1.0)
        common.tube(lod0, pts, radii, straw, 3, uv_scale=2.0, colour_fn=col, cap_end=False)
    print(f"{name}: LOD0 {lod0.triangle_count()} tris")
    return finish(name, lod0, None, 3000, None, 0.8)


def finish(name, lod0_b, lod1_b, budget, lod1_budget, height):
    objs = [lod0_b.build("LOD0")]
    if lod1_b is not None:
        objs.append(lod1_b.build("LOD1"))
    path = os.path.join(common.MODELS, name + ".glb")
    common.export_glb(objs, path, budget, lod1_budget)
    common.save_work(name)
    if PREVIEW:
        import preview
        lod0 = objs[0]
        for o in objs[1:]:
            o.hide_render = True
        preview.render([lod0], os.path.join(common.PREVIEWS, name + "_game.png"), pitch=40, yaw=-20,
                       distance=max(height, 1.0) * 2.6, samples=20)
        preview.render([lod0], os.path.join(common.PREVIEWS, name + "_close.png"), pitch=35, yaw=-20,
                       focus=(0, 0, height * 0.62), distance=max(height, 1.0) * 0.75, samples=20)
    return path


if __name__ == "__main__":
    os.makedirs(common.WORK, exist_ok=True)
    if ONLY in (None, "twig_card"):
        render_twig_atlas()
    for name, (seed, h, r, ov) in TREES.items():
        if ONLY in (None, name):
            build_tree(name, seed, h, r, ov)
    if ONLY in (None, "bush_a"):
        build_shrub("bush_a", 11, 1.7, 7, 0.6)
    if ONLY in (None, "bush_b"):
        build_shrub("bush_b", 12, 1.1, 9, 0.65)
    if ONLY in (None, "bush_c"):
        # Tall, narrow and upright (a young willow / hazel clump): few long stems, twigs up the whole length.
        build_shrub("bush_c", 14, 2.4, 5, 0.32)
    if ONLY in (None, "bush_grass"):
        build_grass_tuft("bush_grass", 13)
