using System.Numerics;
using WinterLine.Anim;

namespace WinterLine.Scene;

/// <summary>What a ground mark does: a crater (height, thrown earth, scorch), a track (trodden snow: footprints, wheel
/// ruts), fragment pepper (an airburst's peppered snow), or a burn (the snow melting round a burning wreck, its scorch
/// and debris marks).</summary>
public enum MarkKind : byte { Crater, Track, Pepper, Burn }

/// <summary>
/// One mark on the ground, from <see cref="Time"/> on. Craters grow to full size over <see cref="GroundMarks.GrowSeconds"/>;
/// every other mark appears at once. Sizes in metres; angles in radians (atan2(z, x) on the ground plane).
/// </summary>
public sealed record GroundMark(MarkKind Kind, float Time, Vector2 Centre)
{
    /// <summary>Crater: radius of the bowl; pepper and burn: outer radius of the peppered or melted ground.</summary>
    public float Radius { get; init; }
    /// <summary>Crater: depth of the bowl and height of the rim.</summary>
    public float Depth { get; init; }
    public float Rim { get; init; }
    /// <summary>Crater: line of flight; the bowl is stretched along it and the earth is thrown further that way.</summary>
    public float Azimuth { get; init; }
    public float Stretch { get; init; } = 1f;
    public float Lobe { get; init; }
    /// <summary>Crater: how far its thrown earth reaches (x the stage 1 crater's 2 to 3 radii).</summary>
    public float DirtReach { get; init; } = 1f;
    /// <summary>Crater: soot in the bowl (0..1); burn: radius of the scorched ground under the wreck.</summary>
    public float Scorch { get; init; }
    /// <summary>Burn: radius of the debris pepper round the wreck.</summary>
    public float PepperRadius { get; init; }
    /// <summary>Track: heading, half length and half width of the print, and how trodden (0..1).</summary>
    public float Yaw { get; init; }
    public float HalfLength { get; init; }
    public float HalfWidth { get; init; }
    public float Strength { get; init; }

    /// <summary>When the mark is complete (craters grow; the rest appear at once).</summary>
    public float Complete => Kind == MarkKind.Crater ? Time + GroundMarks.GrowSeconds : Time;

    /// <summary>How far from <see cref="Centre"/> the mark changes the ground at all (height or masks).</summary>
    public float Reach => Kind switch
    {
        MarkKind.Crater => Radius * (2.2f * Stretch + 0.3f * (Stretch - 1f)) + Radius * 2.9f * DirtReach * (1f + Lobe),
        MarkKind.Track => MathF.Max(HalfLength, HalfWidth),
        MarkKind.Pepper => Radius,
        _ => MathF.Max(Radius, MathF.Max(Scorch, PepperRadius)) * 1.1f,
    };
}

/// <summary>A regular grid of texels over the detailed patch (texel centres on the grid points).</summary>
public readonly record struct GroundGrid(float OriginX, float OriginZ, float Step, int Width, int Height)
{
    public float X(int i) => OriginX + i * Step;
    public float Z(int j) => OriginZ + j * Step;

    /// <summary>Texel rectangle [X0, X1) x [Z0, Z1) covering a disc, clipped to the grid (may be empty).</summary>
    public GroundRect Cover(Vector2 centre, float radius) => new(
        Math.Clamp((int)MathF.Floor((centre.X - radius - OriginX) / Step), 0, Width),
        Math.Clamp((int)MathF.Floor((centre.Y - radius - OriginZ) / Step), 0, Height),
        Math.Clamp((int)MathF.Ceiling((centre.X + radius - OriginX) / Step) + 1, 0, Width),
        Math.Clamp((int)MathF.Ceiling((centre.Y + radius - OriginZ) / Step) + 1, 0, Height));
}

