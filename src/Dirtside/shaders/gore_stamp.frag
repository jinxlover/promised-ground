#version 450
// What one splash leaves: how much fluid (alpha, adds up), and in rgb (newest on top) its birth, whether human, and cover.
#include "gore_common.glsl"
layout(location = 0) in vec2 q;
layout(location = 1) flat in vec4 a;
layout(location = 2) flat in uint code;
layout(location = 0) out vec4 o;

// Loose drops round a splash: one per cell at most, fewer and smaller further out, longer along the throw.
float satellites(vec2 p, float cell, uint s, float reach, float chance, vec2 dir)
{
    float best = 0.0; vec2 g = p / cell, i = floor(g);
    for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
    {
        vec2 c = i + vec2(x, y); uvec3 k = uvec3(uvec2(ivec2(c)), s); vec2 j = ghash2(k); float w = ghash1(k + uvec3(0, 0, 91));
        vec2 at = (c + 0.2 + 0.6 * j) * cell; float far = length(at) / reach;
        if (w > chance * (1.0 - far) * (1.15 - far) || far > 1.0) continue;
        float r = cell * mix(0.12, 0.42, ghash1(k + uvec3(0, 0, 37))) * (1.0 - 0.55 * far);
        vec2 u = normalize(at + dir * 0.001 + 1e-5), d = p - at; float al = dot(d, u), ac = dot(d, vec2(-u.y, u.x));
        al *= al > 0.0 ? 1.0 / (1.0 + 2.2 * far) : 1.0;
        best = max(best, 1.0 - smoothstep(r * 0.55, r, length(vec2(al, ac))));
    }
    return best;
}

// Jets thrown out from the middle: each its own length, some broken into beads.
float jets(vec2 e, float rr, float t, float count, uint s, float longest, float wide)
{
    float g = t / 6.2831853 * count, best = 0.0;
    for (int k = -1; k <= 1; k++)
    {
        float c = floor(g) + float(k); uvec3 id = uvec3(uint(mod(c + count, count)), s, 5u); vec2 j = ghash2(id); float l = mix(0.12, longest, j.x * j.x * j.x);
        if (ghash1(id + uvec3(0, 0, 3)) < 0.25) continue;
        float off = (g - (c + 0.25 + 0.5 * j.y)) / count * 6.2831853 * rr, x = rr / l;
        off += (gnoise(vec2(rr * 7.0 + 9.0, c + 50.0), s) - 0.5) * 0.06 * x;
        float w = wide * (0.5 + j.y) * (1.0 - 0.75 * x) * (0.55 + 0.9 * gnoise(vec2(rr * 14.0 + 3.0, c + 80.0), s + 2u)) + 0.018 * exp(-pow((x - 0.95) * 14.0, 2.0));
        best = max(best, (1.0 - smoothstep(w * 0.6, w + 0.006, abs(off))) * (1.0 - smoothstep(0.97, 1.02, x)) * smoothstep(0.26, 0.36, gnoise(vec2(rr * 11.0 + 3.0, c + 20.0), s + 4u) + 0.35 * (1.0 - x)));
    }
    return best;
}

void main()
{
    uint kind = code & 7u, seed = code >> 8; float amount = 0.0, r = length(q);
    if (kind == 0u)
    {
        float w = 0.78 + 0.22 * sin(atan(q.y, q.x) * float(3u + seed % 5u) + float(seed % 63u)); vec2 e = vec2(q.x / a.y, q.y);
        amount = 1.0 - smoothstep(0.45 * w, 0.95 * w, length(e));
    }
    else if (kind == 1u || kind == 4u)
    {
        // A splash: a ragged body, tongues thrown outwards, drops beyond. Kind 4 (a body burst) is mostly tongues.
        float burst = kind == 4u ? 1.0 : 0.0; vec2 e = vec2(q.x / a.y, q.y); float rr = length(e), t = atan(e.y, e.x);
        vec2 ring = vec2(cos(t), sin(t));
        vec2 warp = vec2(gnoise(e * 3.1 + 33.0, seed + 1u), gnoise(e * 3.1 + 73.0, seed + 2u)) - 0.5;
        float body = length(e + warp * 0.42) + (gnoise(e * 9.0 + 60.0, seed) - 0.5) * 0.16, size = mix(0.46, 0.36, burst);
        amount = (1.0 - smoothstep(size - 0.05, size, body)) * mix(1.0, 0.6, smoothstep(0.1, size, body) * gnoise(e * 6.0 + 20.0, seed + 8u));
        amount = max(amount, jets(e, rr, t, mix(11.0, 19.0, burst), seed + 21u, mix(0.75, 0.97, burst), 0.055));
        amount = max(amount, jets(e, rr, t, mix(23.0, 47.0, burst), seed + 25u, mix(0.8, 0.97, burst), 0.022) * 0.85);
        amount = max(amount, satellites(e, 0.13, seed + 11u, 0.98, 0.62, vec2(1, 0)) * 0.8);
        amount = max(amount, satellites(e, 0.052, seed + 17u, 0.98, 0.5, vec2(1, 0)) * 0.6);
    }
    else if (kind == 2u)
    {
        // A smear: wide where it struck, running out into streaks and drops.
        float x = q.x / a.y * 0.5 + 0.5, bent = q.y + (gnoise(vec2(x * 3.0, 3.0), seed + 2u) - 0.5) * 0.5 * x;
        float w = 0.42 * smoothstep(0.0, 0.10 + 0.12 * gnoise(vec2(q.y * 4.0 + 9.0, 1.0), seed + 4u), x) * mix(1.0, 0.55, x) * (0.65 + 0.7 * gnoise(vec2(x * 5.0, 9.0), seed + 6u));
        float streak = gnoise(vec2(bent * 7.5 + 30.0, x * 1.3 + 9.0), seed), run = gnoise(vec2(bent * 17.0 + 30.0, x * 2.3), seed + 1u);
        float side = abs(bent);
        amount = (1.0 - smoothstep(w * 0.7, w + 0.05, side)) * smoothstep(x * 0.95 - 0.02, x * 0.95 + 0.10, 0.10 + 0.95 * streak * (0.45 + run));
        amount *= 1.0 - 0.6 * x;
        amount = max(amount, satellites(q, 0.14, seed + 11u, a.y, 0.45, vec2(1, 0)) * step(0.35, x) * (1.0 - smoothstep(0.35, 0.85, side / (0.25 + 0.75 * x))) * 0.8);
    }
    else
    {
        // A pool: lobed, with a clean edge.
        vec2 e = vec2(q.x / a.y, q.y); r = length(e); float t = atan(e.y, e.x); vec2 ring = vec2(cos(t), sin(t));
        vec2 warp = vec2(gnoise(e * 1.9 + 33.0, seed + 1u), gnoise(e * 1.9 + 73.0, seed + 2u)) - 0.5, warp2 = vec2(gnoise(e * 6.0 + 13.0, seed + 3u), gnoise(e * 6.0 + 43.0, seed + 4u)) - 0.5;
        float edge = 0.60 + 0.22 * gnoise(ring * 1.6 + 20.0, seed); r = length(e + warp * 0.62 + warp2 * 0.14);
        amount = 1.0 - smoothstep(edge - 0.16, edge, r);
    }
    amount *= a.z;
    if (amount < 0.002) discard;
    amount = min(amount, 1.0); float human = float((code >> 3) & 1u);
    o = vec4(vec3(a.w, human, 1.0) * amount, amount);
}
