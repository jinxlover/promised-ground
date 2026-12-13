"""The soldiers' textures (build_soldiers.py), baked on the processor from layered materials, and the pictures to judge them by.

Painted surfaces are NEUTRAL GREY (docs/BODIES.md, paint masks): Diffuse alpha 1 = the game colours it, paint.png = which zone (R coat, G chest
panel, B accent, A band, none = plates), arm.png alpha = in what order paint chips (0 first). No colour, mud, light or lettering on them.
"""
import math, os, sys, time
import bpy, numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
import common  # noqa: E402
import build_soldier_1944 as S  # noqa: E402
from suit import SLEEVE  # noqa: E402

# look -> (kind of surface, sRGB colour, paint zone). Zones: 0 never painted, 1 plates, 2 coat, 3 chest panel, 4 accent, 5 helmet band.
G = (128, 128, 128)
LOOK = {
    "plate": ("shell", G, 1), "panel": ("shell", G, 3), "accent": ("shell", G, 4), "band": ("shell", G, 5), "coat": ("quilt", G, 2),
    "trousers": ("cloth", (66, 60, 52), 0), "scarf": ("cloth", (62, 59, 54), 0), "web": ("cloth", (84, 70, 54), 0), "blanket": ("cloth", (88, 84, 75), 0), "lining": ("cloth", (42, 38, 34), 0),
    "boots": ("leather", (60, 46, 37), 0), "sole": ("leather", (34, 29, 25), 0), "pouch": ("leather", (92, 71, 52), 0), "gloves": ("leather", (72, 58, 46), 0), "hide": ("leather", (104, 82, 62), 0),
    "skin": ("skin", (190, 142, 114), 0), "eyes": ("eyes", (206, 198, 186), 0), "gun": ("steel", (66, 65, 66), 0), "sleeve": ("steel", (72, 71, 72), 0), "steel": ("steel", (112, 109, 104), 0), "wood": ("wood", (112, 72, 44), 0), "brass": ("steel", (176, 130, 62), 0),
    # Build 4, the worker: his pale canvas smock is zone 5 (the mask's band channel), which his kind colours with its own colour (worker.body.json "paint" "own"), not the army's band.
    "smock": ("cloth", G, 5), "knit": ("cloth", (40, 38, 36), 0),
    # v0.3.10 (suit_crew.py), the flyers and the hangar crew: cloth in the army's accent (the flyer's shoulder, the hangar man's square), the harness, sacking, the knee pads' canvas.
    "patch": ("cloth", G, 4), "mark": ("cloth", G, 4), "harness": ("cloth", (112, 88, 60), 0), "sack": ("cloth", (138, 114, 80), 0), "pad": ("quilt", (104, 88, 66), 0),
    # v0.1.5 (fp, round 12): the launcher's warhead (olive) and back band (orange) in first person, coated iron as the gun is; the flamer's hose.
    "olive": ("steel", (74, 76, 58), 0), "signal": ("steel", (170, 84, 34), 0), "rubber": ("leather", (38, 36, 34), 0)}
COATED = ("gun", "olive", "signal")  # iron under a coat of paint (not metal) that wears through to bright steel at the edges


def lin(c):
    return tuple((x / 255) / 12.92 if x / 255 <= .04045 else ((x / 255 + .055) / 1.055) ** 2.4 for x in c) + (1.0,)


