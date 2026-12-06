#version 460
struct Piece { vec4 at; vec4 uv; vec4 colour; vec4 clip; vec4 kind; };
layout(std430, set = 0, binding = 0) readonly buffer Pieces { Piece pieces[]; };
layout(set = 0, binding = 1) uniform sampler2D letters;
layout(set = 0, binding = 2) uniform sampler2D landMap;
layout(set = 0, binding = 3) uniform sampler2D landSeen;
layout(set = 0, binding = 4) uniform sampler2D picture;
layout(set = 0, binding = 5) uniform sampler2D icons; // the research tree's icons (assets/ui/tech/atlas.png)
layout(location = 0) in vec2 pixel;
layout(location = 1) in vec2 uv;
layout(location = 2) flat in int piece;
layout(location = 0) out vec4 outColour;

void main()
{
    Piece p = pieces[piece];
    if (pixel.x < p.clip.x || pixel.y < p.clip.y || pixel.x > p.clip.z || pixel.y > p.clip.w) discard;
    if (p.kind.x > 4.5) // a research icon: its own colours, greyed by kind.y and faded by colour.a
    {
        vec4 t = texture(icons, uv); t.rgb = mix(t.rgb, vec3(dot(t.rgb, vec3(0.3, 0.59, 0.11))) * 0.8, p.kind.y) * p.colour.rgb; t.a *= p.colour.a; outColour = vec4(t.rgb * t.a, t.a); return;
    }
    if (p.kind.x > 3.5) // a picture, its colours exactly as they are in the file
    {
        vec4 t = texture(picture, uv); outColour = vec4(t.rgb * t.a, t.a); return;
    }
    float a;
    if (p.kind.x > 2.5)
    {
        vec3 l = texture(landMap, uv).rgb; float inside = step(max(abs(uv.x - 0.5), abs(uv.y - 0.5)), 0.5);
        float river = smoothstep(0.02, 0.12, l.b - l.r); // water is known from orbit
        l = mix(l, (dot(l, vec3(0.3, 0.6, 0.1)) * 0.52 + 0.02) * vec3(0.92, 0.97, 1.08) + river * vec3(0.0, 0.06, 0.11), (1.0 - texture(landSeen, uv).r) * p.kind.y) * inside;
        outColour = vec4(l * p.colour.a, p.colour.a); return;
    }
    if (p.kind.x > 1.5)
    {
        vec2 d = p.at.zw - p.at.xy; float t = clamp(dot(pixel - p.at.xy, d) / max(dot(d, d), 1e-4), 0.0, 1.0);
        a = clamp(p.kind.y + 0.5 - distance(pixel, p.at.xy + d * t), 0.0, 1.0);
    }
    else if (p.kind.x > 0.5)
        a = texelFetch(letters, ivec2(uv), 0).r;
    else
    {
        vec2 h = (p.at.zw - p.at.xy) * 0.5; float r = min(p.kind.y, min(h.x, h.y));
        vec2 q = abs(pixel - p.at.xy - h) - h + r;
        a = clamp(0.5 - (length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r), 0.0, 1.0);
    }
    a *= p.colour.a;
    vec3 c = clamp(p.colour.rgb, 0.0, 1.0); // the window wants sRGB numbers
    c = mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c));
    outColour = vec4(c * a, a);
}
