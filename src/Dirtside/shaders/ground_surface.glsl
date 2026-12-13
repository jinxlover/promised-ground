// What the ground is made of at a point: shared by the open ground and the trenches.
#include "lighting.glsl"
#include "ground_common.glsl"

#define GRASS 0
#define CLODS 1
#define CHALK 2
#define MUD 3
#define PLANKS 4
#define TILE 2.56
// v0.3.8 (G23): how deep each slot's relief is, lowest to highest (m), as tools/textures/build_ground.py made it (fungus mat, ash clods, tephra, ash mud, planks).
const float SLOT_DEPTH[5] = float[](0.070, 0.085, 0.075, 0.050, 0.050);

struct Stuff { vec3 albedo; float height; vec2 bend; float rough; float ao; }; // bend: slope of the small relief

vec2 gradX, gradY; // of the wrapped ground position, set first thing in main (textures are fetched inside branches)

Stuff fetch(int set, vec2 p, mat2 turn, float tile)
{
    vec2 uv = turn * p / tile, gx = turn * gradX / tile, gy = turn * gradY / tile;
    vec4 a = textureGrad(groundTextures[set * 2], uv, gx, gy), n = textureGrad(groundTextures[set * 2 + 1], uv, gx, gy);
    Stuff s; s.albedo = a.rgb; s.height = a.a; vec2 b = n.xy * 2.0 - 1.0; s.bend = transpose(turn) * (-b / sqrt(max(1.0 - dot(b, b), 0.06))); s.rough = n.z; s.ao = n.w;
    return s;
}

// Turned by 3-4-5 triangles, so the turned patterns still repeat after 512 m, where the detail position wraps.
const mat2 STRAIGHT = mat2(1.0, 0.0, 0.0, 1.0);
const mat2 TURN_A = mat2(0.6, -0.8, 0.8, 0.6);
const mat2 TURN_B = mat2(0.8, 0.6, -0.6, 0.8);

Stuff mixed(Stuff a, Stuff b, float t)
{
    return Stuff(mix(a.albedo, b.albedo, t), mix(a.height, b.height, t), mix(a.bend, b.bend, t), mix(a.rough, b.rough, t), mix(a.ao, b.ao, t));
}

// b covers a by t (0..1), the higher parts of each showing first: crisp, natural edges.
float over(float a, float b, float t, float soft)
{
    return smoothstep(-soft, soft, b - a + (t * 2.0 - 1.0) * (1.0 + soft));
}

vec4 noiseAt(vec2 p, float size) { return textureGrad(NOISE, p / size, gradX / size, gradY / size); }

// v0.3.8 (G17): how much of ground wet by `wet` (0..1) has a film of water on it: none while it is only damp (under about 0.35), then its low parts first (the
// slot's height, the colour map's alpha), so thin water lies in the pits and the tops stay matte until it is soaked through.
float wetFilm(float height, float wet) { return smoothstep(0.0, 0.3, wet * 1.6 - 0.55 - height); }

// v0.3.11 (issue 143): the least roughness ground can have by the metres a pixel spans: 0.2 at 2 cm, 0.8 from 9 cm on. A far pixel holds clods, pits and thin water
// together, facing every way, so it can't shine as one wet sheet. It was held at 0.6 at most, and ground keeps its whole shine up to 0.68 (planet.json
// look.light.sheenFrom, sheenTo): by a low moon or sun trodden and wet ground came out about seven times as bright as the plants beside it (more at a lower look), though it is no paler.
// Standing water keeps its own roughness. Seen along the ground a pixel is long and narrow: its area counts, so in first person wet mud still shines near by.
float farMatte() { float across = length(gradX), down = length(gradY); return min(0.8, max(sqrt(across * down), 0.5 * max(across, down)) * 9.0); }

// v0.3.8 (G17): the film's roughness, look.soil.wetGloss, but never finer than the pixel can hold: far off the pits and tops fall in one pixel and a glossy film
// would sparkle under the moving jitter.
float wetGlossHere() { return max(frame.lookSoil.y, farMatte()); }

// Soaked ground. v0.3.8 (G17): it darkens the way porous soil does: water fills the pores, so pale and rough (porous) soil darkens most and dark soil hardly
// (it has little light to lose); a little richer in colour; look.soil.wetDark scales it (1 as made). Roughness: damp soil is matte, and only where the water
// stands as a film (the low parts first) does it fall to look.soil.wetGloss, so wet ground shines in its pits. (It was 0.48x darker everywhere and never shone.)
void wetten(inout Stuff s, float wet)
{
    float lum = dot(s.albedo, vec3(0.3, 0.6, 0.1)), porous = smoothstep(0.4, 0.85, s.rough);
    float most = 0.72 - 0.30 * smoothstep(0.03, 0.30, lum) - 0.08 * porous; // what is left of the light at full soak: 0.34 pale porous ash .. 0.72 dark slick mud
    float soaked = clamp(wet * frame.lookSoil.z, 0.0, 2.0);
    s.albedo *= max(1.0 - soaked * (1.0 - most), 0.05);
    float grey = dot(s.albedo, vec3(0.3, 0.6, 0.1)); s.albedo = max(mix(vec3(grey), s.albedo, 1.0 + 0.25 * min(soaked, 1.0)), vec3(0.0));
    s.rough = max(mix(max(s.rough, 0.62), wetGlossHere(), wetFilm(s.height, wet)), farMatte()); // v0.3.11: farMatte, for the trenches too
}