def material(key, look, riv, model):
    """A layered bake material: emission outputs COL, ARM, CHIP and ID (the zone), and NOR, a normal from bevel and bump."""
    kind, colour, zone = LOOK[look]; m = bpy.data.materials.new("bake." + key); m.use_nodes = True; nt = m.node_tree; N, L = nt.nodes, nt.links; N.clear()

    def node(t, **kw):
        n = N.new(t)
        for a, v in kw.items():
            setattr(n, a, v)
        return n

    def put(sock, x):
        if isinstance(x, bpy.types.NodeSocket):
            L.new(x, sock)
        elif sock.type == "RGBA" and not isinstance(x, (tuple, list)):
            sock.default_value = (x, x, x, 1)
        else:
            sock.default_value = x

    def M(op, a, b=0.0):
        n = node("ShaderNodeMath", operation=op); put(n.inputs[0], a); put(n.inputs[1], b); return n.outputs[0]

    def sat(x):
        n = node("ShaderNodeMath", operation="ADD", use_clamp=True); put(n.inputs[0], x); n.inputs[1].default_value = 0; return n.outputs[0]

    def mix(f, a, b, blend="MIX"):
        n = node("ShaderNodeMix", data_type="RGBA", blend_type=blend); put(n.inputs[0], f); put(n.inputs[6], a); put(n.inputs[7], b); return n.outputs[2]

    def tint(*k):
        return mix(1.0, base, tuple(k) + (1,), "MULTIPLY")

    def ramp(x, a, b):
        n = node("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP"); put(n.inputs[0], x); n.inputs[1].default_value = min(a, b); n.inputs[2].default_value = max(a, b); return n.outputs[0] if a < b else M("SUBTRACT", 1.0, n.outputs[0])

    def split(v):
        n = node("ShaderNodeSeparateXYZ"); L.new(v, n.inputs[0]); return n.outputs

    def attr(name):
        return node("ShaderNodeAttribute", attribute_name=name).outputs["Vector"]

    def grey(x):
        n = node("ShaderNodeCombineColor"); [put(i, x) for i in n.inputs[:3]]; return n.outputs[0]
    tc = node("ShaderNodeTexCoord").outputs["Object"]

    def noise(scale, detail=5, rough=.6, stretch=None):
        n = node("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail; n.inputs["Roughness"].default_value = rough; v = tc
        if stretch:
            mp = node("ShaderNodeMapping"); L.new(tc, mp.inputs[0]); mp.inputs["Scale"].default_value = stretch; v = mp.outputs[0]
        L.new(v, n.inputs["Vector"]); return n.outputs["Fac"]
    fp = str(model).endswith("_fp")  # v0.1.7 (fp, round 14): a first-person weapon's own finer look (bake_fp_looks.py); the men's sheets are unchanged
    base = lin(colour); geo = node("ShaderNodeNewGeometry"); bev = node("ShaderNodeBevel", samples=8 if fp else 6); bev.inputs["Radius"].default_value = .004 if fp else {"shell": .004, "steel": .0025, "quilt": .004, "wood": .004}.get(kind, .003)
    dot = node("ShaderNodeVectorMath", operation="DOT_PRODUCT"); L.new(bev.outputs[0], dot.inputs[0]); L.new(geo.outputs["Normal"], dot.inputs[1]); edge = ramp(M("SUBTRACT", 1.0, dot.outputs["Value"]), .004, .10)
    ao = node("ShaderNodeAmbientOcclusion", samples=12); ao.inputs["Distance"].default_value = .10; A = ao.outputs["AO"]; cav = ramp(A, .95, .25); big, mid, fine = noise(5, 4), noise(22, 6), noise(140, 3)
    P3 = split(tc); height = M("MULTIPLY", fine, .0005); metal = M("ADD", 0.0, 0.0); order = M("ADD", 1.0, 0.0); dome = None
    if riv:
        d = None
        for p in riv[:34]:
            v = node("ShaderNodeVectorMath", operation="DISTANCE"); L.new(tc, v.inputs[0]); v.inputs[1].default_value = p; d = v.outputs["Value"] if d is None else M("MINIMUM", d, v.outputs["Value"])
        dome = M("SQRT", M("MAXIMUM", M("SUBTRACT", 1.0, M("POWER", M("DIVIDE", d, .0072), 2.0)), 0.0)); ring = M("MULTIPLY", ramp(d, .0125, .0078), ramp(d, .0066, .0078)); height = M("ADD", height, M("MULTIPLY", dome, .0046))
    if kind == "shell":  # pressed plate: growth rings, scratches, dents
        wave = M("SINE", M("ADD", M("MULTIPLY", P3[2], 34.0), M("MULTIPLY", noise(3.2, 3), 70.0))); scr = M("MAXIMUM", ramp(noise(8, 3, .7, (34, 5, 3)), .70, .76), ramp(noise(8, 3, .7, (4, 30, 22)), .72, .77))
        tone = M("ADD", M("ADD", .5, M("MULTIPLY", wave, .022)), M("MULTIPLY", M("SUBTRACT", mid, .5), .34)); tone = M("ADD", tone, M("MULTIPLY", M("SUBTRACT", big, .5), .30)); tone = M("ADD", M("SUBTRACT", tone, M("MULTIPLY", scr, .10)), M("MULTIPLY", edge, .10)); wear = M("ADD", M("ADD", mid, M("MULTIPLY", edge, .46)), M("MULTIPLY", scr, .22))
        if dome:
            tone = M("SUBTRACT", tone, M("MULTIPLY", ring, .16)); wear = M("ADD", wear, M("MULTIPLY", ramp(dome, .3, .9), .16))
        col = grey(tone); order = M("SUBTRACT", 1.0, M("MULTIPLY", ramp(wear, .46, 1.0), .96)); height = M("SUBTRACT", M("ADD", height, M("MULTIPLY", noise(13, 2), .0030)), M("MULTIPLY", scr, .0006)); rough = M("ADD", .46, M("MULTIPLY", mid, .24))
    elif kind == "quilt":  # wool over fleece, stitched in diamonds
        q, r = split(attr("loc")), split(attr("round")); ang = M("MULTIPLY", M("DIVIDE", M("ARCTAN2", q[1], q[0]), 2 * math.pi), r[0]); al = M("MULTIPLY", M("DIVIDE", q[2], r[1]), .75)

        def line(x):
            return M("ABSOLUTE", M("SUBTRACT", M("FRACT", x), .5))  # .5 on the seam
        warp = M("MULTIPLY", M("SUBTRACT", noise(16, 2), .5), .12); seam = M("MAXIMUM", line(M("ADD", M("ADD", ang, al), warp)), line(M("SUBTRACT", M("SUBTRACT", ang, al), warp))); puff = M("SQRT", M("MAXIMUM", M("SUBTRACT", 1.0, M("MULTIPLY", seam, 2.0)), 0.0)); folds = noise(6, 3, .5, (1.6, 1.6, .6))
        height = M("ADD", M("ADD", height, M("MULTIPLY", puff, .0075)), M("ADD", M("MULTIPLY", folds, .009), M("MULTIPLY", noise(420, 1), .0007))); tone = M("ADD", M("ADD", .42, M("MULTIPLY", puff, .17)), M("MULTIPLY", M("SUBTRACT", folds, .5), .25)); col = grey(M("ADD", M("ADD", tone, M("MULTIPLY", M("SUBTRACT", mid, .5), .22)), M("MULTIPLY", edge, .08))); rough = M("ADD", .84, M("MULTIPLY", mid, .10))
        if zone == 0: col = mix(1.0, base, mix(1.0, col, (2.0, 2.0, 2.0, 1), "MULTIPLY"), "MULTIPLY")  # v0.3.10: quilting the army doesn't paint (the knee pads)
    elif kind == "steel":
        bare = ramp(M("ADD", mid, M("MULTIPLY", edge, .5)), .66, .80); col = mix(ramp(big, .35, .7), tint(.72, .72, .74), base)
        if look in COATED and fp:  # v0.1.7 (fp, round 14: "flat, matte, blocky"): the coat a hand's length from the eye, in layers as a worn service finish is:
            # a satin coat (roughness about 0.3, not 0.5: a sheen that shows the shape of every face), mottled warmer and cooler; rubbed thin and paler where edges and hands
            # wear it; fine scratches through it; worn through to bright steel only in narrow lines on the sharpest edges; grime packed in the corners, rough and dark.
            scr = M("MAXIMUM", ramp(noise(9, 3, .7, (42, 42, 3)), .73, .775), ramp(noise(9, 3, .7, (3, 42, 42)), .745, .785)); fine2 = noise(260, 2)
            rub = ramp(M("ADD", M("MULTIPLY", mid, .55), M("MULTIPLY", edge, .75)), .50, .74); bare = ramp(M("ADD", M("MULTIPLY", mid, .45), M("MULTIPLY", edge, .9)), .80, .92)
            col = mix(ramp(big, .3, .75), tint(.84, .85, .88), tint(1.10, 1.08, 1.04)); col = mix(M("MULTIPLY", ramp(fine2, .35, .75), .12), col, tint(1.25, 1.24, 1.22))
            col = mix(M("MULTIPLY", rub, .6), col, lin((104, 103, 100))); col = mix(M("MULTIPLY", scr, .55), col, lin((128, 127, 124))); col = mix(bare, col, lin((176, 174, 170)))
            col = mix(M("MULTIPLY", cav, .62), col, lin((26, 21, 17))); metal = M("MAXIMUM", M("MULTIPLY", bare, .95), M("MULTIPLY", scr, .55))
            rough = M("ADD", M("SUBTRACT", M("SUBTRACT", M("SUBTRACT", M("ADD", .29, M("MULTIPLY", mid, .12)), M("MULTIPLY", rub, .06)), M("MULTIPLY", bare, .09)), M("MULTIPLY", scr, .05)), M("MULTIPLY", cav, .20))
            height = M("SUBTRACT", M("ADD", height, M("MULTIPLY", fine2, .00022)), M("MULTIPLY", scr, .00016))
        elif look in COATED:  # v0.1.5 (fp): pressed iron under a dark coat (blued, painted): the coat is not metal (a metal that dark reflects almost nothing and reads black);
            # where it is worn through at the edges the steel shows, bright and metal. Measured: a dark gun finish is about sRGB 60-70 and rough; bare steel about sRGB 150-170.
            col = mix(bare, col, lin((158, 156, 152))); col = mix(M("MULTIPLY", cav, .5), col, lin((30, 24, 20))); metal = M("MULTIPLY", bare, .95); rough = M("SUBTRACT", M("ADD", .40, M("MULTIPLY", mid, .18)), M("MULTIPLY", bare, .12))
        else:  # bare metal (steel, brass): the colour is what it reflects; v0.1.5 (fp): steel this side of sRGB 112 read as wet slate, so at least sRGB 165
            if look == "steel": col = mix(ramp(big, .35, .7), lin((128, 126, 122)), lin((176, 173, 168)))
            col = mix(bare, col, tint(2.0, 2.0, 1.95) if look != "steel" else lin((196, 194, 190))); col = mix(M("MULTIPLY", cav, .5), col, lin((30, 24, 20))); metal = M("ADD", .80 if look != "steel" else .92, 0.0); rough = M("SUBTRACT", M("ADD", .42, M("MULTIPLY", mid, .22)), M("MULTIPLY", bare, .14))
        if key == "sleeve":  # the holes: six round, every other row turned by half
            y0, y1, rad, zc = SLEEVE[model]; q = split(attr("loc")); pitch = .030 if rad > .03 else .026; n = round((y1 - y0 - .03) / pitch); row = M("DIVIDE", M("SUBTRACT", q[1], y0 + .015), pitch); ar = M("ADD", M("MULTIPLY", M("DIVIDE", M("ARCTAN2", q[0], M("SUBTRACT", q[2], zc)), 2 * math.pi), 6.0), M("FRACT", M("MULTIPLY", M("FLOOR", row), .5)))
            dy = M("MULTIPLY", M("SUBTRACT", M("FRACT", row), .5), pitch); da = M("MULTIPLY", M("SUBTRACT", M("FRACT", ar), .5), 2 * math.pi * rad / 6); dd = M("SQRT", M("ADD", M("MULTIPLY", dy, dy), M("MULTIPLY", da, da))); inside = M("MULTIPLY", M("GREATER_THAN", row, 0.0), M("LESS_THAN", row, float(n)))
            hole = M("MULTIPLY", ramp(dd, pitch * .36, pitch * .30), inside); lip = M("MULTIPLY", M("MULTIPLY", ramp(dd, pitch * .46, pitch * .40), ramp(dd, pitch * .34, pitch * .38)), inside); col = mix(M("MULTIPLY", lip, .5), col, tint(2.2, 2.2, 2.1)); col = mix(hole, col, (.004, .004, .004, 1)); height = M("SUBTRACT", height, M("MULTIPLY", hole, .004)); metal = M("MULTIPLY", metal, M("SUBTRACT", 1.0, hole)); rough = M("ADD", rough, M("MULTIPLY", hole, .4))
    elif kind == "cloth":
        folds = noise(7, 3, .5, (1.6, 1.6, .55)); height = M("ADD", height, M("ADD", M("MULTIPLY", folds, .008), M("MULTIPLY", noise(420, 1), .0009))); col = mix(ramp(folds, .32, .68), tint(.66, .66, .66), tint(1.28, 1.26, 1.2)); rough = M("ADD", .84, M("MULTIPLY", mid, .12)); col = mix(M("MULTIPLY", edge, .5), col, tint(1.9, 1.8, 1.65))
        if look == "sack":  # v0.3.10: sacking, a weave as coarse as a match is thick, scorched and oily where it grips
            weave = M("MULTIPLY", M("SINE", M("MULTIPLY", M("ADD", P3[0], P3[2]), 950.0)), M("SINE", M("MULTIPLY", M("ADD", P3[1], M("SUBTRACT", P3[2], P3[0])), 950.0))); height = M("ADD", height, M("MULTIPLY", weave, .0012)); col = mix(ramp(weave, -.2, .6), col, tint(1.22, 1.2, 1.14))
            col = mix(M("MULTIPLY", M("MULTIPLY", ramp(P3[2], .93, .86), ramp(mid, .32, .66)), .72), col, lin((46, 38, 30)))
    elif kind == "leather":
        col = mix(mid, tint(.62, .62, .62), tint(1.4, 1.35, 1.3)); col = mix(M("MULTIPLY", edge, .6), col, tint(2.1, 1.9, 1.7)); height = M("ADD", height, M("MULTIPLY", mid, .003)); rough = M("ADD", .50, M("MULTIPLY", mid, .3))
        if key == "boots":  # laces up the front
            fy = M("ABSOLUTE", M("SUBTRACT", M("ABSOLUTE", P3[1]), M("ADD", .186, M("MULTIPLY", P3[0], .12)))); bars = M("MULTIPLY", ramp(M("SINE", M("MULTIPLY", M("ADD", P3[0], M("MULTIPLY", P3[2], -1.0)), 330.0)), .2, .7), M("MULTIPLY", ramp(fy, .024, .019), M("MULTIPLY", ramp(P3[0], .075, .065), ramp(P3[2], .060, .075)))); col = mix(M("MULTIPLY", bars, .8), col, lin((30, 24, 20))); height = M("ADD", height, M("MULTIPLY", bars, .004))
        if look == "hide":
            col = mix(M("MULTIPLY", ramp(M("ADD", big, M("MULTIPLY", M("SUBTRACT", 1.0, P3[2]), .12)), .50, .68), .75), col, lin((34, 26, 20)))
    elif kind == "wood" and fp:  # v0.1.7 (fp, round 14: the stock read as a flat orange block): oiled hardwood seen close: dark and light grain in two sizes along the
        # length, darker and smoother where hands have oiled it, paler on the worn edges, dirt in the corners; a satin oil finish (rougher in the open grain).
        g = noise(14, 5, .6, (9, 9, 1.2)); g2 = noise(70, 3, .5, (34, 34, 1.6)); grain = ramp(M("ADD", M("MULTIPLY", g, .65), M("MULTIPLY", g2, .35)), .36, .66)
        col = mix(grain, lin((70, 43, 26)), lin((132, 88, 52))); col = mix(M("MULTIPLY", ramp(big, .55, .8), .35), col, lin((58, 36, 22))); col = mix(M("MULTIPLY", edge, .55), col, lin((158, 112, 70)))
        col = mix(M("MULTIPLY", cav, .6), col, lin((28, 19, 12))); rough = M("ADD", M("ADD", .34, M("MULTIPLY", M("SUBTRACT", 1.0, grain), .20)), M("MULTIPLY", cav, .15)); height = M("ADD", height, M("MULTIPLY", g2, .0004))
    elif kind == "wood":
        g = noise(14, 5, .6, (9, 9, 1.2)); col = mix(g, tint(.62, .58, .55), tint(1.35, 1.35, 1.3)); col = mix(M("MULTIPLY", edge, .4), col, tint(1.9, 1.7, 1.5)); rough = M("ADD", .42, M("MULTIPLY", g, .25))
    elif kind == "skin":
        col = mix(M("MULTIPLY", ramp(mid, .4, .75), .35), base, lin((150, 92, 74))); rough = M("ADD", .52, 0.0)
        if key == "face":  # a tired face: brows, shadow round the eyes, lips, stubble, grime
            ay = M("ABSOLUTE", P3[1]); fwd = ramp(P3[0], .085, .115)

            def across(z, w):
                return M("SUBTRACT", 1.0, sat(M("DIVIDE", M("ABSOLUTE", M("SUBTRACT", P3[2], z)), w)))

            def beside(a, b):
                return M("MULTIPLY", ramp(ay, a - .006, a + .004), ramp(ay, b + .006, b - .004))
            brow = M("MULTIPLY", M("MULTIPLY", sat(M("MULTIPLY", across(1.6745, .0062), 2.2)), beside(.014, .050)), M("ADD", .6, M("MULTIPLY", noise(190, 2), .8))); lids = M("MULTIPLY", across(1.654, .020), beside(.012, .050)); lips = M("MULTIPLY", sat(M("MULTIPLY", across(1.5815, .0105), 1.8)), ramp(ay, .030, .020)); stub = M("MULTIPLY", ramp(P3[2], 1.606, 1.588), M("ADD", .5, M("MULTIPLY", noise(260, 2), .8)))
            col = mix(M("MULTIPLY", stub, .42), col, lin((84, 68, 58))); col = mix(M("MULTIPLY", M("MULTIPLY", lids, fwd), .42), col, lin((112, 66, 56))); col = mix(M("MULTIPLY", M("MULTIPLY", lips, fwd), .65), col, lin((132, 74, 66))); col = mix(M("MULTIPLY", sat(brow), .85), col, lin((46, 34, 26))); col = mix(M("MULTIPLY", ramp(big, .50, .72), .45), col, lin((70, 56, 46)))
        col = mix(M("MULTIPLY", cav, .5), col, lin((92, 48, 38)))
    else:  # eyes: pale, with a dark iris
        iy, iz = M("SUBTRACT", M("ABSOLUTE", P3[1]), .0315), M("SUBTRACT", P3[2], 1.6535); d = M("SQRT", M("ADD", M("MULTIPLY", iy, iy), M("MULTIPLY", iz, iz))); col = mix(ramp(d, .0058, .0050), mix(M("MULTIPLY", cav, .2), base, lin((90, 60, 50))), lin((50, 44, 38))); col = mix(ramp(d, .0030, .0022), col, (.002, .002, .002, 1)); rough = M("ADD", .18, 0.0)
    if zone == 0 and kind not in ("eyes", "skin"):
        col = mix(M("MULTIPLY", cav, .55), col, (.010, .008, .006, 1))
    arm = node("ShaderNodeCombineColor"); L.new(ramp(A, .0, .85), arm.inputs[0]); L.new(rough, arm.inputs[1]); L.new(metal, arm.inputs[2]); node("ShaderNodeEmission", name="EM")
    for name, x in (("COL", col), ("ARM", arm.outputs[0]), ("CHIP", grey(sat(order))), ("ID", grey(zone / 8))):
        L.new(x, node("NodeReroute", name=name).inputs[0])
    bump = node("ShaderNodeBump"); bump.inputs["Distance"].default_value = 1.0; L.new(height, bump.inputs["Height"]); L.new(bev.outputs[0], bump.inputs["Normal"]); L.new(bump.outputs[0], node("ShaderNodeBsdfDiffuse", name="NOR").inputs["Normal"])
    node("ShaderNodeOutputMaterial", name="OUT"); N.active = node("ShaderNodeTexImage", name="TARGET"); return m


def bake(obj, mats, model, size):
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.use_denoising = False; sc.render.bake.margin = 12; sc.render.bake.use_selected_to_active = False; sc.render.threads_mode = "FIXED"; sc.render.threads = 10
    folder = common.own_set_dir(model, S.SET); os.makedirs(folder, exist_ok=True); bpy.ops.object.select_all(action="DESELECT"); obj.hide_render = obj.hide_viewport = False; obj.select_set(True); bpy.context.view_layer.objects.active = obj; got = {}
    for kind, samples in (("ID", 1), ("COL", 6), ("CHIP", 6), ("ARM", 6), ("NOR", 10)):
        t0 = time.time(); img = bpy.data.images.new(f"{model}.{kind}", size, size, alpha=True, float_buffer=True); img.colorspace_settings.name = "Non-Color"; sc.cycles.samples = samples
        for m in mats:
            nt = m.node_tree; nt.nodes["TARGET"].image = img; nt.nodes.active = nt.nodes["TARGET"]; out = nt.nodes["OUT"].inputs[0]
            if kind == "NOR":
                nt.links.new(nt.nodes["NOR"].outputs[0], out)
            else:
                nt.links.new(nt.nodes[kind].outputs[0], nt.nodes["EM"].inputs[0]); nt.links.new(nt.nodes["EM"].outputs[0], out)
        bpy.ops.object.bake(type="NORMAL" if kind == "NOR" else "EMIT"); a = np.empty(size * size * 4, np.float32); img.pixels.foreach_get(a); got[kind] = a.reshape(size, size, 4)[::-1].copy(); S.log(f"{model} {kind} {time.time() - t0:.0f}s")
    zone = np.rint(got["ID"][..., 0] * 8).astype(int); c = np.clip(got["COL"][..., :3], 0, 1); col = np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055); seen = {}; linear = lambda g: ((g + .055) / 1.055) ** 2.4
    for z in range(1, 6):  # painted surfaces were made as sRGB values: every zone is brought to a mean of sRGB 128, detail inside 90..170
        w = zone == z
        if w.any():
            g = c[w][:, 0]; g = np.clip(g - g.mean() + .5, 90 / 255, 170 / 255)
            for _ in range(8):
                g = np.clip(g + (.2159 - linear(g).mean()) / .95, 90 / 255, 170 / 255)
            col[w] = g[:, None]; seen[z] = round(float(linear(g).mean()), 3)
    S.log("zones, mean linear grey", seen); byte = lambda x: (np.clip(x, 0, 1) * 255 + .5).astype(np.uint8); n = got["NOR"].copy(); n[..., 3] = 1
    S.write_png_array(os.path.join(folder, "Diffuse.png"), byte(np.dstack([col, (zone > 0).astype(float)]))); S.write_png_array(os.path.join(folder, "arm.png"), byte(np.dstack([got["ARM"][..., :3], np.where(zone > 0, got["CHIP"][..., 0], 1.0)]))); S.write_png_array(os.path.join(folder, "nor_gl.png"), byte(n))
    half = np.stack([(zone == z).astype(float) for z in (2, 3, 4, 5)], -1).reshape(size // 2, 2, size // 2, 2, 4).mean((1, 3)); pick = np.zeros_like(half); np.put_along_axis(pick, half.argmax(-1)[..., None], (half.max(-1) > .49)[..., None].astype(float), -1); S.write_png_array(os.path.join(folder, "paint.png"), byte(pick))


# ------------------------------------------------------------------------------------------------ pictures

CLIPS = {"soldier_gunner": "soldier_gunner", "worker": "worker", "worker_hangar": "worker", "soldier_flyer": "worker"}  # whose clips a model is looked at in
SCHEMES = {"registry": ("302E2B", "4A4845", "CEC7BC", "E87C2F", "CEC7BC"), "limekiln": ("D3CCBE", "5A5752", "33312E", "BF3D27", "33312E")}


def review_mat(model, scheme="registry", worn=.28):
    """The game's paint, near enough to judge a model by: zone colours through the masks, chips where the order is below `worn`."""
    m = bpy.data.materials.new(f"review.{model}.{scheme}"); m.use_nodes = True; nt = m.node_tree; L = nt.links; bs = nt.nodes["Principled BSDF"]; d = common.own_set_dir(model, S.SET); C = [lin(tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))) for h in SCHEMES[scheme]]

    def tex(n, cs):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(d, n + ".png"), check_existing=False); t.image.colorspace_settings.name = cs; t.image.alpha_mode = "CHANNEL_PACKED"; return t

    def put(s, x):
        if isinstance(x, bpy.types.NodeSocket):
            L.new(x, s)
        else:
            s.default_value = x

    def mix(f, a, b, blend="MIX"):
        n = nt.nodes.new("ShaderNodeMix"); n.data_type = "RGBA"; n.blend_type = blend; put(n.inputs[0], f); put(n.inputs[6], a); put(n.inputs[7], b); return n.outputs[2]

    def math_(op, a, b=0.0):
        n = nt.nodes.new("ShaderNodeMath"); n.operation = op; put(n.inputs[0], a); put(n.inputs[1], b); return n.outputs[0]
    df, pt, ar = tex("Diffuse", "sRGB"), tex("paint", "Non-Color"), tex("arm", "Non-Color"); sp = nt.nodes.new("ShaderNodeSeparateColor"); L.new(pt.outputs[0], sp.inputs[0]); col = mix(sp.outputs[1], mix(sp.outputs[0], C[0], C[1]), C[2])
    at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = "restco"; xyz = nt.nodes.new("ShaderNodeSeparateXYZ"); L.new(at.outputs["Vector"], xyz.inputs[0]); col = mix(pt.outputs[1], mix(math_("MULTIPLY", sp.outputs[2], math_("GREATER_THAN", xyz.outputs[1], 0.0)), col, C[3]), C[4])
    paint = mix(1.0, col, mix(1.0, df.outputs[0], (4.63, 4.63, 4.63, 1), "MULTIPLY"), "MULTIPLY"); paint = mix(math_("LESS_THAN", ar.outputs[1], worn), paint, mix(math_("LESS_THAN", ar.outputs[1], worn * .45), (.07, .06, .05, 1), (.42, .38, .31, 1)))
    L.new(mix(df.outputs[1], df.outputs[0], paint), bs.inputs["Base Color"]); s2 = nt.nodes.new("ShaderNodeSeparateColor"); L.new(ar.outputs[0], s2.inputs[0]); L.new(s2.outputs[1], bs.inputs["Roughness"]); L.new(s2.outputs[2], bs.inputs["Metallic"])
    nm = nt.nodes.new("ShaderNodeNormalMap"); L.new(tex("nor_gl", "Non-Color").outputs[0], nm.inputs["Color"]); L.new(nm.outputs[0], bs.inputs["Normal"]); return m


