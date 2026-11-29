#version 450

// Task 2: flat sun shading only, so the ground's shape can be judged. Task 3 replaces the albedo with
// textured snow, mud and furrows driven by the same masks; task 4 replaces the lighting.

layout(push_constant) uniform Push
{
    mat4 viewProj;
    vec4 sunDirection;
    vec4 sunColour;
    vec4 skyColour;
} pc;

layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec4 masks; // r trench mud, g wheel rut, b crater/scorch, a furrow strength

layout(location = 0) out vec4 outColour;

void main()
{
    vec3 n = normalize(worldNormal);

    vec3 snow = vec3(0.90, 0.92, 0.95);
    vec3 mud = vec3(0.24, 0.20, 0.16);
    vec3 rut = vec3(0.62, 0.62, 0.64);
    vec3 scorch = vec3(0.14, 0.12, 0.11);

    vec3 albedo = snow;
    albedo = mix(albedo, rut, masks.g * 0.6);
    albedo = mix(albedo, mud, masks.r * 0.9);
    albedo = mix(albedo, scorch, masks.b * 0.85);

    float sun = max(dot(n, pc.sunDirection.xyz), 0.0);
    float sky = 0.55 + 0.45 * n.y;
    vec3 light = pc.sunColour.rgb * sun + pc.skyColour.rgb * sky;

    outColour = vec4(albedo * light, 1.0);
}
