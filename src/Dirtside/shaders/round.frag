#version 450

// v0.1.6 (shells): a round's surface, lit as every model is (lighting.glsl shade), from its own set (Diffuse, nor_gl, arm). Its own convention (tools/blender/war/build_rounds.py):
// the Diffuse alpha is the glow (255 none; the tracer's face, a pod's veins and curing skin), lit in the round's glow colour; vertex colour g marks a pod's skin, through which its
// contents show (tint); b is the cavity.
#include "lighting.glsl"
#include "round_common.glsl"

layout(set = 1, binding = 0) uniform sampler2D albedoMap;
layout(set = 1, binding = 1) uniform sampler2D normalMap;
layout(set = 1, binding = 2) uniform sampler2D armMap;

layout(location = 0) in vec3 world;
layout(location = 1) in vec3 normal;
layout(location = 2) in vec4 tangent;
layout(location = 3) in vec2 uv;
layout(location = 4) in vec4 colour;
layout(location = 5) flat in vec4 tint;
layout(location = 6) flat in vec4 glow;

layout(location = 0) out vec4 outColour;

void main()
{
    vec4 base = texture(albedoMap, uv);
    vec3 n0 = normalize(normal);
    vec3 t0 = normalize(tangent.xyz - n0 * dot(n0, tangent.xyz) + vec3(1e-5, 0.0, 0.0));
    vec3 b0 = cross(n0, t0) * (tangent.w < 0.0 ? -1.0 : 1.0);
    vec3 nt = texture(normalMap, uv).xyz * 2.0 - 1.0;
    vec3 n = normalize(t0 * nt.x + b0 * nt.y + n0 * max(nt.z, 0.05));
    vec3 geometric = normalize(cross(dFdx(world), dFdy(world)));
    if (dot(geometric, n0) < 0.0)
        geometric = -geometric;

    vec3 arm = texture(armMap, uv).rgb;
    vec3 albedo = base.rgb * pc.tint.rgb;
    // A pod's contents (smoke, gas, crude, resin) show through its skin.
    float skin = clamp(colour.g * tint.a, 0.0, 1.0);
    albedo = mix(albedo, tint.rgb * 0.35, 0.55 * skin);

    Surface s;
    s.albedo = albedo;
    s.normal = n;
    s.geometricNormal = geometric;
    s.roughness = clamp(arm.g * pc.material.z, 0.04, 1.0);
    s.metallic = arm.b * pc.material.w;
    s.occlusion = arm.r * mix(1.0, colour.b, 0.85);
    s.translucency = 0.0;
    // Its own light: the tracer burning in the base, the pod's skin curing. It lights nothing else.
    outColour = vec4(shade(s, world) + glow.rgb * glow.w * (1.0 - base.a), 1.0);
}
