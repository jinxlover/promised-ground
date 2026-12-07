using System.Numerics;
using Dirtside.Anim;

namespace Dirtside.Scene;

/// <summary>
/// Which rounds of a belt or magazine are tracers (task 8; research and sources in the task 8 report).
/// <paramref name="Every"/> &gt; 0: every Every-th round of the belt (4:1 = every fifth). <paramref name="FromBottom"/>:
/// positions counted from the bottom of each magazine (1 = the last round), loaded as an "almost empty" warning.
/// </summary>
public sealed record Loading(string Name, int Every, int[] FromBottom)
{
    /// <summary>Belt-fed machine guns: four ball to one tracer.</summary>
    public static readonly Loading FourToOne = new("4:1 belt", 5, []);
    /// <summary>Autocannon high-explosive tracer: a tracer element in every round.</summary>
    public static readonly Loading EveryRound = new("every round (HE-T)", 1, []);
    /// <summary>Riflemen: ball, with two tracers two and three rounds from the bottom of the magazine.</summary>
    public static readonly Loading Indicator = new("ball, 2 tracers near the bottom", 0, [2, 3]);
    /// <summary>Fire team leaders: 4:1 mixed in to mark targets, plus the same near-empty warning.</summary>
    public static readonly Loading Leader = new("leader 4:1 + near-empty", 5, [2, 3]);

    /// <summary>Whether round <paramref name="round"/> (0 = the first in the belt or the first magazine) is a tracer.</summary>
    public bool IsTracer(int round, int magazine)
    {
        if (Every > 0 && round % Every == Every - 1)
            return true;
        var fromBottom = magazine - round % magazine;
        return FromBottom.Contains(fromBottom);
    }
}

/// <param name="MuzzleSpeed">m/s.</param>
/// <param name="Magazine">Rounds per magazine or belt.</param>
/// <param name="TracerIgnition">Metres from the muzzle where the trace is first seen.</param>
/// <param name="TracerBurnOut">Metres at which the trace burns out.</param>
/// <param name="FlashLength">Muzzle flash length (m); <paramref name="Brake"/> adds the side jets of a muzzle brake.</param>
/// <param name="Light">Flash light (linear intensity, radius m).</param>
/// <param name="Laser">v0.1.2 (lasers W2): a laser: its bolts fly straight (no drop, no ricochet), every one is seen, a bar <paramref name="BoltLength"/> m long in its
/// colour by weapon (planet.json look.bolts.byWeapon), no smoke and no orange flash.</param>
public sealed record Weapon(string Id, string Kind, float CalibreMm, float MuzzleSpeed, int Magazine, float TracerIgnition,
    float TracerBurnOut, Vector3 TracerColour, float FlashLength, bool Brake, float Light, float LightRadius, float HitSize, bool Laser = false, float BoltLength = 0);

/// <summary>The small arms and guns of the scripted scene (no real names; public figures only).</summary>
public static class Weapons
{
    static readonly Vector3 Red = new(1f, 0.16f, 0.06f);
    /// <summary>v0.1.2 (lasers W2): a weapon's bolt colour, from planet.json look.bolts.byWeapon (0 rifle, 1 machine gun).</summary>
    static Vector3 Bolt(int weapon) => Effects.FxBolts.ColourOf(weapon, Sim.Battle.BattleData.GameLook.Bolts ?? new Sim.Battle.BattleData.BoltsLook());

