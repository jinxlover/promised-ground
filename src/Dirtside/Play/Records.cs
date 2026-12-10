using System.Globalization;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// v0.1.2 (app; B13 gap 54): the Records panel, opened beside Research and Supply. A line for each good (made and used), people (sent and lost), bugs killed,
/// buildings (built and lost) and shells fired, over the last 10 minutes, the last hour or the whole war, each with its small graph. Numbers only.
/// The war's own counters (<see cref="WarRecords"/>) are copied once a second, between steps; drawing makes nothing new.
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
    private int _n, _tab, _copiedTab = -1; private long _copiedAt = -1000;
    private static readonly string[] Tabs = ["10 min", "1 hour", "Whole war"];
    private static readonly (string A, string? B)[] Says = [.. Enumerable.Range(0, Rows).Select(s => s switch { WarRecords.People => ("sent", "lost"), WarRecords.Bugs => ("killed", (string?)null), WarRecords.Buildings => ("built", "lost"), WarRecords.Shells => ("fired", null), _ => ("made", "used") })];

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

    public void Update(PlayContext c, PlayInput input) { if (c.War is null || c.BugsPlayed) Open = false; } // v0.2.1: the records are the humans' own (goods, people, buildings)

    public void OnTick(PlayContext c) { if (Open && c.War is { } w && (w.Tick - _copiedAt >= ISimView.TicksPerSecond || w.Tick < _copiedAt)) Copy(c, w); }

    /// <summary>The chosen span's steps, oldest first, and the sums and words of each line.</summary>
    private void Copy(PlayContext c, IWar war)
    {
        if (c.Live.Sim is not BattleSim s) return; _copiedAt = war.Tick; _copiedTab = _tab; var r = s.Records;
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
            var changed = sa != _sumA[row] || sb != _sumB[row] || _names[row] is null; _sumA[row] = sa; _sumB[row] = sb; _top[row] = top; _show[row] = row >= WarRecords.Goods || sa != 0 || sb != 0;
            if (_names[row] is null) _names[row] = row < WarRecords.Goods ? war.NameOf((Good)row) : row switch { WarRecords.People => "People", WarRecords.Bugs => "Bugs", WarRecords.Buildings => "Buildings", _ => "Shells" };
            if (changed) { var (x, y) = Says[row]; _words[row] = y is null ? string.Create(CultureInfo.InvariantCulture, $"{x} {sa:N0}") : string.Create(CultureInfo.InvariantCulture, $"{x} {sa:N0}, {y} {sb:N0}"); }
        }
        // v0.3.2 (playtest, item 7): the whole war's: what took our people, vehicles lost, bugs seen (words made again only when a number changes)
        if (!r.LostBy.AsSpan().SequenceEqual(_lostBy)) { r.LostBy.AsSpan(0, Math.Min(r.LostBy.Length, _lostBy.Length)).CopyTo(_lostBy); _lostWords = LostTo(r); }
        if (r.VehiclesLost != _vehicles) { _vehicles = r.VehiclesLost; _vehicleWords = _vehicles.ToString("N0", CultureInfo.InvariantCulture); }
        if (r.BugsSeen != _seen) { _seen = r.BugsSeen; _seenWords = _seen.ToString("N0", CultureInfo.InvariantCulture); }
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
            ui.Space(4); if (_lostWords != "") ui.Pair("Lost to", _lostWords, 110); if (_vehicles > 0) ui.Pair("Vehicles lost", _vehicleWords, 110); if (_seen >= 0) ui.Pair("Bugs seen", _seenWords, 110); // v0.3.2 (playtest, item 7): the whole war
            ui.Space(4); if (ui.Button("Close", 100)) Open = false;
        }
        ui.EndPanel();
    }

    /// <summary>Two lines over the span: made (bone) and used (amber), scaled to the line's largest step.</summary>
    private void Graph(IUi ui, int s, Vector2 at, Vector2 size)
    {
        ui.Box(at, size, new Vector4(0, 0, 0, 0.25f)); var top = (float)_top[s]; var dx = size.X / (_n - 1); var hasB = Says[s].B is not null;
        for (var k = 1; k < _n; k++)
        {
            float x0 = at.X + (k - 1) * dx, x1 = at.X + k * dx;
            ui.Line2(new Vector2(x0, at.Y + size.Y * (1 - _a[(k - 1) * Rows + s] / top)), new Vector2(x1, at.Y + size.Y * (1 - _a[k * Rows + s] / top)), Ui.Bone, 1.5f);
            if (hasB) ui.Line2(new Vector2(x0, at.Y + size.Y * (1 - _b[(k - 1) * Rows + s] / top)), new Vector2(x1, at.Y + size.Y * (1 - _b[k * Rows + s] / top)), Palette.Warn, 1.5f);
        }
    }

    public void Dispose() { }
}
