#version 450
#define PLACE_SET 1
#include "place_common.glsl"
invariant gl_Position;
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec4 worldTangent;
layout(location = 3) out vec3 uvLayer;
layout(location = 4) out vec4 colour;
layout(location = 5) out vec3 local;
layout(location = 6) flat out vec4 state;
layout(location = 7) flat out vec4 tint;
layout(location = 8) flat out vec4 light; // lamps, fires, seed, ground height
layout(location = 9) flat out uvec2 grown; // v0.1.1 (bugwire W2): place_common.glsl grownOf
layout(location = 10) flat out vec4 cut;   // v0.1.2 (cutaway W3): place_common.glsl placeCutAway
void main()
{
    vec3 n = inNormal.xyz, t = inTangent.xyz; vec2 uv = inUv; float s = float(inWhat.z) / 255.0;
    vec3 p = movePart(founded(inPosition), inWhat.y, s, iMove.x, iState.z, iState.w, n, t, uv); mat3 m = yawMatrix(iPlace.w); vec3 w = placeWorld(p);
    worldPosition = w; worldNormal = m * n; worldTangent = vec4(m * t, inTangent.w); uvLayer = vec3(uv, float(inWhat.x)); colour = inColour; local = p; state = iState; tint = iTint; light = vec4(iLight.xy, iMove.z, iPlace.y); grown = grownOf(); cut = iCut;
    gl_Position = pc.viewProj * vec4(w, 1.0);
}
