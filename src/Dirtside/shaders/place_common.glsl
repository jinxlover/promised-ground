// Places (buildings, machines, piles): src/Dirtside/Places/PlacePass.cs. One draw a kind and level; every instance is animated,
// built, filled and damaged here from a few numbers.
#ifndef PLACE_COMMON_GLSL
#define PLACE_COMMON_GLSL
#ifndef PLACE_SET
#define PLACE_SET 0
#endif

layout(push_constant) uniform PlacePush
{
    mat4 viewProj;
    vec4 misc;    // x time (s), yz screen size (px)
} pc;

struct Part { vec4 pivot; vec4 axis; vec4 how; }; // pivot xyz, w type; axis xyz; how: x rate, y amp
layout(std430, set = PLACE_SET, binding = 2) readonly buffer Parts { mat4 prevViewProj; mat4 steadyViewProj; Part parts[]; };  // steady: this frame, without jitter

#ifdef STAGE_VERTEX
layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec2 inUv;
layout(location = 2) in vec4 inNormal;
layout(location = 3) in vec4 inTangent;
layout(location = 4) in vec4 inColour; // own light, soot, openness, 1 - wear
layout(location = 5) in uvec4 inWhat;  // layer, part, step, -
// per instance
layout(location = 6) in vec4 iPlace;   // xyz, w yaw
layout(location = 7) in vec4 iState;   // built, health, busy, full
layout(location = 8) in vec4 iMove;    // phase, previous phase, seed, first part
layout(location = 9) in vec4 iTint;    // what it holds: rgb, w height of the place (m)
layout(location = 10) in vec4 iLight;  // x its lamps (0..1), y its fires (0..1), z size (1 as built), w 0 ours, 1 grown (a bug work), 2 a vent's glow (GrownLook)
layout(location = 11) in vec4 iCut;    // v0.1.2 (cutaway W3): x the cut's height (its own metres), y the dithered band, z 1 cut away (0: whole; v0.3.10: -1 or -2 sloped, x and y its rise a metre along its own x and z; -2 red lamps), w -

mat3 yawMatrix(float a) { float s = sin(a), c = cos(a); return mat3(vec3(c, 0, -s), vec3(0, 1, 0), vec3(s, 0, c)); }

vec3 turnAbout(vec3 v, vec3 k, float a) { float c = cos(a); return v * c + cross(k, v) * sin(a) + k * dot(k, v) * (1.0 - c); }

// One vertex of a moving part at `phase`; n and t turn along.
vec3 movePart(vec3 p, uint part, float stepAt, float phase, float busy, float full, inout vec3 n, inout vec3 t, inout vec2 uv)
{
    if (part == 0u) return p;
    Part q = parts[uint(iMove.w) + part - 1u];
    int type = int(q.pivot.w); vec3 k = q.axis.xyz; float rate = q.how.x, amp = q.how.y;
    if (type == 1 || type == 2)
    {
        float a = type == 1 ? phase * rate : amp * sin(phase * rate * 6.2831853) * min(1.0, busy * 3.0);
        n = turnAbout(n, k, a); t = turnAbout(t, k, a);
        return q.pivot.xyz + turnAbout(p - q.pivot.xyz, k, a);
    }
    if (type == 3)
    {
        float f = fract(phase * rate);
        // a hammer: slow up, hard down, a moment on the anvil. Negative amp: an even hoist up and back
        float s = amp > 0.0 ? smoothstep(0.62, 0.74, f) * (1.0 - smoothstep(0.80, 1.0, f)) : 0.5 - 0.5 * cos(f * 6.2831853);
        return p - k * amp * s;
    }
    if (type == 4) { uv.y += phase * rate; return p; }
    if (type == 5)
    {
        if (full <= 0.002) return q.pivot.xyz - vec3(0, 0.5, 0);
        vec3 d = p - q.pivot.xyz; float h = pow(full, 0.6), w = mix(0.35, 1.0, pow(full, 0.4));
        n = normalize(vec3(n.x / w, n.y / h, n.z / w));
        return q.pivot.xyz + d * vec3(w, h, w);
    }
    if (type == 6) return stepAt < full ? p : q.pivot.xyz - vec3(0, 0.5, 0);
    if (type == 7)
    {
        int i = int(stepAt * 9.0); float c = (float((i * 4) % 9) + 0.5) / 9.0;
        return stepAt < full ? p + k * (fract(c + phase * rate / amp) - c) * amp : q.pivot.xyz - vec3(0, 0.5, 0);
    }
    if (stepAt > 0.0 && stepAt >= full) return q.pivot.xyz - vec3(0, 0.5, 0); // v0.3.10 (art-field): what lies on an opening part (a bomb on its hoist) goes with Full, as on a pile
    return p + k * amp * busy; // 8: opens with Busy
}

vec3 placeWorld(vec3 local)
{
    vec3 p = local * iLight.z; if (iCut.z < -0.5) p.y += dot(p.xz, iCut.xy); // v0.3.10 (v0310-picture): a piece of an airstrip lies along its slope (PlacePass.AddRays does the same)
    return iPlace.xyz + yawMatrix(iPlace.w) * p;
}
// Foundations: what stands on the ground at y 0 reaches down into it, so slopes never show a gap. Not grown works (v0.1.1, bugwire W2): they are made
// sitting in the land as the rules leave it (a heap's skirts, a crater's floor, a dig's cut go below their middle by design), nor the glow pieces.
vec3 founded(vec3 p) { if (p.y < 0.004 && inWhat.y == 0u && iLight.w < 0.5) p.y -= 1.2; return p; }
// What the fragment stages need to draw a grown work: x what it is (Light.W: 0 ours, 1 grown, 2 a glow piece), y its face's code byte (PlaceVertex.Spare).
uvec2 grownOf() { return uvec2(uint(iLight.w + 0.5), inWhat.w); }
#endif

