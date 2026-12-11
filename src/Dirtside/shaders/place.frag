#version 450
// Iron, soot, concrete, brass, timber and fire (layers: tools/blender/humans/make_materials.py), weathered by place, height and damage.
// v0.1.1 (bugwire W2, W3): grown bug works (Light.W 1) show by growth order and wear none of that: turf, paste, shell, copper rib, resin, sap, black glass.
#define PLACE_SET 1
#include "lighting.glsl"
#include "place_common.glsl"
layout(set = 1, binding = 0) uniform sampler2DArray colourMap;
layout(set = 1, binding = 1) uniform sampler2DArray detailMap;
layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec4 worldTangent;
layout(location = 3) in vec3 uvLayer;
layout(location = 4) in vec4 colour;
layout(location = 5) in vec3 local;
layout(location = 6) flat in vec4 state;
layout(location = 7) flat in vec4 tint;
layout(location = 8) flat in vec4 light;
layout(location = 9) flat in uvec2 grown; // x 0 ours, 1 grown, 2 a vent's glow; y the face's code (place_common.glsl grownOf)
layout(location = 10) flat in vec4 cut;   // v0.1.2 (cutaway W3): place_common.glsl placeCutAway; v0.1.3 (look): w 1 theirs (no night light for our side)
layout(location = 0) out vec4 outColour;

const vec3 LAMP = vec3(1.0, 0.52, 0.17);  // about 2000 K
const vec3 FIRE = vec3(1.0, 0.33, 0.06);  // about 1700 K

