using System.Numerics;

namespace WinterLine.Scene;

/// <summary>
/// The look-test ground: a 100 x 70 m detailed patch (centred on the origin) inside a coarser 600 x 600 m
/// surround, so no edge shows even at the widest zoom. A trench winds through it in smooth curves from the top
/// of the wide view to its lower right, as in the reference, and runs on off both edges of the terrain; a
/// ploughed field lies west of it.
/// Heights are in metres; X right, Z toward the camera at yaw 0, Y up.
/// <para>
/// The ground is drawn by two meshes: the terrain mesh draws <see cref="GroundHeight"/> (the ground as if every
/// trench were roofed over at its lip) and cuts the trench out where <see cref="DistanceToTrench"/> is below
/// <see cref="TrenchTopHalfWidth"/>; the trench mesh draws the cut (floor and walls). Together they draw
/// exactly <see cref="Height"/>.
/// </para>
/// </summary>
public sealed class Terrain
{
    public const float PatchHalfX = 50f;
    public const float PatchHalfZ = 35f;
    public const float OuterHalfX = 300f;
    public const float OuterHalfZ = 300f;

    /// <summary>Trench floor depth below the surrounding ground (before the spoil berm is added).</summary>
    public const float TrenchDepth = 1.7f;
    /// <summary>The floor is flat out to this distance from the centreline; the wall starts here.</summary>
    public const float TrenchFloorHalfWidth = 0.62f;
    /// <summary>The wall reaches the lip here: a straight, battered (about 82 degree) revetment wall.</summary>
    public const float TrenchTopHalfWidth = 0.86f;
    /// <summary>Beyond this distance from a trench centreline the trench no longer shapes the ground.</summary>
    public const float TrenchInfluence = 3.4f;
    /// <summary>Furrow rows, measured on screenshot 1.</summary>
    public const float FurrowSpacing = 0.7f;
    /// <summary>Radius of the machine-gun pit's floor centre disc (the floor itself reaches this plus the floor half width).</summary>
    public const float PitRadius = 1.0f;

    /// <summary>Cuts: 0 = main trench, 1 = spur, 2 = pit. A lower index wins where two floors overlap.</summary>
    public const int CutCount = 3;

    private const float DistanceCap = 8f;
    private const float BucketSize = 4f;

    private readonly int _seed;
    private readonly List<Vector2[]> _trenches = [];
    private readonly Vector2 _pitCentre;
    private readonly SegmentIndex[] _cutIndex;
    private readonly SegmentIndex _rutIndex;
    private readonly Vector2[] _rutPath;
    private readonly List<(Vector2 Centre, float Radius)> _craters = [];

    // Along the furrows, as seen in screenshot 1 (rows run from upper left to lower right on screen).
    private static readonly Vector2 FurrowAlong = Vector2.Normalize(new Vector2(0.523f, 0.852f));
    private static readonly Vector2 FurrowAcross = new(FurrowAlong.Y, -FurrowAlong.X);

    // The field's east edge, a line from the top of the wide view to its bottom.
    private static readonly Vector2 FieldEdgeA = new(-12.4f, -30.7f);
    private static readonly Vector2 FieldEdgeB = new(1.5f, 30.7f);

    /// <summary>Every trench centreline: the main trench first, then the spur to the pit.</summary>
    public IReadOnlyList<IReadOnlyList<Vector2>> Trenches => _trenches;

    /// <summary>The main trench centreline, densely sampled (about every 0.25 m).</summary>
    public IReadOnlyList<Vector2> TrenchCentreline => _trenches[0];

    /// <summary>Shell craters dug so far (centre on the ground plane, radius in metres).</summary>
    public IReadOnlyList<(Vector2 Centre, float Radius)> Craters => _craters;

    /// <summary>Centre line of the tank's track ruts (every 0.5 m), from where it came onto the field to where it
    /// stopped; the ruts are <see cref="RutGauge"/> apart, one each side of this line.</summary>
    public IReadOnlyList<Vector2> RutPath => _rutPath;

    /// <summary>Track centre to track centre of the look test's tank (tools/blender/build_tank.py GAUGE).</summary>
    public const float RutGauge = 2.6f;

