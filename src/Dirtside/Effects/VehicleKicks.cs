using System.Numerics;
using Dirtside.Crowd;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Effects;

/// <summary>
/// v0.1.2 (vehiclelook, plan B12 2.8): what our vehicles throw up, live (the idea of the look test's VehicleParticles, made from the war): from behind each side's last wheel or
/// track end, dust on dry ground by speed, clods of mud on soft ground by speed and slip, a red or purple splash through blood and bug juice (mud at gore Off), white spray through
/// water; and from each exhaust, smoke that thickens when it pulls hard. One shared budget a tick for every vehicle (planet.json look "kicks" most): the nearest to the camera come
/// first as the crowd lists them, and the effects' list drops its oldest puffs first. The crowd says each vehicle's place, speed, slip and pull (CrowdPart.Kicks); this asks the
/// ground and the liquid under it. Picture only; nothing is allocated.
/// </summary>
public static class VehicleKicks
{
    private static readonly BattleData.KicksLook Plain = new();
    private static readonly Vector3 Spray = new(0.78f, 0.80f, 0.82f), Smoke = new(0.085f, 0.082f, 0.078f);

    /// <summary>Once a tick, after the crowd's tick. Returns how many puffs it started.</summary>
    public static int Emit(LiveContext c, FxParticles particles, ref Dice d)
    {
        if (CrowdPart.Current is not { } crowd) return 0; var kicks = crowd.Kicks; var charges = crowd.ChargeKicks; if (kicks.Length == 0 && charges.Length == 0) return 0;
        var look = BattleData.GameLook.Kicks ?? Plain; var span = Math.Clamp(c.Span, 1, 64); var budget = Math.Max(0, look.Most) * span; if (budget == 0) return 0; // v0.3.3 (v033-perf 4a): a 2x/4x batch's worth
        var earth = c.Renderer.Ground?.Earth; var gore = Gore.GorePart.Level; var near = MathF.Max(0, look.Near); double fx = c.Camera.Focus.X + c.OriginX, fz = c.Camera.Focus.Z + c.OriginZ;
        var dust = FxParticles.LookDust(); var mud = dust * 0.45f; var blood = Colour(BattleData.GameLook.Blood, new Vector3(0.25f, 0.02f, 0.02f)); var juice = Colour(BattleData.GameLook.Juice, new Vector3(0.2f, 0.05f, 0.25f));
        var started = 0;
        // v0.3.1 (v031-melee, plan 07 D.4): a big bug digs in for a charge (a puff at its feet), skids round (dirt off its slewing feet), stumbles into something (a burst).
        foreach (ref readonly var g in charges)
        {
            if (budget <= 0) break; double dx = g.X - fx, dz = g.Z - fz; if (dx * dx + dz * dz > near * near || !float.IsFinite(g.Yaw)) continue; var (sn, cs) = MathF.SinCos(g.Yaw);
            var n = Count(g.What == 1 ? look.Mud * (0.3f + g.Speed * 0.25f) * span : 10 + g.Radius * 3, ref d, budget); budget -= n; started += n;
            for (var i = 0; i < n; i++)
            {
                var a = d.Range(0, MathF.Tau); var r = g.Radius * d.Range(0.4f, 0.95f); double x = g.X + MathF.Sin(a) * r, z = g.Z + MathF.Cos(a) * r;
                var up = g.What == 1 ? new Vector3(-sn * 0.6f + MathF.Sin(a) * 0.5f, 0.9f, -cs * 0.6f + MathF.Cos(a) * 0.5f) : new Vector3(MathF.Sin(a) * 0.7f, 0.5f, MathF.Cos(a) * 0.7f);
                particles.Small(2, c.Place(x, z, 0.1f), Vector3.Normalize(up), (g.What == 1 ? 0.45f : 1.0f + g.Radius * 0.15f) * d.Range(0.8f, 1.2f), g.What == 1 ? 0.9f : look.Life, 0, (g.What == 1 ? mud : dust * 1.1f) * d.Range(0.85f, 1.15f), c.TickTime + d.Range(0, 0.05f), ref d);
            }
        }
        foreach (ref readonly var k in kicks)
        {
            if (budget <= 0) break; double dx = k.X - fx, dz = k.Z - fz; if (dx * dx + dz * dz > near * near || !float.IsFinite(k.Speed + k.Y)) continue;
            var kind = crowd.KindAt(k.Kind); if (kind.RidePoints.Length == 0) continue;
            var (sn, cs) = MathF.SinCos(k.Yaw); Vector2 ahead = new(sn, cs), right = new(-cs, sn); var speed = MathF.Abs(k.Speed); var slip = Math.Clamp(k.Slip, 0, 2);
            var back = float.MaxValue; foreach (var p in kind.RidePoints) back = MathF.Min(back, p.X); back -= kind.Tracked ? 0.4f : kind.WheelRadius * 0.7f;
            var way = k.Speed >= 0 ? -1f : 1f; // it flies off the back going forward, off the front backing
            if (k.Speed < 0) { var front = float.MinValue; foreach (var p in kind.RidePoints) front = MathF.Max(front, p.X); back = front + (kind.Tracked ? 0.4f : kind.WheelRadius * 0.7f); }
            if (speed > 0.4f || slip > 0.05f)
                foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
                {
                    double x = k.X + ahead.X * back + right.X * side * kind.HalfTrack, z = k.Z + ahead.Y * back + right.Y * side * kind.HalfTrack;
                    float wet = 0, water = 0, deep = 0, share = 0;
                    if (earth is not null) { earth.Land.Sample(x, z, out var land); wet = land.Wet; water = land.Water; deep = earth.Liquid.Depth((float)x, (float)z); share = Math.Clamp(earth.Liquid.JuiceShare((float)x, (float)z), 0, 1); }
                    var dir = new Vector3(ahead.X * way, 0.9f, ahead.Y * way); var place = c.Place(x, z, 0.12f);
                    float amount, size, life, rise; Vector3 tint;
                    if (deep > 0.03f) { amount = look.Splash * (speed * 0.35f + slip); tint = gore > 0 ? Vector3.Lerp(blood, juice, share) : mud; size = 0.45f; life = 0.8f; rise = 1.4f; }
                    else if (water > 0.25f) { amount = look.Spray * speed * 0.35f; tint = Spray; size = 0.8f + speed * 0.05f; life = 1.0f; rise = 1.2f; }
                    else if (wet > 0.35f || slip > 0.15f) { amount = look.Mud * (speed * 0.18f + slip * 2.5f); tint = mud; size = 0.4f; life = 0.9f; rise = 1.6f; }
                    else { amount = look.Dust * speed * 0.14f; tint = dust * 1.15f; size = 1.1f + speed * 0.12f; life = look.Life; rise = 0.5f; }
                    var n = Count(amount * span, ref d, budget); budget -= n; started += n;
                    for (var i = 0; i < n; i++)
                        particles.Small(2, place + new Vector3(d.Range(-0.3f, 0.3f), d.Range(0, 0.2f), d.Range(-0.3f, 0.3f)), Vector3.Normalize(dir with { Y = rise } + new Vector3(d.Range(-0.4f, 0.4f), d.Range(-0.2f, 0.3f), d.Range(-0.4f, 0.4f))),
                            size * d.Range(0.8f, 1.2f), life, 0, tint * d.Range(0.85f, 1.15f), c.TickTime + d.Range(0, 0.05f), ref d);
                }
            // v0.3.1 (v031-melee, plan 07 A.8 picture): shoved sideways by a charge, its low side ploughs earth up ahead of the slide; coming down on its side or roof, a dust burst along it.
            if (MathF.Abs(k.Across) > 0.4f && budget > 0)
            {
                var sideOf = MathF.Sign(k.Across); var n = Count(look.Mud * MathF.Abs(k.Across) * 0.6f * span, ref d, budget); budget -= n; started += n;
                for (var i = 0; i < n; i++)
                {
                    var along = d.Range(-0.45f, 0.45f) * MathF.Max(2, kind.HalfTrack * 4); double x = k.X + ahead.X * along + right.X * sideOf * kind.HalfTrack * 1.1f, z = k.Z + ahead.Y * along + right.Y * sideOf * kind.HalfTrack * 1.1f;
                    particles.Small(2, c.Place(x, z, 0.1f), Vector3.Normalize(new Vector3(right.X * sideOf, 1.1f, right.Y * sideOf) + new Vector3(d.Range(-0.3f, 0.3f), 0, d.Range(-0.3f, 0.3f))), 0.5f * d.Range(0.8f, 1.2f), 0.9f, 0, mud * d.Range(0.85f, 1.15f), c.TickTime + d.Range(0, 0.05f), ref d);
                }
            }
            if (k.Landed && budget > 0)
            {
                var sideOf = MathF.Sign(k.Tip == 0 ? 1 : k.Tip); var n = Math.Min(budget, 24); budget -= n; started += n;
                for (var i = 0; i < n; i++)
                {
                    var along = d.Range(-0.5f, 0.5f) * MathF.Max(3, kind.HalfTrack * 5); var outward = d.Range(0.5f, 3.2f); double x = k.X + ahead.X * along + right.X * sideOf * outward, z = k.Z + ahead.Y * along + right.Y * sideOf * outward;
                    particles.Small(2, c.Place(x, z, 0.15f), Vector3.Normalize(new Vector3(d.Range(-0.6f, 0.6f), 0.7f, d.Range(-0.6f, 0.6f))), 1.4f * d.Range(0.8f, 1.3f), look.Life * 1.3f, 0, dust * 1.1f * d.Range(0.85f, 1.15f), c.TickTime + d.Range(0, 0.1f), ref d);
                }
            }
            if (kind.Exhausts.Length == 0 || look.Exhaust <= 0 || budget <= 0) continue;
            var turn = CrowdPart.HullTurn(k.Up, k.Yaw); var hull = new Vector3((float)(k.X - c.OriginX), k.Y, (float)(k.Z - c.OriginZ)); var out_ = Vector3.Transform(kind.ExhaustDir, turn);
            foreach (var pipe in kind.Exhausts)
            {
                var n = Count(look.Exhaust * (0.1f + 0.9f * Math.Clamp(k.Load, 0, 1)) * 0.6f * span, ref d, budget); budget -= n; started += n;
                for (var i = 0; i < n; i++)
                    particles.Small(2, hull + Vector3.Transform(pipe, turn), Vector3.Normalize(out_ + new Vector3(d.Range(-0.2f, 0.2f), 0.8f, d.Range(-0.2f, 0.2f))), (0.6f + 0.8f * k.Load) * d.Range(0.8f, 1.2f), 2.2f, 0,
                        Smoke * (1 - 0.35f * k.Load) * d.Range(0.9f, 1.1f), c.TickTime + d.Range(0, 0.05f), ref d);
            }
        }
        return started;
    }

    /// <summary>A share of a puff becomes one by chance, so a slow vehicle still throws one now and then; never more than the budget left.</summary>
    public static int Count(float amount, ref Dice d, int left)
    {
        if (!(amount > 0) || left <= 0) return 0; var n = (int)MathF.Min(amount, 64); if (d.Unit() < amount - MathF.Floor(amount)) n++; return Math.Min(n, left);
    }

    private static Vector3 Colour(float[]? c, Vector3 or) => c is { Length: >= 3 } && float.IsFinite(c[0] + c[1] + c[2]) ? new Vector3(c[0], c[1], c[2]) : or;
}
