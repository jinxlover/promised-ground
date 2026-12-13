#version 450
// A ghost of a place model (Places/PlacePass's vertex format): the model at rest, turned, scaled, standing where it will be built.
#include "ghost_common.glsl"
layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec2 inUv;
layout(location = 2) in vec4 inNormal;
layout(location = 3) in vec4 inTangent;
layout(location = 4) in vec4 inColour;
layout(location = 5) in uvec4 inWhat;  // layer, part, step, -
layout(location = 6) in vec4 iPlace;   // xyz, w yaw
layout(location = 7) in vec4 iTint;    // ghost colour, a its strength
layout(location = 8) in vec4 iInfo;    // x built (0: not started), y model height (negative: a grown work, v0.1.1), z seed, w size
invariant gl_Position;
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec3 local;
layout(location = 3) flat out vec4 base; // w: 1 + the face's code / 256 (a model), 0 (a box)
layout(location = 4) flat out vec4 tint;
layout(location = 5) flat out vec4 info;

// The material layers' plain colours (tools/blender/humans/make_materials.py order), so the ghost keeps the model's light and dark parts.
// v0.1.1 (bugwire W2): and the bug works' seven after ours: turf, paste, shell, copper rib, resin, sap, black glass.
// v0.3.10 (v0310-picture): and the airstrip's planks, their white paint and its rolled stone.
const vec3 LAYERS[28] = vec3[28](vec3(0.42, 0.40, 0.36), vec3(0.22, 0.22, 0.23), vec3(0.30, 0.28, 0.27), vec3(0.40, 0.22, 0.16), vec3(0.26, 0.27, 0.28), vec3(0.75, 0.38, 0.08),
    vec3(0.50, 0.48, 0.44), vec3(0.18, 0.18, 0.19), vec3(0.36, 0.26, 0.16), vec3(0.30, 0.22, 0.14), vec3(0.45, 0.40, 0.32), vec3(0.40, 0.36, 0.34), vec3(0.30, 0.30, 0.30),
    vec3(0.30, 0.30, 0.30), vec3(0.30, 0.30, 0.30), vec3(0.55, 0.60, 0.62), vec3(0.90, 0.45, 0.15), vec3(0.45, 0.40, 0.32),
    vec3(0.24, 0.20, 0.23), vec3(0.46, 0.42, 0.36), vec3(0.36, 0.25, 0.15), vec3(0.20, 0.13, 0.08), vec3(0.45, 0.25, 0.06), vec3(0.60, 0.36, 0.08), vec3(0.03, 0.03, 0.035),
    vec3(0.27, 0.27, 0.26), vec3(0.63, 0.61, 0.58), vec3(0.43, 0.42, 0.40));

mat3 yawMatrix(float a) { float s = sin(a), c = cos(a); return mat3(vec3(c, 0, -s), vec3(0, 1, 0), vec3(s, 0, c)); }

void main()
{
    vec3 p = inPosition; if (p.y < 0.004 && inWhat.y == 0u && iInfo.y >= 0.0) p.y -= 1.2; // the foundation reaches into the ground, as the built model's does (not a grown work's)
    mat3 m = yawMatrix(iPlace.w); vec3 w = iPlace.xyz + m * (p * iInfo.w);
    worldPosition = w; worldNormal = m * inNormal.xyz; local = p; base = vec4(LAYERS[min(inWhat.x, 27u)], 1.0 + float(inWhat.w) / 256.0); tint = iTint; info = iInfo;
    gl_Position = pc.viewProj * vec4(w, 1.0);
}
