using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.3 (track v033-panel, H10; plan E:/Dirtside-data/v033-prep/plan-v033-panel.md section 3). The Make bar: a slim bar of tiles at the top left, under the top bar, so the ship and the
// gun works are kept busy from the front without a trip back. One tile per thing the ship can make now (war.json order; research and anything still locked by research are left out, as
// the build list leaves them out), a small gap, then one tile per gun works of ours. Ship tiles: the same clicks as the ship's panel, from the same code (MakeClicks): a click makes one,
// Shift+click queues builders.queueMany, a right click takes the last one back, with none waiting keeps making it, while it repeats stops repeating. Its hover is the ship panel's card.
// A gun works tile shows what it makes and how far along; a click takes that works in hand (its panel opens, the camera stays), a double click goes there too. No key, no words on the
// tiles (the hover names them). Humans only (the bug player raises households from a chosen place, with a pick of kinds). Hidden with the research tree, Records, the big map, first
// person and F10. It is a real panel, so no click on it ever falls through to the field. It sends the same Make and Unmake orders as the ship's panel: nothing new on the wire.
// v0.3.4 (v034-garrison, B10): after the gun works, one tile per standing Muster hall and the Quarters (LineTile): what it makes now, how far along, how many wait; clicks as a works tile.
// Numbers: data/interface.json "makeBar".
public sealed partial class WarPanels
{
    internal const string NeedsResearch = "Needs Research"; // the rules' one word for every lock (BattleSim.War.View.cs)
    private readonly QueueNow[] _barQueue = new QueueNow[32];
    private readonly int[] _barMakes = new int[64], _barWorks = new int[32]; private int _barMakesN, _barWorksN;
    private readonly Vector2[] _barAt = new Vector2[96];
    private string[] _barNames = []; private IReadOnlyList<MakeInfo>? _barNamesOf; private readonly string[] _worksNames = new string[32];
    private readonly string[] _worksTip = new string[32]; private readonly int[] _worksTipKey = new int[32];
    private int _barClickWorks = -1; private float _barClickAt = -9;
    private const float BarDoubleClick = 0.35f; // as the commands' double click

    /// <summary>The Make bar, drawn each frame in a human war (WarPanels.Draw, the humans' branch, while the research tree and Records are shut).</summary>
    /// <summary>v0.3.3 (v033-panel, review 3): the bottom edge of the Make bar as last drawn (0: never drawn), in points: where the F1 counts panel first opens, so the two never overlap.</summary>
    internal static float MakeBarBottom;

