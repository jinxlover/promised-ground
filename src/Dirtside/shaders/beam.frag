#version 450

// v0.1.2 (defences W3, B10 3): the beam's light in the air. Brightest along its middle as seen (faces turned to the eye), fading to its edge, and thinning as it spreads
// towards the pool. Premultiplied with alpha 0: it only adds light, as the bolts' glow does.
#include "lighting.glsl"

layout(push_constant) uniform Push
{
    vec4 apex;
    vec4 pool;
    vec4 colour;
    vec4 more;
} pc;

layout(location = 0) in vec3 vWorld;
layout(location = 1) in vec3 vNormal;
layout(location = 2) in float vAlong;

layout(location = 0) out vec4 outColour;

void main()
{
    vec3 toEye = normalize(frame.camera.xyz - vWorld);
    float facing = abs(dot(normalize(vNormal), toEye));
    float core = facing * facing * facing;                       // the middle of the cone as seen
    float spread = pc.apex.w / mix(pc.apex.w, max(pc.pool.w, pc.apex.w), vAlong);
    float fade = mix(1.0, 0.25, vAlong) * mix(0.6, 1.0, spread);  // thinner as it widens
    float nearEnd = smoothstep(0.0, 0.04, vAlong) * (1.0 - smoothstep(0.92, 1.0, vAlong) * 0.6);
    float light = pc.colour.w * pc.more.x * pc.more.y * core * fade * nearEnd;
    outColour = vec4(pc.colour.rgb * light, 0.0);
}
