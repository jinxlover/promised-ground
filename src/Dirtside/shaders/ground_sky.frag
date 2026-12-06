#version 450
#include "lighting.glsl"
layout(location = 0) in vec3 ray;
layout(location = 0) out vec4 outColour;
float wisps(vec2 p) { return volumeGradientNoise(p) * 0.5 + volumeGradientNoise(p * 2.1 + 7.0) * 0.27 + volumeGradientNoise(p * 4.3 + 3.0) * 0.15 + volumeGradientNoise(p * 9.1) * 0.08; }
void main()
{
    vec3 d = normalize(ray); vec3 c = skyRadiance(d); float up = max(d.y, 0.0);
    // A thin high layer and broken low cloud, seen almost edge on: long streaks that thicken to haze at the horizon.
    vec2 q = d.xz / (up + 0.06); float high = smoothstep(0.44, 0.66, wisps(q * vec2(0.9, 2.2) + frame.camera.w * 0.002)), low = smoothstep(0.47, 0.60, wisps(q * 0.8 + 11.0 + frame.camera.w * 0.004));
    float fade = smoothstep(0.0, 0.035, up); vec3 lit = frame.horizon.rgb * 1.1 + frame.sunColour.rgb * 0.09;
    vec3 seen = LOOK(LOOK_CLOUDS_SEEN); c = mix(c, lit, high * seen.x * fade); c = mix(c, mix(frame.horizon.rgb * LOOK(LOOK_CLOUD_SHADE), lit, smoothstep(0.50, 0.70, wisps(q * 0.8 + 11.0 + normalize(frame.sunDirection.xz) * 0.12)) * 0.4 + 0.5), low * seen.y * fade);
    outColour = vec4(c, 1.0);
}
