#version 450

// Instanced meshes (MeshPass colour pass).
#include "mesh_common.glsl"

invariant gl_Position;

layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec4 worldTangent;
layout(location = 3) out vec2 uv;
layout(location = 4) out vec4 vertexColor;
layout(location = 5) flat out vec4 params;

void main()
{
    mat4 model = instanceModel();
    vec4 world = meshWorld();
    // Instances use rotation and uniform scale only, so the model matrix also turns normals.
    worldPosition = world.xyz;
    worldNormal = mat3(model) * inNormal;
    worldTangent = vec4(mat3(model) * inTangent.xyz, inTangent.w);
    uv = inUv;
    vertexColor = inColor;
    params = inParams;
    gl_Position = pc.viewProj * world;
}
