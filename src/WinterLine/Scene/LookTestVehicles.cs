using System.Numerics;
using WinterLine.Anim;

namespace WinterLine.Scene;

/// <summary>A vehicle in the scene: its rig (model, sidecar) and its script.</summary>
public sealed record VehicleUnit(string Name, VehicleRig Rig, TankScript Script)
{
    /// <summary>Whether ground point <paramref name="p"/> is on or within <paramref name="margin"/> metres of the vehicle's
    /// footprint when it stands at <paramref name="ground"/> (TankDrive.Ground).</summary>
    public bool Covers((Vector2 Position, float Yaw) ground, Vector2 p, float margin)
    {
        var d = p - ground.Position;
        var (sin, cos) = MathF.SinCos(ground.Yaw);
        // Into the vehicle's frame: +X forward = (cos, -sin) on the ground plane, +Z right = (sin, cos).
        var x = d.X * cos - d.Y * sin;
        var z = d.X * sin + d.Y * cos;
        var min = Rig.Skinned.BoundsMin;
        var max = Rig.Skinned.BoundsMax;
        return x > min.X - margin && x < max.X + margin && z > min.Z - margin && z < max.Z + margin;
    }
}

/// <summary>
/// The look test's vehicles (task 5): the tank drives the last stretch of its own ruts and stops where stage 1 had it
/// (before the squad's script starts, so the screenshot-1 picture at t = 0 holds), turns its turret toward the
/// trench and fires short bursts; the troop carrier waits behind the attackers' rushes, with a rifleman firing from
/// its roof, then drives off after them. Three of the squad die at the carrier: the man on the roof (falls onto it
/// and rides along or slides off), one kneeling beside its hull (falls back against it) and one running across in
/// front of it (lies in its way when it moves off, and is shoved).
/// </summary>
public static class LookTestVehicles
{
    /// <summary>When the tank sets off along its ruts and how fast it drives (it stops at the ruts' end before -3 s).</summary>
    public const float TankSpeed = 3.6f, TankAccel = 0.9f, TankArrive = -3.4f, TankDrive_ = 44f;
    /// <summary>The coaxial machine gun's bursts (start times, <see cref="BurstRounds"/> rounds each at the gun's cyclic
    /// rate, about 750 rounds a minute; with a 4:1 belt each burst shows three tracers, as the earlier three-round
    /// all-tracer autocannon bursts did).</summary>
    public static readonly float[] Bursts = [0.9f, 4.6f, 9.2f];
    public const int BurstRounds = 15;
    public const float RoundGap = 0.08f;
    /// <summary>Where the carrier waits (ground centre), which way it faces, and when it moves off.</summary>
    public static readonly Vector2 CarrierAt = new(-21f, 8.5f);
    public static readonly Vector2 CarrierHeading = Vector2.Normalize(new Vector2(1f, -0.6f));
    public const float CarrierGo = 6.5f, CarrierSpeed = 2.6f;

    /// <summary>Times of the three deaths at the carrier.</summary>
    public const float RiderShotAt = 2.0f, SideShotAt = 2.7f, FrontShotAt = 1.3f;

    public static IReadOnlyList<VehicleUnit> Build(Terrain terrain, VehicleRig tank, VehicleRig carrier) =>
        [new("tank", tank, TankScript(tank.Spec, terrain)), new("carrier", carrier, CarrierScript(carrier.Spec, terrain))];

    public static TankScript TankScript(VehicleSpec spec, Terrain terrain)
    {
        var (stop, heading) = LookTestUnits.TankStop(terrain);
        // The ruts up to the stop, the last TankDrive_ metres of them.
        var path = terrain.RutPath;
        var end = 0;
        for (var i = 0; i < path.Count; i++)
            if (Vector2.DistanceSquared(path[i], stop) < Vector2.DistanceSquared(path[end], stop))
                end = i;
        var start = end;
        var run = 0f;
        while (start > 0 && run < TankDrive_)
        {
            run += Vector2.Distance(path[start], path[start - 1]);
            start--;
        }
        var points = path.Skip(start).Take(end - start + 1).ToArray();
        var probe = new TankScript(spec, [new TankMove(0f, points, TankSpeed, TankAccel)]);
        var duration = TankDrive.StillAfter(probe) - 3f; // drive time (StillAfter adds the settling)
        var go = TankArrive - duration;
        // Turret: toward the machine-gun pit, then along the trench to the north.
        var hullYaw = Grounding.YawToward(heading);
        float Toward(Vector2 target) => Wrap(Grounding.YawToward(target - stop) - hullYaw);
        // The gun is laid down onto its target (the coaxial machine gun's muzzle stands about 1.85 m above the ground,
        // 1.7 m ahead of the hull centre), so the rounds strike the pit's edge and the trench instead of flying over.
        float Down(Vector2 target, float above) => -MathF.Atan2(1.85f - above, Vector2.Distance(stop, target) - 1.7f);
        var aims = new List<TankAim>
        {
            new(TankArrive + 0.6f, Toward(terrain.PitCentre), Down(terrain.PitCentre, 0.5f)),
            new(7.4f, Toward(new Vector2(1.8f, -16.5f)), Down(new Vector2(1.8f, -16.5f), 0.3f)),
        };
        var shots = Bursts.SelectMany(b => Enumerable.Range(0, BurstRounds).Select(i => b + i * RoundGap)).ToList();
        // The main gun's round (its flash and blast are the timeline's TankFire event) recoils the gun and rocks the hull.
        return new TankScript(spec, [new TankMove(go, points, TankSpeed, TankAccel)], aims, shots)
        { Weapon = Weapons.Coax762.Id, Coax = true, Kick = 0f, MainGun = [LookTestEvents.TankMainGunAt] };
    }

