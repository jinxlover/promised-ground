#version 450
// Inside the trench: wet trodden floor with standing water, walls of cut earth, chalk below, spade marks running down them.
#include "ground_surface.glsl"
#define LIQUID_SET 2
#include "liquid_common.glsl"
layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec4 along;
layout(location = 0) out vec4 outColour;
void main()
{
    vec2 wrapped = worldPosition.xz + pc.origin.xy; Surface lit; vec3 n = normalize(worldNormal); lit.metallic = 0.0; lit.translucency = 0.0; lit.geometricNormal = n;
    float depth = max(along.z, 0.2);
    if (along.w < 0.5)
    {
        gradX = dFdx(worldPosition.xz); gradY = dFdy(worldPosition.xz); vec4 mid = noiseAt(wrapped, 16.0), wide = noiseAt(wrapped, 64.0);
        Stuff s = fetch(MUD, wrapped, TURN_B, TILE); s.albedo *= vec3(0.92, 0.85, 0.75); wetten(s, 0.85);
        float stand = smoothstep(0.0, 0.10, mid.r * 0.7 + wide.g * 0.8 - 0.76 - s.height * 0.3);
        lit.albedo = mix(s.albedo * 1.55, vec3(0.060, 0.048, 0.034), stand); lit.metallic = stand * 0.03; lit.roughness = stand > 0.5 ? 0.08 : max(s.rough, 0.60); lit.normal = normalize(mix(vec3(-s.bend.x, 1.0, -s.bend.y), vec3(0.0, 1.0, 0.0), stand));
        lit.occlusion = s.ao;
    }
    else
    {
        vec2 uv = along.xy; gradX = dFdx(uv); gradY = dFdy(uv); vec4 mid = noiseAt(uv, 8.0), fine = noiseAt(uv * vec2(2.0, 0.5), 4.0);
        Stuff s = fetch(CLODS, uv, STRAIGHT, TILE); s.albedo *= vec3(1.05, 0.95, 0.85); s.bend *= 0.6;
        Stuff c = fetch(CHALK, uv, STRAIGHT, TILE); c.bend *= 0.6; float chalk = smoothstep(0.55, 0.95, uv.y + (mid.g - 0.5) * 0.7) * 0.85; s = mixed(s, c, over(s.height, c.height, chalk, 0.15));
        s.albedo *= 0.72 + 0.5 * fine.g; s.albedo *= mix(vec3(0.5, 0.55, 0.45), vec3(1.0), smoothstep(0.03, 0.16, uv.y + (mid.b - 0.5) * 0.12)); // roots and turf at the lip
        float wet = smoothstep(depth - 0.65, depth, uv.y + (mid.b - 0.5) * 0.4); wetten(s, wet * 0.8); s.albedo *= 1.0 - 0.3 * wet;
        vec3 t = normalize(cross(vec3(0.0, 1.0, 0.0), n)); s.bend.x += (fine.g - 0.5) * 0.5;
        lit.albedo = s.albedo; lit.roughness = s.rough; lit.normal = normalize(n - t * s.bend.x + cross(n, t) * s.bend.y); lit.occlusion = s.ao * mix(1.0, 0.8, clamp(uv.y / depth, 0.0, 1.0)); lit.albedo *= 1.25;
    }
    // v0.1.7 (item 4): blood or juice standing in the trench: its floor and the foot of its walls are seen through the liquid (liquid_common.glsl).
    { float under_; lit.albedo *= poolSwallows(worldPosition, worldPosition.xz + pc.origin.zw, under_); lit.roughness = mix(lit.roughness, 1.0, under_); lit.metallic *= 1.0 - under_; }
    // Sunlight thrown back by the wall across, which no shadow map knows.
    rtBias = rtGroundBias(worldPosition); // RT
    outColour = vec4(shade(lit, worldPosition) + lit.albedo * frame.sunColour.rgb * vec3(1.0, 0.88, 0.70) * 0.075, 1.0);
}