/// <summary>Texel rectangle [X0, X1) x [Z0, Z1).</summary>
public readonly record struct GroundRect(int X0, int Z0, int X1, int Z1)
{
    public bool IsEmpty => X1 <= X0 || Z1 <= Z0;
    public int Area => IsEmpty ? 0 : (X1 - X0) * (Z1 - Z0);
    public GroundRect Union(GroundRect o) => IsEmpty ? o : o.IsEmpty ? this
        : new(Math.Min(X0, o.X0), Math.Min(Z0, o.Z0), Math.Max(X1, o.X1), Math.Max(Z1, o.Z1));
    public bool Overlaps(GroundRect o) => !IsEmpty && !o.IsEmpty && X0 < o.X1 && o.X0 < X1 && Z0 < o.Z1 && o.Z0 < Z1;
}

/// <summary>
/// The marks the battle leaves on the ground, as a pure function of time: craters dug by impacts at their time (size
/// and shape from the munition table and fuze), scorch and thrown earth by direction, an airburst's peppered snow,
/// trodden snow behind soldiers and wheel ruts behind vehicles as they move, and the melting ring, scorch and debris
/// marks round a burning wreck. Only craters change the height; the rest are masks for the ground shader. A loop or a
/// replay is simply an earlier time: nothing carries over. Craters never reach the trench (its walls and floor stay as
/// built) and fade out at the edge of the detailed patch.
/// </summary>
public sealed class GroundMarks
{
    /// <summary>A crater grows to its full size over this long after the impact.</summary>
    public const float GrowSeconds = 0.08f;
    /// <summary>The drawn bowl is the apparent crater (after fallback), this share of the table's true depth.</summary>
    public const float ApparentDepth = 0.6f;

    /// <summary>Height offsets: one texel per vertex of the 0.125 m patch grid of <see cref="TerrainMesh"/>.</summary>
    public static readonly GroundGrid HeightGrid = new(-Terrain.PatchHalfX, -Terrain.PatchHalfZ, 0.125f,
        (int)(Terrain.PatchHalfX * 2f / 0.125f) + 1, (int)(Terrain.PatchHalfZ * 2f / 0.125f) + 1);
    /// <summary>Masks: twice as fine (footprints are a few texels).</summary>
    public static readonly GroundGrid MaskGrid = new(-Terrain.PatchHalfX, -Terrain.PatchHalfZ, 0.0625f,
        (int)(Terrain.PatchHalfX * 2f / 0.0625f) + 1, (int)(Terrain.PatchHalfZ * 2f / 0.0625f) + 1);

    private readonly Terrain _terrain;
    private readonly GroundMark[] _craters;
    private readonly Dictionary<GroundMark, (Vector2 At, float Radius)[]> _anchors = new(ReferenceEqualityComparer.Instance);

    /// <summary>Craters leave this much ground untouched round each anchor (a prop standing there), fading to their full
    /// depth over the next metres: the prop stays on its ground instead of floating over a new hole.</summary>
    public const float AnchorFade = 0.9f;

    /// <summary>Every mark, ordered by the time it is complete (ties keep their given order).</summary>
    public IReadOnlyList<GroundMark> Marks { get; }

    /// <param name="anchors">Where props stand (ground point, radius of their base): craters keep the ground under them.</param>
    public GroundMarks(Terrain terrain, IEnumerable<GroundMark> marks, IEnumerable<(Vector2 At, float Radius)>? anchors = null)
    {
        _terrain = terrain;
        Marks = marks.Select((m, i) => (m, i)).OrderBy(p => p.m.Complete).ThenBy(p => p.i).Select(p => p.m).ToArray();
        foreach (var m in Marks)
            if (!float.IsFinite(m.Time) || !float.IsFinite(m.Centre.X) || !float.IsFinite(m.Centre.Y))
                throw new ArgumentException($"A ground mark needs a finite time and place (got {m.Kind} at {m.Time} s, {m.Centre}).");
        _craters = Marks.Where(m => m.Kind == MarkKind.Crater).ToArray();
        var anchorList = anchors?.ToArray() ?? [];
        foreach (var c in _craters)
        {
            var reach = HeightReach(c);
            _anchors[c] = anchorList.Where(a => Vector2.Distance(a.At, c.Centre) < reach + a.Radius + AnchorFade).ToArray();
        }
    }

