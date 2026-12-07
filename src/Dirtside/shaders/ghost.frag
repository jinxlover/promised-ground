#version 450
// The ghost's look (Build 5 item 9, X 9.6): the model's own light and dark, lit by the sun, mixed toward the tint and see-through; a bright rim at grazing edges;
// a faint band rising through it; behind the land or other buildings only a faint outline. Drawn twice: first its own depth (so only its nearest surface shows),
// then the colour where that depth is equal. The picture is already graded, so this writes display colours.
#include "ghost_common.glsl"
layout(set = 0, binding = 0) uniform sampler2D sceneDepth; // reversed Z: nearer is larger
layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec3 local;
layout(location = 3) flat in vec4 base;   // rgb its own colour, w 1 (+ the face's code / 256) a place model, 0 a box
layout(location = 4) flat in vec4 tint;
layout(location = 5) flat in vec4 info;
layout(location = 0) out vec4 outColour;

float ghostHash(vec3 p) { p = fract(p * 0.1031); p += dot(p, p.yzx + 33.33); return fract((p.x + p.y) * p.z); }

void main()
{
    // Rising: the part already built is drawn solid by the places; the ghost keeps only the rest (place_common.glsl placeThere, turned round).
    if (info.x > 0.0)
    {
        // v0.1.1 (bugwire W2): a grown work (negative height) by its growth order, as place_common.glsl grownThere.
        if (base.w > 0.5 && info.y < 0.0) { uint code = uint((base.w - 1.0) * 256.0 + 0.5); if (float(code >> 3u) / 31.0 <= info.x) discard; }
        else if (base.w > 0.5) { vec3 c = floor(local / vec3(0.62, 0.5, 0.62) + 0.001); float ahead = ghostHash(c + info.z * 17.0) * 1.1 - 0.55; if (info.x * (abs(info.y) + 1.4) - 0.7 + ahead - (c.y + 1.0) * 0.5 >= 0.0) discard; }
        else if (worldPosition.y < info.w) discard;
    }
    if (pc.sun.w < 0.5) { outColour = vec4(0.0); return; } // the depth step: nothing on the picture
    vec3 n = normalize(worldNormal); if (!gl_FrontFacing) n = -n; vec3 v = normalize(pc.camera.xyz - worldPosition);
    float lit = 0.42 + 0.58 * max(dot(n, normalize(pc.sun.xyz)), 0.0) + 0.12 * n.y;
    vec3 c = base.rgb * lit * 1.6; float grey = dot(c, vec3(0.30, 0.59, 0.11)); c = mix(vec3(grey), c, 0.4); c = mix(c, tint.rgb, pc.look.y);
    float rim = pow(1.0 - abs(dot(n, v)), 2.5);
    float band = pc.look.z * smoothstep(0.0, 0.25, fract(worldPosition.y * 0.18 - pc.camera.w * 0.25)) * smoothstep(0.32, 0.25, fract(worldPosition.y * 0.18 - pc.camera.w * 0.25));
    float a = tint.a * mix(pc.look.x, pc.screen.w, rim) + band * tint.a;
    vec3 colour = c + tint.rgb * rim * 0.6 + vec3(band * 0.5);
    // Behind the land or a building: only a faint outline shows (x-ray).
    float scene = texture(sceneDepth, gl_FragCoord.xy * pc.screen.xy).r;
    if (scene > gl_FragCoord.z * (1.0 + pc.look.w)) { a = tint.a * pc.screen.z * (0.35 + 0.65 * rim); colour = tint.rgb; }
    colour = pow(clamp(colour, 0.0, 1.0), vec3(1.0 / 2.2)); // display colours, as the graded picture
    outColour = vec4(colour * a, a);
}