    /// <summary>v0.1.2: both sides' rifles are laser rifles (blue bolts, 220 m/s, 2.5 m long).</summary>
    public static readonly Weapon RifleA = new("rifle_a", "rifle", 5.56f, 220f, 30, 0.35f, 400f, Bolt(0), 0.35f, false, 6f, 4f, 0.25f, Laser: true, BoltLength: 2.5f);
    /// <summary>v0.1.2: the defenders' laser rifle (the same blue: colour is by weapon, not by side).</summary>
    public static readonly Weapon RifleB = new("rifle_b", "rifle", 7.62f, 220f, 30, 0.35f, 400f, Bolt(0), 0.4f, false, 6f, 4f, 0.28f, Laser: true, BoltLength: 2.5f);
    /// <summary>The carrier's roof machine gun, v0.1.2 a laser machine gun (red bolts, 200 m/s, 4 m long).</summary>
    public static readonly Weapon Hmg127 = new("hmg_127", "hmg", 12.7f, 200f, 100, 0.35f, 500f, Bolt(1), 0.8f, false, 12f, 6f, 0.45f, Laser: true, BoltLength: 4f);
    /// <summary>A 30 mm autocannon firing HE-T (no vehicle in the look test carries one since the tank pass; kept for
    /// infantry fighting vehicles).</summary>
    public static readonly Weapon Autocannon30 = new("autocannon_30", "autocannon", 30f, 960f, 340, 10f, 4000f, Red, 1.2f, true, 26f, 9f, 0.9f);
    /// <summary>The tank's coaxial machine gun (7.62 x 54R class, beside the main gun): 250-round belts, 4:1 tracer,
    /// about 850 m/s; the trace burns to about 1000 m (estimate). See tank-realism-report.md.</summary>
    public static readonly Weapon Coax762 = new("coax_762", "mg", 7.62f, 200f, 250, 0.35f, 500f, Bolt(1), 0.5f, false, 9f, 5f, 0.32f, Laser: true, BoltLength: 4f); // v0.1.2: a laser machine gun

    public static readonly IReadOnlyList<Weapon> All = [RifleA, RifleB, Hmg127, Autocannon30, Coax762];

    public static Weapon Get(string id) => All.FirstOrDefault(w => w.Id == id)
        ?? throw new ArgumentException($"No weapon '{id}' (known: {string.Join(", ", All.Select(w => w.Id))}).", nameof(id));

    /// <summary>The loading a weapon's shooter uses.</summary>
    public static Loading LoadingOf(Weapon w, bool leader) => w.Laser ? Loading.EveryRound : w.Kind switch // v0.1.2: every bolt is seen
    {
        "hmg" or "mg" => Loading.FourToOne,
        "autocannon" => Loading.EveryRound,
        _ => leader ? Loading.Leader : Loading.Indicator,
    };
}

/// <summary>One leg of a round's flight: from <see cref="Start"/> at <see cref="StartAge"/> with
/// <see cref="Velocity"/>, under gravity (drag ignored over the second or so a round is followed).</summary>
public readonly record struct FlightLeg(float StartAge, Vector3 Start, Vector3 Velocity);

/// <summary>A round in flight: where it is at any age after the shot, where and when it strikes the ground (or ends).</summary>
public sealed record ShotFlight(TimelineEvent Event, Weapon Weapon, Vector3 Muzzle, Vector3 Direction, FlightLeg[] Legs, float EndAge, float StrikeAge)
{
    public float Time => Event.Time;
    public Vector3 PositionAt(float age)
    {
        age = Math.Clamp(age, 0f, EndAge);
        var leg = Legs[0];
        foreach (var l in Legs)
            if (age >= l.StartAge)
                leg = l;
        var a = age - leg.StartAge;
        return leg.Start + leg.Velocity * a + new Vector3(0f, Weapon.Laser ? 0f : -0.5f * Emitters.Gravity * a * a, 0f); // v0.1.2: a bolt flies straight
    }

    /// <summary>Where the round strikes (or where it is no longer followed).</summary>
    public Vector3 End => PositionAt(EndAge);
    /// <summary>Whether it strikes the ground (at <see cref="StrikeAge"/>, where it may ricochet on).</summary>
    public bool Strikes => StrikeAge >= 0f;
    public Vector3 StrikePoint => PositionAt(StrikeAge);

    /// <summary>Age at which the trace is first seen and at which it is gone (burnt out, struck or no longer followed).</summary>
    public (float From, float To) TraceAges => (Weapon.TracerIgnition / Weapon.MuzzleSpeed,
        MathF.Min(EndAge, Weapon.TracerBurnOut / Weapon.MuzzleSpeed));
}

/// <summary>
/// Gunfire of the scripted scene as timeline events (<see cref="EventKind.GunMuzzle"/>): each rifle round from the
/// recoil frames of the soldiers' firing clip, each vehicle round from its script, with the muzzle and barrel where they
/// were at that moment and whether the round is a tracer in its weapon's loading. Pure: same inputs, same events.
/// </summary>
public static class Gunfire
{
    /// <summary>Recoil frames of the kneeling fire clip (tools/motion/clips.json "kneel_fire".recoil.frames): one round each.</summary>
    public static readonly int[] KneelFireRounds = [16, 34, 52, 70, 88];
    /// <summary>Longest a round is followed (s); far past the patch by then.</summary>
    public const float MaxFlight = 1.0f;

