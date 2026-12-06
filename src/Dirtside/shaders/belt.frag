#version 450
#include "lighting.glsl"
#include "belt_shape.glsl"
layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec2 local;
layout(location = 2) flat in vec4 state;
layout(location = 3) flat in vec4 lane0;
layout(location = 4) flat in vec4 lane1;
layout(location = 5) flat in float len;
layout(location = 0) out vec4 outColour;
// A painted belt tile, our own drawing in Factorio's manner: dark rubber with fine ridges and a bold chevron that move ahead at the belt's speed (still when dark or stuck),
// steel rails on both sides with an orange line, a seam at each tile's end. Amber chevrons: moving. Grey: no power. Dull amber: stuck behind a full belt.
// Far away one plate is a whole strip: each lane in the colour of what rides it, as strong as the lane is full. A ghost is pale green rails until it is laid.
void main()
{
    vec2 uv; if (!beltShape(local, state, uv)) discard; float u = uv.x, v = uv.y, a = abs(u); float far = length(fwidth(uv));
    bool ghost = beltGhostPart(uv, len, state.w); if (ghost && a < 0.6) discard;
    vec3 rubber = vec3(0.030, 0.028, 0.026), steel = vec3(0.11, 0.115, 0.12), orange = vec3(0.80, 0.17, 0.012), pale = vec3(0.75, 0.72, 0.62);
    vec3 c; float glow = 0.0;
    if (a > 0.6)
    {
        // The rails: steel, a thin orange line along the outside, a dark seam where tiles meet.
        c = steel * (0.85 + 0.3 * smoothstep(0.75, 0.62, a)); c = mix(c, orange * 0.6, smoothstep(0.012 + far, 0.0, abs(a - 0.69)));
        if (state.y < 2.5) { float seam = abs(fract(v / 1.5 + 0.5) - 0.5) * 1.5; c *= mix(0.45, 1.0, smoothstep(0.0, 0.03 + far, seam)); }
        if (ghost) { c = vec3(0.10, 0.45, 0.10); glow = 0.06; }
    }
    else if (state.y > 2.5)
    {
        // A far strip: each lane in the colour of what rides it, stronger the fuller it is; a thin dark line between the lanes.
        vec4 lane = u < 0.0 ? lane0 : lane1; c = mix(rubber * 2.0, lane.rgb, lane.w > 0.0 ? 0.35 + 0.65 * lane.w : 0.0); c *= mix(0.5, 1.0, smoothstep(0.0, 0.04 + far, a));
    }
    else
    {
        float p = v - state.x; // the surface, moved along
        float ridge = abs(fract(p / 0.1875) - 0.5); c = rubber * (1.0 + 0.9 * smoothstep(0.32, 0.5, ridge) * smoothstep(0.3, 0.05, far));
        // The chevron, one in each half tile, pointing the way it runs.
        float ch = fract((p - a * 0.55) / 0.75); float bar = smoothstep(0.0, 0.02 + far, ch) * smoothstep(0.17 + far, 0.15, ch) * smoothstep(0.52, 0.46, a);
        vec3 ink = state.z > 1.5 ? vec3(0.32, 0.17, 0.04) : state.z > 0.5 ? vec3(0.95, 0.50, 0.06) : vec3(0.20, 0.20, 0.19); c = mix(c, ink * 0.55, bar); if (state.z > 0.5 && state.z < 1.5) glow = bar * 0.05;
        if (state.w < 0.999) c = mix(c, pale * 0.4, 0.25); // a ghost's laid part, still pale
    }
    Surface s; s.albedo = c; s.normal = vec3(0.0, 1.0, 0.0); s.geometricNormal = s.normal; s.roughness = a > 0.6 ? 0.45 : 0.85; s.metallic = a > 0.6 ? 0.6 : 0.0; s.occlusion = 1.0; s.translucency = 0.0;
    outColour = vec4(shade(s, worldPosition) + c * glow * 9.0, 1.0);
}
