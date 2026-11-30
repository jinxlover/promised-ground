using System.Numerics;
using WinterLine.Anim;

namespace WinterLine.Scene;

/// <summary>
/// The animated soldiers: scripted tracks (<see cref="SoldierTrack"/>) played by <see cref="Locomotion"/>. The look-test
/// squad follows screenshot 1: attackers crossing the field toward the trench in short rushes (running, dropping prone,
/// crawling, kneeling to fire, getting up again), the two nearest the hero blast thrown by it (ragdolls), two more
/// diving for cover, one runner and one defender shot (ragdolls), and defenders firing from behind the trench. Every
/// track is checked over its whole script and nudged until it stays clear of trenches, craters, blocking scenery and
/// the other soldiers.
/// </summary>
public sealed class Squad
{
    public IReadOnlyList<SoldierTrack> Tracks { get; }

    private Squad(IReadOnlyList<SoldierTrack> tracks) => Tracks = tracks;

    /// <summary>Where the "soldiers" views look: the rushes beside the hero blast (south-west of it).</summary>
    public static readonly Vector2 Centre = new(-20f, 12f);

    /// <summary>Kit variants per faction (<see cref="SoldierKit.Variants"/>).</summary>
    public const int Variants = 6;

    /// <summary>The scripted time span the checks cover (scene seconds).</summary>
    public const float ScriptStart = -3f, ScriptEnd = 22f;

    /// <summary>Every clip the tracks play (including the still clip between beats).</summary>
    public IEnumerable<string> ClipNames =>
        Tracks.SelectMany(t => t.Beats.Select(b => b.Clip)).Append(Locomotion.StillClip).Distinct();

    /// <summary>Scenery a soldier must not walk through (the stage 1 statues are not drawn with the animated squad).</summary>
    public static bool Blocks(string model) =>
        LookTestScene.Trees.Contains(model) || LookTestScene.Bushes.Contains(model) || LookTestScene.Sandbags.Contains(model)
        || model is "power_pole" or "tank_trap" or "tank" or "wire_coil";

    // ------------------------------------------------------------------------------------------------ scripts

    /// <summary>Writes one soldier's beats in order, keeping track of where he is (exactly as Locomotion plays it).</summary>
    private sealed class Script
    {
        private readonly List<SoldierBeat> _beats = [];
        private readonly int _id;
        private float _heading;
        public Vector2 At { get; private set; }
        public float Time { get; private set; }
        public float Scale = 1f;

        public Script(int id, Vector2 start, float heading, float time)
        {
            _id = id;
            At = start;
            _heading = heading;
            Time = time;
        }

        private Vector2 Dir(float turn) => new(MathF.Cos(_heading + turn), -MathF.Sin(_heading + turn));

        /// <summary>Plays <paramref name="clip"/> where he is for <paramref name="seconds"/> (default: the whole clip).</summary>
        public Script Play(string clip, float? seconds = null)
        {
            var c = ClipLibrary.Get(clip);
            _beats.Add(new SoldierBeat(Time, clip, _beats.Count == 0 ? [At, At + Dir(0f)] : null));
            Time += seconds ?? c.Length;
            Settle();
            return this;
        }

        /// <summary>Turns (radians, + = left) and plays a moving clip for <paramref name="metres"/> (times the script's scale).</summary>
        public Script Move(string clip, float metres, float turn = 0f)
        {
            var c = ClipLibrary.Get(clip);
            metres *= Scale;
            _heading += turn;
            _beats.Add(new SoldierBeat(Time, clip, [At, At + Dir(0f) * metres]));
            Time += metres / c.GroundSpeed;
            Settle();
            return this;
        }

        private void Settle()
        {
            var track = new SoldierTrack(_id, "a", 0, _beats.ToList());
            var s = Locomotion.At(track, Time - 1e-4f, ClipLibrary.Get, (_, _) => 0f);
            At = new Vector2(s.Position.X, s.Position.Z);
            _heading = s.Yaw;
        }

        public SoldierTrack Track(string faction, int variant, SoldierFall? fall = null) =>
            new(_id, faction, variant, _beats.ToList()) { Fall = fall };
    }

    private enum Role { Runner, Prone, Kneeler, Crouch, Diver, Thrown, Defender, DefenderProne, DefenderRunner }

