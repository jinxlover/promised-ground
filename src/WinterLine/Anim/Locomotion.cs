using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.CompilerServices;
using WinterLine.Assets;
using WinterLine.Scene;

namespace WinterLine.Anim;

/// <summary>
/// One scripted action from <paramref name="Start"/> (scene seconds) until the next beat starts. A moving clip (a loop
/// that travels: run, crouch_walk, prone_crawl) follows <paramref name="Path"/> from its first point at the clip's
/// ground speed and changes to the still clip when the path runs out. Any other clip plays where the soldier is; a
/// path then places him: its first point is where he is, the second the way he faces (a beat without a path carries
/// on from where the last one ended, facing the same way).
/// </summary>
public sealed record SoldierBeat(float Start, string Clip, Vector2[]? Path);

/// <summary>
/// The moment a soldier is killed or thrown and the push he gets (world metres per second, along the blast or the
/// shot). From <see cref="Time"/> on he plays his baked ragdoll fall (<see cref="SquadFalls"/>) instead of his beats;
/// <see cref="Locomotion.FallAge"/> says how long he has been falling.
/// </summary>
public sealed record SoldierFall(float Time, Vector3 Impulse);

/// <summary>One soldier's script: faction "a" (attackers) or "b" (defenders), kit variant, beats in time order.</summary>
public sealed record SoldierTrack(int Id, string Faction, int Variant, IReadOnlyList<SoldierBeat> Beats)
{
    /// <summary>Task 4b: when this soldier is killed or thrown (null: never).</summary>
    public SoldierFall? Fall { get; init; }
    /// <summary>Task 5: the ground he stands on when it is not the terrain (a soldier on a vehicle's roof): world x, z
    /// to height. Null: the height the caller gives (the terrain).</summary>
    public Func<float, float, float>? Height { get; init; }
}

/// <summary>
/// Where a soldier is and what he plays at one time: <see cref="Position"/> is the ground point under his hips (height
/// = terrain - <see cref="Grounding.SoldierSink"/>), <see cref="Yaw"/> turns the clips' +X forward like
/// <see cref="Grounding.YawToward"/>. During the 0.25 s after a clip change <see cref="FromClip"/> (at
/// <see cref="FromClipTime"/>) is mixed in with weight 1 - <see cref="Blend"/>; otherwise it is null and Blend is 1.
/// </summary>
public sealed record SoldierState(Vector3 Position, float Yaw, string Clip, float ClipTime, string? FromClip, float Blend,
    float FromClipTime = 0f);

/// <summary>The clips by name from assets/anim (loaded once each; a missing or damaged one is an AssetException). A
/// name with no .wlanim but a still pose in assets/anim/poses (<see cref="StaticPose"/>) loads that, as a one-frame clip.</summary>
public static class ClipLibrary
{
    private static readonly ConcurrentDictionary<string, Lazy<AnimClip>> Clips = new();

    public static AnimClip Get(string name) =>
        Clips.GetOrAdd(name, n => new Lazy<AnimClip>(() =>
        {
            var clip = Path.Combine(AssetFolder.Find(), "anim", n + ".wlanim");
            var pose = Path.Combine(StaticPose.Folder, n + ".json");
            return !File.Exists(clip) && File.Exists(pose) ? StaticPose.Load(pose, StaticPose.ShippedSkeleton, Get) : AnimClip.Load(clip);
        })).Value;
}

/// <summary>
/// Soldiers moving through their beats, as a pure function of time: the same track and time always give the same
/// state, whatever was asked before (captures repeat; last frame's state is simply the state at last frame's time).
/// The clips' horizontal root travel (which their feet were locked to) moves the soldier, so planted feet do not
/// slide: along a path the distance covered is the clip's own root progress, its sideways sway kept.
/// </summary>
public static class Locomotion
{
    public const float BlendSeconds = 0.25f;
    /// <summary>What a soldier plays standing between beats, before the first and after a path runs out.</summary>
    public const string StillClip = "idle_ready";
    /// <summary>Clips slower than this (m/s) play where the soldier is instead of following a path.</summary>
    public const float MovingSpeed = 0.1f;

    private sealed record Segment(float Start, float End, string Clip, bool Moving, Vector2[]? Path, Vector2 Origin, float Yaw);

