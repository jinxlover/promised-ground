// v0.3.8 (contract): the sky as water and glass see it. Included by lighting.glsl right after skyRadiance; the shore track writes skySeen() here
// (one sun: the disc's size comes from frame.sunDirection.w, the shadows' own sun).
// v0.3.8 (shore, G19a): one sky for the drawn sky (ground_sky.frag) and every mirror (water in ground.frag, pools and gore through mirror.glsl and
// liquid_look.glsl fluidSky): skyRadiance's gradient and glow round the sun, the sun's own disc, by night the stars and our moon, the thin high layer and the
// broken low cloud drifting with the one wind, and the far smoke columns. Moved here from ground_sky.frag (v0.1.2 night W1, v0.1.7 item 6), which draws what it
// drew, and the disc. Not for light falling on things (shade() keeps skyRadiance and the sky's fill), so open ground does not change.
// blur: radians a look is spread over. 0 for the sky itself; a mirror passes its pixel's own spread and its ripples'. The sun's disc and the moon widen and dim with
// it; stars too, and they go where they would be wider than their own cell (a star one pixel wide on moving ripples would sparkle under TAA); the fine half of
// the cloud goes as it passes about 0.01 to 0.03 (far and rippled water, gore: cheaper too).

// Streaks of cloud: four layers of noise, the two finest weighed in by 'fine' (0: their mean).
float skyWisps(vec2 p, float fine)
{
    float w = volumeGradientNoise(p) * 0.5 + volumeGradientNoise(p * 2.1 + 7.0) * 0.27;
    if (fine <= 0.0) return w + 0.115; // 0.5 x (0.15 + 0.08): what the two finest layers give on average
    return w + mix(0.115, volumeGradientNoise(p * 4.3 + 3.0) * 0.15 + volumeGradientNoise(p * 9.1) * 0.08, fine);
}

