#version 450

// v0.1.2 (defences W3, B10 3): a spotlight's beam, a soft see-through cone from the lamp to its pool on the ground, drawn additively through the night air.
// No vertex buffer: SIDES slices round the cone, two triangles each, from the push constants (Effects/FxBeams.cs).
#include "lighting.glsl"

layout(push_constant) uniform Push
{
    vec4 apex;   // xyz the lamp (picture space), w its radius (m)
    vec4 pool;   // xyz the middle of the pool on the ground, w its radius (m)
    vec4 colour; // rgb, w brightness
    vec4 more;   // x how much of the beam shows in the air (haze), y the night (0 day .. 1)
} pc;

layout(location = 0) out vec3 vWorld;
layout(location = 1) out vec3 vNormal;
layout(location = 2) out float vAlong;

const int SIDES = 24;

void main()
{
    int slice = gl_VertexIndex / 6, corner = gl_VertexIndex % 6;
    // corners: 0 apex a, 1 pool a, 2 pool b, 3 apex a, 4 pool b, 5 apex b
    int side = (corner == 2 || corner == 4 || corner == 5) ? slice + 1 : slice;
    bool far = corner == 1 || corner == 2 || corner == 4;
    vec3 axis = pc.pool.xyz - pc.apex.xyz;
    float len = max(length(axis), 0.01);
    vec3 w = axis / len;
    vec3 u = normalize(abs(w.y) < 0.95 ? cross(w, vec3(0.0, 1.0, 0.0)) : cross(w, vec3(1.0, 0.0, 0.0)));
    vec3 v = cross(w, u);
    float a = float(side) / float(SIDES) * 6.2831853;
    vec3 ring = u * cos(a) + v * sin(a);
    float r = far ? pc.pool.w : pc.apex.w;
    vec3 p = (far ? pc.pool.xyz : pc.apex.xyz) + ring * r;
    vWorld = p;
    vNormal = normalize(ring * len - w * (pc.pool.w - pc.apex.w));
    vAlong = far ? 1.0 : 0.0;
    gl_Position = frame.viewProj * vec4(p, 1.0);
}
