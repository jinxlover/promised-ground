using System.Numerics;
using WinterLine.Assets;

namespace WinterLine.Scene;

/// <summary>One placed copy of a model from assets/models (file name without .glb).</summary>
public sealed record Placement(string Model, Matrix4x4 Transform);

/// <summary>
/// Where the look test's scenery goes, laid out after screenshot 1: a dense band of frosted bare trees and bushes
/// along the right (+x, east) side of the trench, wire and tank traps out on the field to the west, a power line,
/// sandbags round the pit and along the parapet, and debris and dirty snow thrown up along the lips. Everything is
/// placed from <see cref="Terrain"/>'s own trench lines and heights, seeded, so the same seed gives the same scene.
/// </summary>
public sealed class LookTestScene
{
    /// <summary>Insulator tops of power_pole.glb in model space (tools/blender/build_obstacles.py).</summary>
    public static readonly Vector3[] PowerPoleInsulators =
    [
        new(-0.72f, 7.58f, 0.15f), new(-0.32f, 7.58f, 0.15f), new(0.32f, 7.58f, 0.15f), new(0.72f, 7.58f, 0.15f),
    ];

    public static readonly string[] Trees = ["tree_broad_a", "tree_broad_b", "tree_tall", "tree_young"];
    public static readonly string[] Bushes = ["bush_a", "bush_b", "bush_c"];
    public static readonly string[] Sandbags = ["sandbag_a", "sandbag_b", "sandbag_c"];
    public static readonly string[] Revetments = ["revet_a", "revet_b", "revet_c"];
    public static readonly string[] Debris = ["debris_planks", "debris_crate", "debris_log", "debris_scrap", "debris_clods", "debris_tire"];
    public static readonly string[] SnowClumps = ["snow_clump_a", "snow_clump_b", "snow_clump_c"];

    /// <summary>Length of wire_coil.glb along its x axis (tools/blender/build_obstacles.py).</summary>
    public const float WireCoilLength = 3f;
    /// <summary>How far west of the main trench the wire runs.</summary>
    public const float WireOffset = 7f;

    /// <summary>Whether a model dithers out when the camera is in or next to it: only trees and bushes (the things
    /// tall enough for the camera to enter). Map-wide and code-made models never fade.</summary>
    public static bool FadesNearCamera(string model) => Trees.Contains(model) || Bushes.Contains(model);

    public IReadOnlyList<Placement> Placements { get; }
    /// <summary>Power line spans: insulator to insulator, in world space.</summary>
    public IReadOnlyList<(Vector3 A, Vector3 B)> Wires { get; }

    private LookTestScene(List<Placement> placements, List<(Vector3, Vector3)> wires)
    {
        Placements = placements;
        Wires = wires;
    }

    public IEnumerable<string> ModelNames => Placements.Select(p => p.Model).Distinct();

    /// <summary>The same scene without the stage 1 soldier statues (the animated squad takes their place).</summary>
    /// <summary>The scene without the still tank (task 5: it drives, drawn as a vehicle).</summary>
    public LookTestScene WithoutTank() => new(Placements.Where(p => p.Model != "tank").ToList(), Wires.ToList());

    public LookTestScene WithoutSoldiers() =>
        new(Placements.Where(p => !p.Model.StartsWith("soldier_", StringComparison.Ordinal)).ToList(), Wires.ToList());

