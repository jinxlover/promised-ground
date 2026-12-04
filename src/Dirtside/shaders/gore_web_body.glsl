#include "gore_common.glsl"
layout(location = 0) in vec2 uv;
layout(location = 1) flat in vec4 shape;
layout(location = 2) in vec3 world;
layout(location = 3) in vec3 nor;
layout(location = 4) in vec3 tanU;
layout(location = 5) in vec3 tanV;
layout(location = 6) in vec4 nowClip;
layout(location = 7) in vec4 beforeClip;
layout(location = 8) flat in float strand;
layout(location = 9) in float widthPx;

// How thick a sheet is at a place on it, below 0 torn through. Holes open and the rest draws together into cords.
float sheetThick(vec2 g, float t)
{
    uint s = uint(shape.y * 65535.0);
    float a = gfbm(vec2(g.x * 2.2 + 20.0, g.y * 3.6 + 9.0), s), b = gfbm(vec2(g.x * 5.5 + 60.0, g.y * 8.5 + 30.0), s + 3u);
    float cords = abs(gnoise(vec2(g.x * 3.4 + 2.2 * g.y + 11.0, g.y * 4.6 + 5.0), s + 9u) - 0.5) * 2.0; // 0 along the cords
    float body = a * 0.55 + b * 0.25 + (1.0 - cords) * 0.45;
    float rim = smoothstep(1.0, 0.55, abs(g.x) + 0.35 * (gnoise(vec2(g.y * 5.0, 3.0), s + 1u) - 0.5)) ;
    float tip = 1.0 - smoothstep(0.55, 1.0, g.y + 0.5 * (gnoise(vec2(g.x * 5.0 + 9.0, 8.0), s + 2u) - 0.5));
    float torn = mix(0.20, 1.06, smoothstep(0.0, 0.9, t)) * shape.w;
    return body * (0.45 + 0.55 * rim) * (0.5 + 0.5 * tip) - torn * (0.75 + 0.25 * g.y) - (1.0 - rim) * 0.16 - (1.0 - tip) * 0.16;
}

bool webShape(out vec3 n, out float thick)
{
    thick = 1.0; n = normalize(nor);
    if (strand > 0.5)
    {
        if (widthPx < 0.7 && lightingNoise(gl_FragCoord.xy) > max(widthPx / 0.7, 0.06)) return false;
        // Parts into pieces late in its flight.
        float s = shape.y * 50.0, gap = sin(uv.y * 31.0 + s) * 0.6 + sin(uv.y * 17.0 - s) * 0.4;
        if (gap < mix(-1.6, 0.35, smoothstep(0.25, 1.0, shape.x))) return false;
        if (abs(uv.x) > 1.0) return false;
        n = normalize(nor * sqrt(max(1.0 - uv.x * uv.x, 0.03)) + normalize(tanU) * uv.x); return true;
    }
    thick = sheetThick(uv, shape.x); return thick > 0.0;
}
