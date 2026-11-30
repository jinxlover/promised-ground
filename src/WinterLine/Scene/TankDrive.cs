using System.Numerics;
using System.Runtime.CompilerServices;

namespace WinterLine.Scene;

/// <summary>
/// One drive: from <paramref name="Start"/> (scene seconds) along <paramref name="Path"/> (ground points, smoothed),
/// speeding up at <paramref name="Accel"/> to <paramref name="Speed"/> (m/s) and braking to a stop at its end.
/// </summary>
public sealed record TankMove(float Start, Vector2[] Path, float Speed, float Accel = 1.2f);

/// <summary>From <paramref name="Start"/>, the turret turns to <paramref name="Yaw"/> (radians from the hull's front,
/// + = left) and the gun to <paramref name="Pitch"/> (+ = up, clamped to the gun's limits) at
/// <paramref name="Rate"/> radians per second (traverse; elevation goes at 0.7 of it).</summary>
public sealed record TankAim(float Start, float Yaw, float Pitch, float Rate = 0.7f);

/// <summary>
/// A vehicle's script: its drives in time order (before the first it waits at that path's start, between them at
/// the last one's end), turret aims and shots (scene seconds of each round fired).
/// </summary>
public sealed record TankScript(VehicleSpec Spec, IReadOnlyList<TankMove> Moves, IReadOnlyList<TankAim>? Aims = null,
    IReadOnlyList<float>? Shots = null)
{
    /// <summary>The gun's weapon (<see cref="Weapons"/>) for the shots' flashes and tracers.</summary>
    public string Weapon { get; init; } = Weapons.Autocannon30.Id;
    /// <summary>Share of the full recoil travel and hull rock each round gives (a roof machine gun barely moves its
    /// vehicle; a coaxial machine gun moves neither gun nor hull: 0).</summary>
    public float Kick { get; init; } = 1f;
    /// <summary>The shots come from the coaxial machine gun beside the main gun (sidecar "coax"), not the main muzzle.</summary>
    public bool Coax { get; init; }
    /// <summary>Main gun rounds (scene seconds): full recoil and hull rock of a big gun (<see cref="TankDrive.MainGunKick"/>).
    /// Their flash and blast are timeline events of their own (EventKind.TankFire).</summary>
    public IReadOnlyList<float> MainGun { get; init; } = [];

    /// <summary>A vehicle that stays where it is, facing <paramref name="heading"/> (ground direction).</summary>
    public static TankScript Parked(VehicleSpec spec, Vector2 position, Vector2 heading) =>
        new(spec, [new TankMove(float.PositiveInfinity, [position, position + Vector2.Normalize(heading)], 1f)]);
}

/// <summary>
/// A vehicle at one time. <paramref name="Hull"/> is the hull's world matrix (rocking on its suspension included);
/// <see cref="Chassis"/> the running gear's (on the ground, no rock), which is the model matrix the vehicle is drawn
/// with. Turret yaw and gun pitch in radians, track (or wheel) offsets = metres each side has run, recoil = metres the
/// gun is pushed back.
/// </summary>
public sealed record TankState(Matrix4x4 Hull, float TurretYaw, float GunPitch, float TrackOffsetL, float TrackOffsetR, float Recoil)
{
    public Matrix4x4 Chassis { get; init; } = Hull;
    /// <summary>Front wheel steering angle (radians, + = left; wheeled vehicles).</summary>
    public float Steer { get; init; }
    /// <summary>Ground speed (m/s) and the world velocity of the vehicle.</summary>
    public float Speed { get; init; }
    public Vector3 Velocity { get; init; }
    /// <summary>Signed acceleration along the path (m/s²): + speeding up, - braking.</summary>
    public float Acceleration { get; init; }
    /// <summary>Part overrides: joint name to its matrix in the vehicle's model frame (opened doors, torn-off parts).</summary>
    public IReadOnlyDictionary<string, Matrix4x4>? Parts { get; init; }
}

