// The crowd (Crowd/CrowdPass.cs): one small record per body, skinned here from clips baked into a buffer.
// The including file defines CROWD_SET, the set these buffers are at.
#ifndef CROWD_COMMON_GLSL
#define CROWD_COMMON_GLSL

// CrowdPass.Body (112 bytes).
struct CrowdBody
{
    vec4 place;    // xyz where it stands, w size
    vec4 turn;     // quaternion
    vec4 oldPlace; // last frame's, w variation 0..1
    vec4 oldTurn;
    vec4 pose;     // x baked frame of the clip, y of the clip it is leaving, z how much of that one is left, w mud 0..1
    vec4 oldPose;  // last frame's xyz, w blood 0..1
    uvec4 bits;    // x parts lost, y look (index into crowdLooks) + paint scheme << 16, z glow 0..255 + how far it has sunk together 0..255 << 8 + where the ground is above its place (mm, less 1 m) << 16, w eighths of a second dead 0..255
};

layout(std430, set = CROWD_SET, binding = 0) readonly buffer CrowdBodies { CrowdBody crowdBodies[]; };
layout(std430, set = CROWD_SET, binding = 1) readonly buffer CrowdVisible { uint crowdVisible[]; };
// Three rows per joint per baked frame: dot(row, vec4(p, 1)) is a coordinate of the posed point.
layout(std430, set = CROWD_SET, binding = 2) readonly buffer CrowdRows { vec4 crowdRows[]; };
layout(std430, set = CROWD_SET, binding = 3) readonly buffer CrowdLooks { vec4 crowdLooks[]; }; // shell + roughness, wear + metal
// v0.3.1 (v031-melee, plan 07 D.2): the live ragdolls' poses and the stills of the dead (Anim/RagdollLive.cs LiveRows), in the men's own frame like the clip rows. A body whose frame is
// below 0 reads live frame (-frame - 1) here, CROWD_LIVE_STRIDE rows apart (64 joints of three rows).
layout(std430, set = CROWD_SET, binding = 7) readonly buffer CrowdLive { vec4 crowdLive[]; };
#define CROWD_LIVE_STRIDE 192
layout(std140, set = CROWD_SET, binding = 4) uniform CrowdFrame
{
    mat4 viewProjNoJitter;
    mat4 prevViewProj;
    vec4 screen;
    vec4 bugGlow; // v0.1.2 bugart: rgb the bugs' night glow (planet.json look bugGlow x day.bugGlow x the night), w seconds a dead bug's dots take to fade
} crowdFrame;

// Four rows for each of 32 painted kinds (Build 5; PaintSchemes.MostKinds): bare, rim, number (metres towards his left, up, wide, high on the resting body), -.
// Then data/paint/schemes.json, eight each: plates (w worn), coat, panel, accent (w 1 = on his right), band, marks, spare, -.
layout(std430, set = CROWD_SET, binding = 5) readonly buffer CrowdPaint { vec4 crowdPaint[]; };
layout(set = CROWD_SET, binding = 6) uniform sampler2DArray paintMasks; // a layer for each painted kind: coat, panel, accent, band
#define CROWD_SCHEMES 128

layout(push_constant) uniform CrowdPush
{
    mat4 viewProj;
    vec4 material; // x flags (1 looks colour the shell, 2 painted in code, 4 double sided, 8 human: red blood, 16 wears the army's paint), y mean brightness of the shell texture, z roughness factor, w metal factor
    vec4 tint;     // rgb colour factor
    ivec4 kind;    // x first row of the kind, y joints, z 1 = between frames, 0 = nearest frame, w which painted kind it is
    vec4 glow;
} pc;

#ifdef STAGE_VERTEX
layout(location = 0) in vec3 inPosition;
layout(location = 1) in uvec4 inJoints;
layout(location = 2) in vec4 inWeights;
layout(location = 3) in uint inPart;

void crowdAdd(inout mat3x4 m, int frame, float w)
{
    if (frame < 0)
    {
        int live = (-frame - 1) * CROWD_LIVE_STRIDE;
        for (int i = 0; i < 4; i++)
        {
            float k = inWeights[i] * w;
            if (k <= 0.0)
                break;
            int o = live + int(inJoints[i]) * 3;
            m[0] += crowdLive[o] * k;
            m[1] += crowdLive[o + 1] * k;
            m[2] += crowdLive[o + 2] * k;
        }
        return;
    }
    int base = pc.kind.x + frame * pc.kind.y * 3;
    for (int i = 0; i < 4; i++)
    {
        float k = inWeights[i] * w;
        if (k <= 0.0)
            break; // weights are sorted, largest first
        int o = base + int(inJoints[i]) * 3;
        m[0] += crowdRows[o] * k;
        m[1] += crowdRows[o + 1] * k;
        m[2] += crowdRows[o + 2] * k;
    }
}

