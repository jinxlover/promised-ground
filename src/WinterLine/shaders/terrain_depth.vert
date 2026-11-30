#version 450

// Depth only for the ground (TerrainVertex): the sun's shadow cascades and the camera's depth prepass, with the
// battle's craters (ground_marks.glsl) exactly as terrain.vert places them. Same push block and outputs as shadow.vert
// (shadow.frag cuts the trench out).
layout(push_constant) uniform Push
{
    mat4 viewProj;
    vec4 params; // x mode (0 ground), y trench floor half width, z top half width, w depth
} pc;

#define MARKS_SET 0
#include "ground_marks.glsl"

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec2 inCut;

layout(location = 0) out vec2 cut;

// Same expression as terrain.vert, so the prepass depth matches the colour pass exactly.
invariant gl_Position;

void main()
{
    cut = inCut;
    vec3 position = markedPosition(inPosition);
    gl_Position = pc.viewProj * vec4(position, 1.0);
}