    private static uint HashU(int a, int b)
    {
        var h = (uint)a * 2654435761u ^ (uint)b * 40503u;
        h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12;
        return h;
    }

    private static float Hash(int a, int b) => (HashU(a, b) & 0xffffff) / 16777216f;

    /// <summary>A fire team leader (loads tracers to mark targets): one man in four of the attackers, one in five of the defenders.</summary>
    public static bool IsLeader(SoldierTrack t) => t.Id % (t.Faction == "a" ? 4 : 5) == 0;

    /// <summary>Rifle rounds of every soldier while he plays the firing clip (none once he falls). <paramref name="weapons"/>:
    /// the weapon each soldier holds (its muzzle and stock points and hold offset place the round); null, or null for
    /// him: the shipped rifle's points.</summary>
    public static IEnumerable<TimelineEvent> RifleShots(IReadOnlyList<SoldierTrack> tracks, Skeleton skeleton, Func<string, AnimClip> clips,
        Func<float, Func<float, float, float>> heightAt, float loopStart, float loopEnd, Func<SoldierTrack, WeaponSpec?>? weapons = null)
    {
        var rifle = Array.IndexOf(skeleton.Names, Ragdoll.RifleBone);
        if (rifle < 0)
            yield break;
        var pose = new Pose(skeleton.Names.Length);
        var scratch = new Pose(skeleton.Names.Length);
        var joints = new Matrix4x4[skeleton.Names.Length];
        foreach (var track in tracks)
        {
            var weapon = track.Faction == "b" ? Weapons.RifleB : Weapons.RifleA;
            var held = weapons?.Invoke(track);
            var (muzzlePoint, stockPoint, hold) = held is null ? (Ragdoll.Muzzle, Ragdoll.Stock, Matrix4x4.Identity) : (held.Muzzle, held.Stock, held.Hold);
            var loading = Weapons.LoadingOf(weapon, IsLeader(track));
            // Rounds already fired from his first magazine before the loop starts (each man is at his own point in it).
            var round = (int)(HashU(track.Id, 77) % (uint)weapon.Magazine);
            foreach (var (start, end, clip) in Locomotion.ClipSpans(track))
            {
                if (clip != "kneel_fire")
                    continue;
                var fps = clips(clip).Fps;
                foreach (var frame in KneelFireRounds)
                {
                    var t = start + frame / fps;
                    if (t >= end || t < loopStart || t >= loopEnd || track.Fall is { } f && t >= f.Time)
                        continue;
                    var ground = heightAt(t);
                    var state = Locomotion.At(track, t, clips, ground);
                    Locomotion.Pose(state, clips, pose, scratch);
                    Pose.ModelMatrices(skeleton, pose, joints);
                    var world = joints[rifle] * Locomotion.Model(state);
                    if (held is not null)
                        world = hold * world;
                    var muzzle = Vector3.Transform(muzzlePoint, world);
                    var dir = Vector3.Normalize(muzzle - Vector3.Transform(stockPoint, world));
                    var lift = muzzle.Y - ground(muzzle.X, muzzle.Z);
                    yield return new TimelineEvent(t, EventKind.GunMuzzle, new Vector3(muzzle.X, lift, muzzle.Z), dir, 1f, track.Id * 1000 + round)
                    {
                        Weapon = weapon.Id, Tracer = loading.IsTracer(round, weapon.Magazine), Name = $"soldier {track.Id}",
                    };
                    round++;
                }
            }
        }
    }

