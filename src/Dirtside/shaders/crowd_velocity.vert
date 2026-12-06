#version 450
// The crowd in the camera's depth prepass, which also writes how far each surface moved since last frame.
#define CROWD_SET 0
#include "crowd_common.glsl"

invariant gl_Position;
layout(location = 0) out vec3 nowClip;
layout(location = 1) out vec3 oldClip;

void main()
{
    CrowdBody b = crowdBody();
    if (crowdLost(b)) { gl_Position = CROWD_GONE; nowClip = oldClip = vec3(0.0, 0.0, 1.0); return; }
    vec3 world = crowdWorld(b, crowdPose(b.pose.xyz));
    nowClip = (crowdFrame.viewProjNoJitter * vec4(world, 1.0)).xyw;
    oldClip = (crowdFrame.prevViewProj * vec4(crowdOldWorld(b), 1.0)).xyw;
    // Build 5 (fp W1): the held view (material bit 32) moves with the camera: it stays where it is on the screen.
    if ((int(pc.material.x + 0.5) & 32) != 0) oldClip = nowClip;
    gl_Position = pc.viewProj * vec4(world, 1.0);
}
