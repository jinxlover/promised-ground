#version 450
#include "lighting.glsl"
layout(location = 0) in vec2 disc;
layout(location = 1) flat in vec4 puff;
layout(location = 2) flat in vec3 centre;
layout(location = 3) flat in vec4 axisR;
layout(location = 4) flat in vec3 axisU;
layout(location = 0) out vec4 outColour;
// v0.3.7 (F51, blocky smoke by day, e07): the puffs' shape is a threshold on this noise. It was value noise, whose iso-lines follow its lattice
// (the lesson at lighting.glsl volumeGrad), and the lattice lies along each puff's screen axes, so the smoke's edges and light showed as
// screen-square blocks. Now gradient noise (quintic, whole-number hash), scaled to the old noise's mean and spread (0.5, 0.185).
float smokeCorner(ivec3 c, vec3 d)
{
    uvec3 q = uvec3(c);
    uint h = q.x * 1597334677u ^ q.y * 3812015801u ^ q.z * 2654435761u;
    h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
    h &= 15u;
    float u = h < 8u ? d.x : d.y, v = h < 4u ? d.y : (h == 12u || h == 14u ? d.x : d.z);
    return ((h & 1u) == 0u ? u : -u) + ((h & 2u) == 0u ? v : -v);
}
float noise3(vec3 p)
{
    vec3 i = floor(p), f = p - i, w = f * f * f * (f * (f * 6.0 - 15.0) + 10.0); ivec3 b = ivec3(i);
    float n = mix(mix(mix(smokeCorner(b, f), smokeCorner(b + ivec3(1, 0, 0), f - vec3(1, 0, 0)), w.x),
                      mix(smokeCorner(b + ivec3(0, 1, 0), f - vec3(0, 1, 0)), smokeCorner(b + ivec3(1, 1, 0), f - vec3(1, 1, 0)), w.x), w.y),
                  mix(mix(smokeCorner(b + ivec3(0, 0, 1), f - vec3(0, 0, 1)), smokeCorner(b + ivec3(1, 0, 1), f - vec3(1, 0, 1)), w.x),
                      mix(smokeCorner(b + ivec3(0, 1, 1), f - vec3(0, 1, 1)), smokeCorner(b + ivec3(1, 1, 1), f - vec3(1, 1, 1)), w.x), w.y), w.z);
    return 0.5 + 0.68 * n;
}
void main()
{
    float rr = dot(disc, disc); if (rr > 1.0) discard;
    vec3 back = cross(axisR.xyz, axisU); float z = sqrt(1.0 - rr); vec3 q = vec3(disc, z) * 1.7 + puff.y * 43.0; float lump = noise3(q * 1.3 + vec3(0, 0, puff.x * 3.0)) * 0.6 + noise3(q * 3.1) * 0.28 + noise3(q * 7.0) * 0.12;
    float edge = z * 0.92 + (lump - 0.5) * 1.9; float a = smoothstep(0.22, 1.05, edge) * puff.z; if (a < 0.004) discard;
    float e = 0.12; vec3 dn = vec3(noise3((q + vec3(e, 0, 0)) * 1.3) - noise3((q - vec3(e, 0, 0)) * 1.3), noise3((q + vec3(0, e, 0)) * 1.3) - noise3((q - vec3(0, e, 0)) * 1.3), 0.0) * 2.4; vec3 nl = normalize(vec3(disc, z * 0.9) * 0.7 - dn); vec3 n = normalize(axisR.xyz * nl.x + axisU * nl.y + back * nl.z);
#ifdef RT
    vec3 albedo = mix(vec3(0.24, 0.225, 0.21), vec3(0.045, 0.040, 0.037), clamp(puff.w * (1.0 - puff.x * 0.65), 0.0, 1.0)); float sun = max(0.0, dot(n, frame.sunDirection.xyz) * 0.75 + 0.25); float shadow = axisR.w; /* RT: traced at the puff's corners (place_smoke.vert) */
#else
    vec3 albedo = mix(vec3(0.24, 0.225, 0.21), vec3(0.045, 0.040, 0.037), clamp(puff.w * (1.0 - puff.x * 0.65), 0.0, 1.0)); float sun = max(0.0, dot(n, frame.sunDirection.xyz) * 0.75 + 0.25); float shadow = cascadeSunShadow(centre, n, 0.5);
#endif
    vec3 col = albedo * (frame.sunColour.rgb * sun * shadow * 0.85 + mix(frame.groundColour.rgb, frame.skyColour.rgb, n.y * 0.5 + 0.5) * 0.9); outColour = vec4(col * a, a);
}
