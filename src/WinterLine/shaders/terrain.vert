#version 450

// The ground with the trenches roofed over (TerrainVertex). Shares its outputs and push block with trench.vert,
// so terrain.frag shades both meshes.
layout(push_constant) uniform Push
{
    mat4 viewProj;
    vec4 sunDirection; // xyz toward the sun; w trench floor half width
    vec4 sunColour;    // rgb sun radiance;  w trench top half width
    vec4 skyColour;    // rgb sky fill;      w trench depth
    vec4 camera;       // xyz camera position
} pc;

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
    worldPosition = inPosition;
    worldNormal = inNormal;
    masks = inMasks;
    // U along +X, V along +Z; the bitangent (-V) is -Z = cross(+Y, +X).
    tangent = vec4(1.0, 0.0, 0.0, 1.0);
    uv = inPosition.xz;
    cutDistance = vec2(inTrenchDistance, 1000.0);
    kind = 0.0;
    gl_Position = pc.viewProj * vec4(inPosition, 1.0);
}
