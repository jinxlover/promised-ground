namespace Dirtside.Live;

/// <summary>What a shot looks at. The run finds the place in the battle when the shot (or a cue for it) begins.</summary>
public enum Anchor : byte
{
    /// <summary>The middle of our front trench.</summary>
    Front,
    /// <summary>Where the bugs stand thickest before the trench.</summary>
    BugMass,
    /// <summary>One walking bug, followed.</summary>
    TrackBug,
    /// <summary>The flame bugs put before the trench.</summary>
    FlameBugs,
    /// <summary>One of our machine gunners; the camera looks along his gun.</summary>
    Nest,
    /// <summary>The bugs farther out, where the guns' block falls.</summary>
    Barrage,
}

/// <summary>Where the camera is against its anchor: metres east and south of it (a shot along a gun: ahead and to the right), metres above the ground, the view's width in
/// metres, and degrees of turn and of looking down (a shot along a gun: the turn is added to "behind the gunner").</summary>
public readonly record struct Pose(float X, float Z, float Lift, float Width, float Yaw, float Pitch);

/// <summary>One shot. Seconds of film; the camera eases from <see cref="From"/> to <see cref="To"/>. Slow motion: <see cref="Slow"/> times the speed, from
/// <see cref="SlowFrom"/> seconds into the shot, for <see cref="SlowFor"/> seconds including both ramps. <see cref="StillAt"/>: the moment of the shot's still.</summary>
public sealed record Shot(string Name, float Seconds, Anchor On, Pose From, Pose To, float StillAt)
{
    public float Slow { get; init; } = 1;
    public float SlowFrom { get; init; }
    public float SlowFor { get; init; }
    /// <summary>The camera follows the anchor as it moves.</summary>
    public bool Follow { get; init; }
    /// <summary>The camera stands behind the anchor and looks where it aims.</summary>
    public bool AlongAim { get; init; }
}

public enum FilmCueKind : byte
{
    /// <summary>A shell bursts: Size kg.</summary>
    Burst,
    /// <summary>What = the place in the battle's list of things that can be put in, Many = how many.</summary>
    Put,
    /// <summary>Every battery puts a block on the line through the anchor, Size metres to each side (north and south).</summary>
    Fire,
    /// <summary>One of the battle's cheat switches: What = which (Dirtside.Sim.CheatKind), Many = 1 on, 0 off.</summary>
    Switch,
}

/// <summary>Something the film makes happen so the action is where the camera is. At: seconds of film (below 0: seconds before the first frame). X, Z: metres east and
/// south of the anchor.</summary>
public readonly record struct FilmCue(double At, FilmCueKind Kind, Anchor On, float X, float Z, float Size = 0, int What = 0, int Many = 0);

/// <summary>The film as data: the shots, the speed of time, and what is made to happen when. Nothing here touches the game.</summary>
public static class ShowcaseShots
{
    public const int Fps = 60;
    /// <summary>Seconds from full speed to slow and back.</summary>
    public const float Ramp = 0.25f;
    public const float SlowestSpeed = 0.2f, LongestSlow = 4f;
    /// <summary>Frames drawn and thrown away after every cut, time standing still: ground, TAA and light grids fill.</summary>
    public const int SettleFrames = 12;
    /// <summary>Seconds of battle before the first frame, so craters, stains, smoke, fires and bodies exist.</summary>
    public const double PreRoll = 28;
    /// <summary>The places of flame bugs and blade bugs in the battle's list of things that can be put in (BattleSim.Cheats.cs).</summary>
    public const int FlameBugs = 12, BladeBugs = 0;
    /// <summary>The cheat switch "bugs can't die", as a number (Dirtside.Sim.CheatKind.TheirsLive).</summary>
    public const int TheirsLive = (int)Dirtside.Sim.CheatKind.TheirsLive;

