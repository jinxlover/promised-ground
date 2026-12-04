// What the ground is made of at a point: shared by the open ground and the trenches.
#include "lighting.glsl"
#include "ground_common.glsl"

#define GRASS 0
#define CLODS 1
#define CHALK 2
#define MUD 3
#define PLANKS 4
#define TILE 2.56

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

void wetten(inout Stuff s, float wet)
{
    s.albedo *= mix(1.0, 0.48, wet); s.rough = mix(max(s.rough, 0.66), 0.56, wet * 0.8);
}
