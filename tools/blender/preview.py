"""Close preview renders of built assets (Cycles on the CPU, low samples, so a busy GPU is left alone).
The materials imitate the game's: library textures, snow on up-facing surfaces scaled by vertex colour r,
cavity from vertex colour b. Call after export (it rewires the materials)."""
import math
import os

import bpy
from mathutils import Vector

import common

SNOWY = {"bark", "planks", "burlap", "metal", "earth", "paint", "cloth", "leather"}
FOLDERS = {"planks": "weathered_brown_planks", "snow": "snow_02", "earth": "brown_mud_leaves_01"}


def texture_path(name, kind):
    folder = os.path.join(common.TEXTURES, FOLDERS.get(name, name))
    for ext in (".png", ".jpg"):
        p = os.path.join(folder, kind + ext)
        if os.path.exists(p):
            return p
    raise FileNotFoundError(f"no {kind} texture for material {name} in {folder}")


def setup_material(mat):
    name = mat.name.split(".")[0]
    nt = mat.node_tree
    old = nt.nodes.get("Principled BSDF")
    tint = tuple(old.inputs["Base Color"].default_value) if old else (1, 1, 1, 1)
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    uv = nt.nodes.new("ShaderNodeUVMap")
    col = nt.nodes.new("ShaderNodeTexImage")
    col.image = bpy.data.images.load(texture_path(name, "Diffuse"), check_existing=True)
    nor = nt.nodes.new("ShaderNodeTexImage")
    nor.image = bpy.data.images.load(texture_path(name, "nor_gl"), check_existing=True)
    nor.image.colorspace_settings.name = "Non-Color"
    for t in (col, nor):
        nt.links.new(uv.outputs[0], t.inputs[0])
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nor.outputs[0], nmap.inputs[1])
    nt.links.new(nmap.outputs[0], bsdf.inputs["Normal"])
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(vc.outputs[0], sep.inputs[0])

    # Cavity darkening from vertex colour b.
    ao = nt.nodes.new("ShaderNodeMath")
    ao.operation = "MULTIPLY_ADD"
    ao.inputs[1].default_value = 0.6
    ao.inputs[2].default_value = 0.4
    nt.links.new(sep.outputs[2], ao.inputs[0])
    base = nt.nodes.new("ShaderNodeMix")
    base.data_type = "RGBA"
    base.blend_type = "MULTIPLY"
    base.inputs[0].default_value = 1.0
    nt.links.new(col.outputs[0], base.inputs[6])
    comb = nt.nodes.new("ShaderNodeCombineColor")
    for i in range(3):
        nt.links.new(ao.outputs[0], comb.inputs[i])
    nt.links.new(comb.outputs[0], base.inputs[7])
    colour_out = base.outputs[2]
    # The material's tint (glTF base colour factor), as the game multiplies it.
    tinted = nt.nodes.new("ShaderNodeMix")
    tinted.data_type = "RGBA"
    tinted.blend_type = "MULTIPLY"
    tinted.inputs[0].default_value = 1.0
    nt.links.new(colour_out, tinted.inputs[6])
    tinted.inputs[7].default_value = tint
    colour_out = tinted.outputs[2]
    # Dirt / mud from vertex colour g.
    dirt = nt.nodes.new("ShaderNodeMix")
    dirt.data_type = "RGBA"
    dm = nt.nodes.new("ShaderNodeMath")
    dm.operation = "MULTIPLY"
    dm.inputs[1].default_value = 0.8
    nt.links.new(sep.outputs[1], dm.inputs[0])
    nt.links.new(dm.outputs[0], dirt.inputs[0])
    nt.links.new(colour_out, dirt.inputs[6])
    dirt.inputs[7].default_value = (0.075, 0.055, 0.04, 1.0)
    colour_out = dirt.outputs[2]

    if name in SNOWY:
        # As mesh.frag: cover = smoothstep(0.45, 0.6, up + (breakup - 0.5) * 0.6 + (r - 1) * 0.7).
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        sepn = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(geo.outputs["Normal"], sepn.inputs[0])
        noise = nt.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 7.0
        nt.links.new(geo.outputs["Position"], noise.inputs["Vector"])
        nb = nt.nodes.new("ShaderNodeMath")
        nb.operation = "MULTIPLY_ADD"
        nb.inputs[1].default_value = 0.6
        nb.inputs[2].default_value = -0.3
        nt.links.new(noise.outputs["Fac"], nb.inputs[0])
        rb = nt.nodes.new("ShaderNodeMath")
        rb.operation = "MULTIPLY_ADD"
        rb.inputs[1].default_value = 0.7
        rb.inputs[2].default_value = -0.7
        nt.links.new(sep.outputs[0], rb.inputs[0])
        s1 = nt.nodes.new("ShaderNodeMath")
        s1.operation = "ADD"
        nt.links.new(sepn.outputs[2], s1.inputs[0])
        nt.links.new(nb.outputs[0], s1.inputs[1])
        s2 = nt.nodes.new("ShaderNodeMath")
        s2.operation = "ADD"
        nt.links.new(s1.outputs[0], s2.inputs[0])
        nt.links.new(rb.outputs[0], s2.inputs[1])
        ramp = nt.nodes.new("ShaderNodeMapRange")
        ramp.interpolation_type = "SMOOTHSTEP"
        ramp.inputs[1].default_value = 0.45
        ramp.inputs[2].default_value = 0.6
        nt.links.new(s2.outputs[0], ramp.inputs[0])
        amt = ramp
        snow = nt.nodes.new("ShaderNodeMix")
        snow.data_type = "RGBA"
        nt.links.new(amt.outputs[0], snow.inputs[0])
        nt.links.new(colour_out, snow.inputs[6])
        snow.inputs[7].default_value = (0.82, 0.84, 0.88, 1.0)
        colour_out = snow.outputs[2]
    nt.links.new(colour_out, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85
    if name.endswith("_card"):
        nt.links.new(col.outputs[1], bsdf.inputs["Alpha"])
        mat.blend_method = "CLIP"


def render(objects, path, view="three_quarter", size=900, samples=24, focus=None, distance=None, pitch=40.0,
           yaw=-30.0, ortho_scale=None, device="CPU", width=None, lens=50, sun_yaw=135.0, sun_pitch=18.0,
           setup=True, clear=False):
    """Renders the objects on a snow plane under a low warm sun (like the game's look test).
    clear (v0.1.1, the cards: tools/blender/render_cards.py): no ground, a see-through background and plain even light, so the shape reads."""
    scene = bpy.context.scene
    if setup:
        for mat in {m for o in objects if o.type == "MESH" for m in o.data.materials}:
            if not mat.get("preview_ready"):
                setup_material(mat)
                mat["preview_ready"] = True
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    if device == "GPU":
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for kind in ("OPTIX", "CUDA"):
            try:
                prefs.compute_device_type = kind
                prefs.get_devices()
                if any(d.type == kind for d in prefs.devices):
                    for d in prefs.devices:
                        d.use = d.type == kind
                    scene.cycles.device = "GPU"
                    break
            except TypeError:
                continue
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    scene.cycles.transparent_max_bounces = 96
    scene.render.resolution_x = width or size
    scene.render.resolution_y = size
    scene.render.film_transparent = clear
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"

    world = bpy.data.worlds.new("sky")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.8, 0.8, 0.8, 1.0) if clear else (0.62, 0.7, 0.92, 1.0)
    world.node_tree.nodes["Background"].inputs[1].default_value = 1.1 if clear else 0.9
    scene.world = world

    sun_data = bpy.data.lights.new("sun", "SUN")
    sun_data.energy = 2.6 if clear else 4.5
    sun_data.color = (1.0, 0.98, 0.95) if clear else (1.0, 0.9, 0.78)
    sun_data.angle = math.radians(2.0)
    sun = bpy.data.objects.new("sun", sun_data)
    scene.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(90 - sun_pitch), 0, math.radians(sun_yaw))

    corners = [o.matrix_world @ Vector(v) for o in objects if o.type == "MESH" for v in o.bound_box]
    lo = Vector((min(c[i] for c in corners) for i in range(3)))
    hi = Vector((max(c[i] for c in corners) for i in range(3)))
    centre = (lo + hi) / 2 if focus is None else Vector(focus)
    extent = (hi - lo).length

    ground = None
    if not clear:
        bpy.ops.mesh.primitive_plane_add(size=max(40.0, extent * 4))
        ground = bpy.context.active_object
        gmat = bpy.data.materials.new("preview_snow")
        gmat.use_nodes = True
        gmat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.8, 0.82, 0.86, 1)
        gmat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
        ground.data.materials.append(gmat)
        ground.location.z = lo.z if lo.z > -0.5 else 0.0

    cam_data = bpy.data.cameras.new("cam")
    cam = bpy.data.objects.new("cam", cam_data)
    scene.collection.objects.link(cam)
    d = distance or extent * 1.6
    p, y = math.radians(pitch), math.radians(yaw)
    cam.location = centre + Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p))) * d
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    if ortho_scale:
        cam_data.type = "ORTHO"
        cam_data.ortho_scale = ortho_scale
    else:
        cam_data.lens = lens
    cam_data.clip_end = 1000
    scene.camera = cam
    os.makedirs(os.path.dirname(path), exist_ok=True)
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    # Leave the scene as it was for the next render.
    for o in (cam, sun, ground):
        if o is not None:
            bpy.data.objects.remove(o)
    print("  preview", path)