    /// <summary>Centre of the round machine-gun pit at the end of the spur.</summary>
    public Vector2 PitCentre => _pitCentre;

    /// <summary>Spacing of the centreline samples.</summary>
    public const float CentrelineStep = 0.25f;

    private Terrain(int seed)
    {
        _seed = seed;

        // Traced from screenshot 1 at the wide preset (about 27 px per metre): smooth S-bends, no zig-zags.
        // Both ends run past the edge of the 600 m terrain, so no camera can see where the trench stops.
        Vector2[] control =
        [
            new(-24f, -312f), new(-14f, -200f), new(-12f, -120f), new(-7f, -62f), new(-3.2f, -36f),
            new(-1.4f, -29.5f), new(0.4f, -26.8f), new(1.5f, -22.2f), new(1.8f, -16.5f), new(3.3f, -12.5f),
            new(6.9f, -9.7f), new(9.9f, -6.8f), new(11.7f, -3.4f), new(12.4f, 0f), new(11.4f, 3.4f),
            new(12.0f, 6.8f), new(14.2f, 9.1f), new(17.5f, 11.4f), new(20.4f, 14.3f), new(21.9f, 17.7f),
            new(22.4f, 23.0f), new(23.6f, 32f), new(26.5f, 46f), new(30f, 72f), new(28f, 120f),
            new(35f, 200f), new(42f, 312f),
        ];
        var main = Resample(CatmullRom(control, CentrelineStep), CentrelineStep);
        _trenches.Add(main);

        // A short spur west to a round pit (a machine-gun position), joined at the main trench.
        _pitCentre = new Vector2(3.3f, -2.3f);
        var join = main.MinBy(p => Vector2.DistanceSquared(p, new Vector2(10.6f, -1.6f)));
        _trenches.Add(Resample(CatmullRom([join, Vector2.Lerp(join, _pitCentre, 0.5f) + new Vector2(0f, 0.6f), _pitCentre],
            CentrelineStep), CentrelineStep));

        _cutIndex = [new SegmentIndex([_trenches[0]]), new SegmentIndex([_trenches[1]])];

        // The tank's ruts across the field: two lines a track gauge apart, from the bottom-left edge of the patch to
        // where it stands in the upper left of the wide view (screenshot 1), swinging past the old craters.
        _rutPath = Resample(CatmullRom([new(-47f, 33f), new(-36.5f, 13f), new(-27.5f, -2f), new(-23.6f, -10.2f), new(-19.9f, -12.1f), new(-15.5f, -14.35f)], 0.5f), 0.5f);
        _rutIndex = new SegmentIndex([Offset(_rutPath, RutGauge / 2f), Offset(_rutPath, -RutGauge / 2f)]);
    }

    public static Terrain Generate(int seed)
    {
        var terrain = new Terrain(seed);

        // A few old shell craters in the open, away from the trench.
        var rng = new Rng(seed * 7919 + 17);
        for (var placed = 0; placed < 4;)
        {
            var centre = new Vector2(rng.Range(-44f, 44f), rng.Range(-30f, 30f));
            var radius = rng.Range(1.5f, 2.8f);
            if (terrain.DistanceToTrench(centre.X, centre.Y) < radius * 2f + 3f)
                continue;
            terrain.AddCrater(centre, radius);
            placed++;
        }

        return terrain;
    }

    /// <summary>Digs a shell crater that is there from the start (the approved stage 1 craters): a bowl about 0.2 r
    /// deep with a raised rim, and scorches the ground. Craters made during the scene are <see cref="Marks"/>.</summary>
    public void AddCrater(Vector2 centre, float radius)
    {
        if (!(radius > 0f) || !float.IsFinite(centre.X) || !float.IsFinite(centre.Y))
            throw new ArgumentOutOfRangeException(nameof(radius), "A crater needs a finite centre and a positive radius.");
        _craters.Add((centre, radius));
    }

    /// <summary>The ground surface, trenches included: what the terrain and trench meshes draw together, before any
    /// mark of the battle (<see cref="HeightAt"/>).</summary>
    public float Height(float x, float z) =>
        GroundHeight(x, z) + TrenchCut(DistanceToTrench(x, z));

    /// <summary>The marks the battle leaves (craters, tracks, burns), as a function of time; none until set.</summary>
    public GroundMarks? Marks { get; set; }

