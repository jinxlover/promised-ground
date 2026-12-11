using System.Globalization;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// v0.1.2 (app; B13 gap 54): the Records panel, opened beside Research and Supply. A line for each good (made and used), people (sent and lost), bugs killed,
/// buildings (built and lost) and shells fired, over the last 10 minutes, the last hour or the whole war, each with its small graph. Numbers only.
/// The war's own counters (<see cref="WarRecords"/>) are copied once a second, between steps; drawing makes nothing new.
/// v0.3.6 (v036-bughand, D24): in a war played as the bugs it shows the Hive's own: its goods (the war records the side played), bugs lost and grown, the men killed, their
/// buildings wrecked, and the whole war's households raised, loads taken home, places grown and lost, craters healed. Its words are in data/bug_names.json ("records.*").
/// </summary>
public sealed class Records : IPlayPart
{
    /// <summary>Open now (the Records button in the corner, WarPanels).</summary>
    public static bool Open { get; set; }
    public string Name => "Records";
    public int Order => 64;

    private const int Rows = WarRecords.Series, Most = WarRecords.Whole;
    private readonly long[] _a = new long[Most * Rows], _b = new long[Most * Rows], _sumA = new long[Rows], _sumB = new long[Rows], _top = new long[Rows];
    private readonly string[] _words = new string[Rows]; private readonly string[] _names = new string[Rows]; private readonly bool[] _show = new bool[Rows];
    private int _n, _tab, _copiedTab = -1; private long _copiedAt = -1000; private int _sideWas = -1; private readonly bool[] _showA = new bool[Rows], _showB = new bool[Rows];
    private static readonly string[] Tabs = ["10 min", "1 hour", "Whole war"];
    private static readonly (string A, string? B)[] Says = [.. Enumerable.Range(0, Rows).Select(s => s switch { WarRecords.People => ("sent", "lost"), WarRecords.Bugs => ("killed", (string?)null), WarRecords.Buildings => ("built", "lost"), WarRecords.Shells => ("fired", null), _ => ("made", "used") })];
    /// <summary>v0.3.6 (v036-bughand, D24): the bug player's words for each line, made once a war is seen played as the bugs: (A's word or null, B's word or null). People: B, our dead;
    /// Bugs: A lost, B grown; Buildings: B, ours wrecked; Shells: not shown.</summary>
    private static (string? A, string? B)[]? _bugSays;
    private static (string? A, string? B)[] BugSays => _bugSays ??= [.. Enumerable.Range(0, Rows).Select(s => s switch
    {
        WarRecords.People => ((string?)null, (string?)BugUi.Word("records.killed", "killed")), WarRecords.Bugs => (BugUi.Word("records.died", "lost"), BugUi.Word("records.grown", "grown")),
        WarRecords.Buildings => (null, BugUi.Word("records.wrecked", "wrecked")), WarRecords.Shells => (null, null), _ => (BugUi.Word("records.gathered", "gathered"), BugUi.Word("records.used", "used")),
    })];
    private readonly int[] _hive = new int[5], _hiveWas = [-1, -1, -1, -1, -1]; private readonly string[] _hiveWords = ["", "", "", "", ""]; private string[]? _hiveNames;

    public Records(PlayContext c) { }

    /// <summary>v0.3.2 (playtest, item 7): the words for each <see cref="LossCause"/>, in its order.</summary>
    public static readonly string[] CauseWords = ["other", "bites", "bug fire", "glue", "blasts", "our own fire", "carried off", "in vehicles", "falling walls"];
    /// <summary>v0.3.2 (playtest, item 7): "bites 12, glue 3" (only what took somebody), or "".</summary>
    public static string LostTo(WarRecords r)
    {
        var b = new System.Text.StringBuilder(); for (var k = 0; k < r.LostBy.Length && k < CauseWords.Length; k++) if (r.LostBy[k] > 0) { if (b.Length > 0) b.Append(", "); b.Append(CauseWords[k]).Append(' ').Append(r.LostBy[k].ToString("N0", CultureInfo.InvariantCulture)); }
        return b.ToString();
    }
    private readonly int[] _lostBy = new int[WarRecords.Causes]; private int _vehicles = -1, _seen = -1; private string _lostWords = "", _vehicleWords = "", _seenWords = "";

