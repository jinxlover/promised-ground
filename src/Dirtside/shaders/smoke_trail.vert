#version 450

// v0.3.10 (v0310-bugs-seen): one piece of a thin smoke or steam ribbon (Effects/FxSmokeTrails.cs). Two triangles between two places of the way flown, turned to the eye. Each end is turned by the way through
// its neighbours, so that two pieces meet without a gap.
#include "lighting.glsl"
#include "round_common.glsl"

layout(location = 0) in vec4 iAhead;  // the place before the newer end (w: seconds since each was passed)
layout(location = 1) in vec4 iFrom;   // the newer end
layout(location = 2) in vec4 iTo;     // the older end
layout(location = 3) in vec4 iBehind; // the place after the older end
layout(location = 4) in vec4 iColour; // rgb its albedo, w how thick
layout(location = 5) in vec4 iSize;   // x metres wide when new, y when old, z seconds it lasts

layout(location = 0) out float across;
layout(location = 1) out float thick;
layout(location = 2) out vec3 place;
layout(location = 3) flat out vec3 albedo;

void main()
{
    // corners: 0 (new, -), 1 (new, +), 2 (old, +), 3 (new, -), 4 (old, +), 5 (old, -)
    int corner = gl_VertexIndex % 6;
    bool old = corner == 2 || corner == 4 || corner == 5;
    float side = (corner == 1 || corner == 2 || corner == 4) ? 1.0 : -1.0;
    vec4 p = old ? iTo : iFrom;
    vec3 way = old ? iFrom.xyz - iBehind.xyz : iAhead.xyz - iTo.xyz;
    vec3 toEye = frame.camera.xyz - p.xyz;
    float dist = max(length(toEye), 0.1);
    vec3 sideWay = cross(way, toEye);
    float l = length(sideWay);
    sideWay = l > 1e-4 ? sideWay / l : vec3(1.0, 0.0, 0.0);
    float age = clamp(p.w / max(iSize.z, 1e-3), 0.0, 1.0);
    float wide = mix(iSize.x, iSize.y, sqrt(age));
    float least = pc.more.y * dist / max(pc.more.x, 1.0);
    float drawn = max(wide, least);
    p.xyz += sideWay * 0.5 * drawn * side;
    across = side;
    thick = iColour.w * (1.0 - age) * (1.0 - age) * clamp(wide / drawn, 0.25, 1.0);
    place = p.xyz;
    albedo = iColour.rgb;
    gl_Position = frame.viewProj * vec4(p.xyz, 1.0);
}
