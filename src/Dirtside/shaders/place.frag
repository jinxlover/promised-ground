#version 450
// Iron, soot, concrete, brass, timber and fire (layers: tools/blender/humans/make_materials.py), weathered by place, height and damage.
#define PLACE_SET 1
#include "lighting.glsl"
#include "place_common.glsl"
layout(set = 1, binding = 0) uniform sampler2DArray colourMap;
layout(set = 1, binding = 1) uniform sampler2DArray detailMap;
layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec4 worldTangent;
layout(location = 3) in vec3 uvLayer;
layout(location = 4) in vec4 colour;
layout(location = 5) in vec3 local;
layout(location = 6) flat in vec4 state;
layout(location = 7) flat in vec4 tint;
layout(location = 8) flat in vec4 light;
layout(location = 0) out vec4 outColour;

const vec3 LAMP = vec3(1.0, 0.52, 0.17);  // about 2000 K
const vec3 FIRE = vec3(1.0, 0.33, 0.06);  // about 1700 K

void main()
{
    bool broken = state.x < 0.999 || state.y < 0.5; float under = broken ? placeThere(local, state, tint.w, light.z) : 1000.0;
    if (under < 0.0) discard;
    int layer = int(uvLayer.z + 0.5); vec4 c = texture(colourMap, vec3(uvLayer.xy, layer)), d = texture(detailMap, vec3(uvLayer.xy, layer));
    vec3 n0 = normalize(worldNormal); bool inside = !gl_FrontFacing; if (inside) n0 = -n0;
    vec3 t0 = normalize(worldTangent.xyz - n0 * dot(n0, worldTangent.xyz) + vec3(1e-5, 0, 0)), b0 = cross(n0, t0) * (worldTangent.w < 0.0 ? -1.0 : 1.0);
    vec2 nxy = d.xy * 2.0 - 1.0; vec3 n = normalize(t0 * nxy.x + b0 * nxy.y + n0 * sqrt(max(0.05, 1.0 - dot(nxy, nxy))));
    vec3 g = normalize(cross(dFdx(worldPosition), dFdy(worldPosition))); if (dot(g, n0) < 0.0) g = -g;
    vec3 albedo = c.rgb; float rough = c.a, metal = d.a, occlusion = d.b * mix(0.40, 1.0, colour.b), up = local.y, wear = 1.0 - colour.a;
    bool stone = layer == 0 || layer == 6, iron = layer == 1 || layer == 2 || layer == 4 || layer == 7, wood = layer == 8 || layer == 9, loose = layer == 10 || layer == 17, glass = layer == 15, fire = layer == 16;
    float big = placeNoise(worldPosition * 0.21 + 7.0), mid = placeNoise(worldPosition * 1.7), steep = 1.0 - abs(n0.y);
    if (layer == 10) albedo *= tint.rgb * 1.7;
    if (layer == 11) albedo *= vec3(0.80, 0.74, 0.72);

    if (!glass && !fire)
    {
        albedo *= 1.02 + 0.42 * big;
        // Worn edges: bright iron, pale broken concrete.
        if (wear > 0.02 && !loose)
        {
            float w = wear * smoothstep(0.30, 0.62, placeNoise(worldPosition * 9.0) * 0.6 + mid * 0.25 + wear * 0.15);
            albedo = mix(albedo, stone ? vec3(0.34, 0.32, 0.28) : wood ? vec3(0.30, 0.22, 0.14) : vec3(0.36, 0.34, 0.31), w * (stone ? 0.55 : 0.8));
            rough = mix(rough, stone ? 0.9 : 0.38, w); if (!stone && !wood && !loose) metal = mix(metal, 0.85, w);
        }
        // Rain streaks: soot washed down from ledges, rust under iron, longest where the wall is closed in.
        vec2 along = vec2(dot(worldPosition, normalize(vec3(n0.z, 0, -n0.x) + vec3(1e-4, 0, 0))), worldPosition.y); float drip = placeNoise(vec3(along.x * 3.1, along.y * 0.16, light.z * 5.0)) * 0.65 + placeNoise(vec3(along.x * 9.0, along.y * 0.35, 3.0)) * 0.35;
        float streak = steep * smoothstep(0.50, 0.74, drip) * (0.35 + 0.65 * (1.0 - colour.b)); albedo = mix(albedo, stone ? vec3(0.055, 0.047, 0.040) : vec3(0.085, 0.045, 0.024), streak * (stone ? 0.70 : 0.45)); rough = mix(rough, 0.75, streak * 0.4);
        // Soot: what the model says (chimneys), and everything high up near the smoke.
        float soot = clamp(colour.g * 1.1 + smoothstep(0.45, 1.0, up / max(tint.w, 4.0)) * 0.30 * 1.5 * smoothstep(3.0, 9.0, tint.w) + (1.0 - colour.b) * 0.22, 0.0, 1.0) * smoothstep(0.26, 0.70, big * 0.5 + mid * 0.5 + 0.12);
        albedo = mix(albedo, vec3(0.026, 0.023, 0.021), soot * 0.68); metal *= 1.0 - soot * 0.7; rough = mix(rough, 0.92, soot * 0.6);
        // Mud thrown up from the ground, and damp above it.
        float mud = smoothstep(0.95, 0.0, up + (mid - 0.5) * 0.9) * (loose ? 0.0 : 1.0); albedo = mix(albedo * (1.0 - 0.25 * smoothstep(2.4, 0.3, up + big)), vec3(0.105, 0.075, 0.048) * (0.7 + 0.6 * mid), mud * 0.75); metal *= 1.0 - mud; rough = mix(rough, 0.8, mud * 0.7);
        // Damage: scorch from half health down, ragged bright edges where it broke.
        float hurt = clamp(1.0 - state.y, 0.0, 1.0); float scorch = smoothstep(1.0 - hurt * 1.1, 1.25 - hurt * 1.1, placeNoise(worldPosition * 0.55 + light.z * 11.0) * 0.7 + mid * 0.3 + 0.25); albedo = mix(albedo, vec3(0.016, 0.014, 0.013), scorch * 0.68); metal *= 1.0 - scorch * 0.8; rough = mix(rough, 0.95, scorch);
        if (state.y < 0.5 && under < 0.22) { albedo = mix(stone ? vec3(0.20, 0.18, 0.155) : vec3(0.10, 0.07, 0.05), albedo, smoothstep(0.03, 0.22, under)); metal *= 0.3; }
        if (state.x < 0.999) { float fresh = smoothstep(1.2, 0.1, under); albedo = mix(albedo, albedo * 1.25 + 0.02, fresh); }
    }
    if (inside) { albedo *= 0.5; occlusion *= 0.45; metal = 0.0; rough = 0.95; }

    Surface s; s.albedo = albedo; s.normal = n; s.geometricNormal = g; s.roughness = clamp(rough, 0.05, 1.0); s.metallic = clamp(metal, 0.0, 1.0); s.occlusion = occlusion; s.translucency = 0.0;
    float flicker = 0.86 + 0.14 * placeNoise(vec3(pc.misc.x * 5.0, light.z * 40.0, 0.0)), lampOn = light.x * state.x * step(0.25, state.y), fireOn = light.y * step(0.25, state.y);
    if (glass) { s.albedo = c.rgb * 0.16; s.roughness = 0.12; s.metallic = 0.0; }
    if (fire) { s.albedo = vec3(0.03) * c.a; s.metallic = 0.0; s.roughness = 0.9; }
    vec3 result = shade(s, worldPosition);
    // Light it gives, and its own light on its own walls (baked into colour.r by the builder).
    if (glass) result += mix(c.rgb, vec3(0.7, 0.5, 0.3), 0.35) * vec3(1.0, 0.58, 0.22) * c.a * lampOn * mix(0.45, 1.0, placeNoise(local * 0.9 + light.z * 9.0)) * 4.6 * flicker;
    if (fire)
    {
        float burn = placeNoise(vec3(local.xz * 2.2 + local.y * vec2(1.3, -1.7), pc.misc.x * 1.7)) * 0.6 + placeNoise(vec3(local.xz * 6.0 - local.y, pc.misc.x * 3.1)) * 0.4;
        result += mix(FIRE * 0.6, vec3(1.0, 0.62, 0.26), smoothstep(0.35, 1.0, c.a)) * c.a * (0.5 + burn) * (0.08 + 3.6 * fireOn);
    }
    result += albedo * mix(LAMP, FIRE, light.y * 0.6) * colour.r * max(lampOn, fireOn) * 7.0 * flicker * d.b;
    outColour = vec4(result, 1.0);
}
