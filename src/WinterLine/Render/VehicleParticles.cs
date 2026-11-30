using System.Numerics;
using WinterLine.Scene;

namespace WinterLine.Render;

/// <summary>
/// A vehicle's smoke and snow through the particle system (task 5), as a pure function of time: puffs are released
/// on a fixed clock (release k at k * interval), each placed from the vehicle's state at its own release time, so any
/// capture repeats exactly. Exhaust: grey puffs from each exhaust, thicker while speeding up, rising and drifting.
/// Snow: white spray thrown up and back behind each track (or rear wheel) while moving, falling back. Gun: a flash
/// and a puff of grey smoke at the muzzle for every round.
/// </summary>
public sealed class VehicleParticles(VehicleUnit unit, Func<float, float, float> height) : IParticleSource
{
    public const float ExhaustEvery = 0.07f, ExhaustLife = 2.4f, SprayEvery = 0.035f, SprayLife = 1.1f, SmokeLife = 2.2f;
    private static readonly Vector3 Wind = new(0.35f, 0f, 0.15f);
    private readonly Dictionary<float, (Vector3 Muzzle, Vector3 Barrel)> _muzzles = [];
    private readonly Vector3[] _sprayPoints = SprayPoints(unit.Rig.Spec);

    /// <summary>Where snow leaves the running gear (model frame): behind each track, or behind each rear wheel.</summary>
    private static Vector3[] SprayPoints(VehicleSpec spec)
    {
        var rear = spec.Contacts.Min(c => c.X);
        return spec.Contacts.Where(c => c.X < rear + 0.3f).GroupBy(c => MathF.Sign(c.Z))
            .Select(g => new Vector3(rear - 0.5f, 0.25f, g.Average(c => c.Z))).ToArray();
    }

    private static float Hash(int k, int salt)
    {
        var h = (uint)(k * 73856093) ^ (uint)(salt * 19349663);
        h ^= h >> 13;
        h *= 0x5bd1e995;
        h ^= h >> 15;
        return (h & 0xffffff) / (float)0x1000000;
    }

