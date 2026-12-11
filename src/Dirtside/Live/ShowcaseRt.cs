using System.Globalization;
using Dirtside.Render.Rt;

namespace Dirtside.Live;

/// <summary>
/// RT (T6): what this ray-traced copy adds to the film (<see cref="ShowcaseRun"/>, shared with the plain copy): its word in the stats ('rt'), its own folder,
/// the ray rungs of the governor's ladder (<see cref="RayGovernor"/>) put before render scale and bug count, the numbers handed to the renderer after every
/// frame, and the crowd's count in the ray scene (posed stand-ins, rigid, close-up bodies skinned exactly, dropped because the scene was full).
/// Program.cs calls <see cref="Install"/> before the film starts; the film applies it only on a card with rays. Allocates nothing per frame.
/// </summary>
public static class ShowcaseRt
{
    public const string Copy = "rt";
    public const string Out = "E:/Dirtside-data/out/showcase/rt/film.mp4";
    public const string Says = "ray traced: sun and light shadows, ambient occlusion and one bounce of light by ray queries; no shadow cascades, no SSAO";

    private static RayGovernor? _rays;
    private static long _frames, _proxies, _rigid, _heroes, _heroTriangles, _dropped, _instances, _sceneDropped; private static int _mostHeroes, _mostDropped, _scaled;
    // T7: the card's time of each pass, by shot (the film's shots at its own 60 a second; another --fps puts frames in the wrong shot). Names are kept as first seen.
    private const int Passes = 32; private static readonly string[] _passNames = new string[Passes]; private static int _passCount;
    private static readonly double[] _byShot = new double[ShowcaseShots.Table.Length * Passes]; private static readonly int[] _shotFrames = new int[ShowcaseShots.Table.Length];

    /// <summary>The numbers a film starts with: <see cref="RayBudget"/>'s own (T7 sets them there, so the game and the film start the same).</summary>
    public static RayBudget Start => new();

    /// <summary>v0.1.5: hands the film what rays add; the film calls it only once the card is known to have rays.</summary>
    public static void Install() => ShowcaseRun.WithRays = Apply;

    private static void Apply()
    {
        ShowcaseRun.Copy = Copy; ShowcaseRun.CopySays = Says; ShowcaseRun.DefaultOut = Out;
        ShowcaseRun.MoreSteps = _ => { _rays = new RayGovernor(Start); return _rays.Steps; };
        ShowcaseRun.AfterFrame = Frame;
        ShowcaseRun.CrowdNote = CrowdSays;
        ShowcaseRun.MoreStats = Stats;
    }

    /// <summary>After every measured frame: the governor's numbers go to the renderer for the next one; the film's frames are counted.</summary>
    public static void Frame(LiveContext c, int filmFrame)
    {
        if (c.Renderer.Rays is not { } rays) return; // only told on a card with rays (WithRays); kept so a renderer without a ray scene never counts
        if (_rays is { } g && !ReferenceEquals(rays.Budget, g.Budget)) rays.Budget = g.Budget;
        if (filmFrame < 0) return;
        _frames++; _instances += rays.Count; _sceneDropped += rays.Dropped; if (_rays is { } r && r.Budget != r.Start) _scaled++;
        var shot = ShowcaseShots.Where(filmFrame / (double)ShowcaseShots.Fps).Shot; _shotFrames[shot]++;
        foreach (var (name, ms) in c.Renderer.LastTimings)
        {
            var at = Array.IndexOf(_passNames, name, 0, _passCount); if (at < 0) { if (_passCount == Passes) continue; at = _passCount++; _passNames[at] = name; }
            _byShot[shot * Passes + at] += ms;
        }
        if (Dirtside.Crowd.CrowdPart.Current?.RayCrowd is { } rc)
        {
            _proxies += rc.LastProxies; _rigid += rc.LastRigid; _heroes += rc.LastHeroes; _heroTriangles += rc.LastHeroTriangles; _dropped += rc.LastDropped;
            _mostHeroes = Math.Max(_mostHeroes, rc.LastHeroes); _mostDropped = Math.Max(_mostDropped, rc.LastDropped);
        }
    }

    private static double Mean(long sum) => sum / (double)Math.Max(1, _frames);

    /// <summary>The crowd line's note: what rays could hit of the crowd, a film frame on average.</summary>
    public static string CrowdSays() => Note(Mean(_proxies), Mean(_rigid), Mean(_heroes), _mostHeroes, Mean(_heroTriangles), Mean(_dropped), _mostDropped);

    public static string Note(double proxies, double rigid, double heroes, int mostHeroes, double heroTriangles, double dropped, int mostDropped) => string.Create(CultureInfo.InvariantCulture,
        $"(in the ray scene a frame on average: {proxies:F0} posed stand-ins (proxies), {rigid:F0} rigid, {heroes:F1} close-up heroes skinned exactly ({heroTriangles:F0} triangles; {mostHeroes} at most), {dropped:F1} dropped because the scene was full ({mostDropped} at most))");

    private static IEnumerable<string> Stats()
    {
        var g = _rays; var start = Start;
        yield return string.Create(CultureInfo.InvariantCulture, $"ray scene: {Mean(_instances):F0} instances a frame on average, {Mean(_sceneDropped):F1} left out because it was full");
        yield return $"ray numbers at the start: {Numbers(start)}";
        if (g is not null && g.Budget != start) yield return $"ray numbers at the end: {Numbers(g.Budget)}";
        yield return string.Create(CultureInfo.InvariantCulture, $"ray rungs: at least one taken in {_scaled} of {_frames} film frames ({100.0 * _scaled / Math.Max(1, _frames):F1}%)");
        foreach (var line in ByShot(_passNames[.._passCount], _byShot, _shotFrames, Passes)) yield return line;
    }

    /// <summary>T7: the card's mean ms of every pass in every shot (passes under 0.1 ms in every shot left out).</summary>
    public static IEnumerable<string> ByShot(string[] names, double[] byShot, int[] frames, int stride)
    {
        var inv = CultureInfo.InvariantCulture; var keep = new List<int>();
        for (var p = 0; p < names.Length; p++) for (var s = 0; s < frames.Length; s++) if (frames[s] > 0 && byShot[s * stride + p] / frames[s] >= 0.1) { keep.Add(p); break; }
        var lines = new List<string> { "card ms per pass, by shot (mean):", "  " + "shot".PadRight(24) + string.Concat(keep.Select(p => " | " + names[p])) };
        for (var s = 0; s < frames.Length; s++)
        {
            if (frames[s] == 0) continue; var row = "  " + ShowcaseShots.Table[s].Name.PadRight(24);
            foreach (var p in keep) row += " | " + (byShot[s * stride + p] / frames[s]).ToString("F2", inv).PadLeft(names[p].Length);
            lines.Add(row);
        }
        return lines;
    }

    public static string Numbers(RayBudget b) => string.Create(CultureInfo.InvariantCulture,
        $"sun rays {b.SunDistance:0} m (moving things within {b.SunStillBeyond:0} m of the focus), AO {b.AoDistance:0.0} m x {b.AoRays}, bounce {b.GiDistance:0} m on {(b.GiEvery <= 1 ? "every pixel (every other pixel in a view wider than look.frames.bounceWideFrom)" : "every other pixel")}, {b.LightShadows} shadowed light(s) a pixel (bolts within {b.BoltShadowRange:0} m), close-up bodies {b.HeroTriangles} triangles, off-screen bodies cast within {b.CrowdRange:0} m");
}
