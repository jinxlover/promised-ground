#include "gore_common.glsl"
layout(location = 0) in vec2 q;
layout(location = 1) flat in vec4 shape;
layout(location = 2) in vec3 world;
layout(location = 3) flat in vec3 along;
layout(location = 4) flat in vec3 across;
layout(location = 5) flat in vec3 toEye;
layout(location = 6) in vec4 nowClip;
layout(location = 7) in vec4 beforeClip;

// False outside the drop. n: its surface.
bool dropShape(out vec3 n)
{
    float back = clamp(-q.x / (1.0 + shape.x), 0.0, 1.0), seed = shape.z * 57.0;
    float w = q.x > 0.0 ? sqrt(max(1.0 - q.x * q.x, 0.0)) : pow(1.0 - back, mix(0.5, 1.15, min(shape.x * 0.3, 1.0)));
    // Long ones neck and bead.
    if (shape.x > 2.0) w *= 1.0 - 0.45 * smoothstep(0.1, 0.5, back) * (0.5 + 0.5 * sin(q.x * 1.9 + seed));
    float bend = shape.x > 1.0 ? sin(q.x * 0.55 + seed) * 0.22 * back : 0.0, y = (q.y - bend) / max(w, 1e-3);
    n = vec3(0.0, 1.0, 0.0);
    if (w < 0.03 || abs(y) > 1.0 || back >= 1.0) return false;
    if (shape.y < 1.0 && lightingNoise(gl_FragCoord.xy) > shape.y) return false;
    n = normalize(across * y + toEye * sqrt(max(1.0 - y * y, 0.02)) + along * (q.x > 0.0 ? q.x : -0.25 * back));
    return true;
}
