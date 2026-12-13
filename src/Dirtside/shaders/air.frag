#version 450

// v0.3.10 (v0310-picture): an aircraft's surface, lit as every model is (lighting.glsl shade), in the army's paint through its hull's mask, as crowd.frag paints our vehicles: the texture is neutral grey
// (1.0 at sRGB 128), the Diffuse alpha says where paint is, the arm map's alpha the order it chips in. Every piece wears its hull's maps and its hull's mask.
#include "lighting.glsl"
#include "air_common.glsl"

layout(set = 1, binding = 0) uniform sampler2D albedoMap;
layout(set = 1, binding = 1) uniform sampler2D normalMap;
layout(set = 1, binding = 2) uniform sampler2D armMap;
layout(set = 2, binding = 0) uniform sampler2DArray paintMasks;
// Eight rows a hull: plates (w how worn), coat, panel, accent, band, then what is under the paint, and where that is most worn.
layout(set = 2, binding = 1, std430) readonly buffer AirPaint { vec4 airPaint[]; };

layout(location = 0) in vec3 world;
layout(location = 1) in vec3 normal;
layout(location = 2) in vec4 tangent;
layout(location = 3) in vec2 uv;
layout(location = 4) in vec4 colour;
layout(location = 5) flat in float fade;

layout(location = 0) out vec4 outColour;

void main()
{
    // The maps first: after a discard the card no longer knows how fast uv changes.
    vec4 base = texture(albedoMap, uv), armChip = texture(armMap, uv);
    vec3 nt = texture(normalMap, uv).xyz * 2.0 - 1.0;
    vec4 mask = texture(paintMasks, vec3(uv, max(pc.more.x, 0.0)));
    vec3 geometric = normalize(cross(dFdx(world), dFdy(world)));
    if (fade < 1.0 && airFaded(fade))
        discard;

    vec3 n0 = normalize(normal);
    if (!gl_FrontFacing)
        n0 = -n0;
    vec3 t0 = normalize(tangent.xyz - n0 * dot(n0, tangent.xyz) + vec3(1e-5, 0.0, 0.0));
    vec3 b0 = cross(n0, t0) * (tangent.w < 0.0 ? -1.0 : 1.0);
    vec3 n = normalize(t0 * nt.x + b0 * nt.y + n0 * max(nt.z, 0.05));
    if (dot(geometric, n0) < 0.0)
        geometric = -geometric;

    vec3 albedo = base.rgb * pc.tint.rgb;
    if (pc.more.x >= 0.0)
    {
        int k = int(pc.more.x + 0.5) * 8;
        vec3 coat = airPaint[k].rgb * max(0.0, 1.0 - mask.r - mask.g - mask.b - mask.a) + airPaint[k + 1].rgb * mask.r + airPaint[k + 2].rgb * mask.g + airPaint[k + 3].rgb * mask.b + airPaint[k + 4].rgb * mask.a;
        float tone = base.g / 0.2159, w = clamp(airPaint[k].w, 0.0, 0.95);
        vec3 coated = coat * tone;
        // Chips: the paint goes first where its order is lowest; under it dark iron, pale where most worn. A dark edge gives it thickness.
        float chip = 1.0 - smoothstep(w - 0.04, w + 0.04, armChip.a);
        coated *= 1.0 - 0.35 * (1.0 - smoothstep(w + 0.04, w + 0.16, armChip.a));
        coated = mix(coated, mix(airPaint[k + 5].rgb, airPaint[k + 6].rgb, 1.0 - smoothstep(w * 0.25, w * 0.6, armChip.a)) * (0.6 + 0.4 * tone), chip);
        albedo = mix(albedo, coated, base.a);
    }

    Surface s;
    s.albedo = albedo;
    s.normal = n;
    s.geometricNormal = geometric;
    s.roughness = clamp(armChip.g * pc.material.z, 0.04, 1.0);
    s.metallic = armChip.b * pc.material.w;
    s.occlusion = armChip.r * mix(1.0, colour.b, 0.85);
    s.translucency = 0.0;
    vec3 lit = shade(s, world);
    // Ours stay readable at night, as our vehicles do (nothing by day).
    if (frame.nightSeen.x != 0.0 || frame.nightSeen.y != 0.0)
        lit += oursAtNight(albedo, n, world, frame.nightSeen.x, frame.nightSeen.y, 3.0);
    outColour = vec4(lit, 1.0);
}
