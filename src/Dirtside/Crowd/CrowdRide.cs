using System.Numerics;

namespace Dirtside.Crowd;

/// <summary>
/// v0.1.2 (vehiclelook, plan B12 2.8): how a vehicle's body rides its running gear in the picture. The rules move it, turn it and say its wheels' angle and slip
/// (BodyView.Steer, Slip); this only draws it. Each wheel (a truck) or each road wheel of each track (a tank) asks the ground under it and sits on its own spring
/// and damper; the hull is the plane the springs hold it on: it heaves, pitches and rolls, squats when it pulls away and dives when it brakes (pitchPerAccel), leans
/// out of a bend (rollPerSide) and is jolted when a wheel drops off a lip or hits one. The wheels stay on the ground within their travel: that is how far each is
/// drawn up or down from where it sits on the model. Spin and track run come from the distance each side has gone. Pure arithmetic: nothing is allocated.
/// </summary>
public static class RideMaths
{
    /// <summary>The most spring points one vehicle has (the Construction Vehicle: seven rollers a side).</summary>
    public const int Most = 16;

    /// <summary>A hull on its springs: its height at the origin (world m), nose-up pitch and right-side-up roll (radians: the hull's plane rises by Pitch a metre forward and
    /// Roll a metre to its right), and their speeds.</summary>
    public struct Hull { public float H, Pitch, Roll, VH, VPitch, VRoll; public bool Started; }

    /// <summary>The sidecar's "springs": travel (m), frequency (Hz), damping (share of critical), nose-up per m/s2 of pull (radians), lean per m/s2 sideways (radians), the
    /// jolt (m/s) a sudden step under a wheel gives.</summary>
    public readonly record struct Spec(float Travel, float Hz, float Damping, float PitchPerAccel, float RollPerSide, float Jolt)
    {
        /// <summary>Used when a sidecar gives none (said once in the log).</summary>
        public static readonly Spec Plain = new(0.15f, 1.6f, 0.55f, 0.018f, 0.015f, 0.06f);
    }

    private const float Gravity = 8.83f, StepAt = 0.12f, MostTilt = 0.45f;

    /// <summary>The plane that best fits the ground under the points (least squares): its height at the origin and its rise a metre forward and a metre to the right.
    /// Fewer than three points or a line of them: level at their mean. Never NaN when the heights are numbers.</summary>
    public static (float H, float Pitch, float Roll) Fit(ReadOnlySpan<Vector2> at, ReadOnlySpan<float> ground)
    {
        var n = Math.Min(at.Length, ground.Length); if (n == 0) return (0, 0, 0);
        double sx = 0, sz = 0, sg = 0, sxx = 0, szz = 0, sxz = 0, sxg = 0, szg = 0;
        for (var j = 0; j < n; j++) { double x = at[j].X, z = at[j].Y, g = ground[j]; sx += x; sz += z; sg += g; sxx += x * x; szz += z * z; sxz += x * z; sxg += x * g; szg += z * g; }
        double mx = sx / n, mz = sz / n, mg = sg / n, cxx = sxx / n - mx * mx, czz = szz / n - mz * mz, cxz = sxz / n - mx * mz, cxg = sxg / n - mx * mg, czg = szg / n - mz * mg;
        var det = cxx * czz - cxz * cxz; double p = 0, r = 0;
        if (det > 1e-6) { p = (cxg * czz - czg * cxz) / det; r = (czg * cxx - cxg * cxz) / det; } else if (cxx > 1e-6) p = cxg / cxx; else if (czz > 1e-6) r = czg / czz;
        p = Math.Clamp(p, -MostTilt * 2, MostTilt * 2); r = Math.Clamp(r, -MostTilt * 2, MostTilt * 2);
        var h = mg - p * mx - r * mz; return double.IsFinite(h) ? ((float)h, (float)p, (float)r) : ((float)mg, 0, 0);
    }