/// <summary>
/// Vehicles driving their scripts as a pure function of time (the same script and time always give the same state):
/// along a smoothed path with a speed profile, hull pitched and rolled to the ground under its contacts, rocking on
/// its suspension when it speeds up, brakes or fires, the turret slewing at a fixed rate, each track (or each side's
/// wheels) running the distance its side covers, so the outer track runs further in a turn.
/// </summary>
public static class TankDrive
{
    /// <summary>Gun elevation limits (radians).</summary>
    public static readonly float GunMin = -8f * MathF.PI / 180f, GunMax = 20f * MathF.PI / 180f;
    /// <summary>Recoil travel of the gun (metres) and its timing.</summary>
    public const float RecoilTravel = 0.12f;
    /// <summary>A main gun round's recoil and rock as a share of <see cref="RecoilTravel"/> / the per-round rock (a 125 mm
    /// gun runs back about 0.3 m; the hull visibly rocks).</summary>
    public const float MainGunKick = 2.5f;
    /// <summary>The hull rocks about this point (model frame) on its suspension.</summary>
    public static readonly Vector3 RockPivot = new(0f, 0.9f, 0f);
    /// <summary>Hull pitch per m/s² of acceleration (radians) and the suspension's ringing.</summary>
    private const float PitchPerAccel = 0.9f * MathF.PI / 180f, ShotRock = 0.45f * MathF.PI / 180f;
    private const float RockHz = 1.3f, RockDamping = 0.35f;

    private sealed class DrivePath
    {
        public readonly Vector2[] Points;
        public readonly float[] Along;
        public readonly float[] Yaw; // unwrapped heading of each segment
        public float Length => Along[^1];

        public DrivePath(Vector2[] control)
        {
            var dense = control.Length > 2 ? Terrain.Resample(Terrain.CatmullRom(control, 0.25f), 0.1f) : Terrain.Resample(control, 0.1f);
            Points = dense.Length >= 2 ? dense : [control[0], control[0] + new Vector2(1e-3f, 0f)];
            Along = new float[Points.Length];
            for (var i = 1; i < Points.Length; i++)
                Along[i] = Along[i - 1] + Vector2.Distance(Points[i - 1], Points[i]);
            Yaw = new float[Points.Length - 1];
            for (var i = 0; i < Yaw.Length; i++)
            {
                var d = Points[i + 1] - Points[i];
                var y = d.LengthSquared() > 1e-12f ? Grounding.YawToward(d) : (i > 0 ? Yaw[i - 1] : 0f);
                if (i > 0)
                {
                    while (y - Yaw[i - 1] > MathF.PI) y -= MathF.Tau;
                    while (y - Yaw[i - 1] < -MathF.PI) y += MathF.Tau;
                }
                Yaw[i] = y;
            }
        }

        private int Segment(float s)
        {
            var i = Array.BinarySearch(Along, s);
            if (i < 0)
                i = ~i - 1;
            return Math.Clamp(i, 0, Yaw.Length - 1);
        }

        public Vector2 Point(float s)
        {
            s = Math.Clamp(s, 0f, Length);
            var i = Segment(s);
            var seg = Along[i + 1] - Along[i];
            return Vector2.Lerp(Points[i], Points[i + 1], seg > 0f ? (s - Along[i]) / seg : 0f);
        }

        /// <summary>Heading, blended between segment midpoints so it turns smoothly.</summary>
        public float YawAt(float s)
        {
            s = Math.Clamp(s, 0f, Length);
            var i = Segment(s);
            var mid = (Along[i] + Along[i + 1]) / 2f;
            var j = s < mid ? i - 1 : i + 1;
            if (j < 0 || j >= Yaw.Length)
                return Yaw[i];
            var otherMid = (Along[j] + Along[j + 1]) / 2f;
            var t = Math.Clamp((s - mid) / (otherMid - mid), 0f, 1f);
            return Yaw[i] + (Yaw[j] - Yaw[i]) * t;
        }
    }

    private sealed record Leg(TankMove Move, DrivePath Path, float Top, float Accel, float AccelTime, float Duration,
        float BaseL, float BaseR);

    private sealed record Plan(Leg[] Legs, float Gauge);

    private static readonly ConditionalWeakTable<TankScript, Plan> Plans = new();

    private static Plan PlanFor(TankScript script)
    {
        if (Plans.TryGetValue(script, out var plan))
            return plan;
        if (script.Moves.Count == 0)
            throw new ArgumentException("A vehicle script needs at least one move (or TankScript.Parked).");
        var gauge = script.Spec.Gauge;
        var legs = new List<Leg>();
        float baseL = 0f, baseR = 0f;
        foreach (var move in script.Moves)
        {
            var path = new DrivePath(move.Path);
            var a = MathF.Max(move.Accel, 0.05f);
            var v = MathF.Max(move.Speed, 0.05f);
            if (v * v / a > path.Length)
                v = MathF.Sqrt(path.Length * a);
            var tAcc = v / a;
            var duration = 2f * tAcc + (path.Length - v * tAcc) / MathF.Max(v, 1e-4f);
            legs.Add(new Leg(move, path, v, a, tAcc, duration, baseL, baseR));
            var turn = path.YawAt(path.Length) - path.YawAt(0f);
            baseL += path.Length - gauge / 2f * turn;
            baseR += path.Length + gauge / 2f * turn;
        }
        plan = new Plan(legs.ToArray(), gauge);
        Plans.AddOrUpdate(script, plan);
        return plan;
    }