    public static LookTestScene Build(Terrain terrain, int seed)
    {
        var rng = new Random(seed * 1013 + 5);
        var placements = new List<Placement>();
        var occupied = new List<(Vector2 P, float R)>();
        var main = terrain.TrenchCentreline;

        bool Free(Vector2 p, float r) => occupied.All(o => Vector2.Distance(o.P, p) >= o.R + r);
        float Clearance(Vector2 p) => terrain.DistanceToTrench(p.X, p.Y);
        Matrix4x4 Upright(Vector2 p, float yaw, float scale, float sink = 0f) =>
            Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(yaw) *
            Matrix4x4.CreateTranslation(p.X, terrain.Height(p.X, p.Y) - sink, p.Y);
        Matrix4x4 OnGround(Vector2 p, float yaw, float scale, float sink = 0f)
        {
            // Small things follow the slope of the ground.
            const float e = 0.25f;
            var dx = terrain.Height(p.X + e, p.Y) - terrain.Height(p.X - e, p.Y);
            var dz = terrain.Height(p.X, p.Y + e) - terrain.Height(p.X, p.Y - e);
            var n = Vector3.Normalize(new Vector3(-dx, 2f * e, -dz));
            var tilt = Vector3.UnitY == n ? Matrix4x4.Identity
                : Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(Vector3.UnitY, n)), MathF.Acos(Math.Clamp(n.Y, -1f, 1f)));
            return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(yaw) * tilt *
                Matrix4x4.CreateTranslation(p.X, terrain.Height(p.X, p.Y) - sink, p.Y);
        }
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        T Pick<T>(IReadOnlyList<T> list) => list[rng.Next(list.Count)];
        (Vector2 P, Vector2 East) AlongMain(float z)
        {
            var i = 0;
            var best = float.MaxValue;
            for (var k = 0; k < main.Count; k++)
            {
                var d = MathF.Abs(main[k].Y - z);
                if (d < best)
                {
                    best = d;
                    i = k;
                }
            }
            var t = Vector2.Normalize(main[Math.Min(i + 2, main.Count - 1)] - main[Math.Max(i - 2, 0)]);
            var east = new Vector2(t.Y, -t.X);
            return (main[i], east.X >= 0f ? east : -east);
        }

        // Pit sandbags first (they claim the pit's rim), two courses round the lip, open where the spur enters.
        var pit = terrain.PitCentre;
        for (var course = 0; course < 2; course++)
        {
            var radius = Terrain.PitRadius + Terrain.TrenchTopHalfWidth + 0.2f + course * 0.06f;
            var count = (int)(MathF.Tau * radius / 0.56f);
            for (var i = 0; i < count; i++)
            {
                var a = (i + course * 0.5f) / count * MathF.Tau;
                var p = pit + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius;
                if (terrain.DistanceToCut(1, p.X, p.Y) < Terrain.TrenchTopHalfWidth + 0.35f)
                    continue;
                var ground = terrain.GroundHeight(p.X, p.Y);
                var yaw = -a + MathF.PI / 2f + R(-0.08f, 0.08f);
                placements.Add(new Placement(Pick(Sandbags), Matrix4x4.CreateRotationY(yaw) *
                    Matrix4x4.CreateTranslation(p.X, ground + course * 0.13f - 0.02f, p.Y)));
            }
        }
        occupied.Add((pit, Terrain.PitRadius + 1.4f));

        // Parapet stretches of sandbags along the west lip of the main trench (the side facing the field).
        foreach (var (z0, z1) in new[] { (-30f, -24f), (-12f, -6.5f), (6f, 11f), (19f, 25f) })
        {
            for (var z = z0; z < z1; z += 0.55f)
            {
                var (c, east) = AlongMain(z);
                var west = -east;
                var along = new Vector2(-west.Y, west.X);
                for (var course = 0; course < 2; course++)
                {
                    var p = c + west * (Terrain.TrenchTopHalfWidth + 0.24f) + along * (course * 0.27f);
                    if (terrain.DistanceToCut(1, p.X, p.Y) < 1.3f || terrain.DistanceToCut(2, p.X, p.Y) < 1.6f)
                        continue;
                    var yaw = MathF.Atan2(-along.Y, along.X) + R(-0.1f, 0.1f);
                    placements.Add(new Placement(Pick(Sandbags), Matrix4x4.CreateRotationY(yaw) *
                        Matrix4x4.CreateTranslation(p.X, terrain.GroundHeight(p.X, p.Y) + course * 0.13f - 0.02f, p.Y)));
                }
                occupied.Add((c + west * 1.15f, 0.4f));
            }
        }

        // The tree line east of the trench: dense near it, thinning out toward the east edge.
        var treeCount = 0;
        for (var attempt = 0; attempt < 6000 && treeCount < 58; attempt++)
        {
            var z = R(-40f, 40f);
            var (c, east) = AlongMain(z);
            var offset = 3.2f + 22f * MathF.Pow((float)rng.NextDouble(), 1.6f);
            var p = c + east * offset + new Vector2(R(-1.5f, 1.5f), R(-1.5f, 1.5f));
            var clearance = Clearance(p);
            if (clearance < 3.0f || !Free(p, 2.6f))
                continue;
            var name = offset < 9f ? Pick(new[] { "tree_broad_a", "tree_broad_b", "tree_tall", "tree_broad_a" }) : Pick(Trees);
            placements.Add(new Placement(name, Upright(p, R(0f, MathF.Tau), R(0.85f, 1.15f), 0.05f)));
            occupied.Add((p, 2.6f));
            treeCount++;
        }
        // A few trees on the west side near the top of the view, as in the screenshot.
        foreach (var p in new[] { new Vector2(-6.5f, -30f), new Vector2(-9f, -36f), new Vector2(-3.5f, -38f) })
            if (Free(p, 2.4f) && Clearance(p) > 3f)
            {
                placements.Add(new Placement(Pick(Trees), Upright(p, R(0f, MathF.Tau), R(0.8f, 1.05f), 0.05f)));
                occupied.Add((p, 2.4f));
            }

        // Bushes: under and between the trees, and in clumps along both lips.
        for (int attempt = 0, placed = 0; attempt < 6000 && placed < 70; attempt++)
        {
            var z = R(-38f, 38f);
            var (c, east) = AlongMain(z);
            var westSide = rng.NextDouble() < 0.22;
            var offset = westSide ? R(2.0f, 5f) : 1.9f + 20f * MathF.Pow((float)rng.NextDouble(), 1.3f);
            var p = c + (westSide ? -east : east) * offset + new Vector2(R(-1f, 1f), R(-1f, 1f));
            if (Clearance(p) < 1.7f || !Free(p, 0.7f))
                continue;
            placements.Add(new Placement(Pick(Bushes), Upright(p, R(0f, MathF.Tau), R(0.7f, 1.3f), 0.03f)));
            occupied.Add((p, 0.7f));
            placed++;
        }
        // Frosted grass tufts, mostly in the open.
        for (int attempt = 0, placed = 0; attempt < 4000 && placed < 60; attempt++)
        {
            var p = new Vector2(R(-48f, 48f), R(-34f, 34f));
            if (Clearance(p) < 1.4f || !Free(p, 0.35f))
                continue;
            placements.Add(new Placement("bush_grass", OnGround(p, R(0f, MathF.Tau), R(0.7f, 1.3f), 0.02f)));
            occupied.Add((p, 0.35f));
            placed++;
        }

        // Concertina wire on the field: a line about 7 m west of the main trench. The offset line loses its folds
        // (where a bend is tighter than the offset), then coils are laid end to end along it by 3 m chords, so
        // every coil keeps its modelled 3 m length (unit scale).
        var wireLine = new List<Vector2>();
        for (var k = 2; k + 2 < main.Count; k++)
        {
            if (MathF.Abs(main[k].Y) > 38f)
                continue;
            var t = Vector2.Normalize(main[k + 2] - main[k - 2]);
            var east = new Vector2(t.Y, -t.X);
            if (east.X < 0f)
                east = -east;
            var offset = WireOffset + 0.6f * MathF.Sin(main[k].Y * 0.21f);
            var p = main[k] - east * offset;
            if (terrain.DistanceToCut(0, p.X, p.Y) < offset - 0.6f)
                continue; // a fold on the inside of a bend
            if (wireLine.Count > 0 && Vector2.Dot(p - wireLine[^1], t) < 0.05f)
                continue; // would run backwards
            wireLine.Add(p);
        }
        foreach (var (a, b) in Chords(wireLine, WireCoilLength))
        {
            if (rng.NextDouble() < 0.1 || Clearance(a) < 3f)
                continue; // a gap cut in the wire
            var d = b - a;
            var yaw = MathF.Atan2(-d.Y, d.X);
            placements.Add(new Placement("wire_coil", Matrix4x4.CreateRotationY(yaw) *
                Matrix4x4.CreateTranslation(a.X, terrain.Height(a.X, a.Y) - 0.03f, a.Y)));
            occupied.Add(((a + b) / 2f, 1.2f));
        }

        // Tank traps: a staggered double row farther west.
        for (var z = -34f; z < 34f; z += 4.2f)
        for (var row = 0; row < 2; row++)
        {
            var (c, east) = AlongMain(z + row * 2.1f);
            var p = c - east * (15f + row * 2.6f) + new Vector2(R(-0.5f, 0.5f), R(-0.5f, 0.5f));
            if (!Free(p, 1.1f) || Clearance(p) < 4f)
                continue;
            placements.Add(new Placement("tank_trap", Upright(p, R(0f, MathF.Tau), R(0.9f, 1.1f))));
            occupied.Add((p, 1.1f));
        }

        // The power line: poles crossing the east side, wires between their insulators.
        var poles = new List<Matrix4x4>();
        foreach (var p0 in new[] { new Vector2(27f, -46f), new Vector2(30f, -19f), new Vector2(33f, 8f), new Vector2(36f, 35f) })
        {
            var p = p0;
            for (var tries = 0; tries < 20 && !Free(p, 1f); tries++)
                p += new Vector2(0.8f, 0.3f);
            var dir = Vector2.Normalize(new Vector2(3f, 27f));
            var yaw = MathF.Atan2(dir.X, dir.Y); // crossarm (model x) across the line
            var m = Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateRotationZ(R(-0.025f, 0.025f)) *
                Matrix4x4.CreateTranslation(p.X, terrain.Height(p.X, p.Y), p.Y);
            poles.Add(m);
            placements.Add(new Placement("power_pole", m));
            occupied.Add((p, 1f));
        }
        var wires = new List<(Vector3, Vector3)>();
        for (var i = 0; i + 1 < poles.Count; i++)
            foreach (var ins in PowerPoleInsulators)
                wires.Add((Vector3.Transform(ins, poles[i]), Vector3.Transform(ins, poles[i + 1])));

        // Along the lips: thrown snow with earth in it, and debris; more near the trench, both sides.
        for (int attempt = 0, placed = 0; attempt < 5000 && placed < 90; attempt++)
        {
            var z = R(-36f, 36f);
            var (c, east) = AlongMain(z);
            var side = rng.NextDouble() < 0.5 ? 1f : -1f;
            var offset = Terrain.TrenchTopHalfWidth + 0.35f + 3.2f * MathF.Pow((float)rng.NextDouble(), 2f);
            var p = c + east * side * offset + new Vector2(R(-0.4f, 0.4f), R(-0.4f, 0.4f));
            var clump = rng.NextDouble() < 0.62;
            var r = clump ? 0.5f : 0.6f;
            if (Clearance(p) < Terrain.TrenchTopHalfWidth + 0.3f + (clump ? 0.25f : 0.5f) || !Free(p, r * 0.6f))
                continue;
            var name = clump ? Pick(SnowClumps) : Pick(Debris);
            placements.Add(new Placement(name, OnGround(p, R(0f, MathF.Tau), clump ? R(0.6f, 1.3f) : R(0.85f, 1.1f), clump ? 0.06f : 0.01f)));
            occupied.Add((p, r * 0.6f));
            placed++;
        }
        // Earth and snow thrown out of the old craters.
        foreach (var (centre, radius) in terrain.Craters)
            for (var k = 0; k < 9; k++)
            {
                var a = R(0f, MathF.Tau);
                var p = centre + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius * R(1.1f, 2.3f);
                if (Clearance(p) < 1.5f)
                    continue;
                var name = k % 3 == 0 ? "debris_clods" : Pick(SnowClumps);
                placements.Add(new Placement(name, OnGround(p, R(0f, MathF.Tau), R(0.6f, 1.1f), 0.05f)));
            }

        // The tank, stopped on its own ruts in the upper left of the wide view (screenshot 1), tracks bedded in the
        // snow, with snow and earth pushed out beside the ruts. Placed after the scenery (with its own random numbers,
        // so the scenery layout stays as it was) and small things under its footprint are cleared away.
        var unitRng = new Random(seed * 4241 + 9);
        float U(float a, float b) => a + (float)unitRng.NextDouble() * (b - a);
        var (tankCentre, tankHeading) = LookTestUnits.TankStop(terrain);
        var tankYaw = Grounding.YawToward(tankHeading);
        bool UnderTank(Vector2 p, float margin)
        {
            var d = p - tankCentre;
            var along = Vector2.Dot(d, tankHeading);
            var across = Vector2.Dot(d, new Vector2(tankHeading.Y, -tankHeading.X));
            return MathF.Abs(along) < 3.9f + margin && MathF.Abs(across) < 1.75f + margin;
        }
        placements.RemoveAll(p => UnderTank(new Vector2(p.Transform.M41, p.Transform.M43), p.Model == "tank_trap" ? 1.4f : 0.6f));
        placements.Add(new Placement("tank", Grounding.Place(terrain.Height, tankCentre, tankYaw,
            Grounding.TankContacts, followSlope: true, Grounding.TankSink)));
        occupied.Add((tankCentre, 4.2f));
        var ruts = terrain.RutPath;
        for (var k = ruts.Count - 4; k > ruts.Count - 60 && k > 2; k -= 2)
        {
            var along = Vector2.Normalize(ruts[k + 1] - ruts[k - 1]);
            var across = new Vector2(along.Y, -along.X);
            foreach (var sideSign in new[] { -1f, 1f })
            {
                if (unitRng.NextDouble() < 0.45)
                    continue;
                var p = ruts[k] + across * sideSign * (Terrain.RutGauge / 2f + U(0.38f, 0.6f)) + along * U(-0.3f, 0.3f);
                if (UnderTank(p, 0.3f) || Clearance(p) < 2f)
                    continue;
                placements.Add(new Placement(SnowClumps[unitRng.Next(SnowClumps.Length)], OnGround(p, U(0f, MathF.Tau), U(0.32f, 0.55f), 0.05f)));
            }
        }

        // The squads last. They keep clear of anything big (trees, bushes, sandbags, poles, traps, wire, the tank, each
        // other); small loose things (snow clumps, debris, grass tufts) under a soldier are cleared away instead.
        var contacts = SoldierContacts.Default;
        var blocking = new List<(Vector2 P, float R)>();
        foreach (var pl in placements)
        {
            var name = pl.Model;
            var at = new Vector2(pl.Transform.M41, pl.Transform.M43);
            float? r = Trees.Contains(name) ? 0.9f : Bushes.Contains(name) ? 0.6f : Sandbags.Contains(name) ? 0.35f
                : name switch { "power_pole" => 0.6f, "tank_trap" => 1.0f, "tank" => 4.2f, _ => null };
            if (name == "wire_coil")
            {
                var end = Vector3.Transform(new Vector3(WireCoilLength, 0f, 0f), pl.Transform);
                at = (at + new Vector2(end.X, end.Z)) / 2f;
                r = 1.7f;
            }
            if (r is { } radius)
                blocking.Add((at, radius));
        }
        bool Open(Vector2 p, float r) => blocking.All(b => Vector2.Distance(b.P, p) >= b.R + r);
        foreach (var spot in LookTestUnits.Squads(terrain, contacts, Open, seed))
        {
            var radius = spot.Pose == "prone" ? 1.2f : 0.6f;
            placements.RemoveAll(pl => (SnowClumps.Contains(pl.Model) || Debris.Contains(pl.Model) || pl.Model == "bush_grass")
                && Vector2.Distance(new Vector2(pl.Transform.M41, pl.Transform.M43), spot.Position) < radius + 0.5f);
            placements.Add(new Placement(spot.Model, Grounding.Place(terrain.Height, spot.Position, spot.Yaw,
                contacts.Poses[spot.Pose], followSlope: true, Grounding.SoldierSink, contacts.Support[spot.Pose])));
            blocking.Add((spot.Position, radius));
        }

        return new LookTestScene(placements, wires);
    }

    /// <summary>Consecutive points along a polyline exactly <paramref name="chord"/> apart (straight-line distance).</summary>
    public static IEnumerable<(Vector2 A, Vector2 B)> Chords(IReadOnlyList<Vector2> line, float chord)
    {
        if (line.Count < 2)
            yield break;
        var a = line[0];
        var k = 1;
        while (k < line.Count)
        {
            // First segment that leaves the circle of radius `chord` round a; solve for the crossing point.
            while (k < line.Count && Vector2.Distance(a, line[k]) < chord)
                k++;
            if (k >= line.Count)
                yield break;
            var p = line[k - 1];
            var q = line[k];
            var d = q - p;
            var f = p - a;
            var qa = Vector2.Dot(d, d);
            var qb = 2f * Vector2.Dot(f, d);
            var qc = Vector2.Dot(f, f) - chord * chord;
            var t = (-qb + MathF.Sqrt(MathF.Max(qb * qb - 4f * qa * qc, 0f))) / (2f * qa);
            var b = p + d * Math.Clamp(t, 0f, 1f);
            yield return (a, b);
            a = b;
        }
    }

    /// <summary>The power line wires as one model: sagging tubes between each pair of insulators.</summary>
    public static Model WireModel(IReadOnlyList<(Vector3 A, Vector3 B)> spans, float sag = 0.75f, float radius = 0.007f)
    {
        var vertices = new List<MeshVertex>();
        var indices = new List<uint>();
        const int segments = 32, sides = 5;
        foreach (var (a, b) in spans)
        {
            var start = (uint)vertices.Count;
            var length = Vector3.Distance(a, b);
            for (var i = 0; i <= segments; i++)
            {
                var t = i / (float)segments;
                // Parabolic sag (close to a catenary at this tension).
                var p = Vector3.Lerp(a, b, t) - Vector3.UnitY * (sag * 4f * t * (1f - t));
                var slope = (b - a) / length - Vector3.UnitY * (sag * 4f * (1f - 2f * t) / length);
                var dir = Vector3.Normalize(slope);
                var side = Vector3.Normalize(Vector3.Cross(dir, Vector3.UnitY));
                var up = Vector3.Cross(side, dir);
                for (var s = 0; s <= sides; s++)
                {
                    var angle = s / (float)sides * MathF.Tau;
                    var n = side * MathF.Cos(angle) + up * MathF.Sin(angle);
                    vertices.Add(new MeshVertex
                    {
                        Position = p + n * radius,
                        Normal = n,
                        Tangent = new Vector4(dir, 1f),
                        Uv = new Vector2(s / (float)sides, t * length / 0.5f),
                        Color = new Vector4(0.8f, 0f, 1f, 1f),
                    });
                }
            }
            for (var i = 0; i < segments; i++)
            for (var s = 0; s < sides; s++)
            {
                var r0 = start + (uint)(i * (sides + 1) + s);
                var r1 = r0 + sides + 1;
                indices.AddRange([r0, r1, r0 + 1, r0 + 1, r1, r1 + 1]);
            }
        }
        var metal = new ModelMaterial("metal", new Vector4(0.55f, 0.55f, 0.55f, 1f), 1f, 1f, false, 0.5f, false);
        return Model.FromParts("power_wires", [metal], [new ModelPart(0, vertices.ToArray(), indices.ToArray())]);
    }
}
