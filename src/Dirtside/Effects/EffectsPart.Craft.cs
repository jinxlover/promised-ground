using System.Numerics;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Effects;

// v0.3.10 (v0310-picture, issue 89): what our aircraft's fans and engines blow up from the ground when they are low: dust where it is dry, spray over water, next to nothing off mud.
public sealed partial class EffectsPart
{
    private readonly CraftView[] _lowCraft = new CraftView[64];

    private const int CannonWhat = 22, BombWhat = 23, SmallBombWhat = 24, FireCanWhat = 25, BigBombWhat = 28; // the rules' numbers of what burst (docs/ONLINE.md 16)
    private int _bombs; private double _bombAt = double.NegativeInfinity, _joltAt = double.NegativeInfinity; private float _jolt;

    /// <summary>Whether this burst gets a smoke cloud of its own. There are 32 for the whole war, and four Sparrows let go 24 bombs in as many moments: every third bomb or rocket of a strike has one, four at most. Cannon shells, small bombs and fire bombs have none. The
    /// others have puffs, as any burst without a cloud.</summary>
    private bool Clouded(in Happening h, double at)
    {
        if (h.What is CannonWhat or SmallBombWhat or FireCanWhat) return false; if (h.What is not (BombWhat or CraftRocketBurst)) return true; if (Math.Abs(at - _bombAt) > 8) _bombs = 0; _bombAt = at; var n = _bombs++; return n % 3 == 0 && n < 12;
    }

    /// <summary>A bomb of ours, near the middle of the view: the picture trembles a little, the heavier the more. Nothing smaller does it, and never while the player aims or builds (OrbitCamera.Steady).</summary>
    private void Jolts(in Happening h, Vector3 place, double at)
    {
        if (h.What is not (BombWhat or BigBombWhat)) return; var look = ((_c.Sim as IChanging)?.Data.Look ?? BattleData.GameLook).Craft; var off = 1 - Vector3.Distance(place, _c.Camera.Focus) / MathF.Max(1, look.ShakeNear); if (off <= 0) return;
        var much = look.Shake * MathF.Cbrt(MathF.Min(h.Size, 250) / 250) * off * Math.Clamp(2 * look.ShakeNear / MathF.Max(1, _c.Camera.ViewWidthMetres), 0, 1); if (much <= Trembles(at, look.ShakeSeconds)) return; _jolt = much; _joltAt = at;
    }
    private float Trembles(double now, float seconds) { var t = (float)((now - _joltAt) / MathF.Max(0.05f, seconds)); return t is < 0 or >= 1 ? 0 : _jolt * (1 - t) * (1 - t); }

    private void Sways(LiveContext c)
    {
        var look = ((c.Sim as IChanging)?.Data.Look ?? BattleData.GameLook).Craft; var much = c.Time == c.PreviousTime ? 0 : Trembles(c.Time, look.ShakeSeconds); if (much <= 0) { c.Camera.Sway = default; return; }
        var t = (float)(c.Time - _joltAt); c.Camera.Sway = new Vector2(MathF.Sin(t * 61) * 0.6f, MathF.Cos(t * 83)) * much; // two beats that don't fit together, so it never swings
    }

    /// <summary>Once a tick: each aircraft lower than look.craft windLow metres over the ground, its engine running, near the middle of the view, blows a ring outward from under itself: stronger the lower it is.
    /// One budget for them all (windPuffs a tick). Puffs only, as the vehicles' dust is; nothing is made.</summary>
    private void CraftWind(LiveContext c, IWar? war)
    {
        if (war is null) return; var look = ((c.Sim as IChanging)?.Data.Look ?? BattleData.GameLook).Craft; var span = Math.Clamp(c.Span, 1, 64); var left = look.WindPuffs * span; if (left <= 0 || look.WindLow <= 0) return;
        var n = war.CopyCraft(_lowCraft); var seen = look.WindSeen * look.WindSeen; var focus = _c.Camera.Focus; var earth = c.Renderer.Ground?.Earth; var dust = Dust(c); double fx = focus.X + c.OriginX, fz = focus.Z + c.OriginZ;
        for (var i = 0; i < n && left > 0; i++)
        {
            ref readonly var v = ref _lowCraft[i]; if (!Flight.AirPart.EngineRuns(v)) continue; double dx = v.ToX - fx, dz = v.ToZ - fz; if (dx * dx + dz * dz > seen) continue;
            var high = MathF.Max(0, v.ToY - c.Sim.Ground(v.ToX, v.ToZ)); var force = 1 - high / look.WindLow; if (force <= 0) continue; float wet = 0, water = 0; if (earth is not null) { earth.Land.Sample(v.ToX, v.ToZ, out var land); wet = land.Wet; water = land.Water; }
            var spray = water > 0.25f; var much = force * force * (spray ? 0.8f : 1 - 0.8f * Math.Clamp(wet, 0, 1)) * 5 * span; var puffs = Math.Min(left, (int)much + (_d.Range(0, 1) < much - MathF.Floor(much) ? 1 : 0)); left -= puffs;
            for (var p = 0; p < puffs; p++)
            {
                var (s, k) = MathF.SinCos(_d.Range(0, MathF.Tau)); var r = _d.Range(2.5f, 6f) + high * 0.2f;
                _particles.Small(2, c.Place(v.ToX + s * r, v.ToZ + k * r, 0.15f), Vector3.Normalize(new Vector3(s, 0.22f, k)), (1.2f + 1.6f * force) * _d.Range(0.8f, 1.25f), spray ? 1.1f : 2.2f, 0,
                    (spray ? new Vector3(0.78f, 0.80f, 0.82f) : dust * 1.1f) * _d.Range(0.85f, 1.15f), c.TickTime + _d.Range(0, 0.05f), ref _d);
            }
        }
    }
}