    public static readonly Shot[] Table =
    [
        new("wide", 6, Anchor.Front, new(-30, 0, 0, 150, 62, 30), new(-22, 0, 0, 120, 74, 26), 3f),
        new("along the trench", 6, Anchor.Front, new(2, 34, 4, 50, 8, 30), new(1, 4, 2.5f, 26, 14, 22), 4.5f), // stills round 2: lower, it looked through the rifles' smoke and saw nothing
        new("zoom 1: the blast", 6, Anchor.BugMass, new(0, 0, 1, 56, 64, 26), new(0, 0, 1, 38, 80, 21), 3.4f) { Slow = 0.2f, SlowFrom = 0.85f, SlowFor = 3.9f }, // stills round 3: still all flash and haze; wider and steeper (ground, not haze, behind it), the shell beyond the bugs
        new("one bug", 6, Anchor.TrackBug, new(0, 0, 0.6f, 10, 25, 8), new(0, 0, 0.6f, 7.5f, 40, 7), 3f) { Follow = true },
        new("zoom 2: flame bugs", 6, Anchor.FlameBugs, new(-2, 0, 1, 24, -62, 14), new(0, 0, 1, 14, -78, 11), 3f) { Slow = 0.25f, SlowFrom = 1f, SlowFor = 4f },
        new("the machine gun", 5, Anchor.Nest, new(4, 0, 1.1f, 11, 14, 9), new(6, 0, 1.1f, 8, 8, 7), 2.5f) { AlongAim = true },
        new("zoom 3: the barrage", 6, Anchor.Barrage, new(0, 0, 0, 72, 70, 26), new(0, 0, 0, 52, 84, 21), 2.6f) { Slow = 0.3f, SlowFrom = 0.8f, SlowFor = 4f }, // stills round 3: a fireball against haze; wider and steeper
        new("pull out", 4, Anchor.Front, new(-18, 0, 0, 48, 96, 26), new(-30, 0, 0, 170, 108, 44), 3.2f), // stills round 3: half the frame smoke and haze; it looks down more steeply
    ];

    /// <summary>Seconds of film. (Above the cues on purpose: they are made from it, and statics are filled in the order they are written.)</summary>
    public static float Seconds { get; } = Table.Sum(s => s.Seconds);

    /// <summary>In order of time.</summary>
    public static readonly FilmCue[] Cues = MakeCues();
    public static int Frames(int fps = Fps) => (int)MathF.Round(Seconds * fps);
    /// <summary>When a shot begins, in seconds of film.</summary>
    public static float Start(int shot) { var t = 0f; for (var i = 0; i < shot; i++) t += Table[i].Seconds; return t; }

    /// <summary>The shot a moment of the film lies in, and how far into it.</summary>
    public static (int Shot, float Local) Where(double seconds)
    {
        var t = (float)Math.Max(0, seconds);
        for (var i = 0; i < Table.Length; i++) { if (t < Table[i].Seconds || i == Table.Length - 1) return (i, MathF.Min(t, Table[i].Seconds)); t -= Table[i].Seconds; }
        return (Table.Length - 1, Table[^1].Seconds);
    }

    /// <summary>How fast the battle's time runs at a moment of the film: 1, or down to the shot's slow motion and back over <see cref="Ramp"/>.</summary>
    public static float Speed(double seconds) { var (i, t) = Where(seconds); return Speed(Table[i], t); }

    public static float Speed(Shot s, float t)
    {
        if (s.Slow >= 1 || s.SlowFor <= 0) return 1; float a = s.SlowFrom, b = a + s.SlowFor; if (t <= a || t >= b) return 1;
        if (t < a + Ramp) return 1 + (s.Slow - 1) * (t - a) / Ramp; if (t > b - Ramp) return s.Slow + (1 - s.Slow) * (t - (b - Ramp)) / Ramp; return s.Slow;
    }

    /// <summary>Seconds of battle that pass during the first <paramref name="frames"/> frames, as the run counts them: each frame adds speed / fps.</summary>
    public static double SimSeconds(int frames, int fps = Fps) { var t = 0.0; for (var f = 0; f < frames; f++) t += Speed(f / (double)fps) / fps; return t; }

    /// <summary>The same for the whole film, worked out from the table: each slow motion loses (1 - slow) x (its length less one ramp).</summary>
    public static double SimSecondsExact => Table.Sum(s => s.Seconds - (s.Slow < 1 && s.SlowFor > 0 ? (1 - s.Slow) * (s.SlowFor - Ramp) : 0));