    /// <summary>
    /// The ground at a time: <see cref="Height"/> plus the craters dug by then (<see cref="GroundMarks.HeightOffset"/>).
    /// Drawing, grounding (soldiers, vehicles, falls) and debris all use it, so they agree at every time.
    /// </summary>
    public float HeightAt(float x, float z, float time) =>
        Height(x, z) + (Marks?.HeightOffset(x, z, time) ?? 0f);

    /// <summary><see cref="HeightAt"/> as a height function for one time.</summary>
    public Func<float, float, float> HeightFunc(float time) =>
        Marks is null ? Height : (x, z) => HeightAt(x, z, time);

    /// <summary>The highest the ground ever is at a point over the loop (the camera keeps clear of it).</summary>
    public float CameraHeight(float x, float z) => Height(x, z) + (Marks?.MaxRaise(x, z) ?? 0f);

    /// <summary>
    /// The ground as if every trench were roofed over at its lip: equal to <see cref="Height"/> wherever
    /// <see cref="DistanceToTrench"/> is at least <see cref="TrenchTopHalfWidth"/>. The terrain mesh draws this.
    /// </summary>
    public float GroundHeight(float x, float z)
    {
        var p = new Vector2(x, z);
        var detail = PatchFade(x, z);

        var h = 0.35f * (Noise(p / 40f, 1) - 0.5f) * 2f
            + 0.12f * (Noise(p / 12f, 2) - 0.5f) * 2f
            + detail * 0.04f * (Noise(p / 2.5f, 3) - 0.5f) * 2f;

        // Ploughed furrows: low ridges, only on the detailed patch (the coarse surround cannot show them).
        var furrow = FurrowMask(p);
        if (furrow > 0f && detail > 0f)
        {
            var phase = Vector2.Dot(p, FurrowAcross) / FurrowSpacing * MathF.Tau;
            h += detail * furrow * 0.06f * (0.5f + 0.5f * MathF.Cos(phase));
        }

        if (detail > 0f)
            h -= detail * 0.08f * RutCore(p);

        h += SpoilBerm(p);

        foreach (var (centre, radius) in _craters)
        {
            var s = Vector2.Distance(p, centre) / radius;
            if (s > 2.2f)
                continue;
            // Shallow (screenshot 3's craters are scoops, not pits): about 0.2 r deep.
            var bowl = s < 1f ? -0.2f * radius * (1f - s * s) * (1f - s * s) : 0f;
            var rimT = (s - 1.05f) / 0.28f;
            h += bowl + 0.12f * radius * MathF.Exp(-rimT * rimT);
        }

        return h;
    }

    /// <summary>r = trench mud, g = wheel rut, b = crater / scorch, a = furrow strength; each in [0, 1].</summary>
    public Vector4 Masks(float x, float z)
    {
        var p = new Vector2(x, z);
        var d = DistanceToTrench(x, z);

        var mud = 1f - SmoothStep(TrenchTopHalfWidth, TrenchTopHalfWidth + 0.3f, d);
        var spoil = 0.45f * (1f - SmoothStep(1.1f, 2.6f, d)) * (0.5f + 0.5f * Noise(p / 1.5f, 4));
        var trench = MathF.Max(mud, spoil);

        // Scorched bowl inside the crater, then thrown earth fading out to 2 to 3 radii, ragged at the edge.
        var scorch = 0f;
        foreach (var (centre, radius) in _craters)
        {
            var s = Vector2.Distance(p, centre) / radius;
            var edge = 2.1f + 0.8f * Noise(p / 0.9f, 5);
            scorch = MathF.Max(scorch, 1f - SmoothStep(0.85f, edge, s));
        }

        return new Vector4(Clamp01(trench), Clamp01(RutCore(p)), Clamp01(scorch), Clamp01(FurrowMask(p)));
    }

    /// <summary>
    /// Distance to the nearest trench floor centre, over all cuts (the pit counts as a disc of
    /// <see cref="PitRadius"/>); capped at 8 m.
    /// </summary>
    public float DistanceToTrench(float x, float z)
    {
        var best = DistanceCap;
        for (var cut = 0; cut < CutCount; cut++)
            best = MathF.Min(best, DistanceToCut(cut, x, z));
        return best;
    }

