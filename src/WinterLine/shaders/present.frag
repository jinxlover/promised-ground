#version 450

// Placeholder for task 4's grade: a soft exposure curve, then sRGB encoding (the output image is UNORM and
// stores values as written).

layout(set = 0, binding = 0) uniform sampler2D sceneColour;

layout(location = 0) in vec2 uv;
layout(location = 0) out vec4 outColour;

vec3 encodeSrgb(vec3 c)
{
    c = clamp(c, 0.0, 1.0);
    return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c));
}

void main()
{
    vec3 hdr = texture(sceneColour, uv).rgb;
    vec3 mapped = 1.0 - exp(-hdr * 1.1);
    outColour = vec4(encodeSrgb(mapped), 1.0);
}
