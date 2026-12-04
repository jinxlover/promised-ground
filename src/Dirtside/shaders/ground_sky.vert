#version 450
// The sky: one triangle over the screen at infinite distance.
#include "lighting.glsl"
layout(location = 0) out vec3 ray;
void main()
{
    vec2 p = vec2(gl_VertexIndex == 1 ? 3.0 : -1.0, gl_VertexIndex == 2 ? 3.0 : -1.0);
    vec4 a = frame.invViewProj * vec4(p, 0.5, 1.0), b = frame.invViewProj * vec4(p, 0.9, 1.0);
    ray = a.xyz / a.w - b.xyz / b.w; gl_Position = vec4(p, 0.0, 1.0);
}