    private sealed record Plan(Func<string, AnimClip> Clips, Segment[] Segments);

    private static readonly ConditionalWeakTable<SoldierTrack, Plan> Plans = new();

    public static SoldierState At(SoldierTrack track, float time, Terrain terrain) => At(track, time, ClipLibrary.Get, terrain.Height);

    public static SoldierState At(SoldierTrack track, float time, Func<string, AnimClip> clips, Func<float, float, float> height)
    {
        height = track.Height ?? height;
        var segments = PlanFor(track, clips);
        var first = segments[0];
        if (time < first.Start)
        {
            // Before the script: stand (or hold the first clip's first frame if it does not travel) where it starts.
            var clip = first.Moving ? StillClip : first.Clip;
            var hold = first.Moving ? time - first.Start : 0f;
            return Grounded(first.Origin, first.Yaw, clip, hold, null, 1f, 0f, height);
        }
        var k = segments.Length - 1;
        while (k > 0 && time < segments[k].Start)
            k--;
        var s = segments[k];
        var (position, yaw) = Place(s, time - s.Start, clips);
        var age = time - s.Start;
        if (k > 0 && age < BlendSeconds)
        {
            var from = segments[k - 1];
            var w = Smooth(age / BlendSeconds);
            var (_, fromYaw) = Place(from, MathF.Min(time, from.End) - from.Start, clips);
            yaw = fromYaw + Wrap(yaw - fromYaw) * w;
            return Grounded(position, yaw, s.Clip, age, from.Clip, w, time - from.Start, height);
        }
        return Grounded(position, yaw, s.Clip, age, null, 1f, 0f, height);
    }

    /// <summary>What the soldier plays from when to when (the beats after planning, still spans included).</summary>
    public static IReadOnlyList<(float Start, float End, string Clip)> ClipSpans(SoldierTrack track) =>
        PlanFor(track, ClipLibrary.Get).Select(s => (s.Start, s.End, s.Clip)).ToList();

    /// <summary>Seconds since the soldier's <see cref="SoldierTrack.Fall"/> began (null: not falling at this time).</summary>
    public static float? FallAge(SoldierTrack track, float time) =>
        track.Fall is { } f && time >= f.Time ? time - f.Time : null;

    /// <summary>
    /// The in-place pose for <paramref name="state"/>: the clip (blended with the one before during a change) with its
    /// root over the model origin (the root keeps the clip's height; <see cref="SoldierState.Position"/> carries the
    /// travel). <paramref name="scratch"/> is a second pose of the same size, used for the blend.
    /// </summary>
    public static void Pose(SoldierState state, Func<string, AnimClip> clips, Anim.Pose into, Anim.Pose scratch)
    {
        Anim.Pose.Sample(clips(state.Clip), state.ClipTime, into);
        into.Root = new Vector3(0f, into.Root.Y, 0f);
        if (state.FromClip is null)
            return;
        Anim.Pose.Sample(clips(state.FromClip), state.FromClipTime, scratch);
        scratch.Root = new Vector3(0f, scratch.Root.Y, 0f);
        Anim.Pose.Blend(scratch, into, state.Blend, into);
    }

    /// <summary>The model matrix of a soldier in <paramref name="state"/> (turned by yaw, standing on its position).</summary>
    public static Matrix4x4 Model(SoldierState state) =>
        Matrix4x4.CreateRotationY(state.Yaw) * Matrix4x4.CreateTranslation(state.Position);

    private static SoldierState Grounded(Vector2 p, float yaw, string clip, float clipTime, string? from, float blend, float fromTime,
        Func<float, float, float> height) =>
        new(new Vector3(p.X, height(p.X, p.Y) - Grounding.SoldierSink, p.Y), yaw, clip, clipTime, from, blend, fromTime);

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    private static float Wrap(float angle)
    {
        while (angle > MathF.PI) angle -= MathF.Tau;
        while (angle < -MathF.PI) angle += MathF.Tau;
        return angle;
    }

