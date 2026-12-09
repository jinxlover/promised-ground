#version 450
#include "lighting.glsl"
layout(location = 0) in vec3 ray;
layout(location = 0) out vec4 outColour;
float wisps(vec2 p) { return volumeGradientNoise(p) * 0.5 + volumeGradientNoise(p * 2.1 + 7.0) * 0.27 + volumeGradientNoise(p * 4.3 + 3.0) * 0.15 + volumeGradientNoise(p * 9.1) * 0.08; }
void main()
{
    vec3 d = normalize(ray); vec3 c = skyRadiance(d); float up = max(d.y, 0.0);
    // v0.1.2 (night W1, B4 2): the night sky, behind the cloud: stars coming out as the night falls (a fixed field, thinned by the haze low down), and our own pale moon.
    if (frame.night.y > 0.001 && d.y > -0.01)
    {
        vec3 g = d * 420.0, cell = floor(g), f = g - cell - 0.5; uvec3 q = uvec3(ivec3(cell) + 4096);
        uint h = q.x * 73856093u ^ q.y * 19349663u ^ q.z * 83492791u; h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
        float pick = float(h & 0xFFFFu) / 65535.0, size = float((h >> 16) & 0xFFu) / 255.0;
        if (pick < 0.045)
        {
            vec3 at = (vec3(float((h >> 3) & 7u), float((h >> 6) & 7u), float((h >> 9) & 7u)) / 7.0 - 0.5) * 0.6; float r = length(f - at);
            float twinkle = 0.8 + 0.2 * sin(frame.camera.w * (1.3 + size * 2.0) + float(h & 255u));
            float star = (1.0 - smoothstep(0.06, 0.16 + 0.12 * size, r)) * (0.25 + 1.6 * size * size) * twinkle;
            c += frame.starsColour.rgb * star * 0.09 * frame.night.y * smoothstep(0.015, 0.22, d.y);
        }
        vec3 m = frame.moonDirection.xyz; float rad = max(frame.moonDirection.w, 1e-4), across = acos(clamp(dot(d, m), -1.0, 1.0));
        if (frame.moonColour.w > 0.001 && across < rad * 1.2)
        {
            vec3 e1 = normalize(cross(m, vec3(0.0, 1.0, 0.0)) + vec3(1e-5, 0.0, 0.0)), e2 = cross(e1, m); vec2 o = vec2(dot(d - m, e1), dot(d - m, e2)) / rad;
            float maria = volumeGradientNoise(o * 2.1 + 5.3) * 0.6 + volumeGradientNoise(o * 5.7 + 1.1) * 0.4, pits = smoothstep(0.62, 0.70, volumeGradientNoise(o * 11.0 + 9.0));
            float disc = 1.0 - smoothstep(rad * 0.94, rad, across), limb = mix(0.78, 1.0, sqrt(max(0.0, 1.0 - dot(o, o))));
            c = mix(c, frame.moonColour.rgb * 1.4 * limb * (0.62 + 0.38 * smoothstep(0.35, 0.65, maria)) * (1.0 - 0.18 * pits), disc * frame.moonColour.w * smoothstep(-0.01, 0.02, d.y));
        }
    }
    // A thin high layer and broken low cloud, seen almost edge on: long streaks that thicken to haze at the horizon.
    vec2 q = d.xz / (up + 0.06); float high = smoothstep(0.44, 0.66, wisps(q * vec2(0.9, 2.2) - frame.wind.zw * vec2(0.9, 2.2) * 0.0028)), low = smoothstep(0.47, 0.60, wisps(q * 0.8 + 11.0 - frame.wind.zw * 0.8 * 0.0057)); // v0.1.7 (item 6): they drift with the one wind
    float fade = smoothstep(0.0, 0.035, up); vec3 lit = frame.horizon.rgb * 1.1 + frame.sunColour.rgb * 0.09;
    vec3 seen = LOOK(LOOK_CLOUDS_SEEN); c = mix(c, lit, high * seen.x * fade); c = mix(c, mix(frame.horizon.rgb * LOOK(LOOK_CLOUD_SHADE), lit, smoothstep(0.50, 0.70, wisps(q * 0.8 + 11.0 + normalize(frame.sunDirection.xz) * 0.12)) * 0.4 + 0.5), low * seen.y * fade);
    // Far smoke columns (planet.json look skySmoke: how many, how high, how dark): the planet burns somewhere beyond the horizon. Fixed bearings, leaning
    // with the wind (v0.1.7: the one wind, frame.wind) and widening as they climb; the wisp noise is read only inside a column. 0 columns: nothing here runs.
    vec3 sm = LOOK(LOOK_SKY_SMOKE); int columns = min(int(sm.x), 8);
    if (columns > 0 && d.y > -0.02)
    {
        float bearing = atan(d.z, d.x), rise = clamp(up / max(sm.y, 0.01), 0.0, 1.0), smoke = 0.0;
        for (int i = 0; i < columns; i++)
        {
            float k = float(i), at = fract(sin(k * 12.9898 + 4.1) * 43758.5453) * 2.0 * PI, width = 0.010 + 0.018 * fract(sin(k * 78.233 + 1.7) * 12543.13);
            float w = width * (1.0 + 3.0 * rise), off = abs(mod(bearing - at - rise * rise * 0.06 * (frame.wind.y * cos(at) - frame.wind.x * sin(at)) + PI, 2.0 * PI) - PI); // v0.1.7 (item 6): leaning with the one wind
            if (off > w) continue;
            float body = (1.0 - smoothstep(0.35, 1.0, off / w)) * (1.0 - smoothstep(0.55, 1.0, rise));
            body *= 0.55 + 0.45 * smoothstep(0.35, 0.65, wisps(vec2(off / w * 1.5 + k * 7.0, up * 40.0 - frame.camera.w * 0.03)));
            smoke = max(smoke, body);
        }
        c = mix(c, frame.horizon.rgb * LOOK(LOOK_CLOUD_SHADE) * 0.3, smoke * sm.z * smoothstep(-0.02, 0.01, d.y));
    }
    outColour = vec4(c, 1.0);
}
