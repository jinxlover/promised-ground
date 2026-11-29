"""Beauty renders of the finished units for judging them up close (task 6): the four soldier poses side by side in
each faction's colours, and the tank with a soldier for scale.

Run after build_soldier.py and build_tank.py (it opens their saved .blend files on E:, not the downloaded bundle):
    blender -b --factory-startup --python tools/blender/render_lineup.py [-- --gpu]
Writes E:\\WinterLine-data\\blender\\previews\\lineup_faction_{a,b}.png and lineup_tank.png.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(__file__))
import common  # noqa: E402
import preview  # noqa: E402
from build_soldier import FACTIONS, POSES  # noqa: E402

GPU = "GPU" if "--gpu" in common.script_args() else "CPU"


def soldiers_in_row(faction):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(common.WORK, "soldier.blend"))
    objs = []
    for i, pose in enumerate(POSES):
        obj = bpy.data.objects[f"soldier_{pose}"]
        obj.location = Vector((0.0, -1.6 * i + 2.4, 0.0))
        objs.append(obj)
    for o in bpy.data.objects:
        o.hide_render = o not in objs
    for name, col in FACTIONS[faction].items():
        mat = bpy.data.materials.get(name)
        if mat:
            mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*col, 1.0)
    bpy.context.view_layer.update()
    preview.render(objs, os.path.join(common.PREVIEWS, f"lineup_faction_{faction}.png"), size=900, width=1800, samples=96,
                   pitch=22, yaw=62, distance=8.5, device=GPU, lens=50, focus=(0.0, 0.0, 0.55))


def tank_with_soldier():
    bpy.ops.wm.open_mainfile(filepath=os.path.join(common.WORK, "tank.blend"))
    with bpy.data.libraries.load(os.path.join(common.WORK, "soldier.blend"), link=False) as (src, dst):
        dst.objects = ["soldier_kneel_aim"]
    s = dst.objects[0]
    bpy.context.scene.collection.objects.link(s)
    s.location = Vector((3.9, -2.2, 0.0))
    s.rotation_euler = (0.0, 0.0, math.radians(-20))
    parts = [o for o in bpy.data.objects if o.type == "MESH"]
    for o in bpy.data.objects:
        o.hide_render = o.type == "MESH" and o not in parts
    preview.render(parts, os.path.join(common.PREVIEWS, "lineup_tank.png"), size=1000, width=1600, samples=96, pitch=30,
                   yaw=55, distance=13.5, device=GPU, lens=50, focus=(0.5, -0.4, 0.9))


if __name__ == "__main__":
    soldiers_in_row("a")
    soldiers_in_row("b")
    tank_with_soldier()