    /// <summary>The beats for one role, starting so the soldier is at <paramref name="spot"/> around t = 0.</summary>
    private static SoldierTrack Write(Role role, int id, string faction, int variant, Vector2 spot, float yaw, float scale, float jitter)
    {
        var h = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw));
        var run = ClipLibrary.Get("run").GroundSpeed;
        var crouch = ClipLibrary.Get("crouch_walk").GroundSpeed;
        Script S(Vector2 start, float t) => new(id, start, yaw, t + jitter) { Scale = scale };
        switch (role)
        {
            case Role.Runner:
                // Rushes through his spot at t = 0, drops, fires, gets up and rushes again.
                return S(spot - h * run * 2f * scale, -2f)
                    .Move("run", run * 4.2f).Play("to_prone").Play("prone_aim", 2.5f).Play("from_prone")
                    .Move("run", run * 2.4f, 0.1f).Play("kneel_fire").Play("kneel_aim", 30f)
                    .Track(faction, variant);
            case Role.Prone:
                return S(spot, -3f)
                    .Play("prone_aim", 4.5f).Move("prone_crawl", 1.3f).Play("prone_aim", 2f).Play("from_prone")
                    .Move("run", run * 2.2f, -0.1f).Play("to_prone").Play("prone_aim", 30f)
                    .Track(faction, variant);
            case Role.Kneeler:
                return S(spot, -3f)
                    .Play("kneel_fire").Play("kneel_fire").Move("run", run * 3f, 0.05f).Play("to_prone")
                    .Move("prone_crawl", 1f).Play("prone_aim", 30f)
                    .Track(faction, variant);
            case Role.Crouch:
                return S(spot - h * crouch * 2f * scale, -2f)
                    .Move("crouch_walk", crouch * 4.5f).Play("kneel_fire").Play("kneel_aim", 1.5f)
                    .Move("crouch_walk", 2.5f, -0.1f).Play("kneel_fire").Play("kneel_aim", 30f)
                    .Track(faction, variant);
            case Role.Diver:
                // Running when the hero shell lands; dives flat a moment later, then crawls on.
                return S(spot - h * run * 2.4f * scale, -3f)
                    .Move("run", run * 2.25f).Play("dive").Play("prone_aim", 2f).Move("prone_crawl", 1.5f)
                    .Play("prone_aim", 30f)
                    .Track(faction, variant);
            case Role.Thrown:
                // Thrown by the hero blast: a ragdoll from his Fall on (the dive after it is never seen).
                return S(spot - h * run * 2.5f * scale, -3f)
                    .Move("run", run * 2.4f).Play("dive").Play("prone_aim", 30f)
                    .Track(faction, variant);
            case Role.Defender:
                return S(spot, -3f)
                    .Play("kneel_fire").Play("kneel_fire").Play("kneel_aim", 1f).Play("kneel_fire").Play("kneel_fire")
                    .Play("kneel_fire").Play("kneel_aim", 30f)
                    .Track(faction, variant);
            case Role.DefenderProne:
                return S(spot, -3f)
                    .Play("prone_aim", 30f)
                    .Track(faction, variant);
            default: // DefenderRunner: runs up to the trench line and kneels to fire.
                return S(spot - h * run * 1.5f * scale, -3f)
                    .Move("run", run * 3.5f).Play("kneel_fire").Play("kneel_fire").Play("kneel_fire").Play("kneel_aim", 30f)
                    .Track(faction, variant);
        }
    }

    // ------------------------------------------------------------------------------------------------ placement

    /// <summary>Checks tracks against the ground, the scenery, the vehicles (wherever they are at each moment, and
    /// over all their driving before the scripts start, when every soldier waits where his script begins) and the
    /// soldiers already placed.</summary>
    private sealed class Field(Terrain terrain, LookTestScene scene, IReadOnlyList<VehicleUnit>? vehicles = null)
    {
        /// <summary>How long before <see cref="ScriptStart"/> vehicle driving is checked against waiting soldiers.</summary>
        private const float VehicleLead = 30f;
        private readonly (VehicleUnit Unit, (Vector2, float)[] During, (Vector2, float)[] Before)[] _vehicles =
            (vehicles ?? []).Select(v => (v,
                Enumerable.Range(0, Samples).Select(i => TankDrive.Ground(v.Script, ScriptStart + i * Step)).ToArray(),
                Enumerable.Range(1, (int)(VehicleLead / Step)).Select(i => TankDrive.Ground(v.Script, ScriptStart - i * Step)).ToArray())).ToArray();

        private readonly List<Vector2> _blocking = scene.Placements.Where(p => Blocks(p.Model))
            .Select(p => new Vector2(p.Transform.M41, p.Transform.M43)).ToList();
        private readonly List<Vector2[]> _taken = [];
        private const float Step = 0.25f;
        private static readonly int Samples = (int)((ScriptEnd - ScriptStart) / Step) + 1;

        public Vector2[]? Clear(SoldierTrack track)
        {
            var path = new Vector2[Samples];
            for (var i = 0; i < Samples; i++)
            {
                var s = Locomotion.At(track, ScriptStart + i * Step, ClipLibrary.Get, terrain.Height).Position;
                var q = new Vector2(s.X, s.Z);
                if (MathF.Abs(q.X) > Terrain.PatchHalfX - 3f || MathF.Abs(q.Y) > Terrain.PatchHalfZ - 3f)
                    return null;
                if (terrain.DistanceToTrench(q.X, q.Y) < Terrain.TrenchTopHalfWidth + 0.95f)
                    return null;
                foreach (var (c, r) in terrain.Craters)
                    if (Vector2.Distance(c, q) < r * 1.25f)
                        return null;
                foreach (var b in _blocking)
                    if (Vector2.Distance(b, q) < 1.3f)
                        return null;
                foreach (var other in _taken)
                    if (Vector2.Distance(other[i], q) < 1.9f) // a prone body reaches 0.9 m either side of his hips
                        return null;
                foreach (var (unit, during, before) in _vehicles)
                {
                    if (unit.Covers(during[i], q, 1.2f))
                        return null;
                    if (i == 0 && before.Any(g => unit.Covers(g, q, 1.2f)))
                        return null;
                }
                var slope = MathF.Abs(terrain.Height(q.X + 0.5f, q.Y) - terrain.Height(q.X - 0.5f, q.Y))
                    + MathF.Abs(terrain.Height(q.X, q.Y + 0.5f) - terrain.Height(q.X, q.Y - 0.5f));
                if (slope > 0.3f)
                    return null;
                path[i] = q;
            }
            return path;
        }

        public void Take(Vector2[] samples) => _taken.Add(samples);

        /// <summary>Takes a scripted track's ground without checking it (the men placed by hand at the vehicles).</summary>
        public void Force(SoldierTrack track) => Take(Enumerable.Range(0, Samples).Select(i =>
        {
            var s = Locomotion.At(track, ScriptStart + i * Step, ClipLibrary.Get, terrain.Height).Position;
            return new Vector2(s.X, s.Z);
        }).ToArray());

        /// <summary>The first variation of the role (nudged place, turned heading, shorter rushes) that is clear.</summary>
        public SoldierTrack? Place(Role role, int id, string faction, int variant, Vector2 spot, float yaw, float jitter, int tries = 120)
        {
            for (var k = 0; k < tries; k++)
            {
                var a = k * 2.399963f;
                var p = k == 0 ? spot : spot + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (0.3f + 0.12f * k);
                var turn = (k % 5 - 2) * 0.12f;
                // Shorter rushes help in tight places; the diving soldiers keep theirs (their dive is timed to the blast).
                var scale = role is Role.Thrown or Role.Diver ? 1f : 1f - (k % 3) * 0.25f;
                var track = Write(role, id, faction, variant, p, yaw + turn, scale, jitter);
                if (Clear(track) is { } samples)
                {
                    Take(samples);
                    return track;
                }
            }
            return null;
        }
    }

    /// <summary>
    /// The look-test squad on the stage 1 spots (<see cref="LookTestUnits.Squads"/>): each soldier is near his spot,
    /// in a pose like his stage 1 one, around t = 0 (the default capture time, 0.6 s after the hero shell lands).
    /// </summary>
    public static Squad LookTest(Terrain terrain, LookTestScene scene, IReadOnlyList<VehicleUnit>? vehicles = null)
    {
        var field = new Field(terrain, scene, vehicles);
        // The men who die at the carrier are placed by hand first, so the others keep clear of them.
        var atCarrier = vehicles?.FirstOrDefault(v => v.Name == "carrier") is { } carrier
            ? LookTestVehicles.CarrierCasualties(carrier, terrain, 100) : [];
        foreach (var t in atCarrier)
            field.Force(t);
        var spots = LookTestUnits.Squads(terrain, SoldierContacts.Default, (_, _) => true, WinterLine.LookTest.Seed);
        var hero = LookTestBlasts.HeroXZ;
        // The attackers nearest the hero blast are thrown by it; the next two dive for cover.
        var byDistance = spots.Select((s, i) => (s, i)).Where(x => x.s.Faction == "a")
            .OrderBy(x => Vector2.Distance(x.s.Position, hero)).Select(x => x.i).ToList();
        var thrown = byDistance.Take(2).ToHashSet();
        var divers = byDistance.Skip(2).Take(2).ToHashSet();
        var tracks = new List<SoldierTrack>();
        var count = new Dictionary<string, int> { ["a"] = 0, ["b"] = 0 };
        for (var i = 0; i < spots.Count; i++)
        {
            var spot = spots[i];
            var role = spot.Faction == "b"
                ? spot.Pose switch { "prone" => Role.DefenderProne, "run" => Role.DefenderRunner, _ => Role.Defender }
                : thrown.Contains(i) ? Role.Thrown : divers.Contains(i) ? Role.Diver
                : spot.Pose switch { "run" => Role.Runner, "prone" => Role.Prone, "kneel_aim" => Role.Kneeler, _ => Role.Crouch };
            var yaw = spot.Yaw;
            var position = spot.Position;
            if (role is Role.Thrown or Role.Diver)
            {
                // Running past the blast's side: away from it when it lands (thrown men are pushed along that line).
                var away = position - hero;
                if (away.LengthSquared() < 1e-4f)
                    away = Vector2.UnitX;
                position = hero + Vector2.Normalize(away) * MathF.Max(away.Length(), role == Role.Thrown ? 4f : 6f);
                yaw = Grounding.YawToward(Vector2.Normalize(Vector2.Normalize(away) + new Vector2(1f, 0f)));
            }
            var variant = count[spot.Faction]++ % Variants;
            var jitter = role is Role.Thrown or Role.Diver ? 0f : 0.37f * ((i * 7) % 5 - 2);
            var track = field.Place(role, i, spot.Faction, variant, position, yaw, jitter)
                ?? field.Place(spot.Faction == "a" ? Role.Prone : Role.DefenderProne, i, spot.Faction, variant, spot.Position, spot.Yaw, 0f)
                ?? throw new InvalidOperationException($"No clear place for soldier {i} ({spot.Pose}) near {spot.Position}.");
            if (role == Role.Thrown)
            {
                var at = Locomotion.At(track, LookTestBlasts.HeroStart, terrain).Position;
                var away = Vector2.Normalize(new Vector2(at.X, at.Z) - hero);
                track = track with { Fall = new SoldierFall(LookTestBlasts.HeroStart + 0.05f, new Vector3(away.X * 6f, 4f, away.Y * 6f)) };
            }
            tracks.Add(track);
        }
        return new Squad(ShotCasualties(tracks, terrain).Concat(atCarrier).ToList());
    }

    /// <summary>When the two shot casualties of the look-test squad fall (scene seconds).</summary>
    public const float ShotRunningAt = -0.4f, ShotKneelingAt = 1.0f;

    /// <summary>
    /// Two men shot (ragdoll falls, task 4b): the attacker nearest the hero blast who is running at
    /// <see cref="ShotRunningAt"/> (hit from the trench: pushed back toward the west), and the defender kneeling
    /// nearest the pit at <see cref="ShotKneelingAt"/>, who slumps forward onto its edge (the pit and trench cuts).
    /// </summary>
    private static List<SoldierTrack> ShotCasualties(List<SoldierTrack> tracks, Terrain terrain)
    {
        var hero = LookTestBlasts.HeroXZ;
        Vector2 At(SoldierTrack t, float time)
        {
            var p = Locomotion.At(t, time, terrain).Position;
            return new Vector2(p.X, p.Z);
        }
        var runner = tracks.Where(t => t.Faction == "a" && t.Fall is null && Locomotion.At(t, ShotRunningAt, terrain).Clip == "run")
            .MinBy(t => Vector2.Distance(At(t, ShotRunningAt), hero));
        var kneeler = tracks.Where(t => t.Faction == "b" && Locomotion.At(t, ShotKneelingAt, terrain).Clip == "kneel_fire")
            .MinBy(t => Vector2.Distance(At(t, ShotKneelingAt), terrain.PitCentre));
        return tracks.Select(t =>
        {
            if (t == runner)
                return t with { Fall = new SoldierFall(ShotRunningAt, new Vector3(-1.5f, 0f, 0f)) };
            if (t != kneeler)
                return t;
            // Toward the nearest point of the trench (down the slope of its cut).
            var p = At(t, ShotKneelingAt);
            var grad = new Vector2(terrain.DistanceToTrench(p.X + 0.1f, p.Y) - terrain.DistanceToTrench(p.X - 0.1f, p.Y),
                terrain.DistanceToTrench(p.X, p.Y + 0.1f) - terrain.DistanceToTrench(p.X, p.Y - 0.1f));
            var toward = -Vector2.Normalize(grad);
            return t with { Fall = new SoldierFall(ShotKneelingAt, new Vector3(toward.X * 1.8f, 0f, toward.Y * 1.8f)) };
        }).ToList();
    }

    /// <summary>Where the variety line-up stands (the "lineup" view): open, gentle ground at the field's west end.</summary>
    public static readonly Vector2 LineupCentre = new(-38f, -25f);

    /// <summary>Every kit variant of both factions standing in one row facing the camera of the "lineup" view (faction a
    /// on the left), with each one's usual tone, snow and mud.</summary>
    public static Squad Lineup()
    {
        var tracks = new List<SoldierTrack>();
        var facing = new Vector2(0f, 1f);
        for (var i = 0; i < 2 * Variants; i++)
        {
            var p = LineupCentre + new Vector2((i - (2 * Variants - 1) / 2f) * 1.25f, 0f);
            tracks.Add(new SoldierTrack(i, i < Variants ? "a" : "b", i % Variants,
                [new SoldierBeat(-10f, Locomotion.StillClip, [p, p + facing])]));
        }
        return new Squad(tracks);
    }

    /// <summary>
    /// <paramref name="count"/> soldiers for timing runs (<c>--soldiers</c>): attackers on a jittered grid over the
    /// field, every role mixed, and a fifth of them defending behind the main trench. Deterministic.
    /// </summary>
    public static Squad Crowd(Terrain terrain, LookTestScene scene, int count, IReadOnlyList<VehicleUnit>? vehicles = null)
    {
        var field = new Field(terrain, scene, vehicles);
        var rng = new Random(9173);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var tracks = new List<SoldierTrack>();
        var defenders = count / 5;
        var line = terrain.TrenchCentreline;
        Role[] attackerRoles = [Role.Runner, Role.Prone, Role.Kneeler, Role.Crouch, Role.Runner, Role.Diver];
        for (var attempt = 0; tracks.Count < count && attempt < count * 40; attempt++)
        {
            var id = tracks.Count;
            var defending = tracks.Count(t => t.Faction == "b") < defenders && attempt % 5 == 4;
            if (defending)
            {
                // Behind the main trench (its east side), facing west across it.
                var k = rng.Next(4, line.Count - 4);
                var along = Vector2.Normalize(line[k + 1] - line[k - 1]);
                var across = new Vector2(along.Y, -along.X);
                if (across.X < 0f)
                    across = -across;
                var p = line[k] + across * R(2.2f, 3.2f);
                var role = attempt % 3 == 0 ? Role.DefenderProne : Role.Defender;
                var track = field.Place(role, id, "b", id % Variants, p, Grounding.YawToward(-across) + R(-0.2f, 0.2f), R(-1f, 1f), tries: 6);
                if (track is not null)
                    tracks.Add(track);
            }
            else
            {
                var p = new Vector2(R(-44f, -2f), R(-30f, 30f));
                var role = attackerRoles[attempt % attackerRoles.Length];
                var track = field.Place(role, id, "a", id % Variants, p, R(-0.35f, 0.35f), R(-2f, 2f), tries: 6);
                if (track is not null)
                    tracks.Add(track);
            }
        }
        if (tracks.Count < count)
            throw new InvalidOperationException($"Only {tracks.Count} of {count} crowd soldiers found clear ground.");
        return new Squad(tracks);
    }
}
