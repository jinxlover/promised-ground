#version 450
// Pieces from <kind>.gore.glb with their own texture set (docs/BODIES.md): the look colours only the shell (alpha of Diffuse).
#include "gore_piece_body.glsl"
layout(set = 2, binding = 0) uniform sampler2D albedoMap;
layout(set = 2, binding = 1) uniform sampler2D normalMap;
layout(set = 2, binding = 2) uniform sampler2D armMap;
void main()
{
    GorePiece p = pieces[which]; vec3 geo = facing(normalize(normal)); vec4 look = unpackUnorm4x8(p.shell); look.rgb *= look.rgb;
    vec4 base = texture(albedoMap, uv); vec3 arm = texture(armMap, uv).rgb, m = texture(normalMap, uv).xyz * 2.0 - 1.0;
    vec3 t = normalize(tangent.xyz - geo * dot(tangent.xyz, geo) + 1e-6), b = cross(geo, t) * tangent.w; vec3 n = normalize(t * m.x + b * m.y + geo * max(m.z, 0.1));
    // The shell is painted neutral grey-brown (about 0.21): the look's colour replaces its hue and keeps its light and dark.
    vec3 albedo = mix(base.rgb, look.rgb * (dot(base.rgb, vec3(0.2126, 0.7152, 0.0722)) / 0.21), base.a * step(0.001, look.r + look.g + look.b));
    // v0.1.2 (humans W5): where a man's piece was torn (u below -0.5: tools/blender/humans/build_gore.py) it is raw, wet flesh.
    float raw = step(uv.x, -0.5); albedo = mix(albedo, vec3(0.16, 0.022, 0.024), raw);
    o = vec4(finish(n, geo, albedo, mix(mix(arm.g, min(arm.g, look.a + 0.1), base.a), 0.25, raw), arm.b * (1.0 - raw), max(1.0 - base.a, raw), mix(arm.r, 0.8, raw), p), 1.0);
}
