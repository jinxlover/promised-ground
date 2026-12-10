using System.Numerics;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Effects;

/// <summary>
/// v0.3.3 (v033-ages, H02): a section of the ship coming down from orbit on its own engines, as the picture shows it. Everything comes from the war's <see cref="AgeNow"/> alone
/// (stage 2: falling), so a guest sees it as the host does: where it lands, which section, the second it touches down, how long it falls, how high it starts and its slant along the
/// ship's bearing in the sky (war.json overhead.skyYaw). It brakes all the way: height above its spot = Height x u squared, where u = seconds left / Fall, so it touches down at no speed
/// exactly when the rules crush and set it down; across along the bearing Slant x that height. A slow sway of a degree or two. Its model is drawn by <see cref="RoundsPart"/>; here,
/// once a tick, the fire from each of its engine bells (planet.json look.landing.engines, the model's own metres), their smoke, the dust it throws up under look.landing.dustFrom m,
/// and one point light (look.landing.light). No sound. Nothing allocated per tick.
/// </summary>
public static class SectionFall
{
    private static long _tick = -1; private static AgeNow _now; private static double _landsAt; private static string _name = ""; private static int _kind = -1;
    private static readonly Vector3 Exhaust = new(0.09f, 0.085f, 0.08f), Warm = new(1f, 0.78f, 0.55f); // the look's own when planet.json gives none
    private static readonly Lazy<float> OwnSkyYaw = new(() => BattleData.Load().Overhead.SkyYaw); // a guest's: war.json overhead.skyYaw from its own data
    private static readonly BattleData.LandingLook NoLook = new();

    /// <summary>The falling look: the war's numbers, else the planet's, else the record's own.</summary>
    private static BattleData.LandingLook LookOf(LiveContext c) => (c.Sim as IChanging)?.Data.Look.Landing ?? BattleData.GameLook.Landing ?? NoLook;

    /// <summary>The section falling now (Stage 2), the battle second it touches down, and its building kind's name ("" none). Asked once a tick by both picture parts.</summary>
    public static bool Falling(LiveContext c, out AgeNow a, out double landsAt, out string name)
    {
        if (c.Sim.Tick != _tick)
        {
            _tick = c.Sim.Tick; _now = c.Sim is IWar w ? w.Ages : default; _landsAt = c.Sim.Tick / (double)ISimView.TicksPerSecond + _now.Lands;
            if (_now.Stage == 2 && _now.Kind != _kind && c.Sim is IWar war) { var all = war.BuildingKinds; _kind = _now.Kind; _name = (uint)_kind < (uint)all.Count ? all[_kind].Name : ""; } // once a section
        }
        a = _now; landsAt = _landsAt; name = _kind == _now.Kind ? _name : ""; return _now.Stage == 2 && _now.Kind >= 0;
    }

    /// <summary>Where the section's foot is at battle second <paramref name="time"/> (picture space) and its turn: upright, turned to its yaw, swaying a little.</summary>
    public static (Vector3 At, Quaternion Turn, float High) Where(LiveContext c, in AgeNow a, double landsAt, double time)
    {
        var fall = MathF.Max(0.5f, a.Fall); var u = (float)Math.Clamp((landsAt - time) / fall, 0, 1); var high = MathF.Max(0, a.Height) * u * u;
        var sky = ((c.Sim as IChanging)?.Data.Overhead.SkyYaw ?? OwnSkyYaw.Value) * MathF.PI / 180; var (s, co) = MathF.SinCos(sky); var off = high * MathF.Max(0, a.Slant);
        double x = a.X + s * off, z = a.Z + co * off; var ground = c.Sim.Ground(a.X, a.Z);
        var at = new Vector3((float)(x - c.OriginX), ground + high, (float)(z - c.OriginZ)); var t = (float)time;
        var rock = LookOf(c).Sway is { Length: >= 2 } sw ? new Vector2(sw[0], sw[1]) : Vector2.Zero;
        var sway = Quaternion.CreateFromAxisAngle(Vector3.UnitX, rock.X * u * MathF.Sin(t * 0.7f)) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, rock.Y * u * MathF.Sin(t * 0.53f + 1.3f));
        return (at, Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY, a.Yaw) * sway), high);
    }

    /// <summary>The light under the falling section this tick (picture space) and how strong; Strength 0: none.</summary>
    public static Vector3 LightAt { get; private set; }
    public static float LightStrength { get; private set; }
    /// <summary>Its reach (m) and colour (planet.json look.landing reach, glow).</summary>
    public static float LightReach { get; private set; }
    public static Vector3 LightColour { get; private set; }

    /// <summary>Once a tick (EffectsPart.OnTick): fire and smoke from each engine bell, dust low down, and the light.</summary>
    public static void Emit(LiveContext c, FxParticles particles, ref Dice d)
    {
        LightStrength = 0; if (!Falling(c, out var a, out var landsAt, out var name)) return; var look = LookOf(c);
        var span = Math.Clamp(c.Span, 1, 64); // v0.3.3 (join: v033-ages with v033-perf 4a): a 2x/4x batch's worth of ticks, so the fire, smoke and dust keep their rate
        var (at, turn, high) = Where(c, a, landsAt, c.TickTime); var flame = MathF.Max(0, look.Flame); var smoke = look.Smoke is { Length: 3 } sm ? new Vector3(sm[0], sm[1], sm[2]) : Exhaust;
        var down = Vector3.Transform(-Vector3.UnitY, turn); var engines = look.Engines is { } all && name.Length > 0 && all.TryGetValue(name, out var list) ? list : null;
        if (engines is not null && flame > 0)
            foreach (var e in engines)
            {
                if (e is not { Length: >= 3 }) continue; var p = at + Vector3.Transform(new Vector3(e[0], e[1], e[2]), turn);
                for (var k = 0; k < span; k++)
                {
                    particles.Small(0, p, down, flame * d.Range(0.85f, 1.15f), 2.5f, 0, Vector3.One, c.TickTime + d.Range(0, 0.04f), ref d); // the back-blast's tongue and its torn smoke
                    if (d.Chance(Math.Clamp(look.SmokeChance, 0, 1))) particles.Vent(p - new Vector3(0, 1.5f, 0), 1.2f + flame * 0.4f, 6, smoke * d.Range(0.9f, 1.1f), c.TickTime, ref d);
                }
            }
        if (high < MathF.Max(0, look.DustFrom) && look.Dust is { Length: >= 3 } du) // the blast reaches the ground: earth and dust thrown out round the spot (look.landing.dust)
        {
            var near = 1 - high / MathF.Max(1, look.DustFrom); var ground = c.Place(a.X, a.Z, 0.1f); var n = (1 + (int)(near * 4)) * span;
            float least = MathF.Max(0, du[0]), most = MathF.Max(least, du[1]), more = MathF.Max(0, du[2]);
            for (var i = 0; i < n; i++)
            {
                var ang = d.Range(0, MathF.Tau); var r = d.Range(least, most + more * near); var out_ = new Vector3(MathF.Sin(ang), 0, MathF.Cos(ang));
                particles.Small(2, ground + out_ * r, Vector3.Normalize(out_ + new Vector3(0, 0.35f, 0)), 1.2f + 2.2f * near, 2.2f, 0, FxParticles.LookDust() * d.Range(0.85f, 1.15f), c.TickTime + d.Range(0, 0.05f), ref d);
            }
        }
        LightAt = at + down * 3; LightStrength = MathF.Max(0, look.Light); LightReach = MathF.Max(1, look.Reach); LightColour = look.Glow is { Length: 3 } g ? new Vector3(g[0], g[1], g[2]) : Warm;
    }
}