    public static TankScript CarrierScript(VehicleSpec spec, Terrain terrain)
    {
        var h = CarrierHeading;
        var right = new Vector2(-h.Y, h.X);
        // Moves off after the rushes, bearing a little left, round the hero shell's crater.
        Vector2[] path = [CarrierAt, CarrierAt + h * 5.5f, CarrierAt + h * 8.5f - right * 0.5f, CarrierAt + h * 11f - right * 1.6f];
        // The roof machine gun lays down onto the trench (about 30 m off) and fires short bursts while the rushes go in.
        var shots = CarrierBursts.SelectMany(b => Enumerable.Range(0, b.Rounds).Select(i => b.At + i * HmgGap)).ToList();
        return new TankScript(spec, [new TankMove(CarrierGo, path, CarrierSpeed, 0.8f)],
            [new TankAim(-2f, 0.25f, -0.075f), new TankAim(CarrierGo + 1f, -0.2f, -0.06f)], shots)
        { Weapon = Weapons.Hmg127.Id, Kick = 0.2f };
    }

    /// <summary>The carrier's roof gun: bursts (start, rounds) and the gap between rounds (a heavy machine gun's
    /// cyclic rate, about 550 rounds a minute).</summary>
    public static readonly (float At, int Rounds)[] CarrierBursts = [(-1.6f, 6), (2.4f, 7), (5.1f, 5), (9.6f, 6), (12.1f, 8)];
    public const float HmgGap = 0.11f;

    private static float Wrap(float a)
    {
        while (a > MathF.PI) a -= MathF.Tau;
        while (a < -MathF.PI) a += MathF.Tau;
        return a;
    }

    /// <summary>A point in the carrier's frame (x forward, z right, y up from the ground under it) as world ground point
    /// and the carrier's yaw, while it waits.</summary>
    private static (Vector3 World, float Yaw) OnCarrier(VehicleUnit carrier, Vector3 local, Func<float, float, float> height)
    {
        var state = TankDrive.At(carrier.Script, -10f, height);
        var (_, yaw) = TankDrive.Ground(carrier.Script, -10f);
        return (Vector3.Transform(local, state.Chassis), yaw);
    }

    /// <summary>
    /// The three who die at the carrier (ids from <paramref name="firstId"/>): the rifleman kneeling on its roof
    /// (standing on the roof's height), one kneeling beside its left side facing out (shot from the front, falls back
    /// against the hull) and one running across in front of it (falls in its way). Faction a, firing toward the trench.
    /// </summary>
    public static List<SoldierTrack> CarrierCasualties(VehicleUnit carrier, Terrain terrain, int firstId)
    {
        var height = terrain.Height;
        var roofLocal = new Vector3(-0.35f, 0f, -0.3f);
        var roofY = Vector3.Transform(new Vector3(roofLocal.X, 2.0f, roofLocal.Z), TankDrive.At(carrier.Script, -10f, height).Chassis).Y;
        var (roof, yaw) = OnCarrier(carrier, roofLocal, height);
        var forward = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw));
        var right = new Vector2(-forward.Y, forward.X);
        Vector2 Ground(Vector3 w) => new(w.X, w.Z);

        // On the roof: fires over the front, ducks, fires again; shot at RiderShotAt (pushed back and to his left).
        var rider = new SoldierTrack(firstId, "a", 2, [
            new SoldierBeat(-6f, "kneel_fire", [Ground(roof), Ground(roof) + forward]),
            new SoldierBeat(-3.6f, "kneel_aim", null),
            new SoldierBeat(-2.2f, "kneel_fire", null),
            new SoldierBeat(0.2f, "kneel_fire", null),
            new SoldierBeat(2.6f, "kneel_aim", null),
        ])
        {
            Height = (_, _) => roofY + Grounding.SoldierSink,
            // Pushed back and toward the roof's middle, so he falls onto the roof, not off it.
            Fall = new SoldierFall(RiderShotAt, new Vector3(-forward.X * 0.3f + right.X * 0.5f, 0f, -forward.Y * 0.3f + right.Y * 0.5f)),
        };

        // Beside its right side (the side the look test's camera sees), facing out, kneeling to fire; shot from the
        // front: pushed back into the hull.
        var (side, _) = OnCarrier(carrier, new Vector3(-1.1f, 0f, 2.05f), height);
        var outward = right;
        var sideMan = new SoldierTrack(firstId + 1, "a", 4, [
            new SoldierBeat(-6f, "kneel_aim", [Ground(side), Ground(side) + outward]),
            new SoldierBeat(-1.4f, "kneel_fire", null),
            new SoldierBeat(1.0f, "kneel_fire", null),
            new SoldierBeat(3.4f, "kneel_aim", null),
        ])
        {
            Fall = new SoldierFall(SideShotAt, new Vector3(-right.X, 0f, -right.Y) * 1.9f),
        };

        // Running across the carrier's front (from its left to its right), 2.2 m ahead of the nose; shot just before he
        // crosses the line of its left wheels, he falls in its way.
        var (from, _) = OnCarrier(carrier, new Vector3(5.6f, 0f, -6f), height);
        var (to, _) = OnCarrier(carrier, new Vector3(5.6f, 0f, 6f), height);
        var run = ClipLibrary.Get("run").GroundSpeed;
        var crossAt = FrontShotAt - (6f - 4.4f) / run; // 4.4 m left of the middle at FrontShotAt: his run carries him onto the left wheels' line
        var frontMan = new SoldierTrack(firstId + 2, "a", 1, [
            new SoldierBeat(crossAt, "run", [Ground(from), Ground(to)]),
        ])
        {
            Fall = new SoldierFall(FrontShotAt, new Vector3(forward.X * 0.6f, 0f, forward.Y * 0.6f)),
        };
        return [rider, sideMan, frontMan];
    }
}
