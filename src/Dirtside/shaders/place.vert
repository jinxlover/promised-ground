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
// v0.3.8 (places G12, M10): neighbouring buildings no longer show the same plates in the same places: each building's own seed (iMove.z) moves its
// texture, but only by whole plates on ship plate (1 m by 2 m in its 8 m tile), so seams stay on the model's ribs and bars; by whole boards up concrete
// (its pours and tie holes keep their rows) and any whole texel on bug turf and paste (no layout to keep). Every other layer stays as modelled.
vec2 placeShift(uint layer, float seed)
{
    vec2 r = fract(vec2(seed * 7.13, seed * 3.71) + vec2(0.31, 0.67));
    if (layer == 1u) return floor(r * vec2(8.0, 4.0)) / vec2(8.0, 4.0);
    if (layer == 0u) return vec2(floor(r.x * 1024.0) / 1024.0, floor(r.y * 16.0) / 16.0);
    if (layer == 18u || layer == 19u) return floor(r * 1024.0) / 1024.0;
    return vec2(0.0);
}
void main()
{
    vec3 n = inNormal.xyz, t = inTangent.xyz; vec2 uv = inUv; float s = float(inWhat.z) / 255.0;
    vec3 p = movePart(founded(inPosition), inWhat.y, s, iMove.x, iState.z, iState.w, n, t, uv); mat3 m = yawMatrix(iPlace.w); vec3 w = placeWorld(p);
    worldPosition = w; worldNormal = m * n; worldTangent = vec4(m * t, inTangent.w); uvLayer = vec3(uv + placeShift(inWhat.x, iMove.z), float(inWhat.x)); colour = inColour; local = p; state = iState; tint = iTint; light = vec4(iLight.xy, iMove.z, iPlace.y); grown = grownOf(); cut = iCut;
    gl_Position = pc.viewProj * vec4(w, 1.0);
}
