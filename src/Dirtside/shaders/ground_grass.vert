#version 450

// Grass: tufts of real blades, standing where the ground says grass grows. No vertex buffers: the tuft's place, size, lean and colour
// come from its number. The first n tufts of a cell are always spread evenly, so fewer are drawn far away without gaps.
#include "lighting.glsl"
#include "ground_common.glsl"

#define BLADES 7
invariant gl_Position;
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 sunlit;    // light that the sky's shade (SSAO) does not touch
layout(location = 2) out vec4 skylit;    // w haze: share of the blade's own light that arrives
layout(location = 3) out vec3 air;       // light the air adds
#ifdef RT
layout(location = 4) out vec3 sunOnly;   // RT: the sun's own share, before its shadow: the pixel traces that (ground_grass.frag)
#endif

float hash(uint n) { n ^= n >> 16; n *= 0x7feb352du; n ^= n >> 15; n *= 0x846ca68bu; n ^= n >> 16; return float(n >> 8) / 16777216.0; }

#ifdef RT
// Grass covers most of the screen with slivers: it is lit at its corners, the pixels only mix.
// RT: the sun's shadow is not looked up here any more (never a ray a corner): the pixel traces one ray and dims the sun's share (ground_grass.frag).
#else
// Grass covers most of the screen with slivers: it is lit at its corners, the pixels only mix. One soft look into the nearest shadow map.
float sunAt(vec3 p)
{
    for (int c = 0; c < CASCADE_COUNT; c++)
    {
        float texel = frame.cascadeInfo[c].x; vec4 sc = frame.cascade[c] * vec4(p + vec3(0.0, texel * 1.5, 0.0) + frame.sunDirection.xyz * texel, 1.0);
        if (max(abs(sc.x), abs(sc.y)) < CASCADE_USABLE_EDGE && sc.z >= 0.0 && sc.z <= 1.0)
            return texture(shadowMapCompare, vec4(sc.xy * 0.5 + 0.5, float(c), sc.z));
    }
    return 1.0;
}
#endif

// v0.3.8 (shore, G20): a low sun seen through the blade: the same lobe as light through blood (liquid_look.glsl), strongest looking straight into the sun and more
// at the thin tips (tip 0 at the foot .. 1 at the tip), x look.shore.grassThrough. It goes with the sun's own share, so the pixel's traced shadow (RT) or the
// shadow map takes it away where the blade is in shade.
float backlit(vec3 look, vec3 l, float tip) { return frame.lookShore.z * 0.55 * pow(max(dot(look, l), 0.0), 4.0) * mix(0.35, 1.0, tip); }

void light(vec3 p, vec3 n, vec3 albedo, float open, float tip)
{
#ifdef RT
    vec3 l = frame.sunDirection.xyz; float sun = volumeSunTransmittance(p) * cloudShade(p);
    float through = max((dot(n, l) + 0.27) / 1.27, 0.0); vec3 d = p - frame.camera.xyz; float far = length(d);
    through += backlit(d / max(far, 1e-4), l, tip); // v0.3.8 (shore, G20)
    sunOnly = albedo * through * sun * frame.sunColour.rgb; sunlit = vec3(0.0); skylit = vec4(albedo * open * mix(frame.groundColour.rgb, frame.skyColour.rgb, n.y * 0.5 + 0.5), 1.0);
#else
    vec3 l = frame.sunDirection.xyz; float sun = sunAt(p) * volumeSunTransmittance(p) * cloudShade(p);
    float through = max((dot(n, l) + 0.27) / 1.27, 0.0); vec3 d = p - frame.camera.xyz; float far = length(d);
    through += backlit(d / max(far, 1e-4), l, tip); // v0.3.8 (shore, G20)
    sunlit = albedo * through * sun * frame.sunColour.rgb; skylit = vec4(albedo * open * mix(frame.groundColour.rgb, frame.skyColour.rgb, n.y * 0.5 + 0.5), 1.0);
#endif
    for (uint lightBits = pointLightsAt(p); lightBits != 0u; lightBits &= lightBits - 1u) // v0.1.3 (perf, playtest 13): only the lights that may reach p, and none past its reach
    {
        int i = findLSB(lightBits);
        vec4 lp = frame.pointLights[i * 2]; vec3 to = lp.xyz - p; float d2 = dot(to, to); if (d2 >= lp.w * lp.w) continue; float window = clamp(1.0 - pow(d2 / (lp.w * lp.w), 2.0), 0.0, 1.0);
        sunlit += albedo * (0.4 + 0.6 * max(dot(n, to * inversesqrt(max(d2, 1e-4))), 0.0)) * frame.pointLights[i * 2 + 1].rgb * window * window / (d2 + 1.0);
    }
    air = hazed(vec3(0.0), p); skylit.w = clamp(dot(hazeKeep(p), vec3(1.0 / 3.0)), 0.0, 1.0); // v0.2 (Step 2a): was hazed(1) - air, the same
}