    private void MakeBar(PlayContext c, IUi ui, IWar w)
    {
        if (ui is not Ui u) return; // the tests' paper: the ship's panel has the same tiles
        var look = InterfaceData.Now.MakeBar; var tile = MathF.Max(16, look.Tile); var gap = MathF.Max(0, look.Gap); var split = MathF.Max(0, look.Split);
        // what goes on it: the ship's makes (only while the ship stands), then our standing gun works by number
        var ship = -1; var queued = 0; if (w.Building(w.War.Ours, out var s) && !s.Ruin && s.Built >= 1) { ship = s.Number; queued = w.CopyQueue(ship, _barQueue); }
        _barMakesN = 0; if (ship >= 0) for (var i = 0; i < _makes.Count && _barMakesN < _barMakes.Length; i++) { var m = _makes[i]; if (m.Side == Side.Humans && m.Made is not (Made.Research or Made.Craft /* v0.3.10 (v0310-hand) */) && m.Why != NeedsResearch) _barMakes[_barMakesN++] = i; }
        _barWorksN = 0; for (var i = 0; i < _allN && _barWorksN < _barWorks.Length; i++) { ref var b = ref _all[i]; if (b.Side == Side.Humans && !b.Ruin && b.Built >= 1 && KindOf(b) is { Name: "gun_works" }) _barWorks[_barWorksN++] = i; }
        _barLinesN = 0; for (var i = 0; i < _allN && _barLinesN < _barLines.Length; i++) { ref var b = ref _all[i]; if (b.Side == Side.Humans && !b.Ruin && b.Built >= 1 && KindOf(b) is { } lk && LineKind(lk)) _barLines[_barLinesN++] = i; } // v0.3.4 (v034-garrison, B10): the Muster halls and the Quarters
        var n = _barMakesN + _barWorksN + _barLinesN; if (n == 0 || n > _barAt.Length) return;
        // where each tile goes: in a row, onto another line past makeBar.mostShare of the window's width
        var most = MathF.Max(tile, ui.Size.X * Math.Clamp(look.MostShare, 0.1f, 1)); float x = 0, y = 0, wide = 0;
        for (var k = 0; k < n; k++)
        {
            if (k > 0) { x += k == _barMakesN || k == _barMakesN + _barWorksN && _barWorksN == 0 ? split : gap; if (x + tile > most) { x = 0; y += tile + gap; } }
            _barAt[k] = new Vector2(x, y); x += tile; wide = MathF.Max(wide, x);
        }
        var tall = y + tile; var at = new Vector2(MathF.Max(0, look.Left), UiStyle.TopBar + MathF.Max(0, look.Top));
        MakeBarBottom = at.Y + tall + 2 * UiStyle.Pad; // the F1 counts panel opens below it (SettingsPart.Tell)
        if (ui.Panel("make bar", "", at, new Vector2(wide + 2 * UiStyle.Pad, tall + 2 * UiStyle.Pad), false))
        {
            var o = u.Reserve(wide, tall).At; if (!ReferenceEquals(_barNamesOf, _makes)) { _barNamesOf = _makes; _barNames = new string[_makes.Count]; } // the tiles' names, made once a list
            var making = -1; var part = 0f; for (var i = 0; i < queued; i++) { var q = _barQueue[i]; if ((uint)q.Make < (uint)_makes.Count && _makes[q.Make].Made != Made.Research) { making = q.Make; part = q.Part; break; } } // the one being made now
            for (var k = 0; k < _barMakesN; k++) ShipTile(c, u, o + _barAt[k], tile, _makes[_barMakes[k]], ship, queued, making == _makes[_barMakes[k]].Number ? part : -1);
            for (var k = 0; k < _barWorksN; k++) if (w.Building(_all[_barWorks[k]].Number, out var now)) WorksTile(c, u, o + _barAt[_barMakesN + k], tile, k, now); // asked fresh: its progress moves every frame
            for (var k = 0; k < _barLinesN; k++) if (w.Building(_all[_barLines[k]].Number, out var line)) LineTile(c, u, o + _barAt[_barMakesN + _barWorksN + k], tile, k, line); // v0.3.4 (v034-garrison, B10)
        }
        ui.EndPanel();
    }

    /// <summary>One of the ship's makes: its picture (grey when it can't be made now: the reason is on its card), how many wait, the loop mark, the progress of the one being made
    /// (part: its share done, -1 not being made). The ship panel's clicks and card.</summary>
    private void ShipTile(PlayContext c, Ui u, Vector2 at, float tile, in MakeInfo m, int ship, int queued, float part)
    {
        var waits = 0; var last = -1; var loop = false; for (var i = 0; i < queued; i++) if (_barQueue[i].Make == m.Number) { waits++; last = i; loop |= _barQueue[i].Repeat; }
        if ((uint)m.Number < (uint)_barNames.Length) u.Call(_barNames[m.Number] ??= "makebar." + m.Name); // not "make.": the smoke finds the ship panel's tiles by those names
        var clicked = u.Square(m.Name, at, tile); var hover = u.LastHover; var right = u.RightOnLastTile; var spot = u.LastTile; var off = m.Why != "" ? m.Why : null;
        var picture = CostCard.MakePicture(m.Name); var pad = MathF.Max(2, tile * 0.08f); u.Icon(at + new Vector2(pad), new Vector2(tile - 2 * pad), picture, off is null ? 0 : 1, off is null ? 1 : 0.55f);
        if (part >= 0) u.Box(at + new Vector2(0, tile - MathF.Max(1, InterfaceData.Now.MakeBar.Progress)), new Vector2(tile * Math.Clamp(part, 0, 1), MathF.Max(1, InterfaceData.Now.MakeBar.Progress)), Ui.Orange, 0);
        if (waits > 0) { var size = MathF.Max(8, InterfaceData.Now.MakeBar.Count); var words = CostCard.Num(waits); u.TextAt(at + new Vector2(tile - u.Measure(words, size) - 3, tile - size * 1.25f - 1), words, Ui.Bone, size); }
        if (loop) Loop(u, spot, MathF.Max(10, tile * 0.32f));
        MakeClicks(c, ship, m, waits, last, loop, clicked && off is null, u.Shift, right);
        if (hover) u.Card(picture, m.Shown, m.Means, m.Cost, m.Seconds, _have.Have, m.Crew, off);
    }

