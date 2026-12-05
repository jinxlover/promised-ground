#version 450
// Trench floors and walls (Ground/TrenchWorks.cs).
#include "lighting.glsl"
#include "ground_common.glsl"
layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec4 inAlong;   // xy texture place (m along the wall, m below the lip), z depth of the cut here, w 1 on walls
invariant gl_Position;
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec4 along;
void main() { worldPosition = inPosition; worldNormal = inNormal; along = inAlong; gl_Position = pc.viewProj * vec4(inPosition, 1.0); }
