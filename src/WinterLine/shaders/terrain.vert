#version 450

// The ground with the trenches roofed over (TerrainVertex), lowered and raised by the battle's craters
// (ground_marks.glsl). Shares its outputs and push block with trench.vert, so terrain.frag shades both meshes.
layout(push_constant) uniform Push
{
    mat4 viewProj;
    vec4 trench; // x floor half width, y top half width, z depth
} pc;

#include "ground_marks.glsl"

// Same expression as terrain_depth.vert, so the colour pass lands exactly on the prepass depth.
invariant gl_Position;

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec4 inMasks;
layout(location = 3) in float inTrenchDistance;

layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec4 masks;
layout(location = 3) out vec4 tangent;
layout(location = 4) out vec2 uv;
layout(location = 5) out vec2 cutDistance;
layout(location = 6) flat out float kind;

void main()
{
    vec3 position = markedPosition(inPosition);
    worldPosition = position;
    worldNormal = markedNormal(inPosition, inNormal);
    masks = inMasks;
    // U along +X, V along +Z; the bitangent (-V) is -Z = cross(+Y, +X).
    tangent = vec4(1.0, 0.0, 0.0, 1.0);
    uv = inPosition.xz;
    cutDistance = vec2(inTrenchDistance, 1000.0);
    kind = 0.0;
    gl_Position = pc.viewProj * vec4(position, 1.0);
}
