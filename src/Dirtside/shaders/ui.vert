#version 460
// Every piece of the interface is one of these: a box, a letter or a thick line, in window pixels.
struct Piece { vec4 at; vec4 uv; vec4 colour; vec4 clip; vec4 kind; }; // kind: x 0 box, 1 letter, 2 line, 3 the land's map, 4 the picture; y corner radius or half width
layout(std430, set = 0, binding = 0) readonly buffer Pieces { Piece pieces[]; };
layout(push_constant) uniform Push { vec4 screen; } pc;
layout(location = 0) out vec2 pixel;
layout(location = 1) out vec2 uv;
layout(location = 2) flat out int piece;

void main()
{
    piece = gl_VertexIndex / 6;
    Piece p = pieces[piece];
    vec2 c = vec2[6](vec2(0, 0), vec2(1, 0), vec2(1, 1), vec2(0, 0), vec2(1, 1), vec2(0, 1))[gl_VertexIndex % 6];
    if (p.kind.x > 1.5 && p.kind.x < 2.5)
    {
        vec2 d = p.at.zw - p.at.xy; float l = length(d); d = l > 1e-4 ? d / l : vec2(1, 0); float r = p.kind.y + 1.0;
        pixel = mix(p.at.xy - d * r, p.at.zw + d * r, c.x) + vec2(-d.y, d.x) * (c.y * 2.0 - 1.0) * r;
    }
    else
        pixel = mix(p.at.xy, p.at.zw, c);
    uv = mix(p.uv.xy, p.uv.zw, c);
    gl_Position = vec4(pixel * pc.screen.zw * 2.0 - 1.0, 0.0, 1.0);
}