    /// <summary>Like <see cref="DistanceToTrench"/>, for one cut only (0 main trench, 1 spur, 2 pit).</summary>
    public float DistanceToCut(int cut, float x, float z)
    {
        var p = new Vector2(x, z);
        return cut switch
        {
            0 or 1 => _cutIndex[cut].Distance(p),
            2 => MathF.Min(DistanceCap, MathF.Max(0f, Vector2.Distance(p, _pitCentre) - PitRadius)),
            _ => throw new ArgumentOutOfRangeException(nameof(cut)),
        };
    }

    /// <summary>
    /// The trench profile below <see cref="GroundHeight"/>: a flat floor <see cref="TrenchDepth"/> down, then a
    /// straight wall up to the lip, then nothing.
    /// </summary>
    public static float TrenchCut(float distance)
    {
        if (distance >= TrenchTopHalfWidth)
            return 0f;
        var wall = Clamp01((distance - TrenchFloorHalfWidth) / (TrenchTopHalfWidth - TrenchFloorHalfWidth));
        return -TrenchDepth * (1f - wall);
    }

    /// <summary>A low spoil berm beside the lip that fades out by <see cref="TrenchInfluence"/>.</summary>
    private float SpoilBerm(Vector2 p)
    {
        var d = DistanceToTrench(p.X, p.Y);
        if (d >= TrenchInfluence || d <= TrenchTopHalfWidth)
            return 0f;
        var bermT = (d - TrenchTopHalfWidth) / (TrenchInfluence - TrenchTopHalfWidth);
        return 0.12f * MathF.Sin(MathF.PI * bermT) * (0.6f + 0.4f * Noise(p / 3f, 6));
    }

    private float FurrowMask(Vector2 p)
    {
        // Positive west of the field edge.
        var edge = FieldEdgeB - FieldEdgeA;
        var west = (edge.X * (p.Y - FieldEdgeA.Y) - edge.Y * (p.X - FieldEdgeA.X)) / edge.Length();
        var field = SmoothStep(0f, 3f, west);
        var clearOfTrench = SmoothStep(1.5f, 4f, DistanceToTrench(p.X, p.Y));
        return field * clearOfTrench;
    }

    private float RutCore(Vector2 p)
    {
        // Each rut is about 0.45 m wide.
        return 1f - SmoothStep(0.15f, 0.3f, _rutIndex.Distance(p));
    }

    private static Vector2[] Offset(Vector2[] line, float by)
    {
        var result = new Vector2[line.Length];
        for (var i = 0; i < line.Length; i++)
        {
            var t = Vector2.Normalize(line[Math.Min(i + 1, line.Length - 1)] - line[Math.Max(i - 1, 0)]);
            result[i] = line[i] + new Vector2(-t.Y, t.X) * by;
        }

        return result;
    }

    /// <summary>1 inside the detailed patch, fading to 0 over its outer 5 m.</summary>
    private static float PatchFade(float x, float z)
    {
        var inside = MathF.Min(PatchHalfX - MathF.Abs(x), PatchHalfZ - MathF.Abs(z));
        return SmoothStep(0f, 5f, inside);
    }

    /// <summary>Polyline segments bucketed on a 4 m grid, for fast "distance to the nearest line, capped at 8 m".</summary>
    private sealed class SegmentIndex
    {
        private readonly List<(Vector2 A, Vector2 B)> _segments = [];
        private readonly List<int>?[] _buckets;
        private readonly int _countX;
        private readonly int _countZ;

        public SegmentIndex(IEnumerable<IReadOnlyList<Vector2>> lines)
        {
            foreach (var line in lines)
                for (var i = 0; i + 1 < line.Count; i++)
                    _segments.Add((line[i], line[i + 1]));

            _countX = (int)MathF.Ceiling(OuterHalfX * 2f / BucketSize);
            _countZ = (int)MathF.Ceiling(OuterHalfZ * 2f / BucketSize);
            _buckets = new List<int>?[_countX * _countZ];
            for (var s = 0; s < _segments.Count; s++)
            {
                var (a, b) = _segments[s];
                var min = Vector2.Min(a, b) - new Vector2(DistanceCap);
                var max = Vector2.Max(a, b) + new Vector2(DistanceCap);
                for (var bx = BucketX(min.X); bx <= BucketX(max.X); bx++)
                for (var bz = BucketZ(min.Y); bz <= BucketZ(max.Y); bz++)
                    (_buckets[bz * _countX + bx] ??= []).Add(s);
            }
        }

