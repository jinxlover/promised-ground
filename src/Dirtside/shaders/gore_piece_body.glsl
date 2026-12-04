#include "gore_common.glsl"
layout(location = 0) in vec3 world;
layout(location = 1) in vec3 normal;
layout(location = 2) in vec4 tangent;
layout(location = 3) in vec2 uv;
layout(location = 4) in vec4 colour;
layout(location = 5) in vec3 own;
layout(location = 6) flat in uint which;
layout(location = 0) out vec4 o;

vec3 facing(vec3 n) { vec3 g = cross(dFdx(world), dFdy(world)); if (dot(g, frame.camera.xyz - world) < 0.0) g = -g; return dot(n, g) < 0.0 ? -n : n; }
// Leans a normal by the slope of a noise on the piece itself.
vec3 lean(vec3 n, vec3 slope, vec4 q) { vec3 s = turn(q, slope); return normalize(n - (s - n * dot(s, n))); }

// The surface as it was, then what it is covered with: fluid from its own torn end and from the burst, drying in time.
vec3 finish(vec3 n, vec3 geo, vec3 albedo, float rough, float metal, float raw, float ao, GorePiece p)
{
    vec4 blotch = gnoise3(own * 7.0 + p.chance * 31.0), spat = gnoise3(own * 34.0 + p.chance * 57.0);
    float coat = smoothstep(0.60, 0.50, blotch.x * 0.75 + spat.x * 0.25 + 0.46 - p.wet * 0.50 - raw * 0.22);
    float age = max(GORE_TIME - p.birth, 0.0), dry = smoothstep(30.0, 260.0, age);
    vec3 wet, through; fluidColour(0.35 + 0.65 * smoothstep(0.35, 0.65, blotch.x), dry, p.prevPos.w, wet, through);
    float noise = lightingNoise(gl_FragCoord.xy);
    vec3 dryLit = vec3(0.0), wetLit = vec3(0.0);
    if (coat > 0.01) wetLit = shadeFluid(n, geo, world, wet, through * 0.2, mix(0.18, 0.5, dry), mix(0.85, 0.2, dry), ao, noise);
    if (coat < 0.99)
    {
        Surface s; s.albedo = albedo; s.normal = n; s.geometricNormal = geo; s.roughness = rough; s.metallic = metal; s.occlusion = ao; s.translucency = 0.0;
        dryLit = shadeWithAo(s, world, texture(ambientOcclusionMap, gl_FragCoord.xy * frame.screen.zw).r, noise);
    }
    return goreAir(mix(dryLit, wetLit, coat), world);
}
