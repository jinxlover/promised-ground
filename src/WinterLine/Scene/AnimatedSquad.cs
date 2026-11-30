using System.Numerics;
using WinterLine.Anim;

namespace WinterLine.Scene;

/// <summary>
/// One animated soldier of the stage 2 task 3 showcase: a clip played in place or along a short straight lane.
/// <paramref name="Yaw"/> turns the clip's forward (+X) like <see cref="Grounding.YawToward"/>. A looping clip plays
/// <paramref name="Cycles"/> whole cycles along the lane, then starts again from <paramref name="Start"/> (0 = one cycle,
/// in place for the still clips); a clip that does not loop plays through and starts again. <paramref name="Phase"/>
/// (seconds) keeps the soldiers out of step.
/// </summary>
public sealed record AnimatedSoldier(string Clip, Vector2 Start, float Yaw, int Cycles, float Phase);

/// <summary>Where a soldier is drawn at one time: the model matrix (the clip's root travel moved into it), the time
/// inside the clip, and which pass round the lane this is (it changes when the soldier starts the lane again).</summary>
public readonly record struct SoldierPlacement(Matrix4x4 Model, float ClipTime, int Lap);

/// <summary>
/// The animated soldiers: a pure function of scene time (the same time gives the same pose and matrix, whatever was
/// drawn before), so captures repeat and last frame's pose for the velocity target is simply the pose at last
/// frame's time. Full paths, beats and variety are stage 2 task 4; this is the small squad that shows the clips.
/// </summary>
public static class AnimatedSquad
{
    /// <summary>
    /// Samples <paramref name="soldier"/> at <paramref name="time"/> into <paramref name="pose"/>. The pose is made
    /// "in place": its root keeps the clip's height, and the clip's horizontal root travel (which the feet were locked
    /// to) moves the model matrix instead, so the soldier covers exactly the clip's ground and his bounding sphere stays
    /// round the model origin. The model stands on <paramref name="height"/> under the hips, pressed
    /// <see cref="Grounding.SoldierSink"/> into the snow like the stage 1 soldiers.
    /// </summary>
    public static SoldierPlacement At(AnimatedSoldier soldier, AnimClip clip, float time, Func<float, float, float> height, Pose pose)
    {
        var period = Math.Max(1, soldier.Cycles) * clip.Length;
        var t = time + soldier.Phase;
        var lap = (int)MathF.Floor(t / period);
        var local = Math.Clamp(t - lap * period, 0f, period);
        Pose.Sample(clip, local, pose);
        var root = pose.Root;
        var (sin, cos) = MathF.SinCos(soldier.Yaw);
        var position = soldier.Start + new Vector2(root.X * cos + root.Z * sin, -root.X * sin + root.Z * cos);
        pose.Root = new Vector3(0f, root.Y, 0f);
        var model = Matrix4x4.CreateRotationY(soldier.Yaw) *
            Matrix4x4.CreateTranslation(position.X, height(position.X, position.Y) - Grounding.SoldierSink, position.Y);
        return new SoldierPlacement(model, local, lap);
    }

    /// <summary>
    /// This frame's placement and pose and last frame's (for the velocity target), both from time alone. With no
    /// previous time (the first frame, a cut) or across a lane restart the soldier gets no motion for that frame:
    /// <paramref name="previous"/> = <paramref name="now"/> and <c>Still</c> is true.
    /// </summary>
    public static (SoldierPlacement Now, SoldierPlacement Previous, bool Still) NowAndPrevious(AnimatedSoldier soldier, AnimClip clip,
        float time, float? previousTime, Func<float, float, float> height, Pose now, Pose previous)
    {
        var current = At(soldier, clip, time, height, now);
        if (previousTime is { } before)
        {
            var last = At(soldier, clip, before, height, previous);
            if (last.Lap == current.Lap)
                return (current, last, false);
        }
        previous.Root = now.Root;
        Array.Copy(now.Local, previous.Local, now.Local.Length);
        return (current, current, true);
    }

    /// <summary>Scenery a soldier must not walk through (big things and the stage 1 soldiers).</summary>
    public static bool Blocks(string model) =>
        LookTestScene.Trees.Contains(model) || LookTestScene.Bushes.Contains(model) || LookTestScene.Sandbags.Contains(model)
        || model is "power_pole" or "tank_trap" or "tank" or "wire_coil" || model.StartsWith("soldier_", StringComparison.Ordinal);