        public float Distance(Vector2 p)
        {
            var best = DistanceCap;
            if (MathF.Abs(p.X) >= OuterHalfX || MathF.Abs(p.Y) >= OuterHalfZ)
                return best;
            var bucket = _buckets[BucketZ(p.Y) * _countX + BucketX(p.X)];
            if (bucket is null)
                return best;
            foreach (var s in bucket)
            {
                var (a, b) = _segments[s];
                best = MathF.Min(best, SegmentDistance(p, a, b));
            }

            return best;
        }

        private int BucketX(float x) => Math.Clamp((int)((x + OuterHalfX) / BucketSize), 0, _countX - 1);
        private int BucketZ(float z) => Math.Clamp((int)((z + OuterHalfZ) / BucketSize), 0, _countZ - 1);
    }

    /// <summary>Smooth value noise in [0, 1], different per seed and per layer.</summary>
    private float Noise(Vector2 p, int layer)
    {
        var x0 = MathF.Floor(p.X);
        var z0 = MathF.Floor(p.Y);
        var fx = p.X - x0;
        var fz = p.Y - z0;
        var ix = (int)x0;
        var iz = (int)z0;
        var a = Hash(ix, iz, layer);
        var b = Hash(ix + 1, iz, layer);
        var c = Hash(ix, iz + 1, layer);
        var d = Hash(ix + 1, iz + 1, layer);
        var u = fx * fx * (3f - 2f * fx);
        var v = fz * fz * (3f - 2f * fz);
        return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
    }

    private float Hash(int x, int z, int layer)
    {
        unchecked
        {
            var h = (uint)(x * 374761393 + z * 668265263 + _seed * 1274126177 + layer * 1911520717);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }

    internal static List<Vector2> CatmullRom(Vector2[] points, float step)
    {
        var result = new List<Vector2>();
        for (var i = 0; i + 1 < points.Length; i++)
        {
            var p0 = points[Math.Max(i - 1, 0)];
            var p1 = points[i];
            var p2 = points[i + 1];
            var p3 = points[Math.Min(i + 2, points.Length - 1)];
            var count = Math.Max(1, (int)(Vector2.Distance(p1, p2) / step * 2f));
            for (var k = 0; k < count; k++)
            {
                var t = k / (float)count;
                var t2 = t * t;
                var t3 = t2 * t;
                result.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
                    + (3f * p1 - p0 - 3f * p2 + p3) * t3));
            }
        }

        result.Add(points[^1]);
        return result;
    }

    /// <summary>Evenly spaced points along a polyline.</summary>
    internal static Vector2[] Resample(IReadOnlyList<Vector2> line, float step)
    {
        var result = new List<Vector2> { line[0] };
        var carried = 0f;
        for (var i = 0; i + 1 < line.Count; i++)
        {
            var a = line[i];
            var b = line[i + 1];
            var length = Vector2.Distance(a, b);
            var at = step - carried;
            while (at <= length)
            {
                result.Add(Vector2.Lerp(a, b, at / length));
                at += step;
            }

            carried = length - (at - step);
        }

        if (Vector2.Distance(result[^1], line[^1]) > step * 0.25f)
            result.Add(line[^1]);
        return result.ToArray();
    }

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var lengthSquared = ab.LengthSquared();
        var t = lengthSquared > 0f ? Math.Clamp(Vector2.Dot(p - a, ab) / lengthSquared, 0f, 1f) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        var t = Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static float Clamp01(float x) => Math.Clamp(x, 0f, 1f);

    /// <summary>Small deterministic generator (xorshift), so a seed means the same scene on every machine.</summary>
    private struct Rng(int seed)
    {
        private uint _state = (uint)seed * 2654435761u | 1u;

        public float Range(float min, float max)
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return min + (max - min) * ((_state & 0xFFFFFF) / 16777216f);
        }
    }
}
