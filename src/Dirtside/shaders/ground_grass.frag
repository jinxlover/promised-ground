#version 450
#include "lighting.glsl"
#ifdef RT
layout(location = 0) in vec3 worldPosition;
#endif
layout(location = 1) in vec3 sunlit;
layout(location = 2) in vec4 skylit;
layout(location = 3) in vec3 air;
#ifdef RT
layout(location = 4) in vec3 sunOnly;
#endif
layout(location = 0) out vec4 outColour;
void main()
{
    float ao = mix(1.0, texture(ambientOcclusionMap, gl_FragCoord.xy * frame.screen.zw).r, frame.groundColour.w);
#ifdef RT
    // One ray toward the sun a pixel (grass is in the depth prepass, so each pixel is lit once); a blade's foot is at the ground, so it stands off as the ground does.
    rtBias = rtGroundBias(worldPosition);
    float sun = rtSunShadow(worldPosition, vec3(0.0, 1.0, 0.0), vec2(lightingNoise(gl_FragCoord.xy), lightingNoise(gl_FragCoord.yx + 17.0)));
    outColour = vec4((sunOnly * sun + sunlit + skylit.rgb * ao) * skylit.w + air, 1.0);
#else
    outColour = vec4((sunlit + skylit.rgb * ao) * skylit.w + air, 1.0);
#endif
}
