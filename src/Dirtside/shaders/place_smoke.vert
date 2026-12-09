#version 450
// Chimney smoke without any memory: each stack is a fixed number of puffs whose place and size follow from the time alone.
#include "lighting.glsl"
struct Stack { vec4 at; vec4 how; }; // xyz mouth, w radius; x strength 0..1, y seed, z soot 0..1
layout(std430, set = 1, binding = 0) readonly buffer Stacks { vec4 wind; Stack stacks[]; }; // wind xyz m/s, w puffs a stack
layout(location = 0) out vec2 disc;
layout(location = 1) flat out vec4 puff;  // age 0..1, seed, opacity, soot
layout(location = 2) flat out vec3 centre;
layout(location = 3) flat out vec4 axisR; // w: RT, 1 when the puff's middle sees the sun
layout(location = 4) flat out vec3 axisU;
float h1(float x) { return fract(sin(x * 91.345) * 47453.5453); }
void main()
{
    int n = int(wind.w); Stack s = stacks[gl_InstanceIndex / n]; int k = n - 1 - gl_InstanceIndex % n; float life = 19.0;
    float turn = frame.camera.w / life + s.how.y, id = floor(turn * float(n)), f = fract(turn * float(n)); float age = (float(k) + f) / float(n), born = id - float(k); float r1 = h1(born + s.how.y * 77.0), r2 = h1(born * 1.7 + 3.1), r3 = h1(born * 2.3 + 9.7); float t = age * life;
    float strength = s.how.x; float rise = (1.0 + 1.6 * strength) * (1.0 - exp(-t * 0.42)) / 0.42 * (0.85 + 0.3 * r1); vec3 p = s.at.xyz + vec3(0, rise, 0) + wind.xyz * (t - (1.0 - exp(-t * 0.5)) / 0.5) * (0.85 + 0.3 * r2) + vec3(r1 - 0.5, (r3 - 0.5) * 0.6, r2 - 0.5) * (0.5 * s.at.w + t * 0.42);
    float r = s.at.w * 1.10 + t * (0.17 + 0.15 * r3) * (0.6 + 0.8 * min(1.0, s.at.w)) + 0.05;
    vec3 back = normalize(frame.camera.xyz - p), right = normalize(cross(vec3(0, 1, 0), back)), upv = cross(back, right); vec2 c = vec2[](vec2(-1, -1), vec2(1, -1), vec2(1, 1), vec2(-1, -1), vec2(1, 1), vec2(-1, 1))[gl_VertexIndex];
#ifdef RT
    disc = c; puff = vec4(age, r1, 0.8 * sqrt(strength) * smoothstep(0.0, 0.05, age) * pow(1.0 - age, 1.7), s.how.z); centre = p; axisR = vec4(right, strength <= 0.001 ? 1.0 : rtSunPlain(p, RT_STATIC)); /* RT: w, the puff's share of the sun: one ray a corner, not one a pixel */ axisU = upv; gl_Position = strength <= 0.001 ? vec4(2, 2, 2, 1) : frame.viewProj * vec4(p + (right * c.x + upv * c.y) * r, 1.0);
#else
    disc = c; puff = vec4(age, r1, 0.8 * sqrt(strength) * smoothstep(0.0, 0.05, age) * pow(1.0 - age, 1.7), s.how.z); centre = p; axisR = vec4(right, r); axisU = upv; gl_Position = strength <= 0.001 ? vec4(2, 2, 2, 1) : frame.viewProj * vec4(p + (right * c.x + upv * c.y) * r, 1.0);
#endif
}