    /// <summary>The clip's root (hips) position at <paramref name="seconds"/>, as Pose.Sample gives it.</summary>
    internal static Vector3 RootAt(AnimClip clip, float seconds)
    {
        var last = clip.FrameCount - 1;
        if (last == 0)
            return clip.Root[0];
        var frame = seconds * clip.Fps;
        var offset = Vector3.Zero;
        if (clip.Loops)
        {
            var cycles = MathF.Floor(frame / last);
            frame -= cycles * last;
            offset = clip.CycleOffset * cycles;
        }
        frame = Math.Clamp(frame, 0f, last);
        var i = Math.Min((int)frame, last - 1);
        return Vector3.Lerp(clip.Root[i], clip.Root[i + 1], frame - i) + offset;
    }

    /// <summary>Ground position and yaw <paramref name="age"/> seconds into a segment.</summary>
    private static (Vector2 Position, float Yaw) Place(Segment s, float age, Func<string, AnimClip> clips)
    {
        var clip = clips(s.Clip);
        var root = RootAt(clip, age) - clip.Root[0];
        if (s.Moving)
        {
            // Along the path by the clip's own forward progress; its sideways sway kept across the path.
            var path = s.Path!;
            var along = Math.Clamp(root.X, 0f, PathFollow.Length(path));
            var heading = PathFollow.HeadingAt(path, along);
            var side = new Vector2(-heading.Y, heading.X);
            return (PathFollow.PointAt(path, along) + side * root.Z, Grounding.YawToward(heading));
        }
        var (sin, cos) = MathF.SinCos(s.Yaw);
        return (s.Origin + new Vector2(root.X * cos + root.Z * sin, -root.X * sin + root.Z * cos), s.Yaw);
    }

    private static Segment[] PlanFor(SoldierTrack track, Func<string, AnimClip> clips)
    {
        if (Plans.TryGetValue(track, out var plan) && plan.Clips == clips)
            return plan.Segments;
        var segments = Build(track, clips);
        Plans.AddOrUpdate(track, new Plan(clips, segments));
        return segments;
    }

    /// <summary>The beats as segments with their start places, plus a still segment wherever a path runs out early.</summary>
    private static Segment[] Build(SoldierTrack track, Func<string, AnimClip> clips)
    {
        if (track.Beats.Count == 0)
            throw new ArgumentException($"Soldier {track.Id} has no beats.");
        var list = new List<Segment>();
        var position = Vector2.Zero;
        var yaw = 0f;
        var placed = false;
        for (var i = 0; i < track.Beats.Count; i++)
        {
            var beat = track.Beats[i];
            var end = i + 1 < track.Beats.Count ? track.Beats[i + 1].Start : float.PositiveInfinity;
            if (end < beat.Start)
                throw new ArgumentException($"Soldier {track.Id}: beats are not in time order ({beat.Start} then {end}).");
            var clip = clips(beat.Clip);
            var path = beat.Path;
            if (path is { Length: > 0 })
            {
                position = path[0];
                if (path.Length > 1 && Vector2.DistanceSquared(path[1], path[0]) > 1e-8f)
                    yaw = Grounding.YawToward(path[1] - path[0]);
                placed = true;
            }
            if (!placed)
                throw new ArgumentException($"Soldier {track.Id}: the first beat needs a path to say where he starts.");
            var moving = clip.Loops && clip.GroundSpeed > MovingSpeed && path is { Length: > 1 };
            if (moving)
            {
                var length = PathFollow.Length(path!);
                var arrive = beat.Start + length / clip.GroundSpeed;
                // Stand still only when the path runs out a whole blend before the next beat; a shorter gap (float rounding
                // of a scripted arrival, or a real sliver) would pop, since blends do not chain: he keeps his clip
                // (held at the path end) until the next beat instead.
                var still = end - arrive >= BlendSeconds;
                var stop = still ? arrive : end;
                var segment = new Segment(beat.Start, stop, beat.Clip, true, path, position, yaw);
                list.Add(segment);
                (position, yaw) = Place(segment, MathF.Min(stop, arrive) - beat.Start, clips);
                if (still)
                    list.Add(new Segment(arrive, end, StillClip, false, null, position, yaw));
            }
            else
            {
                var segment = new Segment(beat.Start, end, beat.Clip, false, null, position, yaw);
                list.Add(segment);
                if (float.IsFinite(end))
                    (position, yaw) = Place(segment, MathF.Min(end - beat.Start, clip.Loops ? end - beat.Start : clip.Length), clips);
            }
        }
        return list.ToArray();
    }
}
