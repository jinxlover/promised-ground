// Shared by particle.comp/.vert/.frag (ParticlePass). Kinds match Scene.ParticleKind.
#ifndef PARTICLE_COMMON_GLSL
#define PARTICLE_COMMON_GLSL

#define KIND_SPARK 0
#define KIND_FINGER 1
#define KIND_GRAIN 2
#define KIND_CLOD 3
#define KIND_SNOWSPIKE 4
#define KIND_SNOWPUFF 5
#define KIND_FLAKE 6
#define KIND_FLAME 7
#define KIND_CLOD_LANDED 8 // GPU only: a clod lying on the snow (contact shadow, sunk base, splash)
#define CLOD_REST_LIFT 0.2 // Emitters.RestLift: its centre sits this share of its size above the snow

// One lit particle (particle.comp writes, particle.vert reads); 96 bytes = ParticlePass.OutStride.
struct Lit
{
    vec4 head;    // xyz world, w width (m)
    vec4 tail;    // xyz world, w width (m)
    vec4 colour;  // albedo (or emission colour for sparks), a alpha
    vec4 params;  // x kind, y spin angle, z emission strength, w tint / seed
    vec4 sun;     // rgb sunlight reaching it (shadows and smoke included)
    vec4 ambient; // rgb sky + snow bounce + blast lights
};

layout(push_constant) uniform Push
{
    vec4 info;  // x debris count, y snow count, z time (s), w focus distance (m)
    vec4 farA, farB, midA, midB, nearA, nearB; // snow layers: centre xyz + tile (m); count, flake size, alpha, first index
    vec4 draw;  // x pixels per (metre / distance), y near-flake blur (px), z min radius (px)
} pc;

#endif
