#version 450

// v0.1.2 (night W1, B4 3): the glowing plants, one model a plant (tools/blender/plants), placed by the graphics card per 8 m patch like the stones: no list kept anywhere.
// They stand only where the land lives (living(), as Living.At), never where the change maps say burnt, thrown, dug or trodden, so whatever we burn, shell, dig or walk
// over loses them for good. Never placed by where the bugs are. The same rule in C#: Ground/GlowPlants.cs Grows (the checks hold them together).
// pc.misc.x: plants of this species a cell * 4 + the species (0 lantern caps, 1 bell clusters, 2 veil fronds, 3 pool rims); pc.misc.y: the first cell; pc.misc.z: look.day.plantNear.
#include "lighting.glsl"
#include "ground_common.glsl"

#define DEAD_SOIL 0.06
invariant gl_Position;
layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec4 inColour;   // r 0, g how far up the plant, b cavity, a the glow mask
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec4 colour;    // x cavity, y how far up, z the glow mask, w the plant's own breath phase
layout(location = 3) flat out float tone;

float hash(uint n) { n ^= n >> 16; n *= 0x7feb352du; n ^= n >> 15; n *= 0x846ca68bu; n ^= n >> 16; return float(n >> 8) / 16777216.0; }

// How likely a plant of this species stands here, 0..1 (GlowPlants.Grows).
float plantGrows(int species, float alive, float wet, float shore, float road, vec4 soil, float trench, float clump, float wetter)
{
    if (trench < TRENCH_TOP + 0.4) return 0.0;                                             // in or at the lip of a trench: dug
    if (max(max(soil.r, soil.g), max(soil.b, soil.a)) > DEAD_SOIL) return 0.0;              // burnt, thrown, dug or trodden: dead for good
    if (shore > -0.3 || road < 1.3) return 0.0;                                            // nothing grows in the water or on a road
    float bank = smoothstep(-6.0, -0.5, shore), life = smoothstep(0.55, 0.85, alive), w = clamp(wet, 0.0, 1.0); wetter = max(wetter, 0.0);
    float kind = species == 0 ? 1.0 - 0.5 * bank : species == 3 ? max(bank, w) : 1.0;
    return clamp(life * kind * (0.3 + 0.7 * clamp(clump, 0.0, 1.0)) * (1.0 + wetter * max(w, bank)) / (1.0 + wetter), 0.0, 1.0);
}

void main()
{
    int per = int(pc.misc.x) / 4, species = int(pc.misc.x) % 4, cell = int(pc.misc.y) + gl_InstanceIndex / per, i = (gl_InstanceIndex % per) * 4 + species;
    Patch p = patches[cell];
    uvec2 at = uvec2(ivec2(floor((p.place.xy + pc.origin.xy) / 8.0 + 0.5)) + 4096); uint seed = at.x * 2246822519u ^ at.y * 3266489917u ^ 0x9E3779B9u;
    vec2 r = fract(vec2(0.7548776662, 0.5698402910) * float(i + 1) + vec2(hash(seed), hash(seed + 1u))); r = fract(r + 0.13 * (vec2(hash(seed + uint(i) * 101u), hash(seed + uint(i) * 103u + 5u)) - 0.5));
    uint me = seed + uint(i) * 2654435761u; vec2 m = r * p.place.z;
    gl_Position = vec4(0.0, 0.0, -1.0, 1.0); worldPosition = worldNormal = vec3(0.0); colour = vec4(0.0); tone = 0.0;

    vec4 kind = textureLod(baseKinds, kindUv(p, m), 0.0), soil = vec4(0.0); float y = baseBetween(p, m), trench = 99.0;
    if (p.layers.y >= 0.0) { vec3 uv = changeUv(p, m); vec2 shape = textureLod(changeShape, uv, 0.0).rg; trench = shape.g; y += shape.r; soil = textureLod(changeSoil, uv, 0.0); }
    vec2 wrapped = p.place.xy + m + pc.origin.xy, whole = p.place.xy + m + pc.origin.zw;
    float clump = textureLod(NOISE, wrapped.yx / 27.0 + 0.37, 0.0).b, road = (1.0 - kind.r) * 8.0, shore = (kind.g - 0.5) * 32.0;
    float grows = plantGrows(species, living(whole, y, kind.b, kind.g), kind.b, shore, road, soil, trench, smoothstep(0.3, 0.7, clump), frame.plantGlow.w);
    if (hash(me) >= grows) return;

    // Its own size, turn and lean; far off they shrink away rather than pop.
    vec3 base = vec3(p.place.x + m.x, y - 0.03, p.place.y + m.y); float far = distance(frame.camera.xyz, base);
    float size = mix(0.75, 1.3, hash(me + 1u)) * (species == 3 ? 1.0 + 0.4 * smoothstep(-4.0, -0.5, shore) : 1.0) * (1.0 - smoothstep(0.72, 1.0, far / max(pc.misc.z, 1.0)));
    if (size < 0.02) return;
    float turn = hash(me + 2u) * 6.2831853, c = cos(turn), s = sin(turn);
    vec3 v = inPosition * size, n = inNormal;
    // v0.3.8 (shore, G21): they lean with the grass's gusts (gustAt, the one wind), more toward the top (height squared), x look.shore.plantSway, round a slow sway of
    // their own; veil fronds flutter at their tips, caps nod a little. Kept slow: a plant writes no motion for TAA, so its top moves under about half a rendered
    // pixel a frame at a 12 m view (at most about 0.15 m/s).
    float phase = hash(me + 3u) * 6.2831853, up = inColour.g, sway = frame.lookShore2.y * up * up * size, gust = gustAt(wrapped), clock = frame.camera.w;
    vec2 own = vec2(sin(clock * 0.55 + phase), cos(clock * 0.43 + phase * 1.7)) * (0.025 + 0.012 * gust);
    vec2 bend = frame.wind.xy * (0.02 + 0.07 * gust), across = vec2(-frame.wind.y, frame.wind.x);
    if (species == 2) own += across * sin(clock * 6.5 + phase * 3.0 + inPosition.y * 4.0) * 0.007 * (0.4 + gust) * up; // fronds: a quick small flutter, most at the tips
    else if (species == 0) own += frame.wind.xy * sin(clock * 1.3 + phase) * 0.012 * (0.3 + gust); // caps: a nod along the wind
    bend += 0.30 * craftWash(base.xz, 0.0); // v0.3.10 (v0310-picture): and away from under an aircraft's fans
    vec2 moved = (own + bend) * sway; // in the world's directions (the wind's), so added after the plant's own turn
    v.xz = vec2(c * v.x + s * v.z, -s * v.x + c * v.z) + moved; n.xz = vec2(c * n.x + s * n.z, -s * n.x + c * n.z);
    worldPosition = base + v; worldNormal = n; colour = vec4(inColour.b, up, inColour.a, phase); tone = hash(me + 4u);
    gl_Position = pc.viewProj * vec4(worldPosition, 1.0);
}