    public void Emit(float time, List<ParticlePass.DebrisGpu> into)
    {
        var script = unit.Script;
        var spec = unit.Rig.Spec;

        // Exhaust.
        if (spec.Exhausts.Length > 0)
        {
            for (var k = (int)MathF.Floor((time - ExhaustLife) / ExhaustEvery) + 1; k <= (int)MathF.Floor(time / ExhaustEvery); k++)
            {
                var release = k * ExhaustEvery;
                var age = time - release;
                var (p, yaw, speed, accel) = TankDrive.Motion(script, release);
                var strength = 0.32f + 0.05f * speed + 0.35f * MathF.Max(accel, 0f);
                var rotation = Matrix4x4.CreateRotationY(yaw);
                var ground = height(p.X, p.Y);
                foreach (var exhaust in spec.Exhausts)
                {
                    var start = Vector3.Transform(exhaust, rotation) + new Vector3(p.X, ground, p.Y);
                    var dir = Vector3.TransformNormal(spec.ExhaustDirection, rotation);
                    var jitter = new Vector3(Hash(k, 1) - 0.5f, Hash(k, 2) - 0.5f, Hash(k, 3) - 0.5f) * 0.5f;
                    var forward = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
                    var v0 = dir * 1.6f + jitter + forward * speed * 0.6f;
                    const float drag = 2.2f;
                    var at = start + v0 * ((1f - MathF.Exp(-drag * age)) / drag) + (new Vector3(0f, 0.45f, 0f) + Wind) * age;
                    Add(into, at, age, ExhaustLife, 0.32f + 0.08f * Hash(k, 4), Hash(k, 5),
                        new Vector3(0.075f, 0.072f, 0.07f), MathF.Min(strength, 0.75f));
                }
            }
        }

        // Snow spray behind the tracks / wheels while moving.
        for (var k = (int)MathF.Floor((time - SprayLife) / SprayEvery) + 1; k <= (int)MathF.Floor(time / SprayEvery); k++)
        {
            var release = k * SprayEvery;
            var age = time - release;
            var (p, yaw, speed, _) = TankDrive.Motion(script, release);
            if (speed < 0.3f)
                continue;
            var rotation = Matrix4x4.CreateRotationY(yaw);
            var forward = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
            for (var side = 0; side < _sprayPoints.Length; side++)
            {
                var salt = side * 31;
                var start = Vector3.Transform(_sprayPoints[side], rotation) + new Vector3(p.X, height(p.X, p.Y), p.Y);
                var lateral = Vector3.Transform(new Vector3(0f, 0f, MathF.Sign(_sprayPoints[side].Z)), rotation);
                var v0 = -forward * (0.6f + 0.5f * speed * Hash(k, salt + 1)) + new Vector3(0f, 1.2f + 1.4f * Hash(k, salt + 2), 0f)
                         + lateral * (Hash(k, salt + 3) - 0.3f) * 0.9f + forward * speed * 0.8f;
                const float drag = 2.6f;
                var g = new Vector3(0f, -Scene.Emitters.Gravity, 0f) / drag;
                var at = start + g * age + (v0 - g) * ((1f - MathF.Exp(-drag * age)) / drag);
                var floor = height(at.X, at.Z) + 0.05f;
                at.Y = MathF.Max(at.Y, floor);
                Add(into, at, age, SprayLife, 0.2f + 0.12f * Hash(k, salt + 4), Hash(k, salt + 5),
                    new Vector3(0.82f, 0.83f, 0.85f), Math.Clamp(speed / 3f, 0f, 1f) * 0.55f);
            }
        }

        // Gun: flash and smoke for every round.
        foreach (var shot in script.Shots ?? [])
        {
            var age = time - shot;
            if (age < 0f || age > SmokeLife)
                continue;
            if (!_muzzles.TryGetValue(shot, out var gun))
            {
                // Where the muzzle was and which way the barrel pointed when the round left (once per round).
                var gunWorld = unit.Rig.JointWorld(TankDrive.At(script, shot, height), spec.Gun);
                _muzzles[shot] = gun = (Vector3.Transform(spec.Muzzle, gunWorld),
                    Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitX, gunWorld)));
            }
            var (muzzle, barrel) = gun;
            var k = (int)(shot * 1000f);
            if (age < 0.07f)
                AddFlash(into, muzzle + barrel * 0.25f, barrel, age);
            for (var i = 0; i < 3; i++)
            {
                var v0 = barrel * (5f + 3f * i) + new Vector3(Hash(k, i) - 0.5f, Hash(k, i + 7) * 0.5f, Hash(k, i + 13) - 0.5f);
                const float drag = 3.5f;
                var at = muzzle + v0 * ((1f - MathF.Exp(-drag * age)) / drag) + (new Vector3(0f, 0.3f, 0f) + Wind) * age;
                Add(into, at, age, SmokeLife, 0.28f + 0.1f * i, Hash(k, i + 21), new Vector3(0.36f, 0.355f, 0.35f), 0.75f);
            }
        }
    }

    private static void Add(List<ParticlePass.DebrisGpu> into, Vector3 at, float age, float life, float size, float tint, Vector3 colour, float alpha)
    {
        var p = new Particle(ParticleKind.SnowPuff, at, Vector3.Zero, 0f, 0f, life, size, 0f, tint * MathF.Tau, tint,
            float.PositiveInfinity, at);
        var g = ParticlePass.Appearance(p, age, 1f, at, at, Scene.Emitters.Widths(p, age));
        g.Colour = new Vector4(colour, g.Colour.W / 0.4f * alpha * 0.4f);
        into.Add(g);
    }

    private static void AddFlash(List<ParticlePass.DebrisGpu> into, Vector3 at, Vector3 dir, float age)
    {
        var p = new Particle(ParticleKind.Flame, at, Vector3.Zero, 0f, 0f, 0.07f, 0.55f, 0f, 0f, 0.5f, float.PositiveInfinity, at);
        var g = ParticlePass.Appearance(p, age, 1f, at + dir * 0.35f, at - dir * 0.1f, (0.55f, 0.25f));
        into.Add(g);
    }
}
