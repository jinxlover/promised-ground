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
    // Far smoke columns (planet.json look skySmoke: how many, how high, how dark): the planet burns somewhere beyond the horizon. Fixed bearings, leaning
    // with the wind and widening as they climb; the wisp noise is read only inside a column. 0 columns: nothing here runs.
    vec3 sm = LOOK(LOOK_SKY_SMOKE); int columns = min(int(sm.x), 8);
    if (columns > 0 && d.y > -0.02)
    {
        float bearing = atan(d.z, d.x), rise = clamp(up / max(sm.y, 0.01), 0.0, 1.0), smoke = 0.0;
        for (int i = 0; i < columns; i++)
        {
            float k = float(i), at = fract(sin(k * 12.9898 + 4.1) * 43758.5453) * 2.0 * PI, width = 0.010 + 0.018 * fract(sin(k * 78.233 + 1.7) * 12543.13);
            float w = width * (1.0 + 3.0 * rise), off = abs(mod(bearing - at - rise * rise * 0.06 + PI, 2.0 * PI) - PI);
            if (off > w) continue;
            float body = (1.0 - smoothstep(0.35, 1.0, off / w)) * (1.0 - smoothstep(0.55, 1.0, rise));
            body *= 0.55 + 0.45 * smoothstep(0.35, 0.65, wisps(vec2(off / w * 1.5 + k * 7.0, up * 40.0 - frame.camera.w * 0.03)));
            smoke = max(smoke, body);
        }
        c = mix(c, frame.horizon.rgb * LOOK(LOOK_CLOUD_SHADE) * 0.3, smoke * sm.z * smoothstep(-0.02, 0.01, d.y));
    }
    outColour = vec4(c, 1.0);
}
