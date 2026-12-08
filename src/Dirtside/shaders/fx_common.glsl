// Shared by fx.comp/.vert/.frag: the live battle's particles (Effects/FxParticles.cs), made on the card from one small record per event.
#ifndef FX_COMMON_GLSL
#define FX_COMMON_GLSL

// What a block of 64 makes (FxParticles.Emit).
#define E_DUST 0     // ring of dust running out along the ground
#define E_JET 1      // fountains of earth: many thin jets, each a chain of streaks with a spread of speeds
#define E_CLOD 2     // lumps of earth that fly, land and lie
#define E_TRAIL 3    // the dust the biggest lumps leave behind them in the air
#define E_GRAIN 4    // fine earth
#define E_SPARK 5    // burning fragments
#define E_EMBER 6    // glowing flakes that climb with the smoke
#define E_PUFF 7     // a whole small or far blast as lit puffs (no volume free, or too small to see one)
#define E_FIRE 8     // a lasting fire without volumes (flames, embers, smoke); tint.w 0 = only the embers over one that has them
#define E_SMALL 9    // eight small events (shots, hits), eight particles each
#define E_HANG 10    // what is left of a blast's smoke: a thin veil that hangs and shears for a quarter of a minute
// Build 4 (item 5): a shoulder-fired rocket, one record (FxRockets): at = tube's mouth, start; dir = way (raised), w end time (1e7: still flying);
// more = motor (leaving speed, coast metres, top speed, burn seconds); tint = xyz the small correction that makes it meet its burst, w seed.
#define E_ROCKET 11  // the missile, its tracer and motor flame, the launch flash and smoke, the back-blast flame and dust
#define E_RTRAIL 12  // its smoke trail, a puff every 0.5 m it flew while the motor burned
#define E_RTRAIL2 13 // the same, a puff every 1 m (far off, or many rockets up)
#define ROCKET_SMOKE 6.0 // seconds a trail puff lasts (FxRockets.SmokeLife)

// Shapes.
#define K_GLOW 0     // additive streak, brightest at the head
#define K_DIRT 1     // lit ragged ribbon
#define K_LUMP 2     // solid lump
#define K_PUFF 3     // soft lit smoke
#define K_FLASH 4    // muzzle flash: a hot tongue
#define K_DOT 5      // small hard dark grain

#define GROUND_N 6   // heights per side of a blast's patch of ground

struct Event
{
    vec4 at;   // xyz, w start time (s)
    vec4 dir;  // xyz direction (shots: aim; hits: what hit it; blasts: lean), w size
    vec4 more; // x kind of small event / ground patch, y seed, z life (s), w distance to the end of the flight (shots)
    vec4 tint; // rgb earth or smoke colour, w strength
};
struct Block { uvec4 v; }; // event (or place in the list), what, first particle, how many

struct Lit
{
    vec4 head;   // xyz, w width (m)
    vec4 tail;   // xyz, w width (m)
    vec4 colour; // albedo or glow colour, a cover
    vec4 par;    // x shape, y seed, z glow, w place along the jet (ribbons), spin (lumps) or age share (puffs)
    vec4 sun;    // rgb sunlight reaching it, w place along the jet at the tail
    vec4 amb;    // rgb sky, bounce and fires, w softness (m)
    vec4 was;    // xyz where the head was last frame (pc.b.w seconds ago), w 1 = known (solid shapes only; TAA follows them)
};

layout(push_constant) uniform Push
{
    vec4 a; // x time (s), y blocks, z pixels per (metre / distance), w least radius (px)
    vec4 b; // xyz wind (m/s), w seconds since the last frame (0 after a cut)
} pc;

#endif