    /// <summary>How far a crater changes the height.</summary>
    public static float HeightReach(GroundMark m) => m.Radius * (2.2f * m.Stretch + 0.3f * (m.Stretch - 1f));

    public static GroundMarks None(Terrain terrain) => new(terrain, []);

    /// <summary>How much of a mark shows <paramref name="age"/> seconds after its time (0 before it).</summary>
    public static float Weight(GroundMark m, float age)
    {
        if (age < 0f)
            return 0f;
        if (m.Kind != MarkKind.Crater || age >= GrowSeconds)
            return 1f;
        var x = age / GrowSeconds;
        return x * x * (3f - 2f * x);
    }

    /// <summary>Height added to <see cref="Terrain.Height"/> at a point and time (metres; craters only).</summary>
    public float HeightOffset(float x, float z, float time)
    {
        var sum = 0f;
        foreach (var m in _craters)
        {
            var w = Weight(m, time - m.Time);
            if (w > 0f)
                sum += w * CraterHeight(m, x, z);
        }
        return sum;
    }

    /// <summary>The highest the craters' rims ever raise a point (camera clearance).</summary>
    public float MaxRaise(float x, float z)
    {
        var sum = 0f;
        foreach (var m in _craters)
            sum += MathF.Max(0f, CraterHeight(m, x, z));
        return sum;
    }

    /// <summary>
    /// The masks at a point and time: x thrown earth (crater shading), y trodden snow (tracks), z soot (scorch, and
    /// peppered fragments and debris at low values), w melted snow; each in [0, 1], the strongest mark wins.
    /// </summary>
    public Vector4 MaskAt(float x, float z, float time)
    {
        var result = Vector4.Zero;
        foreach (var m in Marks)
        {
            var w = Weight(m, time - m.Time);
            if (w <= 0f)
                continue;
            var d = new Vector2(x, z) - m.Centre;
            if (d.LengthSquared() > m.Reach * m.Reach)
                continue;
            result = Vector4.Max(result, Mask(m, x, z) * w);
        }
        return result;
    }

    // ------------------------------------------------------------------------------------------------ shapes

    /// <summary>Height of a full-grown crater at a point, faded away near the trench and the patch edge. A crater of
    /// radius r with depth 0.2 r and rim 0.12 r (no stretch) is exactly the stage 1 crater (<see cref="Terrain.AddCrater"/>).</summary>
    public float CraterHeight(GroundMark m, float x, float z)
    {
        var s = CraterS(m, x, z, out _);
        if (s > 2.2f)
            return 0f;
        var bowl = s < 1f ? -m.Depth * (1f - s * s) * (1f - s * s) : 0f;
        var rimT = (s - 1.05f) / 0.28f;
        var h = bowl + m.Rim * MathF.Exp(-rimT * rimT);
        return h == 0f ? 0f : h * Fade(x, z) * AnchorFactor(m, x, z);
    }

    private float AnchorFactor(GroundMark m, float x, float z)
    {
        if (!_anchors.TryGetValue(m, out var anchors) || anchors.Length == 0)
            return 1f;
        var f = 1f;
        foreach (var (at, radius) in anchors)
            f = MathF.Min(f, SmoothStep(radius, radius + AnchorFade, Vector2.Distance(new Vector2(x, z), at)));
        return f;
    }

    /// <summary>1 where craters may change the ground; 0 at the trench lip and inside it (walls and floor stay as built)
    /// and at the edge of the detailed patch.</summary>
    public float Fade(float x, float z)
    {
        var inside = MathF.Min(Terrain.PatchHalfX - MathF.Abs(x), Terrain.PatchHalfZ - MathF.Abs(z));
        if (inside <= 0f)
            return 0f;
        var edge = SmoothStep(0f, 2f, inside);
        var lip = Terrain.TrenchTopHalfWidth + 0.05f;
        var d = _terrain.DistanceToTrench(x, z);
        return edge * SmoothStep(lip, lip + 1.2f, d);
    }

