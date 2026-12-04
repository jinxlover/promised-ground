#version 450
#include "gore_common.glsl"
layout(location = 0) in vec2 q;
layout(location = 1) flat in vec4 shape;
layout(location = 2) flat in vec4 lit;
layout(location = 3) in vec3 world;
layout(location = 0) out vec4 o;
void main()
{
    float r = length(q); if (r > 1.0) discard;
    uint s = uint(shape.z * 65535.0); vec2 g = q * 1.5 + vec2(30.0 + shape.z * 9.0, 30.0 - shape.x * 0.5);
    float body = gfbm(g, s) * 0.75 + gfbm(g * 2.7 + 11.0, s + 5u) * 0.45;
    float a = smoothstep(0.34 + 0.22 * shape.x, 0.85, body * (1.0 - r * r * 0.8) + 0.12 * (1.0 - r));
    // Grain: it is made of droplets.
    a *= 0.7 + 0.6 * ghash1(uvec3(uvec2(ivec2(world.xz * 60.0 + 4000.0)), uint(world.y * 60.0 + 4000.0)));
    float d = texelFetch(goreDepth, ivec2(gl_FragCoord.xy), 0).r;
    if (d > 0.0) a *= clamp((frame.skyColour.w / d - frame.skyColour.w / gl_FragCoord.z) / (lit.w * 0.5), 0.0, 1.0);
    a *= shape.y * smoothstep(0.0, 0.05, shape.x) * (1.0 - shape.x) * (1.0 - shape.x * 0.5);
    vec3 c = mix(vec3(0.135, 0.0085, 0.028), vec3(0.32, 0.03, 0.02), shape.w) * lit.rgb;
    o = vec4(goreAir(c, world) * a, a);
}
