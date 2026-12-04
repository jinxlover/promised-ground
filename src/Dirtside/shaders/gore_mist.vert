#version 450
// Fine spray that hangs after a burst: the only part of the gore that blends. Lit once, at its middle.
#include "gore_common.glsl"
layout(location = 0) out vec2 q;
layout(location = 1) flat out vec4 shape;  // age 0..1, dense, chance, human
layout(location = 2) flat out vec4 lit;    // light, radius (m)
layout(location = 3) out vec3 world;

void main()
{
    GorePuff d = puffs[gl_InstanceIndex]; float t = GORE_TIME - d.fromBirth.w, age = t / d.speedLife.w;
    gl_Position = vec4(0.0, 0.0, -1.0, 1.0); q = vec2(0.0); shape = lit = vec4(0.0); world = vec3(0.0);
    if (t < 0.0 || age >= 1.0) return;
    vec3 p = toWorld(flight(d.fromBirth.xyz, d.speedLife.xyz, 3.8, t)); p.y += 0.86 * GRAVITY / 3.8 * (t - (1.0 - exp(-3.8 * t)) / 3.8); // droplets this fine hardly fall
    float r = d.shape.x * (0.35 + 1.15 * (1.0 - exp(-5.0 * t)) + 0.35 * t); vec3 e = normalize(frame.camera.xyz - p), s = normalize(cross(vec3(0, 1, 0), e)), u = cross(e, s);
    vec2 c = vec2[](vec2(-1, -1), vec2(1, -1), vec2(1, 1), vec2(-1, -1), vec2(1, 1), vec2(-1, 1))[gl_VertexIndex]; q = c;
    world = p + (s * c.x + u * c.y) * r; gl_Position = pc.viewProj * vec4(world, 1.0);
    float sun = sunShadow(p, vec3(0, 1, 0), 0.5), front = pow(max(dot(-e, frame.sunDirection.xyz), 0.0), 3.0);
    lit = vec4(frame.sunColour.rgb * sun * (0.30 + 0.6 * front) + frame.skyColour.rgb * 0.5, r); shape = vec4(age, d.shape.y, d.shape.z, d.shape.w);
}
