#version 450
// The crowd in the sun's shadow cascades.
#define CROWD_SET 0
#include "crowd_common.glsl"

void main()
{
    CrowdBody b = crowdBody();
    gl_Position = crowdLost(b) ? CROWD_GONE : pc.viewProj * vec4(crowdWorld(b, crowdPose(b.pose.xyz)), 1.0);
}
