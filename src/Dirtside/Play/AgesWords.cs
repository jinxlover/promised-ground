using System.Globalization;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.3.3 (v033-ages, H02): the words of the colony's ages and of the Hive's growths, for the top bar, the panels and the lessons page. Made again only when a number changes.
/// The age's name comes from interface.json ages.names ("Age 1".."Age 4"); the Hive's works in a war played as the bugs in their own words (data/bug_names.json place.turning...).
/// </summary>
public sealed class AgesWords
{
    public string AgeText { get; private set; } = ""; public string AgeIcon { get; private set; } = ""; public string AgeTip { get; private set; } = "";
    private int _age = -1, _next = -2;

    /// <summary>The age cell: its name, its icon, and the hover: the next step, its price, where it is made.</summary>
    public void Age(IWar war, in AgeNow a)
    {
        if (a.Age == _age && a.Next == _next) return; _age = a.Age; _next = a.Next; var age = Math.Max(1, (int)a.Age);
        AgeText = AgeName(age); AgeIcon = "age_" + Math.Clamp(age, 1, 4).ToString(CultureInfo.InvariantCulture);
        if (a.Next < 0) { AgeTip = "The last age"; return; }
        var makes = war.Makes; foreach (var m in makes) if (m.Number == a.Next) { AgeTip = $"Next: {m.Shown}\n{Price(war, m.Cost)}\nAt the ship"; return; }
        AgeTip = "";
    }

    /// <summary>An age's name (interface.json ages.names), else "Age n".</summary>
    public static string AgeName(int age) { var names = InterfaceData.Now.Ages.Names; return (uint)(age - 1) < (uint)names.Length ? names[age - 1] : "Age " + age.ToString(CultureInfo.InvariantCulture); }

    /// <summary>A price in words: "400 iron, 150 copper".</summary>
    public static string Price(IWar war, in Cost c)
    {
        var s = ""; foreach (var g in Enum.GetValues<Good>()) { if (g == Good.None || c[g] <= 0) continue; s += (s == "" ? "" : ", ") + c[g].ToString(CultureInfo.InvariantCulture) + " " + war.NameOf(g).ToLowerInvariant(); }
        return s == "" ? "Free" : s;
    }

    // ---- The Hive's growths

    public string GrowText { get; private set; } = ""; public string GrowTip { get; private set; } = "";
    private (int Grown, int Next, int Dead, int Need, int Growing, int Part) _grow = (-1, -1, -1, -1, -1, -1);

    /// <summary>The growth cell and the Great Comb's lines: "2 / 4"; the hover "Next: Hearth  Dead home 210 / 400", "Growing 35%" or "All grown".</summary>
    public void Growth(IWar war, in BugNow n, bool bugs)
    {
        var part = (int)(n.GrowPart * 100); var key = (n.Grown, n.GrowNext, n.DeadHome, n.DeadNeed, n.Growing, part); if (key == _grow) return; _grow = key;
        var all = 1 + GrowthKinds(war).Length; GrowText = $"{1 + n.Grown} / {all}";
        if (n.Growing >= 0) GrowTip = $"{BugUi.Word("panel.growth", "Growth")}: {WorkWord(war, n.GrowNext, bugs)} {part}%";
        else if (n.GrowNext < 0) GrowTip = "All grown";
        else GrowTip = $"{BugUi.Word("panel.next", "Next")}: {WorkWord(war, n.GrowNext, bugs)}  {BugUi.Word("panel.dead", "Dead home")} {n.DeadHome} / {n.DeadNeed}";
    }

    [ThreadStatic] private static (IWar? War, int[] Kinds, IReadOnlyList<BuildingInfo> All) _kinds;
    private static readonly Lazy<Sim.Battle.BattleData.GrowthRow[]> OwnRows = new(() => Sim.Battle.BattleData.Load().Growths.Rows ?? []);
    /// <summary>The Hive's grown works (Purpose.Growth), in the order they grow: hive.json growths.rows, as the rules go by them (the war's own numbers, else the data files' for a
    /// guest); a Growth kind the rows leave out comes after them, in war.json order. Made once a war.</summary>
    public static int[] GrowthKinds(IWar war)
    {
        if (ReferenceEquals(_kinds.War, war) && _kinds.Kinds is not null) return _kinds.Kinds; var all = war.BuildingKinds; var list = new List<int>();
        var rows = war is Sim.Battle.IChanging { Data.Growths.Rows: { } own } ? own : OwnRows.Value;
        foreach (var r in rows) for (var k = 0; k < all.Count; k++) if (all[k].Does == Purpose.Growth && all[k].Name == r.Building && !list.Contains(k)) { list.Add(k); break; }
        for (var k = 0; k < all.Count; k++) if (all[k].Does == Purpose.Growth && !list.Contains(k)) list.Add(k);
        _kinds = (war, [.. list], all); return _kinds.Kinds;
    }

    /// <summary>The work that brings the Hive to this growth (2..4), its kind; -1 none.</summary>
    public static int WorkFor(IWar war, int growth) { var k = GrowthKinds(war); return (uint)(growth - 2) < (uint)k.Length ? k[growth - 2] : -1; }

    /// <summary>The growth (2..4) a work of this kind brings, 0 none.</summary>
    public static int GrowthOf(IWar war, int kind) { var at = Array.IndexOf(GrowthKinds(war), kind); return at < 0 ? 0 : at + 2; }

    /// <summary>A work's name: the bugs' word in a war played as the bugs, else our soldiers' word.</summary>
    public static string WorkWord(IWar war, int kind, bool bugs)
    {
        GrowthKinds(war); var all = _kinds.All; if ((uint)kind >= (uint)all.Count) return ""; var b = all[kind]; return bugs ? BugUi.Building(b.Name, b.Shown) : b.Shown;
    }
}
