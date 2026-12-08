#version 450
// Places, depth only (shadow cascades, prepass) and the moving parts' velocity.
#include "place_common.glsl"
invariant gl_Position;
layout(location = 0) out vec3 local;
layout(location = 1) flat out vec4 state;
layout(location = 2) flat out vec2 sizeSeed;
layout(location = 3) out vec4 nowClip;
layout(location = 4) out vec4 beforeClip;
layout(location = 5) flat out uvec2 grown; // v0.1.1 (bugwire W2): shadows and motion follow what shows of a grown work
layout(location = 6) flat out vec4 cut;    // v0.1.2 (cutaway W3): the camera's passes cut (place_common.glsl placeCutAway); shadows don't
void main()
{
    vec3 n = inNormal.xyz, t = inTangent.xyz; vec2 uv = inUv; float s = float(inWhat.z) / 255.0;
    vec3 p = movePart(founded(inPosition), inWhat.y, s, iMove.x, iState.z, iState.w, n, t, uv); vec3 w = placeWorld(p); local = p; state = iState; sizeSeed = vec2(iTint.w, iMove.z); grown = grownOf(); cut = iCut;
    nowClip = beforeClip = vec4(0, 0, 0, 1);
    if (pc.misc.y > 0.0)
    {
        vec3 n2 = n, t2 = t; vec3 q = movePart(founded(inPosition), inWhat.y, s, iMove.y, iState.z, iState.w, n2, t2, uv);
        if (distance(q, p) > 0.7) q = p; // wrapped round a belt, or a hammer's loop
        nowClip = steadyViewProj * vec4(w, 1.0); beforeClip = prevViewProj * vec4(placeWorld(q), 1.0);
    }
    gl_Position = pc.viewProj * vec4(w, 1.0);
}