    /// <summary>The planned squad: clip, lane start, yaw, cycles, phase, and how far the lane reaches (metres, a little
    /// more than the clip covers) for the clearance check.</summary>
    private static readonly (string Clip, Vector2 Start, float Yaw, int Cycles, float Phase, float Reach)[] Plan =
    [
        ("run", new(-24f, 22.5f), 0f, 5, 0f, 10.5f),
        ("crouch_walk", new(-23f, 25f), 0.05f, 4, 0.7f, 5f),
        ("prone_crawl", new(-22f, 27.5f), -0.05f, 3, 1.1f, 2.6f),
        ("kneel_fire", new(-16f, 25.5f), 0.1f, 0, 0.3f, 0f),
        ("prone_aim", new(-15.5f, 28f), -0.1f, 0, 0.9f, 0f),
        ("idle_ready", new(-13f, 23.5f), 0.2f, 0, 0.5f, 0f),
    ];

    /// <summary>The review squad (<c>--squad review</c>): the clips task 2b changed, on the same lanes, so the
    /// "soldiers" view shows each one up close.</summary>
    private static readonly (string Clip, Vector2 Start, float Yaw, int Cycles, float Phase, float Reach)[] ReviewPlan =
    [
        ("dive", new(-24f, 22.5f), 0f, 0, 0f, 4.2f),
        ("crouch_walk", new(-23f, 25f), 0.05f, 4, 0.7f, 5f),
        ("prone_crawl", new(-22f, 27.5f), -0.05f, 3, 1.1f, 2.6f),
        ("kneel_fire", new(-16f, 25.5f), 0.1f, 0, 0.3f, 0f),
        ("throw_grenade", new(-15.5f, 28f), -0.1f, 0, 0f, 0f),
    ];

    /// <summary>Middle of the planned squad (the "soldiers" view looks here).</summary>
    public static readonly Vector2 Centre = new(-19f, 26.5f);

    /// <summary>
    /// The look-test squad, on the open field at the lower left of the wide view (in sunlight, away from the blasts), heading east toward the trench. Each lane
    /// is nudged (spiral search, deterministic) until its whole length, plus body room either side, is clear of the
    /// trenches, craters, blocking scenery and the other lanes, on gentle ground.
    /// </summary>
    public static IReadOnlyList<AnimatedSoldier> LookTest(Terrain terrain, LookTestScene scene, bool review = false)
    {
        var blocking = scene.Placements.Where(p => Blocks(p.Model)).Select(p => new Vector2(p.Transform.M41, p.Transform.M43)).ToList();
        var taken = new List<Vector2>();
        var squad = new List<AnimatedSoldier>();
        foreach (var (clip, start, yaw, cycles, phase, reach) in review ? ReviewPlan : Plan)
        {
            var heading = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw));
            var side = new Vector2(heading.Y, -heading.X);
            List<Vector2> Footprint(Vector2 s)
            {
                var points = new List<Vector2>();
                for (var d = -1.2f; d <= reach + 1.2f; d += 0.4f)
                    for (var l = -0.8f; l <= 0.81f; l += 0.4f)
                        points.Add(s + heading * d + side * l);
                return points;
            }
            bool Clear(Vector2 s)
            {
                foreach (var q in Footprint(s))
                {
                    if (terrain.DistanceToTrench(q.X, q.Y) < Terrain.TrenchTopHalfWidth + 2f)
                        return false;
                    foreach (var (c, r) in terrain.Craters)
                        if (Vector2.Distance(c, q) < r * 1.3f + 1.5f)
                            return false;
                    if (blocking.Any(b => Vector2.Distance(b, q) < 1.6f) || taken.Any(t => Vector2.Distance(t, q) < 1.2f))
                        return false;
                    var slope = MathF.Abs(terrain.Height(q.X + 0.5f, q.Y) - terrain.Height(q.X - 0.5f, q.Y))
                        + MathF.Abs(terrain.Height(q.X, q.Y + 0.5f) - terrain.Height(q.X, q.Y - 0.5f));
                    if (slope > 0.12f)
                        return false;
                }
                return true;
            }
            var p = start;
            for (var k = 0; k < 400 && !Clear(p); k++)
            {
                var a = k * 2.399963f;
                p = start + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (0.25f + 0.05f * k);
            }
            if (!Clear(p))
                throw new InvalidOperationException($"No clear lane for the animated {clip} near {start}.");
            taken.AddRange(Footprint(p).Where((_, i) => i % 5 == 2)); // the lane's centre line
            squad.Add(new AnimatedSoldier(clip, p, yaw, cycles, phase));
        }
        return squad;
    }
}
