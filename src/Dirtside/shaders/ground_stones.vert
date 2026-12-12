#version 450

// Clods of thrown earth, lumps of chalk (Build 5: pumice and tephra) and field stones (on dead ground basalt): one broken lump, turned, squashed and sunk by its number, where the ground
// was torn up or is stony. The largest come first, so the far view simply draws fewer.
#include "lighting.glsl"
#include "ground_common.glsl"

invariant gl_Position;
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 bodyPosition;
layout(location = 2) out vec4 colour;   // w sits this deep in its own shadow

float hash(uint n) { n ^= n >> 16; n *= 0x7feb352du; n ^= n >> 15; n *= 0x846ca68bu; n ^= n >> 16; return float(n >> 8) / 16777216.0; }
const float G = 0.525731, H = 0.850651;
const vec3 BALL[12] = vec3[](vec3(-G, H, 0), vec3(G, H, 0), vec3(-G, -H, 0), vec3(G, -H, 0), vec3(0, -G, H), vec3(0, G, H), vec3(0, -G, -H), vec3(0, G, -H), vec3(H, 0, -G), vec3(H, 0, G), vec3(-H, 0, -G), vec3(-H, 0, G));

// v0.3.8 (speed back, ground P8): a stone a few pixels wide is drawn as the 8-triangle hull of six of its twelve corners (GroundPass's third index range: 0, 1, 2, 3, 4
// and 6, wound outward as the rest). On its way there, between look.frames.stoneHull pixels and half as much again, each of the other six corners slides onto the
// hull corner it folds into (STONE_FOLD) while the whole grows by STONE_HULL_GROW (so on average it covers as many pixels as the full lump). At the switch the full
// lump already is that hull, the same corners by the same sums: no pop.
const int STONE_FOLD[12] = int[](0, 1, 2, 3, 4, 0, 6, 1, 3, 4, 6, 2);
#define STONE_HULL_GROW 1.339

const ivec2 EDGE[30] = ivec2[](ivec2(0, 11), ivec2(5, 11), ivec2(0, 5), ivec2(1, 5), ivec2(0, 1), ivec2(1, 7), ivec2(0, 7), ivec2(7, 10), ivec2(0, 10), ivec2(10, 11), ivec2(5, 9), ivec2(1, 9), ivec2(4, 11), ivec2(4, 5), ivec2(2, 10), ivec2(2, 11), ivec2(6, 7), ivec2(6, 10), ivec2(1, 8), ivec2(7, 8), ivec2(3, 9), ivec2(4, 9), ivec2(3, 4), ivec2(2, 4), ivec2(2, 3), ivec2(2, 6), ivec2(3, 6), ivec2(6, 8), ivec2(3, 8), ivec2(8, 9));