    /// <summary>A gun works of ours: the picture of what it makes now (its own picture, dimmed, while nothing is chosen or it stood down), how far along. A click takes it in hand (its
    /// panel opens, the camera stays); a double click goes there too. Choosing what it makes stays in its panel.</summary>
    private void WorksTile(PlayContext c, Ui u, Vector2 at, float tile, int k, in BuildingNow b)
    {
        u.Call(_worksNames[k] ??= "makebar.works." + k);
        var clicked = u.Square(_worksNames[k], at, tile); var hover = u.LastHover;
        var making = b.Recipe >= 0 && b.Recipe < _recipes.Count; var picture = making ? CostCard.RecipePicture(_recipes[b.Recipe].Name, _recipes[b.Recipe].Makes) : CostCard.BuildingPicture("gun_works");
        var pad = MathF.Max(2, tile * 0.08f); var dim = !making || b.Enough; u.Icon(at + new Vector2(pad), new Vector2(tile - 2 * pad), picture, dim ? 0.6f : 0, dim ? 0.6f : 1);
        if (making && !b.Enough && b.Busy > 0) { var line = MathF.Max(1, InterfaceData.Now.MakeBar.Progress); u.Box(at + new Vector2(0, tile - line), new Vector2(tile * Math.Clamp(b.Busy, 0, 1), line), Ui.Orange, 0); }
        if (clicked)
        {
            var twice = _barClickWorks == b.Number && _now - _barClickAt < BarDoubleClick; _barClickWorks = twice ? -1 : b.Number; _barClickAt = _now;
            c.TakeBuilding?.Invoke(b.Number); if (twice) { c.Camera.Focus = c.Live.Place(b.X, b.Z); c.Jump(new Vector2(b.X, b.Z), c.Camera.ViewWidthMetres); c.Deeds.Did("make bar works there"); }
        }
        if (hover) u.Hint(at, new Vector2(tile), WorksTip(k, b));
    }

    /// <summary>The gun works tile's hover: "Gun works", then what it makes and how far along, or that it stood down, or that nothing is chosen. Made again only when one of them changes.</summary>
    private string WorksTip(int k, in BuildingNow b)
    {
        var making = b.Recipe >= 0 && b.Recipe < _recipes.Count; var whole = making ? (int)(Math.Clamp(b.Busy, 0, 1) * 100) : -1;
        var key = HashCode.Combine(b.Recipe, whole, b.Enough, making ? _recipes[b.Recipe].Shown : ""); if (_worksTip[k] is { } had && _worksTipKey[k] == key) return had; _worksTipKey[k] = key;
        var name = KindOf(b)?.Shown ?? "Gun works";
        return _worksTip[k] = !making ? name + "\nChoose what to make" : b.Enough ? name + "\nStarts again when stock runs low" : $"{name}\nMakes {_recipes[b.Recipe].Shown.ToLowerInvariant()}: {whole}%";
    }

    /// <summary>The ship's make tiles' clicks, for its panel and the Make bar alike (so the two never differ). v0.1.2 (ui-build W4; B13 gaps 45, 46): a click makes one, Shift+click
    /// builders.queueMany; a right click: repeating, stop repeating; some wait, the last taken back; none, keep making it.</summary>
    private void MakeClicks(PlayContext c, int ship, in MakeInfo m, int waits, int last, bool loop, bool clicked, bool shift, bool right)
    {
        shift |= KeyShift; // v0.3.4 (v034-hand, B29): Shift+letter on a making tile (the ship's, the Muster hall's) queues five as Shift+click does
        if (clicked)
        {
            var times = shift ? Math.Max(1, c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Builders.QueueMany : 5) : 1;
            for (var t = 0; t < times; t++) c.Battle.Give(new Order(OrderKind.Make, ship, What: m.Number)); c.Deeds.Did("make " + m.Name);
        }
        if (!right) return;
        if (loop || waits == 0) { c.Battle.Give(new Order(OrderKind.Make, ship, What: m.Number, Force: true)); c.Deeds.Did((loop ? "repeat off " : "repeat ") + m.Name); }
        else { c.Battle.Give(new Order(OrderKind.Unmake, ship, What: last)); c.Deeds.Did("unmake"); }
    }

