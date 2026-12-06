#version 450
#include "gore_web_body.glsl"
layout(location = 0) out vec4 o;
void main()
{
    vec3 n; float thick; if (!webShape(n, thick)) discard;
    vec3 v = normalize(frame.camera.xyz - world); float deep = 0.9;
    if (strand < 0.5)
    {
        // The edge of every hole is a fat rounded cord: lean the surface outward there.
        const float e = 0.02; float k = 0.12; vec2 d = vec2(sheetThick(uv + vec2(e, 0.0), shape.x) - thick, sheetThick(uv + vec2(0.0, e), shape.x) - thick) / e;
        float lu = max(length(tanU), 0.05), lv = max(length(tanV), 0.05); vec2 slope = vec2(d.x / lu, d.y / lv) * k;
        slope *= min(1.0, 1.6 / max(length(slope), 1e-4)); float back = dot(n, v) < 0.0 ? -1.0 : 1.0; n *= back;
        n = normalize(n - tanU / lu * slope.x - tanV / lv * slope.y); if (dot(n, v) < 0.02) n = normalize(n + v * (0.05 - dot(n, v)));
        deep = clamp(0.35 + thick * 2.6, 0.0, 1.0);
    }
    vec3 albedo, through; fluidColour(deep, 0.0, shape.z, albedo, through);
    o = vec4(goreAir(shadeFluid(n, n, world, albedo, through, fluidRough(0.0, 0.0, shape.z), 1.0, 1.0, lightingNoise(gl_FragCoord.xy), fluidMetal(0.0, shape.z), fluidFilm(0.0, 0.0, shape.z), deep + (1.0 - max(dot(n, v), 0.0))), world), 1.0);
}
