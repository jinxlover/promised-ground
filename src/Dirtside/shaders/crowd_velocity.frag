#version 450
// Previous minus current screen position in pixels (Render/Velocity.cs is the reference).
#define CROWD_SET 0
#include "crowd_common.glsl"

layout(location = 0) in vec3 nowClip;
layout(location = 1) in vec3 oldClip;
layout(location = 0) out vec2 outVelocity;

void main()
{
    outVelocity = (oldClip.xy / oldClip.z - nowClip.xy / nowClip.z) * 0.5 * crowdFrame.screen.xy;
}