    /// <summary>The camera at a moment of a shot: eased in and out, the width by ratio so a zoom looks even.</summary>
    public static Pose PoseAt(int shot, float local)
    {
        var s = Table[shot]; var u = Math.Clamp(local / s.Seconds, 0, 1); u = u * u * (3 - 2 * u); Pose a = s.From, b = s.To; float L(float x, float y) => x + (y - x) * u;
        return new Pose(L(a.X, b.X), L(a.Z, b.Z), L(a.Lift, b.Lift), a.Width * MathF.Pow(b.Width / a.Width, u), L(a.Yaw, b.Yaw), L(a.Pitch, b.Pitch));
    }

    private static FilmCue[] MakeCues()
    {
        var c = new List<FilmCue>(); uint r = 0x51DE; float Next() { r = r * 1664525u + 1013904223u; return (r >> 8) / 16777216f; }
        // The battle makes most of its own noise (rifles, machine guns, grenades, rockets, the guns, bugs that burst). The film adds only a little, where the camera is:
        // the first stills showed that much more than this hides the battle in smoke and dust and costs the card three frames' time.
        // Before the film: a shell on the approach now and then, and flame bugs at the lip of the trench twice.
        for (var t = -PreRoll + 1; t < -0.5; t += 2.4) c.Add(new(t, FilmCueKind.Burst, Anchor.Front, -22 - 68 * Next(), -58 + 116 * Next(), 8 + 12 * Next()));
        c.Add(new(-20, FilmCueKind.Put, Anchor.Front, -22, -30, 0, FlameBugs, 10)); c.Add(new(-12, FilmCueKind.Put, Anchor.Front, -22, 34, 0, FlameBugs, 10));
        // All through it: a shell somewhere out on the approach every three seconds.
        for (var t = 0.4; t < Seconds; t += 3.1) c.Add(new(t, FilmCueKind.Burst, Anchor.Front, -32 - 56 * Next(), -55 + 110 * Next(), 8 + 8 * Next()));
        // Zoom 1: one heavy shell into the thick of them, just before time slows.
        var z1 = Start(2); c.Add(new(z1 + 0.7, FilmCueKind.Burst, Anchor.BugMass, -14, 0, 10)); // stills round 2: 25 kg at 17 m wide was all flash; round 3: 14 kg still was, so 10 kg, 14 m beyond the bugs (the camera looks from the east)
        // Zoom 2: flame bugs put before the trench three seconds ahead. Bugs can't die from then until time runs again, or 270 rifles have them down before they spit.
        var z2 = Start(4); c.Add(new(z2 - 3, FilmCueKind.Switch, Anchor.Front, 0, 0, 0, TheirsLive, 1)); c.Add(new(z2 - 3, FilmCueKind.Put, Anchor.Front, -17, 16, 0, FlameBugs, 30)); c.Add(new(z2 + 5.4, FilmCueKind.Switch, Anchor.Front, 0, 0, 0, TheirsLive, 0));
        // The machine gun: something to shoot at.
        var mg = Start(5); c.Add(new(mg - 2.5, FilmCueKind.Put, Anchor.Nest, -38, 0, 0, BladeBugs, 40));
        // Zoom 3: the guns' own block (ordered early, it takes its time), and eight shells in a ragged line as time slows.
        var z3 = Start(6); c.Add(new(z3 - 9, FilmCueKind.Fire, Anchor.Barrage, 0, 0, 25));
        for (var i = 0; i < 8; i++) c.Add(new(z3 + 0.55 + i * 0.15, FilmCueKind.Burst, Anchor.Barrage, -18 + 16 * Next(), -22 + i * 6.3f, i % 3 == 0 ? 18 : 10 + 6 * Next())); // round 3: smaller, and the line beyond the focus, away from the lens
        // The pull-out: two more on the approach.
        var end = Start(7); for (var i = 0; i < 2; i++) c.Add(new(end + 0.4 + i * 1.1, FilmCueKind.Burst, Anchor.Front, -30 - 35 * Next(), -35 + 70 * Next(), 15));
        return [.. c.OrderBy(x => x.At)];
    }
}
