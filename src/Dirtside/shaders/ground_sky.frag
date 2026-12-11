#version 450
#include "lighting.glsl"
layout(location = 0) in vec3 ray;
layout(location = 0) out vec4 outColour;
// The sky: v0.3.8 (shore, G19a): its stars, moon, cloud and smoke columns moved to skySeen (sky_seen.glsl), so water and pools mirror this same sky; it adds the
// sun's disc. Seen directly, nothing is spread (blur 0).
void main()
{
    outColour = vec4(skySeen(normalize(ray), 0.0), 1.0);
}