    /// <summary>One tick of the hull on its springs. <paramref name="at"/>: the spring points (x forward, z right, hull frame, m); <paramref name="ground"/>: the ground under
    /// each now and <paramref name="before"/> a tick ago (world heights); <paramref name="ahead"/> and <paramref name="right"/>: the body's acceleration along its nose and to
    /// its right (m/s2). Writes how far each wheel is drawn up (+) or down from its place on the model, within the travel, into <paramref name="lift"/>.</summary>
    public static void Step(ref Hull h, in Spec spec, ReadOnlySpan<Vector2> at, ReadOnlySpan<float> ground, ReadOnlySpan<float> before, float ahead, float right, float dt, Span<float> lift)
    {
        var n = Math.Min(Math.Min(at.Length, ground.Length), Math.Min(before.Length, Math.Min(lift.Length, Most))); if (n == 0) return;
        for (var j = 0; j < n; j++) if (!float.IsFinite(ground[j])) { lift[..n].Clear(); return; } // nothing sane to stand on: keep the last pose
        if (!h.Started || !float.IsFinite(h.H + h.Pitch + h.Roll + h.VH + h.VPitch + h.VRoll)) { var (fh, fp, fr) = Fit(at[..n], ground[..n]); h = new Hull { H = fh, Pitch = Math.Clamp(fp, -MostTilt, MostTilt), Roll = Math.Clamp(fr, -MostTilt, MostTilt), Started = true }; }
        var travel = Math.Clamp(Num(spec.Travel, 0.15f), 0.01f, 1); var w = MathF.Tau * Math.Clamp(Num(spec.Hz, 1.6f), 0.2f, 8); var zeta = Math.Clamp(Num(spec.Damping, 0.5f), 0, 2);
        var sag = MathF.Min(travel, Gravity / (w * w)); dt = Math.Clamp(Num(dt, 0), 0, 0.25f);
        float mx2 = 0, mz2 = 0; for (var j = 0; j < n; j++) { mx2 += at[j].X * at[j].X; mz2 += at[j].Y * at[j].Y; } mx2 = MathF.Max(0.25f, mx2 / n); mz2 = MathF.Max(0.25f, mz2 / n);
        // A step under a wheel (a lip, a crater's edge, a trench's): a jolt at that wheel.
        var jolt = Math.Clamp(Num(spec.Jolt, 0), 0, 2);
        for (var j = 0; j < n; j++)
        {
            var d = ground[j] - before[j]; if (!float.IsFinite(d) || MathF.Abs(d) < StepAt) continue;
            var kick = MathF.Sign(d) * jolt / n; h.VH += kick; h.VPitch += kick * at[j].X / mx2; h.VRoll += kick * at[j].Y / mz2;
        }
        // Where the springs would hold it: on the ground, plus squat or dive from the pull and lean out of the bend.
        var pitchA = Math.Clamp(Num(spec.PitchPerAccel, 0) * Num(ahead, 0), -0.15f, 0.15f); var rollA = Math.Clamp(Num(spec.RollPerSide, 0) * Num(right, 0), -0.12f, 0.12f);
        const int Sub = 4; var s = dt / Sub;
        for (var k = 0; k < Sub; k++)
        {
            float fh = 0, fp = 0, fr = 0;
            for (var j = 0; j < n; j++)
            {
                float x = at[j].X, z = at[j].Y, y = h.H + h.Pitch * x + h.Roll * z, v = h.VH + h.VPitch * x + h.VRoll * z, want = ground[j] + pitchA * x + rollA * z;
                var f = w * w * MathF.Max(want - y, -sag) - 2 * zeta * w * v; // a wheel off the ground holds nothing up: its corner sags under its own share
                var deep = ground[j] - travel - y; if (deep > 0) f += w * w * 20 * deep - (v < 0 ? 4 * w * v : 0); // on its bump stop
                fh += f; fp += f * x; fr += f * z;
            }
            h.VH += fh / n * s; h.VPitch += fp / (n * mx2) * s; h.VRoll += fr / (n * mz2) * s;
            h.H += h.VH * s; h.Pitch += h.VPitch * s; h.Roll += h.VRoll * s;
        }
        if (MathF.Abs(h.Pitch) > MostTilt) { h.Pitch = Math.Clamp(h.Pitch, -MostTilt, MostTilt); h.VPitch = 0; }
        if (MathF.Abs(h.Roll) > MostTilt) { h.Roll = Math.Clamp(h.Roll, -MostTilt, MostTilt); h.VRoll = 0; }
        h.VH = Math.Clamp(h.VH, -20, 20); h.VPitch = Math.Clamp(h.VPitch, -10, 10); h.VRoll = Math.Clamp(h.VRoll, -10, 10);
        for (var j = 0; j < n; j++) lift[j] = Math.Clamp(ground[j] - (h.H + h.Pitch * at[j].X + h.Roll * at[j].Y), -travel, travel);
    }

    /// <summary>The hull's up (world) for its pitch and roll when it faces <paramref name="yaw"/> (the rules' yaw: 0 is +Z, growing towards +X; models face +X, Z their right).</summary>
    public static Vector3 Up(float pitch, float roll, float yaw)
    {
        var (s, c) = MathF.SinCos(Num(yaw, 0)); var ahead = new Vector3(s, 0, c); var right = new Vector3(-c, 0, s);
        var up = Vector3.UnitY - ahead * Math.Clamp(Num(pitch, 0), -1, 1) - right * Math.Clamp(Num(roll, 0), -1, 1); return Vector3.Normalize(up);
    }

    /// <summary>How fast each side runs (m/s): tracks from the rules' difference of their speeds (BodyView.Steer: the right's less the left's), wheels from the turn
    /// (the outer side runs further); both faster than the ground by the slip (spinning in mud), and still turning when stuck.</summary>
    public static (float Left, float Right) Sides(float speed, float yawRate, float halfTrack, bool tracked, float steer, float slip)
    {
        speed = Num(speed, 0); slip = Math.Clamp(Num(slip, 0), 0, 3);
        float l, r; if (tracked) { var d = Math.Clamp(Num(steer, 0), -50, 50); l = speed - d / 2; r = speed + d / 2; } else { var t = Num(yawRate, 0) * MathF.Max(0, Num(halfTrack, 1)); l = speed - t; r = speed + t; }
        var spin = slip * 1.5f * (speed < -0.05f ? -1 : 1); return (l * (1 + slip) + spin, r * (1 + slip) + spin);
    }

    /// <summary>A turning thing's angle (or a track's run, in links) moved on by <paramref name="by"/>: the two ends of the tick, kept near zero without a jump between them.</summary>
    public static void Turn(ref float was, ref float now, float by, float whole)
    {
        was = now; now += float.IsFinite(by) ? Math.Clamp(by, -whole * 64, whole * 64) : 0;
        if (!float.IsFinite(now) || !float.IsFinite(was)) { was = now = 0; return; }
        if (MathF.Abs(was) > whole * 8) { var off = MathF.Round(was / whole) * whole; was -= off; now -= off; }
    }

    private static float Num(float v, float or) => float.IsFinite(v) ? v : or;
}