// sunK: how much of the sun's disc to show: 1 for the drawn sky; 0 for a mirror that adds the sun's own highlight (water's and pools' GGX sun in shade() and
// shadeFluid already is the sun seen in them; the disc on top counted it twice: checker, v0.3.8).
vec3 skySeenWith(vec3 d, float blur, float sunK)
{
    vec3 c = skyRadiance(d); float up = max(d.y, 0.0), fine = 1.0 - smoothstep(0.01, 0.03, blur);
    // The sun's disc, behind the cloud: its size is the sun's as the shadows see it (frame.sunDirection.w, look.light.sunDisc), its brightness a share of the sun's
    // light (look.shore.sunDiscGlow), so bloom and TAA never meet a blinding speck. A spread look smears it wider and dimmer.
    float sunR = max(frame.sunDirection.w, 1e-4);
    if (sunK > 0.0 && frame.lookShore.x > 0.0 && dot(d, frame.sunDirection.xyz) > 0.0)
    {
        float off = length(cross(d, frame.sunDirection.xyz)), soft = sunR * 0.15 + blur; // sin of the angle off the sun's middle: exact where acos is not
        if (off < sunR + soft)
        {
            float disc = 1.0 - smoothstep(sunR - soft, sunR + soft, off), limb = mix(0.7, 1.0, sqrt(max(0.0, 1.0 - off * off / (sunR * sunR))));
            c += frame.sunColour.rgb * (frame.lookShore.x * sunK) * disc * limb * (sunR * sunR / (sunR * sunR + blur * blur)) * smoothstep(-0.01, 0.01, d.y);
        }
    }
    // v0.1.2 (night W1, B4 2): the night sky, behind the cloud: stars coming out as the night falls (a fixed field, thinned by the haze low down), and our own pale moon.
    if (frame.night.y > 0.001 && d.y > -0.01)
    {
        float spread = blur * 420.0; // in star cells
        if (spread < 0.35)
        {
            vec3 g = d * 420.0, cell = floor(g), f = g - cell - 0.5; uvec3 q = uvec3(ivec3(cell) + 4096);
            uint h = q.x * 73856093u ^ q.y * 19349663u ^ q.z * 83492791u; h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
            float pick = float(h & 0xFFFFu) / 65535.0, size = float((h >> 16) & 0xFFu) / 255.0;
            if (pick < 0.045)
            {
                vec3 at = (vec3(float((h >> 3) & 7u), float((h >> 6) & 7u), float((h >> 9) & 7u)) / 7.0 - 0.5) * 0.6; float edge = 0.16 + 0.12 * size;
                float r = spread > 0.0 ? sqrt(dot(f - at, f - at) + spread * spread) : length(f - at), dim = edge * edge / (edge * edge + spread * spread) * (1.0 - smoothstep(0.15, 0.35, spread));
                float twinkle = 0.8 + 0.2 * sin(frame.camera.w * (1.3 + size * 2.0) + float(h & 255u));
                float star = (1.0 - smoothstep(0.06, edge, r)) * (0.25 + 1.6 * size * size) * twinkle * dim;
                c += frame.starsColour.rgb * star * 0.09 * frame.night.y * smoothstep(0.015, 0.22, d.y);
            }
        }
        vec3 m = frame.moonDirection.xyz; float rad = max(frame.moonDirection.w, 1e-4), across = acos(clamp(dot(d, m), -1.0, 1.0));
        if (frame.moonColour.w > 0.001 && across < rad * 1.2 + blur)
        {
            vec3 e1 = normalize(cross(m, vec3(0.0, 1.0, 0.0)) + vec3(1e-5, 0.0, 0.0)), e2 = cross(e1, m); vec2 o = vec2(dot(d - m, e1), dot(d - m, e2)) / rad;
            float maria = volumeGradientNoise(o * 2.1 + 5.3) * 0.6 + volumeGradientNoise(o * 5.7 + 1.1) * 0.4, pits = smoothstep(0.62, 0.70, volumeGradientNoise(o * 11.0 + 9.0));
            float disc = (1.0 - smoothstep(rad * 0.94 - blur, rad + blur, across)) * (rad * rad / (rad * rad + blur * blur)), limb = mix(0.78, 1.0, sqrt(max(0.0, 1.0 - dot(o, o))));
            c = mix(c, frame.moonColour.rgb * 1.4 * limb * (0.62 + 0.38 * smoothstep(0.35, 0.65, maria)) * (1.0 - 0.18 * pits), disc * frame.moonColour.w * smoothstep(-0.01, 0.02, d.y));
        }
    }
    // A thin high layer and broken low cloud, seen almost edge on: long streaks that thicken to haze at the horizon (v0.1.7, item 6: they drift with the one wind).
    vec2 q = d.xz / (up + 0.06); float high = smoothstep(0.44, 0.66, skyWisps(q * vec2(0.9, 2.2) - frame.wind.zw * vec2(0.9, 2.2) * 0.0028, fine));
    float lowAt = skyWisps(q * 0.8 + 11.0 - frame.wind.zw * 0.8 * 0.0057, fine), low = smoothstep(0.47, 0.60, lowAt);
    float fade = smoothstep(0.0, 0.035, up); vec3 lit = frame.horizon.rgb * 1.1 + frame.sunColour.rgb * 0.09;
    float sunSide = fine > 0.0 ? skyWisps(q * 0.8 + 11.0 + normalize(frame.sunDirection.xz) * 0.12, fine) : lowAt; // the low cloud is brighter on the sun's side
    vec3 seen = LOOK(LOOK_CLOUDS_SEEN); c = mix(c, lit, high * seen.x * fade); c = mix(c, mix(frame.horizon.rgb * LOOK(LOOK_CLOUD_SHADE), lit, smoothstep(0.50, 0.70, sunSide) * 0.4 + 0.5), low * seen.y * fade);
    // Far smoke columns (planet.json look skySmoke: how many, how high, how dark): the planet burns somewhere beyond the horizon. Fixed bearings, leaning
    // with the wind (v0.1.7: the one wind, frame.wind) and widening as they climb; the wisp noise is read only inside a column. 0 columns: nothing here runs.
    // v0.3.8 (speed back, ground P4): not at or above the columns' height (up >= sm.y): there rise is 1, every body is times (1 - smoothstep(0.55, 1, 1)) = 0
    // and the mix below is by 0, so the loop (atan and five trips of sines) only cost time. Most mirrored rays on water climb higher than that.
    vec3 sm = LOOK(LOOK_SKY_SMOKE); int columns = min(int(sm.x), 8);
    if (columns > 0 && d.y > -0.02 && up < max(sm.y, 0.01))
    {
        float bearing = atan(d.z, d.x), rise = clamp(up / max(sm.y, 0.01), 0.0, 1.0), smoke = 0.0;
        for (int i = 0; i < columns; i++)
        {
            float k = float(i), at = fract(sin(k * 12.9898 + 4.1) * 43758.5453) * 2.0 * PI, width = 0.010 + 0.018 * fract(sin(k * 78.233 + 1.7) * 12543.13);
            float w = width * (1.0 + 3.0 * rise), off = abs(mod(bearing - at - rise * rise * 0.06 * (frame.wind.y * cos(at) - frame.wind.x * sin(at)) + PI, 2.0 * PI) - PI);
            if (off > w) continue;
            float body = (1.0 - smoothstep(0.35, 1.0, off / w)) * (1.0 - smoothstep(0.55, 1.0, rise));
            body *= 0.55 + 0.45 * smoothstep(0.35, 0.65, skyWisps(vec2(off / w * 1.5 + k * 7.0, up * 40.0 - frame.camera.w * 0.03), fine));
            smoke = max(smoke, body);
        }
        c = mix(c, frame.horizon.rgb * LOOK(LOOK_CLOUD_SHADE) * 0.3, smoke * sm.z * smoothstep(-0.02, 0.01, d.y));
    }
    return c;
}

// The sky itself (ground_sky.frag), with the sun's disc.
vec3 skySeen(vec3 d, float blur) { return skySeenWith(d, blur, 1.0); }
// The sky in water, pools and gore: without the sun's disc, which their own sun highlight already draws.
vec3 skyMirrored(vec3 d, float blur) { return skySeenWith(d, blur, 0.0); }

// How much wider a mirror's look is spread beyond its pixel and its ripples, so its sky costs little where nobody sees the fine part: where a pixel is over a quarter
// metre (by 0.5 m: no stars, no fine cloud), and as the close-up share falls with the zoom (frame.hero.x, 0 in the wide view: the fine cloud and stars go there,
// whatever the pixel at the focus; checker, v0.3.8).
float mirrorSpread(float footprint) { return 0.03 * max(smoothstep(0.25, 0.5, footprint), 1.0 - smoothstep(0.0, 0.5, frame.hero.x)); }
