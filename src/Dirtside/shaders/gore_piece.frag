#version 450
// Stand-in pieces, coloured by code (PieceShapes.cs): colour r shell, g worn rim, b hollow, a raw flesh.
#include "gore_piece_body.glsl"
void main()
{
    GorePiece p = pieces[which]; vec3 geo = facing(normalize(normal)); vec4 look = unpackUnorm4x8(p.shell); look.rgb *= look.rgb; float seed = p.chance * 19.0;
    vec4 a = gnoise3(own * vec3(9.0, 16.0, 16.0) + seed), b = gnoise3(own * vec3(30.0, 75.0, 75.0) + seed), c = gnoise3(own * 140.0 + seed);
    // Shell: streaked along the body, pitted, earth in the hollows, pale bone where the edge is worn.
    vec3 shell = look.rgb * (0.50 + 0.95 * a.x) * (0.75 + 0.5 * b.x); shell = mix(shell, vec3(0.125, 0.085, 0.052), smoothstep(0.55, 0.8, a.x * 0.5 + b.x * 0.5) * 0.55);
    float rim = smoothstep(0.30, 0.62, colour.g + (b.x - 0.5) * 0.7 + (c.x - 0.5) * 0.4) * step(0.01, colour.g); shell = mix(shell, vec3(0.40, 0.325, 0.225) * (0.65 + 0.5 * c.x), rim * 0.9);
    // Flesh: wine red, in strands, paler sinew.
    vec4 f = gnoise3(own * vec3(16.0, 48.0, 48.0) + seed); float sinew = smoothstep(0.66, 0.8, f.x);
    vec3 flesh = mix(vec3(0.125, 0.010, 0.020), vec3(0.052, 0.0045, 0.013), smoothstep(0.3, 0.7, a.x)); flesh = mix(flesh, vec3(0.30, 0.155, 0.125), sinew * 0.45);
    float isShell = smoothstep(0.3, 0.6, colour.r + (b.x - 0.5) * 0.3), raw = colour.a;
    vec3 albedo = mix(flesh, shell, isShell) * (1.0 - 0.55 * colour.b);
    vec3 n = lean(geo, (a.yzw * vec3(9.0, 16.0, 16.0) * 0.010 + b.yzw * vec3(30.0, 75.0, 75.0) * 0.0028) * isShell + f.yzw * vec3(16.0, 48.0, 48.0) * 0.0075 * (1.0 - isShell), p.quat);
    float rough = mix(0.30, mix(look.a, 0.85, rim * 0.6), isShell) + 0.12 * (c.x - 0.5);
    o = vec4(finish(n, geo, albedo, rough, 0.0, raw, 1.0 - 0.6 * colour.b, p), 1.0);
}
