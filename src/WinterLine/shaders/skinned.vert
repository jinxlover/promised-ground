#version 450

// Skinned meshes (SkinnedMeshPass colour pass): the soldiers, shaded by skinned.frag (mesh_surface.glsl, as every mesh).
#define SKIN_SET 2
#define MESH_SKINNED 1
#include "mesh_common.glsl"
#include "skinned_common.glsl"

invariant gl_Position;

layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec4 worldTangent;
layout(location = 3) out vec2 uv;
layout(location = 4) out vec4 vertexColor;
layout(location = 5) flat out vec4 params;
layout(location = 6) out vec3 patternPosition;
layout(location = 7) out vec3 patternNormal;

void main()
{
    SkinnedInstance instance = skinnedInstance();
    vec4 world = skinnedWorld(instance);
    // Skinning and instance matrices are rotations and translations, so they also turn normals.
    mat3 turn = mat3(instance.model) * mat3(skinMatrix(instance.bones.x));
    worldPosition = world.xyz;
    worldNormal = turn * inNormal;
    worldTangent = vec4(turn * inTangent.xyz, inTangent.w);
    uv = inUv;
    vertexColor = inColor;
    params = instance.params;
    // Bind pose, shifted per soldier, so snow and dirt patterns ride on the body and differ between soldiers.
    patternPosition = inPosition + vec3(37.0, 0.0, 53.0) * instance.params.x;
    patternNormal = inNormal;
    gl_Position = pc.viewProj * world;
}
