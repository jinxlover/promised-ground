using System.Numerics;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Effects;

// v0.3.10 (v0310-picture, issue 89): what our aircraft's fans and engines blow up from the ground when they are low: dust where it is dry, spray over water, next to nothing off mud.
public sealed partial class EffectsPart
{
    private readonly CraftView[] _lowCraft = new CraftView[64];

    /// <summary>Once a tick: each aircraft lower than look.craft windLow metres over the ground, its fans turning, near the middle of the view, blows a ring outward from under itself: stronger the lower it is.
    /// One budget for them all (windPuffs a tick). Puffs only, as the vehicles' dust is; nothing is made.</summary>
    private void CraftWind(LiveContext c, IWar? war)
    {
        if (war is null) return; var look = ((c.Sim as IChanging)?.Data.Look ?? BattleData.GameLook).Craft; var span = Math.Clamp(c.Span, 1, 64); var left = look.WindPuffs * span; if (left <= 0 || look.WindLow <= 0) return;
        var n = war.CopyCraft(_lowCraft); var seen = look.WindSeen * look.WindSeen; var focus = _c.Camera.Focus; var earth = c.Renderer.Ground?.Earth; var dust = Dust(c); double fx = focus.X + c.OriginX, fz = focus.Z + c.OriginZ;
        for (var i = 0; i < n && left > 0; i++)
        {
            ref readonly var v = ref _lowCraft[i]; if (v.Doing == CraftDoing.Parked) continue; double dx = v.ToX - fx, dz = v.ToZ - fz; if (dx * dx + dz * dz > seen) continue;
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
