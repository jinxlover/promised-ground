// v0.1.3 (look, playtest #24): ore lumps (Places/OreYard.cs through BoxPass with Shape.Lumps): each box is drawn as a broken lump of rock, as the field stones are
// (ground_stones.vert): twelve corners pulled in and out by the lump's own number and the middles of the edges between them slightly proud, 80 faces. No vertex buffer.
// Include after box_common.glsl.
#ifndef ORE_LUMP_COMMON_GLSL
#define ORE_LUMP_COMMON_GLSL
const float LUMP_G = 0.525731, LUMP_H = 0.850651;
const vec3 LUMP_BALL[12] = vec3[](vec3(-LUMP_G, LUMP_H, 0), vec3(LUMP_G, LUMP_H, 0), vec3(-LUMP_G, -LUMP_H, 0), vec3(LUMP_G, -LUMP_H, 0), vec3(0, -LUMP_G, LUMP_H), vec3(0, LUMP_G, LUMP_H),
    vec3(0, -LUMP_G, -LUMP_H), vec3(0, LUMP_G, -LUMP_H), vec3(LUMP_H, 0, -LUMP_G), vec3(LUMP_H, 0, LUMP_G), vec3(-LUMP_H, 0, -LUMP_G), vec3(-LUMP_H, 0, LUMP_G));
const ivec2 LUMP_EDGE[30] = ivec2[](ivec2(0, 11), ivec2(5, 11), ivec2(0, 5), ivec2(1, 5), ivec2(0, 1), ivec2(1, 7), ivec2(0, 7), ivec2(7, 10), ivec2(0, 10), ivec2(10, 11), ivec2(5, 9), ivec2(1, 9),
    ivec2(4, 11), ivec2(4, 5), ivec2(2, 10), ivec2(2, 11), ivec2(6, 7), ivec2(6, 10), ivec2(1, 8), ivec2(7, 8), ivec2(3, 9), ivec2(4, 9), ivec2(3, 4), ivec2(2, 4), ivec2(2, 3), ivec2(2, 6), ivec2(3, 6),
    ivec2(6, 8), ivec2(3, 8), ivec2(8, 9));
// The 80 faces, three corners each (the field stones' near index list, Ground/GroundPass.cs).
const int LUMP_FACES[240] = int[240](0, 12, 14, 11, 13, 12, 5, 14, 13, 12, 13, 14, 0, 14, 16, 5, 15, 14, 1, 16, 15, 14, 15, 16, 0, 16, 18, 1, 17, 16, 7, 18, 17, 16, 17, 18, 0, 18, 20, 7, 19, 18, 10, 20, 19, 18, 19, 20, 0, 20, 12, 10, 21, 20, 11, 12, 21, 20, 21, 12, 1, 15, 23, 5, 22, 15, 9, 23, 22, 15, 22, 23, 5, 13, 25, 11, 24, 13, 4, 25, 24, 13, 24, 25, 11, 21, 27, 10, 26, 21, 2, 27, 26, 21, 26, 27, 10, 19, 29, 7, 28, 19, 6, 29, 28, 19, 28, 29, 7, 17, 31, 1, 30, 17, 8, 31, 30, 17, 30, 31, 3, 32, 34, 9, 33, 32, 4, 34, 33, 32, 33, 34, 3, 34, 36, 4, 35, 34, 2, 36, 35, 34, 35, 36, 3, 36, 38, 2, 37, 36, 6, 38, 37, 36, 37, 38, 3, 38, 40, 6, 39, 38, 8, 40, 39, 38, 39, 40, 3, 40, 32, 8, 41, 40, 9, 32, 41, 40, 41, 32, 4, 33, 25, 9, 22, 33, 5, 25, 22, 33, 22, 25, 2, 35, 27, 4, 24, 35, 11, 27, 24, 35, 24, 27, 6, 37, 29, 2, 26, 37, 10, 29, 26, 37, 26, 29, 8, 39, 31, 6, 28, 39, 7, 31, 28, 39, 28, 31, 9, 41, 23, 8, 30, 41, 1, 23, 30, 41, 30, 23);
#define LUMP_VERTICES 240

float lumpHash(uint n) { n ^= n >> 16; n *= 0x7feb352du; n ^= n >> 15; n *= 0x846ca68bu; n ^= n >> 16; return float(n >> 8) / 16777216.0; }
// The lump's own number, from its turn and size (fixed for the lump; never from where it is drawn, which moves with the picture's zero point).
uint lumpSeed() { return floatBitsToUint(iAt.w) * 73856093u ^ floatBitsToUint(iHalf.x) * 19349663u ^ floatBitsToUint(iHalf.z) * 83492791u; }
// The corner of this vertex on a unit lump (-1..1), before its box's size.
vec3 lumpPoint(int k, uint me)
{
    if (k < 12) return LUMP_BALL[k] * (0.62 + 0.60 * lumpHash(me * 31u + uint(k)));
    ivec2 e = LUMP_EDGE[k - 12];
    return (LUMP_BALL[e.x] * (0.62 + 0.60 * lumpHash(me * 31u + uint(e.x))) + LUMP_BALL[e.y] * (0.62 + 0.60 * lumpHash(me * 31u + uint(e.y)))) * (0.50 + 0.20 * lumpHash(me * 17u + uint(k)));
}
// This vertex of the lump in the lot's place: as wide and deep as the box, its height the box's, its foot sunk a little into the ground.
vec3 lumpLocal(out vec3 unit)
{
    uint me = lumpSeed(); unit = lumpPoint(LUMP_FACES[gl_VertexIndex], me);
    return vec3(unit.x * iHalf.x, (unit.y * 0.62 + 0.42) * iHalf.y, unit.z * iHalf.z);
}
#endif