    /// <summary>Distance in crater radii (stretched along the flight), and the cosine of the bearing to the flight.</summary>
    private static float CraterS(GroundMark m, float x, float z, out float along)
    {
        var (sin, cos) = MathF.SinCos(m.Azimuth);
        var rx = x - m.Centre.X;
        var rz = z - m.Centre.Y;
        var u = rx * cos + rz * sin;
        var v = rx * sin - rz * cos;
        var length = MathF.Sqrt(rx * rx + rz * rz);
        along = length > 1e-4f ? u / length : 0f;
        u -= 0.3f * m.Radius * (m.Stretch - 1f);
        return MathF.Sqrt(u / m.Stretch * (u / m.Stretch) + v * v) / m.Radius;
    }

    /// <summary>A full-weight mark's masks at a point (see <see cref="MaskAt"/>).</summary>
    public static Vector4 Mask(GroundMark m, float x, float z)
    {
        var p = new Vector2(x, z);
        switch (m.Kind)
        {
            case MarkKind.Crater:
            {
                var s = CraterS(m, x, z, out var along);
                var reach = m.DirtReach * (1f + m.Lobe * MathF.Max(0f, along));
                var sd = s / reach;
                // As the stage 1 crater: scorched bowl, thrown earth fading out to 2 to 3 radii, ragged at the edge.
                var edge = 2.1f + 0.8f * Noise(p / 0.9f, 5);
                var earth = 1f - SmoothStep(0.85f, edge, sd);
                var soot = m.Scorch * (1f - SmoothStep(0.15f, 1.3f + 0.5f * Noise(p / 0.7f, 6), s));
                // Fragments and clods peppering the snow beyond the thrown earth.
                var pepper = 0.3f * (1f - SmoothStep(1.6f, 3.4f, sd));
                return new Vector4(earth, 0f, MathF.Max(soot, pepper), 0f);
            }
            case MarkKind.Track:
            {
                var (sin, cos) = MathF.SinCos(m.Yaw);
                var d = p - m.Centre;
                var a = (d.X * cos + d.Y * sin) / m.HalfLength;
                var b = (d.X * sin - d.Y * cos) / m.HalfWidth;
                return new Vector4(0f, m.Strength * (1f - SmoothStep(0.55f, 1f, MathF.Sqrt(a * a + b * b))), 0f, 0f);
            }
            case MarkKind.Pepper:
            {
                var r = Vector2.Distance(p, m.Centre) / m.Radius;
                return new Vector4(0f, 0f, 0.36f * (1f - SmoothStep(0.35f, 1f, r + 0.15f * (Noise(p / 1.7f, 7) - 0.5f))), 0f);
            }
            default:
            {
                var r = Vector2.Distance(p, m.Centre);
                var n = Noise(p / 1.3f, 8) - 0.5f;
                // Soft and partial (the user, 2026-11-30: slower and more subtle): wet, thinned snow more than bare ground.
                var melt = MeltStrength * (1f - SmoothStep(0.45f, 1f, r / m.Radius + 0.18f * n));
                var scorch = 0.9f * (1f - SmoothStep(0.45f, 1f, r / m.Scorch + 0.25f * n));
                var pepper = 0.3f * (1f - SmoothStep(0.55f, 1f, r / m.PepperRadius + 0.2f * n));
                return new Vector4(0f, 0f, MathF.Max(scorch, pepper), melt);
            }
        }
    }

    // ------------------------------------------------------------------------------------------------ building marks

    /// <summary>Burn stamps round a burning wreck: every half second the melted ring grows toward its full size.</summary>
    public const float BurnStep = 0.5f, MeltRadius = 4.2f, BurnScorch = 3.0f, BurnPepper = 7.5f;
    /// <summary>The melted ring starts at <see cref="MeltStart"/> of its full radius and grows toward it with this time
    /// constant (seconds); its strongest melt is <see cref="MeltStrength"/>.</summary>
    public const float MeltSeconds = 16f, MeltStart = 0.25f, MeltStrength = 0.75f;