void main()
{
    int count = int(pc.misc.x), cell = int(pc.misc.y) + gl_InstanceIndex / count, i = gl_InstanceIndex % count;
    Patch p = patches[cell]; float want = p.place.w;
    uvec2 at = uvec2(ivec2(floor((p.place.xy + pc.origin.xy) / 8.0 + 0.5)) + 4096); uint seed = at.x * 83492791u ^ at.y * 29349663u;
    vec2 r = fract(vec2(0.7548776662, 0.5698402910) * float(i + 1) + vec2(hash(seed), hash(seed + 1u))); uint me = seed + uint(i) * 2654435761u;
    vec2 m = r * p.place.z; gl_Position = vec4(0.0, 0.0, -1.0, 1.0); worldPosition = bodyPosition = vec3(0.0); colour = vec4(0.0);
    float size = 0.21 * pow(1.0 - float(i) / 900.0, 7.0) * mix(0.5, 1.35, hash(me + 1u)) + 0.014;
    size *= clamp((want - float(i)) / (0.2 * want), 0.0, 1.0); if (size < 0.01) return;
    // v0.3.8 (speed back, ground P8): pc.misc.w: look.frames.stoneHull (pixels) in the far lumps' draw, minus it in the hulls' draw, 0 near the eye (worn lumps). Each
    // stone is in one of the two by its own width on screen (from its cell corner's height: the same in every vertex and pass), the other skips it before any read.
    float hullBelow = abs(pc.misc.w), fold = 0.0;
    if (hullBelow > 0.0)
    {
        float px = 2.0 * size / max(distance(frame.camera.xyz, vec3(p.place.x + m.x, baseAt(p, ivec2(0)), p.place.y + m.y)) * pc.misc.z, 1e-6);
        if ((pc.misc.w < 0.0) != (px < hullBelow)) return;
        fold = 1.0 - smoothstep(hullBelow, hullBelow * 1.5, px);
    }
    vec4 kind = textureLod(baseKinds, kindUv(p, m), 0.0), soil = vec4(0.0); float y = baseBetween(p, m), rise = 0.0;
    if (p.layers.y >= 0.0) { vec3 uv = changeUv(p, m); vec2 shape = textureLod(changeShape, uv, 0.0).rg; if (shape.g < TRENCH_TOP + 0.3) return; rise = shape.r; y += rise; soil = textureLod(changeSoil, uv, 0.0); }
    float shore = (kind.g - 0.5) * 32.0; float thrown = smoothstep(0.25, 0.9, soil.r) * (1.0 - smoothstep(0.75, 1.0, soil.g) * 0.35) * smoothstep(-1.0, -0.2, rise), stony = max(smoothstep(0.45, 1.0, kind.a) * 0.22, smoothstep(-5.0, -1.0, shore) * 0.5) * (1.0 - soil.r);
    float pick = hash(me); if (pick > max(thrown * 0.85, stony) || shore > -0.2) return;
    bool clod = pick < thrown * 0.85;
    // Twelve corners pulled in and out, and the middles of the edges between them slightly proud: a broken, worn lump.
    vec3 v;
    if (gl_VertexIndex < 12)
    {
        v = BALL[gl_VertexIndex] * (0.62 + 0.60 * hash(me * 31u + uint(gl_VertexIndex)));
        if (fold > 0.0) { int to = STONE_FOLD[gl_VertexIndex]; v = mix(v, BALL[to] * (0.62 + 0.60 * hash(me * 31u + uint(to))), fold); }
    }
    else { ivec2 e = EDGE[gl_VertexIndex - 12]; v = (BALL[e.x] * (0.62 + 0.60 * hash(me * 31u + uint(e.x))) + BALL[e.y] * (0.62 + 0.60 * hash(me * 31u + uint(e.y)))) * (0.50 + 0.20 * hash(me * 17u + uint(gl_VertexIndex))); }
    v.y *= mix(0.5, 0.85, hash(me + 2u)); v.x *= mix(0.65, 1.35, hash(me + 3u)); float a = hash(me + 4u) * 6.2831853; v.xz = mat2(cos(a), sin(a), -sin(a), cos(a)) * v.xz; bodyPosition = v * 3.0 + hash(me + 5u) * 40.0;
    vec3 q = vec3(p.place.x + m.x, y + size * mix(-0.40, 0.15, hash(me + 6u)), p.place.y + m.y) + v * (size * mix(1.0, STONE_HULL_GROW, fold));
    float chalk = step(hash(me + 7u), clod ? soil.a * 0.45 + 0.02 : 0.10);
    vec3 c = clod ? mix(LOOK(LOOK_CLOD_DARK), LOOK(LOOK_CLOD_LIGHT), hash(me + 8u)) : mix(LOOK(LOOK_STONE_DARK), LOOK(LOOK_STONE_LIGHT), hash(me + 8u));
    c = mix(c, LOOK(LOOK_STONE_CHALK) * lookRatio(LOOK(LOOK_TEPHRA), LOOK(LOOK_STONE_CHALK)), chalk * 0.85); // pale lumps are pumice and dug tephra (Build 5)
    if (!clod) c *= mix(lookRatio(LOOK(LOOK_BASALT), LOOK(LOOK_CLOD_DARK)), vec3(1.0), clamp(living(p.place.xy + m + pc.origin.zw, y, kind.b, kind.g) + chalk, 0.0, 1.0)); // field stones on dead ground are basalt
    c *= 1.0 - 0.75 * soil.b * step(0.35, soil.b);
    colour = vec4(c, v.y); worldPosition = q; gl_Position = pc.viewProj * vec4(q, 1.0);
}
