#version 450

// Depth only: the sun's shadow cascades and the camera's depth prepass. Any vertex layout works as long as
// location 0 is the position; location 1 carries what the fragment shader needs to cut surfaces away (for the
// ground and trench: distance to the own cut and to the nearest other cut).
layout(push_constant) uniform Push
{
    mat4 viewProj;
    vec4 params; // x mode (0 ground, 1 trench, 2 solid), y trench floor half width, z top half width, w depth
} pc;

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec2 inCut;

layout(location = 0) out vec2 cut;

// Same expression as terrain.vert and trench.vert, so the prepass depth matches the colour pass exactly.
invariant gl_Position;

void main()
{
    cut = inCut;
    gl_Position = pc.viewProj * vec4(inPosition, 1.0);
}
