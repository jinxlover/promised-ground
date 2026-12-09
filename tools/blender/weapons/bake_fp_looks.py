"""v0.1.5 (v015-fp): the first-person weapons' own textures, baked on the processor from the soldiers' layered materials (humans/suit_paint.py).

build_lasers.py gives every laser flat colours (one grey for the iron, one brown for the wood): from a hand's length away they read as plastic boxes. Here
each first-person laser's sets get what made iron and wood show close up: worn bright edges and cavities darkened by grime (from the shape: bevel and
occlusion), mottling, scratches, wood grain, roughness that varies, and a normal map of the rounded edges and the fine grain. The glow set is left as it is
(the game lights it). Our own materials, nothing of another game's.

    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/weapons/bake_fp_looks.py [-- rifle_fp gun_fp ...]
Run it after build_lasers.py (which writes the flat sets).
"""
import os, sys, time
import bpy, numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.dirname(HERE)); sys.path.insert(0, os.path.join(os.path.dirname(HERE), "humans"))
import common  # noqa: E402
import build_soldier_1944 as S  # noqa: E402
import suit_paint as P  # noqa: E402

WEAPONS = ["rifle_fp", "gun_fp", "marksman_fp", "shortgun_fp", "pistol_fp", "tube_fp", "flamer_fp"]
MODEL = {"tube_fp": "weapon_tube_fp", "flamer_fp": "weapon_flamer_fp"}  # v0.1.5 (fp, round 12): the launcher's tube and the flamer's flamer (build_lasers.py OTHER); the rest weapon_laser_<key>
# set -> suit_paint look (pressed iron, bright steel, the stock, the sight's cloth; the warhead, the orange band, the hose)
LOOK_OF = {"gun": "gun", "steel": "steel", "wood": "wood", "cloth": "web", "olive": "olive", "signal": "signal", "rubber": "rubber"}


def bake(model):
    common.reset_scene(); path = os.path.join(common.MODELS, model + ".glb"); bpy.ops.import_scene.gltf(filepath=path)
    obj = next(o for o in bpy.data.objects if o.type == "MESH"); sets = [s.material.name[4:] for s in obj.material_slots]; t0 = time.time()
    # Shapes are in metres along the weapon: the bake materials' noises and bevels are sized for that.
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.use_denoising = False; sc.render.bake.margin = 8; sc.render.bake.use_selected_to_active = False
    sc.render.threads_mode = "FIXED"; sc.render.threads = 10; bpy.ops.object.select_all(action="DESELECT"); obj.select_set(True); bpy.context.view_layer.objects.active = obj
    mats, imgs = {}, {}
    for i, s in enumerate(sets):
        if s not in LOOK_OF: continue
        size = bpy.data.images.load(os.path.join(common.own_set_dir(model, s), "Diffuse.png")).size[0]; m = P.material(s, LOOK_OF[s], None, model); obj.material_slots[i].material = m; mats[s] = m; imgs[s] = size
        for nd in m.node_tree.nodes:  # a weapon is parts set into parts: shade only the tight corners between them, not whole faces near the next part
            if nd.type == "AMBIENT_OCCLUSION": nd.inputs["Distance"].default_value = 0.02
    # A set that is not baked still needs a target image in its material, or the bake stops: it gets a throwaway one.
    for i, s in enumerate(sets):
        if s in mats: continue
        m = bpy.data.materials.new("skip." + s); m.use_nodes = True; t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.new("skip." + s, 8, 8); m.node_tree.nodes.active = t; obj.material_slots[i].material = m
    got = {s: {} for s in mats}
    for kind, samples in (("COL", 8), ("ARM", 8), ("NOR", 12)):
        sc.cycles.samples = samples
        for s, m in mats.items():
            img = bpy.data.images.new(f"{model}.{s}.{kind}", imgs[s], imgs[s], alpha=True, float_buffer=True); img.colorspace_settings.name = "Non-Color"; nt = m.node_tree
            nt.nodes["TARGET"].image = img; nt.nodes.active = nt.nodes["TARGET"]; out = nt.nodes["OUT"].inputs[0]
            if kind == "NOR": nt.links.new(nt.nodes["NOR"].outputs[0], out)
            else: nt.links.new(nt.nodes[kind].outputs[0], nt.nodes["EM"].inputs[0]); nt.links.new(nt.nodes["EM"].outputs[0], out)
            got[s][kind] = img
        bpy.ops.object.bake(type="NORMAL" if kind == "NOR" else "EMIT")
    byte = lambda x: (np.clip(x, 0, 1) * 255 + .5).astype(np.uint8)  # noqa: E731
    for s in mats:
        n = imgs[s]; read = lambda img: (lambda a: (img.pixels.foreach_get(a), a.reshape(n, n, 4)[::-1].copy())[1])(np.empty(n * n * 4, np.float32))  # noqa: E731
        col, arm, nor = read(got[s]["COL"]), read(got[s]["ARM"]), read(got[s]["NOR"]); c = np.clip(col[..., :3], 0, 1); srgb = np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055)
        folder = common.own_set_dir(model, s); ones = np.ones((n, n, 1)); nor[..., 3] = 1
        S.write_png_array(os.path.join(folder, "Diffuse.png"), byte(np.dstack([srgb, ones]))); S.write_png_array(os.path.join(folder, "arm.png"), byte(np.dstack([arm[..., :3], ones]))); S.write_png_array(os.path.join(folder, "nor_gl.png"), byte(nor))
    print(f"[looks] {model}: {sorted(mats)} baked in {time.time() - t0:.0f} s", flush=True)


def main():
    args = common.script_args(); keys = [a for a in args if a in WEAPONS] or WEAPONS
    for k in keys: bake(MODEL.get(k, "weapon_laser_" + k))
    sys.stdout.flush(); os._exit(0)


main()