    /// <summary>Distance along the leg, speed and acceleration at <paramref name="t"/> seconds into it.</summary>
    private static (float S, float V, float A) Profile(Leg leg, float t)
    {
        var a = leg.Accel;
        var v = leg.Top;
        var ta = leg.AccelTime;
        var T = leg.Duration;
        var L = leg.Path.Length;
        if (t <= 0f) return (0f, 0f, 0f);
        if (t < ta) return (0.5f * a * t * t, a * t, a);
        if (t < T - ta) return (0.5f * a * ta * ta + v * (t - ta), v, 0f);
        if (t < T) return (L - 0.5f * a * (T - t) * (T - t), a * (T - t), -a);
        return (L, 0f, 0f);
    }

    public static TankState At(TankScript script, float time, Terrain terrain) => At(script, time, terrain.Height);

    /// <summary>Where the vehicle is on the ground and which way it faces at <paramref name="time"/> (no terrain).</summary>
    public static (Vector2 Position, float Yaw) Ground(TankScript script, float time)
    {
        var (leg, s, _, _) = Locate(PlanFor(script), time);
        return (leg.Path.Point(s), leg.Path.YawAt(s));
    }

    /// <summary>Ground position, yaw, speed and acceleration at <paramref name="time"/> (no terrain; cheap, for effects).</summary>
    public static (Vector2 Position, float Yaw, float Speed, float Acceleration) Motion(TankScript script, float time)
    {
        var (leg, s, v, a) = Locate(PlanFor(script), time);
        return (leg.Path.Point(s), leg.Path.YawAt(s), v, a);
    }

    private static (Leg Leg, float S, float V, float A) Locate(Plan plan, float time)
    {
        var legs = plan.Legs;
        var k = legs.Length - 1;
        while (k > 0 && time < legs[k].Move.Start)
            k--;
        var leg = legs[k];
        if (time < leg.Move.Start)
            return (leg, 0f, 0f, 0f);
        var (s, v, a) = Profile(leg, time - leg.Move.Start);
        return (leg, s, v, a);
    }

    public static TankState At(TankScript script, float time, Func<float, float, float> height)
    {
        var plan = PlanFor(script);
        var spec = script.Spec;
        var (leg, s, speed, accel) = Locate(plan, time);
        var path = leg.Path;
        var position = path.Point(s);
        var yaw = path.YawAt(s);
        var turn = yaw - path.YawAt(0f);
        var offsetL = leg.BaseL + s - plan.Gauge / 2f * turn;
        var offsetR = leg.BaseR + s + plan.Gauge / 2f * turn;
        var chassis = Grounding.Place(height, position, yaw, spec.Contacts, followSlope: true, spec.Sink);

        // Turret and gun.
        var (turretYaw, gunPitch) = Aim(script.Aims, time);

        // Suspension: the hull squats and dives with acceleration (a damped spring's step response to each change of
        // acceleration), and rocks back from each round fired.
        var pitch = 0f;
        foreach (var l in plan.Legs)
        {
            var t0 = l.Move.Start;
            if (!float.IsFinite(t0) || time < t0)
                continue;
            pitch += l.Accel * (Step(time - t0) - Step(time - t0 - l.AccelTime) - Step(time - t0 - (l.Duration - l.AccelTime))
                + Step(time - t0 - l.Duration));
        }
        pitch *= PitchPerAccel;
        var recoil = 0f;
        var shotRock = 0f;
        foreach (var shot in script.Shots ?? [])
        {
            var age = time - shot;
            if (age < 0f || age > 3f)
                continue;
            recoil = MathF.Max(recoil, RecoilAt(age) * script.Kick);
            shotRock += Ring(age) * script.Kick;
        }
        foreach (var shot in script.MainGun)
        {
            var age = time - shot;
            if (age < 0f || age > 3f)
                continue;
            recoil = MathF.Max(recoil, RecoilAt(age) * MainGunKick);
            shotRock += Ring(age) * MainGunKick;
        }
        var gunAxis = Vector3.Cross(new Vector3(MathF.Cos(turretYaw), 0f, -MathF.Sin(turretYaw)), Vector3.UnitY);
        var rock = Vector3.UnitZ * pitch + gunAxis * (shotRock * ShotRock);
        var hull = chassis;
        if (rock.LengthSquared() > 1e-12f)
        {
            var rotation = Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(rock), rock.Length());
            hull = Matrix4x4.CreateTranslation(-RockPivot) * rotation * Matrix4x4.CreateTranslation(RockPivot) * chassis;
        }

