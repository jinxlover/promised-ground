#version 450

// Trench floors and walls (TrenchVertex). Same outputs and push block as terrain.vert.
layout(push_constant) uniform Push
{
    mat4 viewProj;
    vec4 trench; // x floor half width, y top half width, z depth
} pc;

// Same expression as shadow.vert, so the colour pass lands exactly on the prepass depth.
invariant gl_Position;

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec4 inTangent;
layout(location = 3) in vec2 inUv;
layout(location = 4) in vec2 inCut;
layout(location = 5) in float inKind;

layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec4 masks;
layout(location = 3) out vec4 tangent;
layout(location = 4) out vec2 uv;
layout(location = 5) out vec2 cutDistance;
layout(location = 6) flat out float kind;

void main()
{
    worldPosition = inPosition;
    worldNormal = inNormal;
    masks = vec4(1.0, 0.0, 0.0, 0.0);
    tangent = inTangent;
    uv = inUv;
    cutDistance = inCut;
    kind = inKind;
    gl_Position = pc.viewProj * vec4(inPosition, 1.0);
}
