#version 450
#include "lighting.glsl"
layout(location = 1) in vec3 sunlit;
layout(location = 2) in vec4 skylit;
layout(location = 3) in vec3 air;
layout(location = 0) out vec4 outColour;
void main()
{
    float ao = mix(1.0, texture(ambientOcclusionMap, gl_FragCoord.xy * frame.screen.zw).r, frame.groundColour.w);
    outColour = vec4((sunlit + skylit.rgb * ao) * skylit.w + air, 1.0);
}
