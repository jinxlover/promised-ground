#version 450
#include "lighting.glsl"
layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec3 local;
layout(location = 3) flat in vec4 size;
layout(location = 4) flat in vec4 colour;
layout(location = 0) out vec4 outColour;
void main()
{
    vec3 n = normalize(worldNormal); vec2 q = abs(n.y) > 0.5 ? worldPosition.xz : vec2(dot(worldPosition.xz, vec2(-n.z, n.x)), local.y);
    float far = length(fwidth(q)), big = volumeGradientNoise(q * 0.45 + n.xy * 7.0), small = mix(volumeGradientNoise(q * 3.1), 0.5, smoothstep(0.1, 0.5, far));
    vec3 c = colour.rgb * (1.0 + colour.w * ((big - 0.5) * 0.45 + (small - 0.5) * 0.35));
    // Plates a step and a half wide, so that one can tell how large a thing is; a darker foot where the mud comes to.
    if (colour.w > 0.0 && min(size.x, size.z) > 1.0) { vec2 g = abs(fract(q / vec2(1.6, 1.3)) - 0.5) * vec2(1.6, 1.3); c *= 1.0 - 0.30 * smoothstep(0.05 + far, 0.0, min(0.8 - g.x, 0.65 - g.y)) * smoothstep(0.5, 0.1, far); }
    if (abs(n.y) < 0.5) c *= mix(0.62, 1.0, smoothstep(0.0, 0.9 + big, local.y));
    // The sun here is strong: fuller colours burn out.
    Surface s; s.albedo = c * 0.40; s.normal = n; s.geometricNormal = n; s.roughness = 0.75; s.metallic = 0.0; s.occlusion = 1.0; s.translucency = 0.0;
    outColour = vec4(shade(s, worldPosition) + colour.rgb * size.w * 9.0, 1.0);
}