    /// <summary>The marks of one timeline event (none for those that leave nothing, and for the approved stage 1
    /// placements, whose craters are dug at load: they exist before the reference time).</summary>
    public static IEnumerable<GroundMark> FromEvent(TimelineEvent e, float loopEnd)
    {
        var at = new Vector2(e.Position.X, e.Position.Z);
        if (e.Kind == EventKind.VehicleKill)
        {
            for (var age = 0f; e.Time + age < loopEnd; age += BurnStep)
                yield return new GroundMark(MarkKind.Burn, e.Time + age, at)
                {
                    Radius = MeltRadius * e.Scale * (MeltStart + (1f - MeltStart) * (1f - MathF.Exp(-age / MeltSeconds))),
                    Scorch = BurnScorch * e.Scale, PepperRadius = BurnPepper * e.Scale,
                };
            yield break;
        }
        if (e.Kind != EventKind.ShellImpact || e.Authored is not null || e.Munition is null)
            yield break;
        var look = e.Look();
        if (e.Fuze == Fuze.Airburst)
        {
            // Fragments pepper the snow below the burst.
            yield return new GroundMark(MarkKind.Pepper, e.Time + 0.05f, at) { Radius = look.Radius * 1.1f * e.Scale };
            yield break;
        }
        if (look.CraterRadius <= 0f)
            yield break;
        var r = look.CraterRadius * e.Scale;
        var buried = e.Fuze == Fuze.Delay || Munitions.Get(e.Munition).Kind == "mine";
        var angle = e.AngleDeg;
        var hasFlight = new Vector2(e.Direction.X, e.Direction.Z).LengthSquared() > 1e-6f;
        // Flat fire digs a longer bowl and throws its earth on along the flight; a steep fall is near round.
        var (stretch, lobe) = !hasFlight || angle >= 70f ? (1f, 0f) : angle < 35f ? (1.35f, 0.8f) : (1.12f, 0.4f);
        yield return new GroundMark(MarkKind.Crater, e.Time, at)
        {
            Radius = r, Depth = look.CraterDepth * ApparentDepth * e.Scale, Rim = (buried ? 0.17f : 0.12f) * r,
            Azimuth = e.Azimuth, Stretch = stretch, Lobe = lobe,
            // A buried burst throws its earth up and it falls round the hole; a surface burst scorches its bowl.
            DirtReach = buried ? 1.25f : 1f, Scorch = buried ? 0.3f : 0.7f * MathF.Min(1f, look.Emission),
        };
    }