    public void Update(PlayContext c, PlayInput input) { if (c.War is null || c.BugsPlayed && c.Live.Sim is not BattleSim) Open = false; } // v0.3.6 (v036-bughand, D24): the bug player's Records too (v0.2.1 closed it: the records were the humans' own); still closed for an online bug guest, who is not sent the records

    public void OnTick(PlayContext c) { if (Open && c.War is { } w && (w.Tick - _copiedAt >= ISimView.TicksPerSecond || w.Tick < _copiedAt)) Copy(c, w); }

    /// <summary>The chosen span's steps, oldest first, and the sums and words of each line.</summary>
    private void Copy(PlayContext c, IWar war)
    {
        if (c.Live.Sim is not BattleSim s) return; _copiedAt = war.Tick; _copiedTab = _tab; var r = s.Records;
        var bugs = c.BugsPlayed; if ((bugs ? 1 : 0) != _sideWas) { _sideWas = bugs ? 1 : 0; Array.Clear(_names); Array.Clear(_sumA); Array.Clear(_sumB); _hiveNames = null; Array.Fill(_hiveWas, -1); } // v0.3.6 (v036-bughand, D24): another side, its own names and words
        if (_tab < 2)
        {
            var want = _tab == 0 ? 10 : WarRecords.Minutes; _n = Math.Min(want, r.MinutesDone);
            for (var k = 0; k < _n; k++) { var m = (r.MinutesDone - _n + k) % WarRecords.Minutes; Array.Copy(r.MinuteA, m * Rows, _a, k * Rows, Rows); Array.Copy(r.MinuteB, m * Rows, _b, k * Rows, Rows); }
        }
        else { _n = Math.Min(r.WholeN, Most); Array.Copy(r.WholeA, _a, _n * Rows); Array.Copy(r.WholeB, _b, _n * Rows); }
        for (var row = 0; row < Rows; row++)
        {
            long sa = 0, sb = 0, top = 0; for (var k = 0; k < _n; k++) { var a = _a[k * Rows + row]; var b = _b[k * Rows + row]; sa += a; sb += b; top = Math.Max(top, Math.Max(a, b)); }
            if (_tab == 2) (sa, sb) = s.RecordNow(row); // the whole war: the totals, the minute being counted too
            var (x, y) = bugs ? BugSays[row] : Says[row]; _showA[row] = x is not null; _showB[row] = y is not null; // v0.3.6 (v036-bughand, D24): only the lines shown set the graph's height
            top = 0; for (var k = 0; k < _n; k++) top = Math.Max(top, Math.Max(x is null ? 0 : _a[k * Rows + row], y is null ? 0 : _b[k * Rows + row]));
            var changed = sa != _sumA[row] || sb != _sumB[row] || _names[row] is null; _sumA[row] = sa; _sumB[row] = sb; _top[row] = top; _show[row] = (x is not null || y is not null) && (row >= WarRecords.Goods || sa != 0 || sb != 0);
            if (_names[row] is null) _names[row] = row < WarRecords.Goods ? bugs ? BugUi.Good(war, (Good)row) : war.NameOf((Good)row) : row switch { WarRecords.People => bugs ? BugUi.Word("count.men", "Men") : "People", WarRecords.Bugs => bugs ? BugUi.Word("count.bugs", "Bugs") : "Bugs", WarRecords.Buildings => "Buildings", _ => "Shells" };
            if (changed) _words[row] = x is null ? string.Create(CultureInfo.InvariantCulture, $"{y} {sb:N0}") : y is null ? string.Create(CultureInfo.InvariantCulture, $"{x} {sa:N0}") : string.Create(CultureInfo.InvariantCulture, $"{x} {sa:N0}, {y} {sb:N0}");
        }
        // v0.3.2 (playtest, item 7): the whole war's: what took our people, vehicles lost, bugs seen (words made again only when a number changes)
        if (!r.LostBy.AsSpan().SequenceEqual(_lostBy)) { r.LostBy.AsSpan(0, Math.Min(r.LostBy.Length, _lostBy.Length)).CopyTo(_lostBy); _lostWords = LostTo(r); }
        if (r.VehiclesLost != _vehicles) { _vehicles = r.VehiclesLost; _vehicleWords = _vehicles.ToString("N0", CultureInfo.InvariantCulture); }
        if (r.BugsSeen != _seen) { _seen = r.BugsSeen; _seenWords = _seen.ToString("N0", CultureInfo.InvariantCulture); }
        if (!bugs) return; // v0.3.6 (v036-bughand, D24): the Hive's whole war (words made again only when a number changes)
        _hiveNames ??= [BugUi.Word("records.raised", "Households raised"), BugUi.Word("records.loads", "Loads taken home"), BugUi.Word("records.placesgrown", "Places grown"), BugUi.Word("records.placeslost", "Places lost"), BugUi.Word("records.craters", "Craters healed")];
        _hive[0] = r.HousesRaised; _hive[1] = r.LoadsStripped; _hive[2] = r.PlacesGrown; _hive[3] = r.PlacesLost; _hive[4] = r.CratersHealed;
        for (var k = 0; k < _hive.Length; k++) if (_hive[k] != _hiveWas[k]) { _hiveWas[k] = _hive[k]; _hiveWords[k] = _hive[k].ToString("N0", CultureInfo.InvariantCulture); }
    }