#ifdef STAGE_FRAGMENT
float placeHash(vec3 p) { p = fract(p * 0.1031); p += dot(p, p.yzx + 33.33); return fract((p.x + p.y) * p.z); }
float placeNoise(vec3 p)
{
    vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(placeHash(i), placeHash(i + vec3(1, 0, 0)), f.x), mix(placeHash(i + vec3(0, 1, 0)), placeHash(i + vec3(1, 1, 0)), f.x), f.y),
               mix(mix(placeHash(i + vec3(0, 0, 1)), placeHash(i + vec3(1, 0, 1)), f.x), mix(placeHash(i + vec3(0, 1, 1)), placeHash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

// v0.1.2 (cutaway W3, Places/CutAway.cs): a building cut away by a height. Above cut.x it is gone, in a thin band (cut.y) dithered on a 4x4 grid so the edge is
// no ruled line. Only the camera's passes cut (push misc.w 1: prepass, velocity, colour); the shadow cascades (misc.w 0) keep the whole building, so the rooms stay
// in the shade of their own upper floors. The same test in every camera pass, so the prepass and the colour agree.
float placeDither(vec2 frag)
{
    const float bayer[16] = float[16](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
    ivec2 p = ivec2(frag) & 3; return (bayer[p.y * 4 + p.x] + 0.5) / 16.0;
}
bool placeCutAway(vec3 local, vec4 cut) { return pc.misc.w > 0.5 && cut.z > 0.5 && local.y > cut.x + (placeDither(gl_FragCoord.xy) - 0.5) * cut.y; }

// v0.1.1 (bugwire W2): a grown bug work. Each face carries a code (PlaceVertex.Spare = growth << 3 | optional, tools/blender/bugworks/grown.py, the first
// vertex's: Vulkan's provoking vertex). It shows by growth order up to `built` (the frame first, the life last); hurt takes growth away in reverse (the life
// first; the frame stands to the last, a fifth); the seed leaves out about two in five of the optional groups 1..7, so no two look alike. The renders
// (bugworks/pictures.py to_mesh) do the same. Returns how much growth is left above this face (negative: not there).
bool grownLeftOut(uint group, float seed) { return group != 0u && fract(sin((seed * 3.7 + 1.0) * 12.9898 + float(group) * 78.233 + 1.3) * 43758.5453) < 0.4; }
float grownKeep(vec4 state) { return min(state.x, state.y < 0.999 ? 0.2 + 0.8 * clamp(state.y, 0.0, 1.0) : 1.0); }
float grownGrowth(uint code) { return float(code >> 3u) / 31.0; }
float grownThere(uint code, vec4 state, float seed) { return grownLeftOut(code & 7u, seed) ? -1.0 : grownKeep(state) - grownGrowth(code) + 1e-4; }
// Ours or grown, as the instance says (grown.x: 1 grown; 2, a glow piece, is always whole).
float placeOrGrown(vec3 local, vec4 state, float height, float seed, uvec2 grown);

// Below `built` 1 a place rises course by course, some panels ahead of others; below half health it breaks from the top down.
// Returns metres under the edge (negative: not there).
float placeThere(vec3 local, vec4 state, float height, float seed)
{
    float under = 1000.0;
    if (state.x < 0.999)
    {
        vec3 c = floor(local / vec3(0.62, 0.5, 0.62) + 0.001); float ahead = placeHash(c + seed * 17.0) * 1.1 - 0.55;
        under = state.x * (height + 1.4) - 0.7 + ahead - (c.y + 1.0) * 0.5;
    }
    if (state.y < 0.5)
    {
        // Broken in lumps, not cut out of paper: the edge and the shell holes follow crooked blocks, with crumbs on top.
        vec3 bent = local + (vec3(placeNoise(local * 1.9 + seed), placeNoise(local * 1.9 + 11.0), placeNoise(local * 1.9 + 23.0)) - 0.5) * 0.5; vec3 block = floor(bent / vec3(0.55, 0.42, 0.55)); float crumb = (placeNoise(local * 5.5) - 0.5) * 0.35;
        float edge = height * mix(0.14, 1.22, state.y * 2.0) + (placeNoise(vec3(block.xz * 0.42, seed * 9.0)) - 0.5) * height * 0.42 + (placeHash(block + seed) - 0.5) * 0.9; under = min(under, edge + crumb - local.y);
        float hole = placeNoise(block * vec3(0.46, 0.36, 0.46) + seed * 31.0) * 0.85 + placeHash(block.yzx + seed) * 0.15; under = min(under, (0.84 - (0.5 - state.y) * 0.40 - hole) * 3.0 + crumb);
    }
    return under;
}
float placeOrGrown(vec3 local, vec4 state, float height, float seed, uvec2 grown)
{
    if (grown.x == 1u) return grownThere(grown.y, state, seed);
    if (grown.x == 2u) return 1000.0;
    return state.x < 0.999 || state.y < 0.5 ? placeThere(local, state, height, seed) : 1000.0;
}
#endif
#endif
