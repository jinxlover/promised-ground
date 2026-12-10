#version 450
// The crowd, coloured by crowd.frag.
#define CROWD_SET 2
#include "crowd_common.glsl"

invariant gl_Position;
layout(location = 4) in vec4 inNormal;
layout(location = 5) in vec4 inTangent;
layout(location = 6) in vec2 inUv;
layout(location = 7) in vec4 inColour;
layout(location = 8) in vec4 inGlow; // v0.1.2 bugart: night glow dots: weight, spacing, share, seed (tools/blender/bugs/paint.py glow)

layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec4 worldTangent;
layout(location = 3) out vec2 uv;
layout(location = 4) out vec4 colour;
layout(location = 5) out vec4 pattern;       // xyz place on the body, w height above its feet (m)
layout(location = 6) flat out vec4 mood;     // variation, mud, blood, glow
layout(location = 7) flat out uvec2 lookAge; // look, eighths of a second dead
layout(location = 9) flat out int scheme;    // of the army's paint
layout(location = 8) flat out vec3 shift;    // moves the patterns, so no two bodies carry the same ones
layout(location = 10) out vec4 glowDots;     // v0.1.2 bugart: the night glow dots (inGlow)
layout(location = 11) out float burnt;       // v0.1.2 (lasers W2): 1 on a part a laser bolt burnt (CrowdPart.Burn: bits 16-27 of the parts word)
layout(location = 12) flat out uint burnLook; // v0.1.2: the burns' weapon (bits 0-2), how cooled 0..63 (3-8), charred (9)

void main()
{
    CrowdBody b = crowdBody();
    mat3x4 m = crowdPose(b.pose.xyz);
    worldPosition = crowdWorld(b, m);
    gl_Position = crowdLost(b) ? CROWD_GONE : pc.viewProj * vec4(worldPosition, 1.0);
    worldNormal = crowdTurn(b.turn, vec4(inNormal.xyz, 0.0) * m);
    worldTangent = vec4(crowdTurn(b.turn, vec4(inTangent.xyz, 0.0) * m), inTangent.w);
    uv = inUv;
    // Build 4 (the Ox's rail gun belt): a painted kind with a belt (its paint row: rim.w a round's length in v, own.xy the belt's strip in u) slides the strip by the share of a round
    // fed, kept in the top of the glow bits while it lives (Crowd/CrowdPieces.cs), so the rounds move from the box into the gun as its gunner fires.
    if ((int(pc.material.x + 0.5) & 16) != 0)
    {
        int k0 = pc.kind.w * 4; float period = crowdPaint[k0 + 1].w; vec4 strip = crowdPaint[k0 + 3];
        if (period > 0.0 && uv.x >= strip.x && uv.x <= strip.y && (b.bits.z >> 8 & 255u) == 0u) uv.y -= period * fract(float(b.bits.z >> 16) / 65535.0);
    }
    // v0.1.2 (vehiclelook, plan B12 2.8): a kind whose tracks run (pc.glow.w: its three rows after the paint schemes, CrowdPass) slides each track's strip by the share of a link
    // that track has run (the body's Age bits 18-24 the left, 25-31 the right; CrowdRiding.cs), so the links go round the wheels. Never on the dead (sunk bits) or the held view.
    int tracks = int(pc.glow.w + 0.5);
    if (tracks > 0 && (b.bits.z >> 8 & 255u) == 0u)
    {
        vec4 strips = crowdPaint[tracks]; float link = crowdPaint[tracks + 1].x; vec4 along = crowdPaint[tracks + 2]; // u and v both: the swatches share the strips' columns
        if (uv.x >= strips.x && uv.x <= strips.y && uv.y >= along.x && uv.y <= along.y) uv.y -= link * float(b.bits.w >> 18 & 127u) / 128.0;
        else if (uv.x >= strips.z && uv.x <= strips.w && uv.y >= along.z && uv.y <= along.w) uv.y -= link * float(b.bits.w >> 25 & 127u) / 128.0;
    }
    colour = inColour;
    pattern = vec4(inPosition, dot(worldPosition - b.place.xyz, vec3(0.0, 1.0, 0.0)));
    mood = vec4(b.oldPlace.w, b.pose.w, b.oldPose.w, float(b.bits.z & 255u) / 255.0);
    lookAge = uvec2(b.bits.y & 0xffffu, b.bits.w & 255u);
    burnt = inPart < 12u && (b.bits.x >> (16u + inPart) & 1u) != 0u ? 1.0 : 0.0;
    burnLook = b.bits.w >> 8; // bits 18-31 are the tracks' run (above) on a kind with tracks; on a bug bits 18-25 are the salve on it (v0.3.1, crowd.frag); crowd.frag masks what it reads
    scheme = int(b.bits.y >> 16);
    shift = vec3(37.0, 11.0, 53.0) * b.oldPlace.w;
    glowDots = inGlow;
}