    public void Draw(PlayContext c, IUi face)
    {
        if (!Open || c.War is not { } war || face is not Ui ui) return; const float wide = 560, graph = 150, row = 24;
        if (ui.Panel("records", "Records", new Vector2(16, UiStyle.PanelsY), new Vector2(wide, 0)))
        {
            if (ui.Tabs("records span", ref _tab, Tabs) || _copiedTab != _tab) Copy(c, war);
            ui.Space(4); if (_n == 0) ui.Text("Not a minute yet.", Ui.Dim, 14);
            for (var s = 0; s < Rows; s++)
            {
                if (!_show[s] || _names[s] is null) continue; ui.Pair(_names[s], _words[s] ?? "", 110);
                if (_n >= 2 && _top[s] > 0) Graph(ui, s, new Vector2(16 + wide - graph - 18, ui.RowTop + 2), new Vector2(graph, row - 8)); // at the right of its line
            }
            ui.Space(4);
            if (c.BugsPlayed) { if (_hiveNames is { } hn) for (var k = 0; k < hn.Length; k++) ui.Pair(hn[k], _hiveWords[k], 150); } // v0.3.6 (v036-bughand, D24): the Hive's whole war
            else { if (_lostWords != "") ui.Pair("Lost to", _lostWords, 110); if (_vehicles > 0) ui.Pair("Vehicles lost", _vehicleWords, 110); if (_seen >= 0) ui.Pair("Bugs seen", _seenWords, 110); } // v0.3.2 (playtest, item 7): the whole war
            ui.Space(4); if (ui.Button("Close", 100)) Open = false;
        }
        ui.EndPanel();
    }

    /// <summary>Two lines over the span: made (bone) and used (amber), scaled to the line's largest step.</summary>
    private void Graph(IUi ui, int s, Vector2 at, Vector2 size)
    {
        ui.Box(at, size, new Vector4(0, 0, 0, 0.25f)); var top = (float)_top[s]; var dx = size.X / (_n - 1); bool hasA = _showA[s], hasB = _showB[s]; // v0.3.6 (v036-bughand, D24): the lines this side shows
        for (var k = 1; k < _n; k++)
        {
            float x0 = at.X + (k - 1) * dx, x1 = at.X + k * dx;
            if (hasA) ui.Line2(new Vector2(x0, at.Y + size.Y * (1 - _a[(k - 1) * Rows + s] / top)), new Vector2(x1, at.Y + size.Y * (1 - _a[k * Rows + s] / top)), Ui.Bone, 1.5f);
            if (hasB) ui.Line2(new Vector2(x0, at.Y + size.Y * (1 - _b[(k - 1) * Rows + s] / top)), new Vector2(x1, at.Y + size.Y * (1 - _b[k * Rows + s] / top)), Palette.Warn, 1.5f);
        }
    }

    public void Dispose() { }
}