void main()
{
    int count = int(pc.misc.x), cell = int(pc.misc.y) + gl_InstanceIndex / count, i = gl_InstanceIndex % count;
    Patch p = patches[cell]; float want = p.place.w;
    uvec2 at = uvec2(ivec2(floor((p.place.xy + pc.origin.xy) / 8.0 + 0.5)) + 4096); uint seed = at.x * 73856093u ^ at.y * 19349663u;
    vec2 r = fract(vec2(0.7548776662, 0.5698402910) * float(i + 1) + vec2(hash(seed), hash(seed + 1u))); r = fract(r + 0.11 * (vec2(hash(seed + uint(i) * 97u), hash(seed + uint(i) * 89u + 7u)) - 0.5)); uint me = seed + uint(i) * 2654435761u;
#ifdef RT
    vec2 m = r * p.place.z; gl_Position = vec4(0.0, 0.0, -1.0, 1.0); worldPosition = sunlit = sunOnly = air = vec3(0.0); skylit = vec4(0.0);
#else
    vec2 m = r * p.place.z; gl_Position = vec4(0.0, 0.0, -1.0, 1.0); worldPosition = sunlit = air = vec3(0.0); skylit = vec4(0.0);
#endif

    vec4 kind = textureLod(baseKinds, kindUv(p, m), 0.0), soil = vec4(0.0); float y = baseBetween(p, m);
    vec2 wrapped = p.place.xy + m + pc.origin.xy, whole = p.place.xy + m + pc.origin.zw; vec4 mid = textureLod(NOISE, wrapped.yx / 16.0, 0.0);
    if (p.layers.y >= 0.0) { vec3 uv = changeUv(p, m); vec2 shape = textureLod(changeShape, uv, 0.0).rg; if (shape.g < TRENCH_TOP + 0.15) return; y += shape.r; soil = textureLod(changeSoil, uv, 0.0); }
    float road = (1.0 - kind.r) * 8.0, shore = (kind.g - 0.5) * 32.0;
    float grows = (1.0 - smoothstep(0.15, 0.75, soil.r)) * smoothstep(1.3, 3.0, road + (mid.b - 0.5) * 2.0 + 1.2 * smoothstep(0.4, 0.0, road)) * (1.0 - smoothstep(-4.0, -1.0, shore)) * (1.0 - 0.6 * soil.b);
    grows *= 1.0 - 0.85 * smoothstep(0.3, 0.9, kind.a + (mid.g - 0.5) * 0.9); grows *= 1.0 - 0.8 * smoothstep(0.55, 1.0, kind.b + (mid.r - 0.5) * 0.7);
    grows *= 0.35 + 0.95 * smoothstep(0.25, 0.65, mid.b);                                            // it stands in tussocks
    // Build 5 (item 32): fungal tufts where the planet lives; on dead ash only a few (look "ground" ashTufts), grey with ash.
    float alive = living(whole, y, kind.b, kind.g); grows *= mix(frame.lookTufts.y, 1.0, alive);
    if (hash(me) > grows) return;

    vec3 root = vec3(p.place.x + m.x, y, p.place.y + m.y); float far = distance(root, frame.camera.xyz), pixel = far * pc.misc.z;
    float size = mix(0.22, 0.56, hash(me + 1u)) * (0.75 + 0.6 * kind.b + 0.35 * mid.g) * clamp((want - float(i)) / (0.22 * want), 0.0, 1.0) * frame.lookTufts.z;
    float laid = max(soil.g, soil.b * 0.8); float burnt = smoothstep(0.1, 0.6, soil.b);
    size *= (1.0 - 0.35 * laid) * (1.0 - 0.45 * burnt); if (size < 0.02) return;

    int blade = gl_VertexIndex / 5, v = gl_VertexIndex % 5; uint b = me + uint(blade + 5) * 374761393u;
    float turn = hash(b) * 6.2831853, t = v < 2 ? 0.0 : v < 4 ? 0.55 : 1.0, side = v == 4 ? 0.0 : (v & 1) == 0 ? -1.0 : 1.0;
    vec2 out_ = vec2(cos(turn), sin(turn)); float spread = 0.10 + 0.10 * hash(b + 1u);
    vec3 foot = root + vec3(hash(b + 2u) - 0.5, 0.0, hash(b + 3u) - 0.5).xyz * vec3(0.30, 0.0, 0.30); foot.y -= 0.015;
    // Gusts walk over the field; each blade also trembles by itself.
    // v0.1.7 (item 6): the one wind (frame.wind: its way, and how far the air has gone), so gusts walk the way the smoke drifts and turn with it.
    // v0.3.8 (shore, G21): the gust field is gustAt (ground_common.glsl), which the glowing plants bend by too; how far they sway is look.shore.plantSway.
    float gust = gustAt(wrapped);
    vec2 wind = (frame.wind.xy * (0.10 + 0.75 * gust) + out_.yx * 0.10 * sin(frame.camera.w * (3.0 + 2.0 * hash(b + 4u)) + turn * 5.0) * (0.3 + gust)) * frame.lookShore2.y + 1.7 * craftWash(root.xz, hash(b + 4u)); // v0.3.10: laid flat under an aircraft's fans
    float high = size * (0.65 + 0.7 * hash(b + 5u)), lean = 0.30 + 0.55 * hash(b + 6u) + 1.1 * laid;
    vec2 over = (out_ * lean + wind * (1.0 - 0.75 * laid)) * high; float drop = 1.0 / sqrt(1.0 + dot(over, over) / (high * high) * 0.9);
    vec2 bendAt = over * t * t * (1.0 + 1.6 * frame.lookTufts.w); vec3 q = foot + vec3(bendAt.x, high * t * mix(1.0, drop, t) * (1.0 - 0.45 * frame.lookTufts.w * t * t), bendAt.y); // curl: fungal fronds fold over at the tip
    vec3 view = normalize(frame.camera.xyz - root); vec3 along = normalize(vec3(over.x * 2.0 * t, high * drop, over.y * 2.0 * t) + 1e-4);
    // Blades thinner than a pixel would glitter: they widen with distance and there are fewer of them.
    vec3 across = normalize(cross(along, mix(vec3(-out_.y, 0.15, out_.x), view, 0.5)) + 1e-5);
    float width = max(mix(0.006, 0.012, hash(b + 7u)) * (1.0 + 2.5 * frame.lookTufts.w), pixel * 0.62) * (1.0 - 0.35 * t); // curled fronds are fat
    q += across * side * width;

    vec3 face = normalize(cross(across, along)); if (dot(face, view) < 0.0) face = -face;
    vec3 normal = normalize(mix(face, vec3(0.0, 1.0, 0.0), 0.75));
    float straw = smoothstep(0.62, 0.95, hash(b + 8u) * 0.75 + mid.g * 0.45 - kind.b * 0.2);
    vec3 c = mix(mix(LOOK(LOOK_BLADE_DAMP), LOOK(LOOK_BLADE_GREEN), hash(b + 9u)), LOOK(LOOK_BLADE_STRAW), straw);
    c *= grassTone(whole, wrapped, kind.b, 0.0) * (0.86 + 0.3 * hash(me + 3u));
    vec3 tint = mix(lookRatio(LOOK(LOOK_WILD_ASH), LOOK(LOOK_FUNGUS_MAT)), mix(vec3(1.0), lookRatio(LOOK(LOOK_FUNGUS_FLESH), LOOK(LOOK_FUNGUS_MAT)), step(0.8, hash(me + 11u)) * t), alive);
    tint = mix(tint, lookRatio(LOOK(LOOK_TRODDEN), LOOK(LOOK_FUNGUS_MAT)), clamp(soil.g * 0.85, 0.0, 1.0)); c = mix(c, LOOK(LOOK_BLADE_BURNT), burnt * 0.93);
    // Far tufts lose their own colour: single pale blades would sparkle.
    c = mix(c, LOOK(LOOK_BLADE_FAR) * grassTone(whole, wrapped, kind.b, 0.0), smoothstep(60.0, 300.0, far) * 0.85 * (1.0 - burnt));
    c *= mix(tint, vec3(1.0), burnt * 0.93);
    c = mix(vec3(dot(c, vec3(0.3, 0.6, 0.1))), c, 0.70) * 0.92; light(q, normal, c * mix(0.75, 1.15, t), mix(0.62, 1.0, t), t); worldPosition = q; gl_Position = pc.viewProj * vec4(q, 1.0);
}