def review(arm, finals, out, clips):
    """One row a kind: at rest, each clip, LOD1, LOD2, and one in another scheme. Then the first kind close."""
    cam = S.render_setup(); bpy.data.objects["ground"].data.materials[0].node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.16, .14, .11, 1); sc = bpy.context.scene; sc.cycles.samples = 14
    for k, (model, lods) in enumerate(finals.items()):
        mats = {s: review_mat(model, s) for s in SCHEMES}
        for o in lods:
            at = o.data.attributes.new("restco", "FLOAT_VECTOR", "POINT"); at.data.foreach_set("vector", np.array([v.co[:] for v in o.data.vertices], np.float32).ravel()); o.hide_render = True
        for j, clip in enumerate(clips + ["LOD1", "LOD2", "LIME"]):
            lod = lods[int(clip[3])] if clip.startswith("LOD") else lods[0]; rig = arm.copy(); sc.collection.objects.link(rig); v = lod.copy(); v.data = lod.data.copy(); v.data.materials.clear(); v.data.materials.append(mats["limekiln" if clip == "LIME" else "registry"]); sc.collection.objects.link(v); v.hide_render = False; v.parent = rig; v.modifiers["Armature"].object = rig; c, f = clip.split("@") if "@" in clip else ("idle" if model in CLIPS and model != "soldier_gunner" else "aim", "0.5")
            if clip != "rest":
                S.pose_rig(rig, S.clip_skin_matrices(f"{CLIPS.get(model, 'soldier_rifle')}_{c}", float(f)))
            rig.location = (k * -1.9, -j * 1.35, 0); v["col"] = j; v["row"] = k
    n = len(clips) + 3; mid = (-.9 * (len(finals) - 1), -(n - 1) * .675, .9); bpy.context.view_layer.update(); tag = "_".join(m.split("_")[-1] for m in finals)
    S.shoot(cam, os.path.join(out, f"{tag}_row.png"), mid, 14, 12, 8.5 + n, res=(1900, 700), lens=62); S.shoot(cam, os.path.join(out, f"{tag}_rowback.png"), mid, 194, 16, 8.5 + n, res=(1900, 700), lens=62)
    for r in [o for o in sc.objects if "col" in o]:
        r.hide_render = r["col"] > 0 or r["row"] > 0
    S.shoot(cam, os.path.join(out, f"{tag}_rest.png"), (0, 0, .98), 22, 6, 3.6, res=(900, 1200), lens=58); S.shoot(cam, os.path.join(out, f"{tag}_restback.png"), (0, 0, .98), 205, 8, 3.6, res=(900, 1200), lens=58); S.shoot(cam, os.path.join(out, f"{tag}_face.png"), (.05, 0, 1.60), 25, 4, 1.5, res=(900, 800), lens=70); S.log("pictures", out)