    /// <summary>Wheel and track ruts behind each vehicle while it moves inside the loop, under its front wheels.</summary>
    public static IEnumerable<GroundMark> Ruts(VehicleUnit vehicle, float loopStart, float loopEnd)
    {
        var spec = vehicle.Rig.Spec;
        var half = spec.Gauge / 2f;
        var front = spec.Contacts.Length > 0 ? spec.Contacts.Max(c => c.X) : 2f;
        var tracked = spec.Kind != "wheeled";
        const float step = 0.02f, spacing = 0.2f;
        Vector2? last = null;
        for (var t = loopStart; t < loopEnd; t += step)
        {
            var (position, yaw, speed, _) = TankDrive.Motion(vehicle.Script, t);
            if (speed < 0.05f)
            {
                last = null;
                continue;
            }
            var forward = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw));
            var right = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw));
            var nose = position + forward * front;
            if (last is { } l && Vector2.Distance(l, nose) < spacing)
                continue;
            last = nose;
            var heading = MathF.Atan2(forward.Y, forward.X);
            foreach (var side in new[] { -half, half })
                yield return new GroundMark(MarkKind.Track, t, nose + right * side)
                {
                    Yaw = heading, HalfLength = 0.26f, HalfWidth = tracked ? 0.3f : 0.18f, Strength = 0.9f,
                };
        }
    }

    /// <summary>Footprints behind soldiers running or walking (left and right in turn), drag marks behind crawlers.
    /// Soldiers off the ground (on a vehicle) and falling ones leave none.</summary>
    public static IEnumerable<GroundMark> Footprints(SoldierTrack track, Func<string, AnimClip> clips, float loopStart, float loopEnd)
    {
        if (track.Height is not null)
            yield break;
        const float step = 0.02f;
        Vector2? last = null;
        var travelled = 0f;
        var left = (track.Id & 1) == 0;
        for (var t = loopStart; t < loopEnd; t += step)
        {
            if (Locomotion.FallAge(track, t) is not null)
                yield break;
            var s = Locomotion.At(track, t, clips, static (_, _) => 0f);
            var p = new Vector2(s.Position.X, s.Position.Z);
            var crawl = s.Clip == "prone_crawl";
            var walking = s.Clip is "run" or "crouch_walk";
            if (last is not { } l || !(walking || crawl))
            {
                last = p;
                travelled = 0f;
                continue;
            }
            var move = p - l;
            travelled += move.Length();
            last = p;
            var stride = crawl ? 0.3f : s.Clip == "run" ? 0.85f : 0.6f;
            if (travelled < stride || move.LengthSquared() < 1e-8f)
                continue;
            travelled = 0f;
            var heading = MathF.Atan2(move.Y, move.X);
            var side = new Vector2(-MathF.Sin(heading), MathF.Cos(heading));
            if (crawl)
                yield return new GroundMark(MarkKind.Track, t, p) { Yaw = heading, HalfLength = 0.35f, HalfWidth = 0.3f, Strength = 0.4f };
            else
            {
                yield return new GroundMark(MarkKind.Track, t, p + side * (left ? 0.11f : -0.11f))
                {
                    Yaw = heading, HalfLength = 0.16f, HalfWidth = 0.08f, Strength = 0.75f,
                };
                left = !left;
            }
        }
    }

    /// <summary>Every mark of the scene: the timeline's impacts and wrecks, the vehicles' ruts and the squad's prints.</summary>
    public static GroundMarks Build(Terrain terrain, Timeline timeline, IEnumerable<SoldierTrack> tracks, Func<string, AnimClip> clips,
        IEnumerable<VehicleUnit> vehicles, IEnumerable<(Vector2 At, float Radius)>? anchors = null)
    {
        var marks = new List<GroundMark>();
        foreach (var e in timeline.Events)
            marks.AddRange(FromEvent(e, timeline.LoopEnd));
        foreach (var v in vehicles)
            marks.AddRange(Ruts(v, timeline.LoopStart, timeline.LoopEnd));
        var trackList = tracks.ToList();
        var prints = new List<GroundMark>[trackList.Count];
        Parallel.For(0, trackList.Count, i => prints[i] = Footprints(trackList[i], clips, timeline.LoopStart, timeline.LoopEnd).ToList());
        foreach (var p in prints)
            marks.AddRange(p);
        return new GroundMarks(terrain, marks, anchors);
    }

    /// <summary>The scenery's props as anchors (trees, bushes, clumps, debris, poles, traps): radius of each base.</summary>
    public static IEnumerable<(Vector2 At, float Radius)> Anchors(LookTestScene scene) =>
        scene.Placements.Where(p => !p.Model.StartsWith("soldier_", StringComparison.Ordinal))
            .Select(p => (new Vector2(p.Transform.Translation.X, p.Transform.Translation.Z),
                p.Model.StartsWith("tree", StringComparison.Ordinal) ? 0.7f : p.Model == "tank" ? 3.5f : 0.45f));

    // ------------------------------------------------------------------------------------------------ helpers

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        var t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Smooth value noise in [0, 1] (fixed: the marks look the same for every terrain seed).</summary>
    private static float Noise(Vector2 p, int layer)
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

    private static float Hash(int x, int z, int layer)
    {
        unchecked
        {
            var h = (uint)(x * 374761393 + z * 668265263 + layer * 1911520717);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
}

/// <summary>
/// The marks laid into the two GPU grids for one time: <see cref="Height"/> (metres, <see cref="GroundMarks.HeightGrid"/>)
/// and <see cref="Mask"/> (RGBA8, <see cref="GroundMarks.MaskGrid"/>). Moving forward in time only stamps the marks
/// that became due; going back (the loop, a replay, an earlier capture) starts again from nothing. Marks are added in
/// one fixed order (by completion time), so the grids at a time are the same whatever times were shown before, and a
/// height texel equals <see cref="GroundMarks.HeightOffset"/> at its point exactly. After <see cref="Update"/>,
/// <see cref="DirtyHeight"/> and <see cref="DirtyMask"/> list what changed (upload those rectangles).
/// </summary>
public sealed class GroundCanvas
{
    private readonly GroundMarks _marks;
    private readonly GroundGrid _hg = GroundMarks.HeightGrid, _mg = GroundMarks.MaskGrid;
    private readonly float[] _committedHeight;
    private readonly uint[] _committedMask;
    private int _applied;
    private float? _time;
    private readonly List<GroundMark> _partial = [], _lastPartial = [];

    public float[] Height { get; }
    public uint[] Mask { get; }
    public List<GroundRect> DirtyHeight { get; } = [];
    public List<GroundRect> DirtyMask { get; } = [];
    /// <summary>Times the canvas started again from nothing (checks).</summary>
    public int Resets { get; private set; }

    public GroundCanvas(GroundMarks marks)
    {
        _marks = marks;
        _committedHeight = new float[_hg.Width * _hg.Height];
        Height = new float[_committedHeight.Length];
        _committedMask = new uint[_mg.Width * _mg.Height];
        Mask = new uint[_committedMask.Length];
    }

    /// <summary>Brings the grids to <paramref name="time"/>; true when anything changed.</summary>
    public bool Update(float time)
    {
        DirtyHeight.Clear();
        DirtyMask.Clear();
        var marks = _marks.Marks;
        if (_time is not { } previous || time < previous)
        {
            Array.Clear(_committedHeight);
            Array.Clear(_committedMask);
            Array.Clear(Height);
            Array.Clear(Mask);
            _applied = 0;
            _lastPartial.Clear();
            Resets++;
            DirtyHeight.Add(new GroundRect(0, 0, _hg.Width, _hg.Height));
            DirtyMask.Add(new GroundRect(0, 0, _mg.Width, _mg.Height));
        }
        _time = time;

        // Marks complete by now go into the committed grids, in order.
        var heightRects = new List<GroundRect>();
        var maskRects = new List<GroundRect>();
        while (_applied < marks.Count && marks[_applied].Complete <= time)
        {
            var m = marks[_applied++];
            var (hr, mr) = Stamp(m, 1f, _committedHeight, _committedMask, null, null);
            if (!hr.IsEmpty) heightRects.Add(hr);
            maskRects.Add(mr);
        }

        // Craters still growing are laid on top of the committed grids, in the same order.
        _partial.Clear();
        for (var i = _applied; i < marks.Count; i++)
            if (marks[i].Time <= time)
                _partial.Add(marks[i]);
        foreach (var m in _partial.Concat(_lastPartial))
        {
            var (hr, mr) = Rects(m);
            if (!hr.IsEmpty) heightRects.Add(hr);
            maskRects.Add(mr);
        }
        _lastPartial.Clear();
        _lastPartial.AddRange(_partial);

        if (DirtyHeight.Count == 0)
        {
            DirtyHeight.AddRange(Merge(heightRects, _hg));
            DirtyMask.AddRange(Merge(maskRects, _mg));
        }
        foreach (var r in DirtyHeight)
            Compose(r, true);
        foreach (var r in DirtyMask)
            Compose(r, false);
        return DirtyHeight.Count > 0 || DirtyMask.Count > 0;
    }

    /// <summary>Output = committed + the growing craters over one rectangle.</summary>
    private void Compose(GroundRect r, bool height)
    {
        for (var j = r.Z0; j < r.Z1; j++)
        {
            if (height)
                Array.Copy(_committedHeight, j * _hg.Width + r.X0, Height, j * _hg.Width + r.X0, r.X1 - r.X0);
            else
                Array.Copy(_committedMask, j * _mg.Width + r.X0, Mask, j * _mg.Width + r.X0, r.X1 - r.X0);
        }
        foreach (var m in _partial)
        {
            var w = GroundMarks.Weight(m, _time!.Value - m.Time);
            Stamp(m, w, height ? Height : null, height ? null : Mask, height ? r : null, height ? null : r);
        }
    }

    private (GroundRect Height, GroundRect Mask) Rects(GroundMark m) =>
        (m.Kind == MarkKind.Crater ? _hg.Cover(m.Centre, GroundMarks.HeightReach(m)) : default,
         _mg.Cover(m.Centre, m.Reach));

    /// <summary>Adds a mark (weight <paramref name="w"/>) into the given grids, optionally clipped to a rectangle.</summary>
    private (GroundRect, GroundRect) Stamp(GroundMark m, float w, float[]? height, uint[]? mask, GroundRect? clipH, GroundRect? clipM)
    {
        var (hr, mr) = Rects(m);
        if (height is not null && !hr.IsEmpty)
        {
            var r = clipH is { } c ? Clip(hr, c) : hr;
            for (var j = r.Z0; j < r.Z1; j++)
            {
                var z = _hg.Z(j);
                for (var i = r.X0; i < r.X1; i++)
                {
                    var h = _marks.CraterHeight(m, _hg.X(i), z);
                    if (h != 0f)
                        height[j * _hg.Width + i] += w * h;
                }
            }
        }
        if (mask is not null)
        {
            var r = clipM is { } c ? Clip(mr, c) : mr;
            for (var j = r.Z0; j < r.Z1; j++)
            {
                var z = _mg.Z(j);
                for (var i = r.X0; i < r.X1; i++)
                {
                    var v = GroundMarks.Mask(m, _mg.X(i), z) * w;
                    if (v == Vector4.Zero)
                        continue;
                    var k = j * _mg.Width + i;
                    mask[k] = Max(mask[k], Pack(v));
                }
            }
        }
        return (hr, mr);
    }

    private static GroundRect Clip(GroundRect a, GroundRect b) =>
        new(Math.Max(a.X0, b.X0), Math.Max(a.Z0, b.Z0), Math.Min(a.X1, b.X1), Math.Min(a.Z1, b.Z1));

    /// <summary>Few rectangles: overlapping ones are merged, and past 48 everything becomes one.</summary>
    private static List<GroundRect> Merge(List<GroundRect> rects, GroundGrid grid)
    {
        var result = new List<GroundRect>();
        foreach (var r0 in rects)
        {
            if (r0.IsEmpty)
                continue;
            var r = r0;
            for (var k = result.Count - 1; k >= 0; k--)
                if (result[k].Overlaps(r))
                {
                    r = r.Union(result[k]);
                    result.RemoveAt(k);
                    k = result.Count; // look again: the union may touch others
                }
            result.Add(r);
        }
        if (result.Count > 48)
        {
            var all = result.Aggregate(default(GroundRect), (a, b) => a.Union(b));
            result.Clear();
            result.Add(all);
        }
        return result;
    }

    public static uint Pack(Vector4 v)
    {
        static uint B(float x) => (uint)MathF.Round(Math.Clamp(x, 0f, 1f) * 255f);
        return B(v.X) | B(v.Y) << 8 | B(v.Z) << 16 | B(v.W) << 24;
    }

    private static uint Max(uint a, uint b)
    {
        uint r = 0;
        for (var s = 0; s < 32; s += 8)
            r |= Math.Max((a >> s) & 0xFF, (b >> s) & 0xFF) << s;
        return r;
    }
}
