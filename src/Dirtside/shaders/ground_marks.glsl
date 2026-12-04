// The battle's marks on the ground (GroundMarksGpu): craters' height at each terrain vertex, and masks for the ground
// shader. Grids must match GroundMarks.HeightGrid and GroundMarks.MaskGrid (checked by GroundMarksTests).

#ifndef MARKS_SET
#define MARKS_SET 2
#endif

layout(set = MARKS_SET, binding = 0) uniform sampler2D marksHeight; // R32F, texelFetch only
layout(set = MARKS_SET, binding = 1) uniform sampler2D marksMask;   // RGBA8: x earth, y trodden, z soot, w melt

const vec2 MARKS_ORIGIN = vec2(-50.0, -35.0);
const float MARKS_HEIGHT_STEP = 0.125;
const ivec2 MARKS_HEIGHT_SIZE = ivec2(801, 561);
const float MARKS_MASK_STEP = 0.0625;
const vec2 MARKS_MASK_SIZE = vec2(1601.0, 1121.0);

// Height offset at a texel of the height grid (0 outside it).
float markOffsetAt(ivec2 t)
{
    if (any(lessThan(t, ivec2(0))) || any(greaterThanEqual(t, MARKS_HEIGHT_SIZE)))
        return 0.0;
    return texelFetch(marksHeight, t, 0).r;
}

// Terrain mesh vertices on the patch lie exactly on the height grid.
ivec2 markTexel(vec3 p)
{
    return ivec2(round((p.xz - MARKS_ORIGIN) / MARKS_HEIGHT_STEP));
}

// The vertex where the marks put it: the same expression in every pass, so the prepass, shadows and colour agree.
vec3 markedPosition(vec3 p)
{
    return vec3(p.x, p.y + markOffsetAt(markTexel(p)), p.z);
}

// The vertex normal with the craters' slope added (central differences across neighbouring texels).
vec3 markedNormal(vec3 p, vec3 n)
{
    ivec2 t = markTexel(p);
    float dx = (markOffsetAt(t + ivec2(1, 0)) - markOffsetAt(t - ivec2(1, 0))) / (2.0 * MARKS_HEIGHT_STEP);
    float dz = (markOffsetAt(t + ivec2(0, 1)) - markOffsetAt(t - ivec2(0, 1))) / (2.0 * MARKS_HEIGHT_STEP);
    if (dx == 0.0 && dz == 0.0)
        return n;
    vec2 slope = -n.xz / max(n.y, 0.05) + vec2(dx, dz);
    return normalize(vec3(-slope.x, 1.0, -slope.y));
}

#ifdef STAGE_FRAGMENT
// The masks at a ground point (filtered; zero off the patch).
vec4 groundMarksAt(vec2 p)
{
    vec2 g = (p - MARKS_ORIGIN) / MARKS_MASK_STEP;
    if (any(lessThan(g, vec2(-0.5))) || any(greaterThan(g, MARKS_MASK_SIZE - 0.5)))
        return vec4(0.0);
    return texture(marksMask, (g + 0.5) / MARKS_MASK_SIZE);
}
#endif