    // ---- v0.3.4 (v034-garrison, B10): one tile per standing Muster hall and the Quarters, after the gun works

    private readonly int[] _barLines = new int[32]; private int _barLinesN; private readonly QueueNow[] _lineQueue = new QueueNow[32];
    private readonly string[] _lineNames = new string[32]; private readonly string[] _lineTip = new string[32]; private readonly int[] _lineTipKey = new int[32];

    /// <summary>A Muster hall or the Quarters: the picture of what it makes now (its own picture, dimmed, while nothing waits), how far along, how many wait. A click takes it in hand
    /// (its panel opens, the camera stays); a double click goes there too.</summary>
    private void LineTile(PlayContext c, Ui u, Vector2 at, float tile, int k, in BuildingNow b)
    {
        u.Call(_lineNames[k] ??= "makebar.line." + k); var clicked = u.Square(_lineNames[k], at, tile); var hover = u.LastHover;
        var queued = _war!.CopyQueue(b.Number, _lineQueue); var head = -1; var part = 0f; var waits = 0;
        for (var i = 0; i < queued; i++) { var q = _lineQueue[i]; if ((uint)q.Make >= (uint)_makes.Count || _makes[q.Make].Made == Made.Research) continue; waits++; if (head < 0) { head = q.Make; part = q.Part; } }
        var kind = KindOf(b); var picture = head >= 0 ? CostCard.MakePicture(_makes[head].Name) : CostCard.BuildingPicture(kind?.Name ?? "muster_hall");
        var pad = MathF.Max(2, tile * 0.08f); var dim = head < 0; u.Icon(at + new Vector2(pad), new Vector2(tile - 2 * pad), picture, dim ? 0.6f : 0, dim ? 0.6f : 1);
        if (head >= 0 && part > 0) { var line = MathF.Max(1, InterfaceData.Now.MakeBar.Progress); u.Box(at + new Vector2(0, tile - line), new Vector2(tile * Math.Clamp(part, 0, 1), line), Ui.Orange, 0); }
        if (waits > 0) { var size = MathF.Max(8, InterfaceData.Now.MakeBar.Count); var words = CostCard.Num(waits); u.TextAt(at + new Vector2(tile - u.Measure(words, size) - 3, tile - size * 1.25f - 1), words, Ui.Bone, size); }
        if (clicked)
        {
            var twice = _barClickWorks == b.Number && _now - _barClickAt < BarDoubleClick; _barClickWorks = twice ? -1 : b.Number; _barClickAt = _now;
            c.TakeBuilding?.Invoke(b.Number); if (twice) { c.Camera.Focus = c.Live.Place(b.X, b.Z); c.Jump(new Vector2(b.X, b.Z), c.Camera.ViewWidthMetres); c.Deeds.Did("make bar line there"); }
        }
        if (hover) u.Hint(at, new Vector2(tile), LineTip(k, kind?.Shown ?? "Muster hall", head, part, waits));
    }

    /// <summary>The line tile's hover: its name, then what it makes and how far along, or that nothing waits. Made again only when one of them changes.</summary>
    private string LineTip(int k, string name, int head, float part, int waits)
    {
        var whole = head >= 0 ? (int)(Math.Clamp(part, 0, 1) * 100) : -1; var key = HashCode.Combine(name, head, whole, waits); if (_lineTip[k] is { } had && _lineTipKey[k] == key) return had; _lineTipKey[k] = key;
        return _lineTip[k] = head < 0 ? name + "\nNothing to make" : $"{name}\nMakes {_makes[head].Shown.ToLowerInvariant()}: {whole}%{(waits > 1 ? $" ({waits - 1} more)" : "")}";
    }
}
