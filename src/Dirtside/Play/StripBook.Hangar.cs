using System.Numerics;
using Dirtside.Sim;
using CraftData = Dirtside.Sim.Battle.BattleData.CraftData;
using HangarData = Dirtside.Sim.Battle.BattleData.HangarData;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 4.5 to 4.8): the hangars beside the strips, for everybody who shows them: their panel (WarPanels.Hangar.cs), the strip's, a hangar in hand
// (WarBar.Hangar.cs), the Deconstruct tool, and the rows of loads. Only what the rules say, and its words. No garbage in a frame.
public sealed partial class StripBook
{
    private static readonly HangarData FirstHangar = new(); private static readonly CraftData FirstCraft = new();
    /// <summary>The hangars' numbers: as the battle goes by them now, else the first ones (an online guest holds no battle data).</summary>
    public static HangarData HangarNumbers(PlayContext c) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Hangar : FirstHangar;
    /// <summary>How fast an aircraft rolls along its lane (m/s).</summary>
    public static float Taxi(PlayContext c) => MathF.Max(0.5f, c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Craft.Taxi : FirstCraft.Taxi);

    /// <summary>The aircraft's numbers, the same way.</summary>
    public static CraftData CraftNumbers(PlayContext c) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Craft : FirstCraft;

    /// <summary>The hangars of ours, each with its two bays: also one only ordered or being built (it has its place by the strip from then on), but no ruin.</summary>
    public ReadOnlySpan<HangarNow> Hangars(IWar war) { Strips(war); return _hangars.AsSpan(0, _h); }
    /// <summary>The hangar that is this building. False: there is none.</summary>
    public bool Hangar(IWar war, int number, out HangarNow hangar) { foreach (ref readonly var h in Hangars(war)) if (h.Number == number) { hangar = h; return true; } hangar = default; return false; }
    /// <summary>The strip this building is, or stands beside; -1: neither.</summary>
    public int StripOf(IWar war, int number) => number < 0 ? -1 : Find(war, number, out _) ? number : Hangar(war, number, out var h) ? h.Strip : -1;

    /// <summary>How many aircraft stand ready at the hangars of that strip. any: it has a hangar that is finished.</summary>
    public int Ready(IWar war, int strip, out bool any)
    {
        any = false; var n = 0; var all = Hangars(war); for (var i = 0; i < all.Length; i++) { ref readonly var h = ref all[i]; if (h.Strip != strip || (_standing >> i & 1) == 0) continue; any = true; if (h.Left.State == BayState.Ready) n++; if (h.Right.State == BayState.Ready) n++; } return n;
    }
    private static readonly string[] ReadyN = [.. Enumerable.Range(0, 65).Select(n => n == 0 ? "None ready" : n + " ready")];
    public static string ReadyWords(int n) => ReadyN[Math.Clamp(n, 0, ReadyN.Length - 1)];

    // ---- Why it can't be taken down

    public const string HeldWords = "Hangar on it", Inside = "Aircraft inside", OnStrip = "Aircraft on it";
    /// <summary>Why the rules won't take down that strip or hangar now; null: they will, or it is neither.</summary>
    public string? WhyHeld(IWar war, int number)
    {
        if (Find(war, number, out var s)) { if (!s.Held) return null; foreach (ref readonly var h in Hangars(war)) if (h.Strip == number) return HeldWords; return OnStrip; } return Hangar(war, number, out var on) && on.Held ? Inside : null;
    }
    public bool Held(IWar war, int number) => WhyHeld(war, number) is not null;
    /// <summary>The same for every one chosen together: null when one of them can go.</summary>
    public string? WhyHeld(IWar war, ReadOnlySpan<int> all) { string? why = null; foreach (var n in all) { if (WhyHeld(war, n) is not { } w) return null; why ??= w; } return why; }
    /// <summary>Why Deconstruct marks nothing here (a strip or a hangar that is held), or null.</summary>
    public static string? Refuses(PlayContext c, Vector2 at)
    {
        if (c.War is not { } war) return null; var book = Of(c); if (book.Under(c, at) is >= 0 and var n && book.WhyHeld(war, n) is { } why) return why; if (c.Sight is not { } sight) return null;
        foreach (ref readonly var h in book.Hangars(war)) if (h.Held && war.Building(h.Number, out var b) && (uint)b.Kind < (uint)sight.Kinds.Count && Footprint.Holds(b, sight.Kinds[b.Kind], at, 0.5f)) return Inside; return null;
    }

    // ---- Its place along the strip

    /// <summary>The strip a hangar at that spot stands beside, how far along it from the home end (m), and on which side (1 right, -1 left, looking from the home end).</summary>
    public bool Beside(PlayContext c, IWar war, Vector2 at, out StripNow strip, out float metre, out int side)
    {
        strip = default; metre = 0; side = 1; var a = Numbers(c); var d = HangarNumbers(c); var off = a.Level / 2 + d.Lane + d.Apron + d.Deep / 2; var best = d.Snap + 5;
        foreach (ref readonly var s in Strips(war)) { From(s, at, out var m, out var aside, out var length); if (m < 0 || m > length) continue; var miss = MathF.Abs(MathF.Abs(aside) - off); if (miss >= best) continue; best = miss; strip = s; metre = m; side = aside >= 0 ? 1 : -1; } return strip.Number > 0;
    }
    private static int _homeFor = -1; private static string _home = "";
    /// <summary>"12 s to the home end".</summary>
    public static string HomeWords(float seconds) { var s = (int)MathF.Round(MathF.Max(0, seconds)); if (s != _homeFor) { _homeFor = s; _home = $"{s} s to the home end"; } return _home; }

    // ---- What a load still needs

    private static readonly string?[] FirstNeeds = [null, null, null, "baskets", "burners", "smoke_tins", "rocketry", "heavy_bombs"]; // craft.json craftLoads needs, for an online guest
    private readonly string?[] _needs = new string?[8]; private readonly string?[] _needsSaid = new string?[8]; private readonly string?[] _needsOf = new string?[8]; private long _needsAt = long.MinValue;
    /// <summary>"Needs rocketry": the research that load still waits for; null: none. Asked once a second while somebody shows it.</summary>
    public string? Needs(PlayContext c, IWar war, CraftLoad load)
    {
        if ((int)load is < 1 or > 7) return null; if (_needsAt <= war.Tick && war.Tick - _needsAt < ISimView.TicksPerSecond && _needsAt >= 0) return _needs[(int)load]; _needsAt = war.Tick; var makes = war.Makes; var data = c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.CraftLoads : null;
        for (var k = 1; k < _needs.Length; k++)
        {
            _needs[k] = null; var name = data is not null && k <= data.Length ? data[k - 1].Needs : FirstNeeds[k]; if (string.IsNullOrEmpty(name)) continue;
            for (var i = 0; i < makes.Count; i++) { var m = makes[i]; if (m.Name != name || m.Made != Made.Research) continue; if (!m.Done) { if (_needsOf[k] != m.Shown) { _needsOf[k] = m.Shown; _needsSaid[k] = "Needs " + (m.Shown.StartsWith(Research, StringComparison.Ordinal) ? m.Shown[Research.Length..] : m.Shown); } _needs[k] = _needsSaid[k]; } break; }
        }
        return _needs[(int)load];
    }
    private const string Research = "Research: ";
}
