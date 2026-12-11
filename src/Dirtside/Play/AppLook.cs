using System.Numerics;

namespace Dirtside.Play;

/// <summary>
/// v0.1.2 (app): data/interface.json "app". FrameBudgetMs: how long one frame may spend on the rules before it draws (the speed drops instead of the frame rate;
/// 3-hour run issue 11). RealSpeedBelow: the top bar says the real speed when it is below this share of the speed chosen. FieldBook: the field book's page name
/// (a [LINE SLOT] for the owner) and its cards' words by body kind ("bug_hurrier": name and line).
/// </summary>
public sealed class AppLook
{
    public float FrameBudgetMs { get; init; } = 28; public float RealSpeedBelow { get; init; } = 0.9f;
    /// <summary>v0.1.3 (perf, playtest 10): fast time steps the rules while the card draws, sized so the frame keeps this rate (frames a second).</summary>
    public float FastFps { get; init; } = 40; // v0.3.7 (pace, F03): as data/interface.json
    public string FieldBookName { get; init; } = "Field book";
    public Dictionary<string, BookWords> FieldBook { get; init; } = [];
}

/// <summary>A field book card's words: the name, and one short line of what it does.</summary>
public sealed record BookWords(string Name = "", string Does = "");

/// <summary>One colour set of the interface (data/interface.json "palettes"): linear rgba. Good, Warn, Bad: bars, labels and lines that say well, careful, wrong;
/// Theirs: the bugs' words on the small map; Short: a price you can't pay; GhostGood, GhostRefused: a building in hand that may go there or not.</summary>
public sealed class PaletteLook
{
    public float[]? Good { get; init; } public float[]? Warn { get; init; } public float[]? Bad { get; init; } public float[]? Theirs { get; init; } public float[]? Short { get; init; }
    public float[]? GhostGood { get; init; } public float[]? GhostRefused { get; init; }
}

/// <summary>
/// v0.1.2 (app; B13 gap 62): the interface's colours that tell good from bad, swapped as a whole by the player's "Colours: Usual / Red-green safe" (only the interface:
/// the picture of the planet keeps its own). Every part that draws green-for-good or red-for-bad reads these.
/// </summary>
public static class Palette
{
    private static readonly Vector4 GoodUsual = new(0.42f, 0.66f, 0.26f, 1), WarnUsual = new(0.95f, 0.52f, 0.07f, 1), BadUsual = new(0.95f, 0.12f, 0.06f, 1), TheirsUsual = new(0.55f, 0.75f, 0.25f, 1), ShortUsual = new(0.95f, 0.18f, 0.12f, 1);
    public static Vector4 Good { get; private set; } = GoodUsual; public static Vector4 Warn { get; private set; } = WarnUsual; public static Vector4 Bad { get; private set; } = BadUsual;
    public static Vector4 Theirs { get; private set; } = TheirsUsual; public static Vector4 Short { get; private set; } = ShortUsual;
    /// <summary>The set in use: "usual" or "redGreen".</summary>
    public static string Name { get; private set; } = "usual";
    private static float[]? _ghostGood, _ghostRefused;

    /// <summary>Uses a set by its name (a set the data doesn't have: the usual colours). The ghosts' colours are written into the ghost look the picture reads.</summary>
    public static void Use(string name)
    {
        var data = InterfaceData.Now; data.Palettes.TryGetValue(name, out var p); data.Palettes.TryGetValue("usual", out var usual); Name = p is null ? "usual" : name;
        Vector4 Of(float[]? a, float[]? b, Vector4 fallback) => a is { Length: 4 } ? new(a[0], a[1], a[2], a[3]) : b is { Length: 4 } ? new(b[0], b[1], b[2], b[3]) : fallback;
        Good = Of(p?.Good, usual?.Good, GoodUsual); Warn = Of(p?.Warn, usual?.Warn, WarnUsual); Bad = Of(p?.Bad, usual?.Bad, BadUsual); Theirs = Of(p?.Theirs, usual?.Theirs, TheirsUsual); Short = Of(p?.Short, usual?.Short, ShortUsual);
        _ghostGood ??= (float[])data.Ghost.Good.Clone(); _ghostRefused ??= (float[])data.Ghost.Refused.Clone(); // the data's own, before any set wrote over them
        Copy(p?.GhostGood ?? usual?.GhostGood ?? _ghostGood, data.Ghost.Good); Copy(p?.GhostRefused ?? usual?.GhostRefused ?? _ghostRefused, data.Ghost.Refused);
    }
    private static void Copy(float[] from, float[] into) { if (from.Length >= 4 && into.Length >= 4) Array.Copy(from, into, 4); }

    /// <summary>A share of health or of something full: Good above 0.6, Warn above 0.3, Bad below.</summary>
    public static Vector4 Share(float share) => share > 0.6f ? Good : share > 0.3f ? Warn : Bad;
}