// The joints' matrix for this vertex (rows as columns: v * m). pose: frame, frame of the old clip, share of the old clip.
mat3x4 crowdPose(vec3 pose)
{
    mat3x4 m = mat3x4(0.0);
    if (pc.kind.z == 0)
    {
        crowdAdd(m, int(floor((pose.z > 0.5 ? pose.y : pose.x) + 0.5)), 1.0); // floor: a live frame is below 0
        return m;
    }
    int f = int(floor(pose.x));
    float t = pose.x - float(f), now = 1.0 - pose.z;
    crowdAdd(m, f, (1.0 - t) * now);
    if (t > 0.0)
        crowdAdd(m, f + 1, t * now);
    if (pose.z > 0.0)
        crowdAdd(m, int(floor(pose.y + 0.5)), pose.z);
    return m;
}

vec3 crowdTurn(vec4 q, vec3 v) { return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }
CrowdBody crowdBody() { return crowdBodies[crowdVisible[gl_InstanceIndex]]; }
// v0.1.2 (kills W3, B7 2.5 C): a stump cap is a part numbered 16 + its limb's bit; it shows only when that limb is lost (so never at gore Off, where nothing is lost).
// The humans track gives the soldiers' and worker's models their caps; until then no vertex is numbered 16..31 and this changes nothing. C# twin: CrowdPart.LostPoint (Crowd/CrowdKills.cs).
// v0.3.1 (v031-ragdoll): 32 + a part's bit is that cap turned the other way (CrowdLod.Pack), shown only on a torn piece; bit 31 marks a torn piece of a live ragdoll
// (CrowdPass.PieceBit): it shows only the parts set in bits 0-15 and their turned caps (the limb closed where it came off), nothing else.
bool crowdLost(CrowdBody b)
{
    if ((b.bits.x & 0x80000000u) != 0u) return inPart < 16u ? (b.bits.x >> inPart & 1u) == 0u : inPart >= 32u && inPart < 48u ? (b.bits.x >> (inPart - 32u) & 1u) == 0u : true;
    return inPart < 16u ? (b.bits.x >> inPart & 1u) != 0u : inPart < 32u ? (b.bits.x >> (inPart - 16u) & 1u) == 0u : inPart < 48u;
}
// A lost part's triangles all collapse to one point behind the far side of the screen. Every triangle belongs wholly to one part (Build 5, CrowdLod.Pack copies
// seam corners to the limb), so a lost limb's triangles vanish whole instead of stretching from the body to this point (the long dark streaks).
const vec4 CROWD_GONE = vec4(2.0, 2.0, 2.0, 1.0);

// The dead sink together: what stands up of them comes down towards the ground they lie on, so a heap is low and lies.
vec3 crowdSunk(CrowdBody b, vec3 q)
{
    uint z = b.bits.z;
    float k = float(z >> 8 & 255u) / 255.0, low = float(z >> 16) * 0.001 - 1.0;
    if (k > 0.0 && q.y > low)
        q.y = low + (q.y - low) * (1.0 - k);
    return q;
}
// v0.3.1 (v031-medbug, plan 06 round 2): a part a Medbug grows back is scaled in from its root, never popped on. Living bodies only (bits.z 8-15, the sinking of the dead, are 0):
// bits.z 16-19 the part + 1, 20-27 how far it has grown. The part's root (its first joint, at rest) is one of 16 rows the pass puts just before the kind's own (Crowd/CrowdPass.cs).
vec3 crowdGrow(CrowdBody b)
{
    uint z = b.bits.z, part = z >> 16 & 15u;
    if (part == 0u || (z >> 8 & 255u) != 0u || inPart != part - 1u) return inPosition;
    vec4 root = crowdRows[pc.kind.x - 16 + int(part - 1u)];
    if (root.w < 0.5) return inPosition; // not a bug kind (CrowdKind.Grows): another kind's bits there (the Ox hull's belt feed) are not a growing part
    return root.xyz + (inPosition - root.xyz) * (0.06 + 0.94 * float(z >> 20 & 255u) / 255.0);
}
// The one expression for where a vertex is now, shared by every pass that must agree to the bit.
vec3 crowdWorld(CrowdBody b, mat3x4 m) { return crowdSunk(b, crowdTurn(b.turn, (vec4(crowdGrow(b), 1.0) * m) * b.place.w)) + b.place.xyz; }
vec3 crowdOldWorld(CrowdBody b) { return crowdSunk(b, crowdTurn(b.oldTurn, (vec4(crowdGrow(b), 1.0) * crowdPose(b.oldPose.xyz)) * b.place.w)) + b.oldPlace.xyz; }
#endif

#endif