void main()
{
    // v0.1.1 (bugwire W4): the faint glow in a bug work's vent at night (GrownLook.Vents): pale amber, breathing slowly. light.x its strength (night already in it),
    // light.y breaths a second, light.z its seed. Never green.
    if (grown.x == 2u)
    {
        float breath = 0.6 + 0.4 * sin(6.2831853 * (pc.misc.x * light.y + light.z)); float lump = 0.75 + 0.25 * placeNoise(local * 2.5 + vec3(0.0, pc.misc.x * 0.15, light.z * 9.0));
        outColour = vec4(tint.rgb * light.x * breath * lump * 1.6, 1.0); return;
    }
    if (placeCutAway(local, cut)) discard; // v0.1.2 (cutaway W3)
    bool isGrown = grown.x == 1u; float under = placeOrGrown(local, state, tint.w, light.z, grown);
    if (under < 0.0) discard;
    int layer = int(uvLayer.z + 0.5); vec4 c = texture(colourMap, vec3(uvLayer.xy, layer)), d = texture(detailMap, vec3(uvLayer.xy, layer));
    vec3 n0 = normalize(worldNormal); bool inside = !gl_FrontFacing; if (inside) n0 = -n0;
    vec3 t0 = normalize(worldTangent.xyz - n0 * dot(n0, worldTangent.xyz) + vec3(1e-5, 0, 0)), b0 = cross(n0, t0) * (worldTangent.w < 0.0 ? -1.0 : 1.0);
    vec2 nxy = d.xy * 2.0 - 1.0; vec3 n = normalize(t0 * nxy.x + b0 * nxy.y + n0 * sqrt(max(0.05, 1.0 - dot(nxy, nxy))));
    vec3 g = normalize(cross(dFdx(worldPosition), dFdy(worldPosition))); if (dot(g, n0) < 0.0) g = -g;
    vec3 albedo = c.rgb; float rough = c.a, metal = d.a, occlusion = d.b * mix(0.40, 1.0, colour.b), up = local.y, wear = 1.0 - colour.a;
    bool stone = layer == 0 || layer == 6, iron = layer == 1 || layer == 2 || layer == 4 || layer == 7, wood = layer == 8 || layer == 9, loose = layer == 10 || layer == 17, glass = layer == 15, fire = layer == 16;
    float big = placeNoise(worldPosition * 0.21 + 7.0), mid = placeNoise(worldPosition * 1.7), steep = 1.0 - abs(n0.y);
    if (layer == 10) albedo *= tint.rgb * 1.7;
    if (layer == 11) albedo *= vec3(0.80, 0.74, 0.72);

    float through = 0.0;
    if (isGrown)
    {
        // v0.1.1 (bugwire W3): grown, packed and resin-set. Layers after our 18 (make_materials.py): 18 turf, 19 paste, 20 shell, 21 copper rib, 22 resin, 23 sap,
        // 24 black glass. No bright worn edges, no rust, no soot, no scorch (hurt shows by growth taken away, the inside showing). A layer with no branch is plain.
        albedo *= 0.92 + 0.22 * big;
        if (layer == 19) rough = max(rough, 0.82);                                                         // paste: dries pale and matt
        if (layer == 20) through = 0.45;                                                                   // shell: light through its thin edges
        if (layer == 22 || layer == 23) { rough = min(rough, 0.14); metal = 0.0; through = 0.8; }         // resin and sap: glossy, lit through
        if (layer == 24) { albedo = c.rgb * 0.16; rough = 0.05; metal = 0.0; }                             // black glass: still dark water, dark throats
        // New growth is wet and dark (glossy paste), drying as it ends: the last eighth of growth below `built`.
        if (state.x < 0.999) { float wet = smoothstep(state.x - 0.13, state.x - 0.11, grownGrowth(grown.y)); albedo = mix(albedo, vec3(0.045, 0.040, 0.035), wet * 0.9); rough = mix(rough, 0.12, wet); metal *= 1.0 - wet; }
    }
    else if (!glass && !fire)
    {
        albedo *= 0.82 + 0.36 * big; // v0.3.7 (v037-materials, F08): centred on 1 (was 1.02 + 0.42: every one of our surfaces a fifth paler, reading tan)
        // Worn edges: bright iron, pale broken concrete.
        if (wear > 0.02 && !loose)
        {
            float w = wear * smoothstep(0.30, 0.62, placeNoise(worldPosition * 9.0) * 0.6 + mid * 0.25 + wear * 0.15);
            albedo = mix(albedo, stone ? vec3(0.34, 0.32, 0.28) : wood ? vec3(0.30, 0.22, 0.14) : vec3(0.36, 0.34, 0.31), w * (stone ? 0.55 : 0.8));
            rough = mix(rough, stone ? 0.9 : 0.38, w); if (!stone && !wood && !loose) metal = mix(metal, 0.85, w);
        }
        // Rain streaks: soot washed down from ledges, rust under iron, longest where the wall is closed in.
        vec2 along = vec2(dot(worldPosition, normalize(vec3(n0.z, 0, -n0.x) + vec3(1e-4, 0, 0))), worldPosition.y); float drip = placeNoise(vec3(along.x * 3.1, along.y * 0.16, light.z * 5.0)) * 0.65 + placeNoise(vec3(along.x * 9.0, along.y * 0.35, 3.0)) * 0.35;
        float streak = steep * smoothstep(0.50, 0.74, drip) * (0.35 + 0.65 * (1.0 - colour.b)); albedo = mix(albedo, stone ? vec3(0.055, 0.047, 0.040) : vec3(0.085, 0.045, 0.024), streak * (stone ? 0.70 : 0.45)); rough = mix(rough, 0.75, streak * 0.4);
        // Soot: what the model says (chimneys), and everything high up near the smoke.
        float soot = clamp(colour.g * 1.1 + smoothstep(0.45, 1.0, up / max(tint.w, 4.0)) * 0.30 * 1.5 * smoothstep(3.0, 9.0, tint.w) + (1.0 - colour.b) * 0.22, 0.0, 1.0) * smoothstep(0.26, 0.70, big * 0.5 + mid * 0.5 + 0.12);
        albedo = mix(albedo, vec3(0.026, 0.023, 0.021), soot * 0.68); metal *= 1.0 - soot * 0.7; rough = mix(rough, 0.92, soot * 0.6);
        // Mud thrown up from the ground, and damp above it.
        float mud = smoothstep(0.95, 0.0, up + (mid - 0.5) * 0.9) * (loose ? 0.0 : 1.0); albedo = mix(albedo * (1.0 - 0.25 * smoothstep(2.4, 0.3, up + big)), vec3(0.105, 0.075, 0.048) * (0.7 + 0.6 * mid), mud * 0.75); metal *= 1.0 - mud; rough = mix(rough, 0.8, mud * 0.7);
        // Damage: scorch from half health down, ragged bright edges where it broke.
        float hurt = clamp(1.0 - state.y, 0.0, 1.0); float scorch = smoothstep(1.0 - hurt * 1.1, 1.25 - hurt * 1.1, placeNoise(worldPosition * 0.55 + light.z * 11.0) * 0.7 + mid * 0.3 + 0.25); albedo = mix(albedo, vec3(0.016, 0.014, 0.013), scorch * 0.68); metal *= 1.0 - scorch * 0.8; rough = mix(rough, 0.95, scorch);
        if (cut.w > 1.5) { float charring = smoothstep(0.10, 0.45, placeNoise(worldPosition * 0.9 + light.z * 7.0) * 0.6 + mid * 0.4); albedo = mix(albedo, vec3(0.014, 0.012, 0.011), 0.72 + 0.24 * charring); metal *= 0.15; rough = mix(rough, 0.96, 0.85); } // v0.3.5 (v035-siege, C13): a ruin of ours that fell burning (PlacesPart cut.w 2), charred black
        if (state.y < 0.5 && under < 0.22) { albedo = mix(stone ? vec3(0.20, 0.18, 0.155) : vec3(0.10, 0.07, 0.05), albedo, smoothstep(0.03, 0.22, under)); metal *= 0.3; }
        if (state.x < 0.999) { float fresh = smoothstep(1.2, 0.1, under); albedo = mix(albedo, albedo * 1.25 + 0.02, fresh); }
    }
    if (inside) { albedo *= 0.5; occlusion *= 0.45; metal = 0.0; rough = 0.95; }
    // v0.1.2 (cutaway W3): cut away, the walls' insides (their back faces, seen down into the wall's thickness) are dark: the cut reads as solid wall tops.
    if (inside && cut.z > 0.5) { albedo = vec3(0.020, 0.018, 0.016); occlusion = 0.25; through = 0.0; glass = false; fire = false; }

    Surface s; s.albedo = albedo; s.normal = n; s.geometricNormal = g; s.roughness = clamp(rough, 0.05, 1.0); s.metallic = clamp(metal, 0.0, 1.0); s.occlusion = occlusion; s.translucency = through;
    // v0.1.2 (night W1): our lamps and windows burn brighter as the night falls (frame.starsColour.w: 1 by day, look.day.ourLamps at full night). Fire is fire, day or night.
    float flicker = 0.86 + 0.14 * placeNoise(vec3(pc.misc.x * 5.0, light.z * 40.0, 0.0)), lampOn = light.x * state.x * step(0.25, state.y) * (isGrown ? 1.0 : frame.starsColour.w), fireOn = light.y * step(0.25, state.y);
    if (glass) { s.albedo = c.rgb * 0.16; s.roughness = 0.12; s.metallic = 0.0; }
    if (fire) { s.albedo = vec3(0.03) * c.a; s.metallic = 0.0; s.roughness = 0.9; }
    vec3 result = shade(s, worldPosition);
    // Light it gives, and its own light on its own walls (baked into colour.r by the builder).
    if (glass) result += mix(c.rgb, vec3(0.7, 0.5, 0.3), 0.35) * vec3(1.0, 0.58, 0.22) * c.a * lampOn * mix(0.45, 1.0, placeNoise(local * 0.9 + light.z * 9.0)) * 4.6 * flicker;
    if (fire)
    {
        float burn = placeNoise(vec3(local.xz * 2.2 + local.y * vec2(1.3, -1.7), pc.misc.x * 1.7)) * 0.6 + placeNoise(vec3(local.xz * 6.0 - local.y, pc.misc.x * 3.1)) * 0.4;
        result += mix(FIRE * 0.6, vec3(1.0, 0.62, 0.26), smoothstep(0.35, 1.0, c.a)) * c.a * (0.5 + burn) * (0.08 + 3.6 * fireOn);
    }
    result += albedo * mix(LAMP, FIRE, light.y * 0.6) * colour.r * max(lampOn, fireOn) * 7.0 * flicker * d.b;
    // v0.1.3 (look, playtest #8/#32): our buildings stay readable at night (not the bug works).
    if (!isGrown && (cut.w < 0.5 || cut.w > 1.5)) result += oursAtNight(s.albedo, n, worldPosition, frame.nightSeen.z, frame.nightSeen.y * 0.35); // cut.w 1: theirs (PlacesPart); v0.3.5: 2 ours, charred
    outColour = vec4(result, 1.0);
}
