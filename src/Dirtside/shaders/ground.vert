#version 450

// One square of ground: 64 x 64 quads and a skirt, without vertex buffers. Every second vertex slides onto the line between its
// neighbours as the square gets far, so it has its coarser parent's shape exactly when that takes over: no cracks, no pops.
// The same shader serves the shadow maps, the depth prepass and the colour pass.
#include "lighting.glsl"
#include "ground_common.glsl"

#define N 64
#define ROW 65

invariant gl_Position;
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec2 slope;       // of the untouched ground, metres a metre
layout(location = 2) out vec3 kindAt;
layout(location = 3) out vec3 changeAt;    // z < 0: untouched
layout(location = 4) flat out float changeScale;

float surface(Patch p, ivec2 v, vec2 m)
{
    float h = baseAt(p, v);
    if (p.layers.y >= 0.0)
    {
        vec3 uv = changeUv(p, m);
        // Far squares have four change texels a step: take their mean, or small craters would be hit or missed at random.
        if (p.change.z * p.place.z > 1.5 * float(N))
        {
            float e = 1.0 / CHANGE_TEXELS;
            h += 0.25 * (textureLod(changeShape, uv + vec3(e, e, 0.0), 0.0).r + textureLod(changeShape, uv + vec3(-e, e, 0.0), 0.0).r
                + textureLod(changeShape, uv + vec3(e, -e, 0.0), 0.0).r + textureLod(changeShape, uv + vec3(-e, -e, 0.0), 0.0).r);
        }
        else h += textureLod(changeShape, uv, 0.0).r;
    }
    return h;
}

void main()
{
    Patch p = patches[gl_InstanceIndex];
    ivec2 v; float skirt = 0.0; float quad = p.place.z / float(N);
    if (gl_VertexIndex < ROW * ROW) v = ivec2(gl_VertexIndex % ROW, gl_VertexIndex / ROW);
    else
    {
        int k = gl_VertexIndex - ROW * ROW, side = k / ROW, i = k % ROW; skirt = quad * 2.0 + 0.3;
        v = side == 0 ? ivec2(i, 0) : side == 1 ? ivec2(i, N) : side == 2 ? ivec2(0, i) : ivec2(N, i);
    }
    vec2 m = vec2(v) * quad; float h = surface(p, v, m); vec2 xz = p.place.xy + m;
    float far = distance(frame.camera.xyz, vec3(xz.x, h, xz.y)); float morph = smoothstep(0.72, 0.97, far / p.place.w);
    ivec2 odd = v & 1;
    if (morph > 0.0 && (odd.x | odd.y) != 0) h = mix(h, 0.5 * (surface(p, v - odd, m - vec2(odd) * quad) + surface(p, v + odd, m + vec2(odd) * quad)), morph);
    vec2 near = vec2(baseAt(p, v + ivec2(1, 0)) - baseAt(p, v - ivec2(1, 0)), baseAt(p, v + ivec2(0, 1)) - baseAt(p, v - ivec2(0, 1))) / (2.0 * quad);
    vec2 wide = vec2(baseAt(p, v + ivec2(2, 0)) - baseAt(p, v - ivec2(2, 0)), baseAt(p, v + ivec2(0, 2)) - baseAt(p, v - ivec2(0, 2))) / (4.0 * quad);
    slope = mix(near, wide, morph);
    worldPosition = vec3(xz.x, h - skirt, xz.y); kindAt = kindUv(p, m); changeAt = p.layers.y < 0.0 ? vec3(0.0, 0.0, -1.0) : changeUv(p, m); changeScale = p.change.z;
    gl_Position = pc.viewProj * vec4(worldPosition, 1.0);
}