        // Steering (wheeled): the front wheels follow the path's curvature over the wheelbase.
        var steer = 0f;
        if (spec.Wheelbase > 0f && speed > 0f)
        {
            var curvature = (path.YawAt(s + 0.5f) - path.YawAt(s - 0.5f)) / 1f;
            steer = Math.Clamp(MathF.Atan(spec.Wheelbase * curvature), -0.6f, 0.6f);
        }
        var heading = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
        return new TankState(hull, turretYaw, gunPitch, offsetL, offsetR, recoil)
        {
            Chassis = chassis, Steer = steer, Speed = speed, Velocity = heading * speed, Acceleration = accel,
        };
    }

    /// <summary>Scene time after which the vehicle no longer moves at all (drives ended, suspension settled, turret
    /// still, last round's rock gone).</summary>
    public static float StillAfter(TankScript script)
    {
        var plan = PlanFor(script);
        var end = float.NegativeInfinity;
        foreach (var leg in plan.Legs)
            if (float.IsFinite(leg.Move.Start))
                end = MathF.Max(end, leg.Move.Start + leg.Duration + 3f);
        foreach (var aim in script.Aims ?? [])
            end = MathF.Max(end, aim.Start + 6f);
        foreach (var shot in (script.Shots ?? []).Concat(script.MainGun))
            end = MathF.Max(end, shot + 3f);
        return end;
    }

    /// <summary>Recoil travel <paramref name="age"/> seconds after a round: back fast, forward again more slowly.</summary>
    public static float RecoilAt(float age) =>
        age < 0f ? 0f : age < 0.025f ? RecoilTravel * age / 0.025f : RecoilTravel * MathF.Exp(-(age - 0.025f) / 0.09f);

    private static float Omega => MathF.Tau * RockHz;

    /// <summary>Unit step response of the suspension (0 before, settles at 1 after a little overshoot).</summary>
    private static float Step(float t)
    {
        if (t <= 0f)
            return 0f;
        var z = RockDamping;
        var wd = Omega * MathF.Sqrt(1f - z * z);
        return 1f - MathF.Exp(-z * Omega * t) * (MathF.Cos(wd * t) + z / MathF.Sqrt(1f - z * z) * MathF.Sin(wd * t));
    }

    /// <summary>Impulse response (peak about 1): the rock from one round.</summary>
    private static float Ring(float t)
    {
        if (t <= 0f)
            return 0f;
        var z = RockDamping;
        var wd = Omega * MathF.Sqrt(1f - z * z);
        return MathF.Exp(-z * Omega * t) * MathF.Sin(wd * t) * 1.6f;
    }

    /// <summary>Turret yaw and gun pitch at <paramref name="time"/>: each aim slews from where the last left it.</summary>
    public static (float Yaw, float Pitch) Aim(IReadOnlyList<TankAim>? aims, float time)
    {
        float yaw = 0f, pitch = 0f;
        if (aims is null)
            return (yaw, pitch);
        for (var i = 0; i < aims.Count; i++)
        {
            var aim = aims[i];
            if (time < aim.Start)
                break;
            var targetPitch = Math.Clamp(aim.Pitch, GunMin, GunMax);
            var rate = MathF.Max(aim.Rate, 1e-3f);
            var duration = MathF.Max(MathF.Max(MathF.Abs(aim.Yaw - yaw) / rate, MathF.Abs(targetPitch - pitch) / (rate * 0.7f)), 1e-3f);
            var end = i + 1 < aims.Count ? MathF.Min(time, aims[i + 1].Start) : time;
            var t = Smooth((end - aim.Start) / duration);
            yaw += (aim.Yaw - yaw) * t;
            pitch += (targetPitch - pitch) * t;
        }
        return (yaw, Math.Clamp(pitch, GunMin, GunMax));
    }

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }
}