    /// <summary>Every round of each vehicle's script, from its muzzle along its barrel at that moment.</summary>
    public static IEnumerable<TimelineEvent> VehicleShots(IReadOnlyList<VehicleUnit> vehicles, Func<float, Func<float, float, float>> heightAt,
        float loopStart, float loopEnd)
    {
        foreach (var v in vehicles)
        {
            var weapon = Weapons.Get(v.Script.Weapon);
            var loading = Weapons.LoadingOf(weapon, false);
            var round = 0;
            foreach (var t in v.Script.Shots ?? [])
            {
                if (t < loopStart || t >= loopEnd)
                    continue;
                var ground = heightAt(t);
                var state = TankDrive.At(v.Script, t, ground);
                var muzzle = v.Script.Coax ? v.Rig.CoaxWorld(state) : v.Rig.MuzzleWorld(state);
                var dir = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitX, v.Rig.JointWorld(state, v.Rig.Spec.Gun)));
                yield return new TimelineEvent(t, EventKind.GunMuzzle, new Vector3(muzzle.X, muzzle.Y - ground(muzzle.X, muzzle.Z), muzzle.Z), dir,
                    1f, 90000 + v.Name.Length * 1000 + round)
                {
                    Weapon = weapon.Id, Tracer = loading.IsTracer(round, weapon.Magazine), Name = v.Name, Attach = null,
                };
                round++;
            }
        }
    }

    /// <summary>
    /// The flight of one round: straight from the muzzle under gravity until it strikes the ground
    /// (<paramref name="ground"/>, the battle's ground at the shot's time) or <see cref="MaxFlight"/>. A round striking at
    /// a grazing angle (under 12 degrees) ricochets on about half the time: up at 3-14 degrees, a little to one side, at
    /// about half its speed, followed for another 0.25 s.
    /// </summary>
    public static ShotFlight Flight(TimelineEvent e, Func<float, float, float> ground)
    {
        var weapon = Weapons.Get(e.Weapon ?? throw new ArgumentException($"Shot at {e.Time} s has no weapon."));
        var muzzle = new Vector3(e.Position.X, ground(e.Position.X, e.Position.Z) + e.Position.Y, e.Position.Z);
        var dir = Vector3.Normalize(e.Direction);
        var v0 = dir * weapon.MuzzleSpeed;
        var legs = new List<FlightLeg> { new(0f, muzzle, v0) };
        var step = 1.5f / weapon.MuzzleSpeed; var drop = weapon.Laser ? 0f : 1f; // v0.1.2: a bolt flies straight
        float Above(float a)
        {
            var p = muzzle + v0 * a + new Vector3(0f, -0.5f * Emitters.Gravity * a * a * drop, 0f);
            return p.Y - ground(p.X, p.Z);
        }
        var hit = -1f;
        for (var a = step; a <= MaxFlight; a += step)
        {
            if (Above(a) > 0f)
                continue;
            float lo = a - step, hi = a;
            for (var i = 0; i < 20; i++)
            {
                var mid = 0.5f * (lo + hi);
                if (Above(mid) > 0f) lo = mid; else hi = mid;
            }
            hit = hi;
            break;
        }
        if (hit < 0f)
            return new ShotFlight(e, weapon, muzzle, dir, legs.ToArray(), weapon.Laser ? weapon.TracerBurnOut / weapon.MuzzleSpeed : MaxFlight, -1f);

        var at = muzzle + v0 * hit + new Vector3(0f, -0.5f * Emitters.Gravity * hit * hit, 0f);
        var vel = v0 + new Vector3(0f, -Emitters.Gravity * hit, 0f);
        var grazing = MathF.Asin(Math.Clamp(-vel.Y / vel.Length(), -1f, 1f)) * 180f / MathF.PI;
        if (grazing < 12f && Hash(e.Seed, 9) < 0.5f && !weapon.Laser) // v0.1.2: a bolt never ricochets
        {
            var azimuth = MathF.Atan2(vel.Z, vel.X) + (Hash(e.Seed, 10) - 0.5f) * 0.5f;
            var up = (3f + 11f * Hash(e.Seed, 11)) * MathF.PI / 180f;
            var speed = vel.Length() * (0.4f + 0.2f * Hash(e.Seed, 12));
            var bounce = new Vector3(MathF.Cos(up) * MathF.Cos(azimuth), MathF.Sin(up), MathF.Cos(up) * MathF.Sin(azimuth)) * speed;
            legs.Add(new FlightLeg(hit, at + new Vector3(0f, 0.02f, 0f), bounce));
            return new ShotFlight(e, weapon, muzzle, dir, legs.ToArray(), hit + 0.25f, hit);
        }
        return new ShotFlight(e, weapon, muzzle, dir, legs.ToArray(), hit, hit);
    }

    /// <summary>Rounds fired and tracers among them, per weapon, in <paramref name="events"/>.</summary>
    public static IReadOnlyList<(string Weapon, int Rounds, int Tracers)> Count(IEnumerable<TimelineEvent> events) =>
        events.Where(e => e.Kind == EventKind.GunMuzzle && e.Weapon is not null).GroupBy(e => e.Weapon!)
            .Select(g => (g.Key, g.Count(), g.Count(e => e.Tracer))).OrderBy(x => x.Key).ToList();
}
