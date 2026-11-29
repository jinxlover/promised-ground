#version 450

// Shared with TerrainPass.Push (112 bytes).
layout(push_constant) uniform Push
{
    mat4 viewProj;
    vec4 sunDirection; // xyz: unit vector toward the sun
    vec4 sunColour;    // rgb: sun radiance
    vec4 skyColour;    // rgb: sky fill
} pc;

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec4 inMasks;

layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec4 masks;

void main()
{
    worldPosition = inPosition;
    worldNormal = inNormal;
    masks = inMasks;
    gl_Position = pc.viewProj * vec4(inPosition, 1.0);
}
