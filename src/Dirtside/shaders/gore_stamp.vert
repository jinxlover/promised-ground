#version 450
// One mark of fluid drawn into a ground-aligned stain layer (GoreStains.cs). pc.eye: corner x, z, size and texel of this copy of the layer.
#include "gore_common.glsl"
layout(location = 0) out vec2 q;        // in radii; x along the throw
layout(location = 1) flat out vec4 a;   // radius, stretch, amount, birth (ks)
layout(location = 2) flat out uint code;

void main()
{
    Stamp s = stamps[gl_InstanceIndex];
    float stretch = max(length(s.along), 1.0);
    vec2 d = normalize(s.along + vec2(1e-6, 0.0)), e = vec2(-d.y, d.x);
    float r = max(s.radius, pc.eye.w * 0.8);
    vec2 c = vec2[](vec2(-1, -1), vec2(1, -1), vec2(1, 1), vec2(-1, -1), vec2(1, 1), vec2(-1, 1))[gl_VertexIndex];
    q = c * vec2(stretch, 1.0);
    vec2 map = vec2(s.x, s.z) + (d * q.x + e * q.y) * r;
    float thin = s.radius / r;
    a = vec4(r, stretch, s.amount * thin * thin, s.birth * 0.001);
    code = s.code;
    gl_Position = vec4((map - pc.eye.xy) / pc.eye.z * 2.0 - 1.0, 0.0, 1.0);
}
