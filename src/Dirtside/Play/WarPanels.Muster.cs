using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.4 (v034-garrison, B10; plan E:/Dirtside-data/v034-prep/plan-v034-garrison.md section 2). A building of ours with a people's line of its own (a Muster hall, the Quarters): its part of
// the building panel. "Make": a tile for each thing that may be made there (war.json makes whose "at" or "also" names its kind: MakeInfo.Where), drawn with the ship panel's own Tile and
// clicked through the ship panel's own MakeClicks, so they look, card and click as the ship's do (and the keys the panel gives its tiles work here). With several halls chosen a click goes
// to the one with the fewest waiting. Then what waits (a click takes one back) and "Meeting point" (as the ship's; a right click on the ground or a building does the same).
// Nothing new on the wire: the queue is the building's own (CopyQueue), the orders Make, Unmake and Rally as at the ship.
public sealed partial class WarPanels
{
    /// <summary>The make may be made at a building of this kind (its "at" or "also").</summary>
    internal static bool MadeAtKind(in MakeInfo m, string kind) { var w = m.Where; if (w is null) return false; for (var i = 0; i < w.Count; i++) if (w[i] == kind) return true; return false; }

    /// <summary>Some make of ours may be made at a building of this kind that is not the ship.</summary>
    private bool LineKind(BuildingInfo k)
    {
        if (k.Does == Purpose.Headquarters) return false;
        if (!ReferenceEquals(_lineKindsOf, _makes)) // review 5: the kinds with a line, found again only when the list of makes is new, never per building per frame
        {
            _lineKindsOf = _makes; _lineKinds.Clear();
            for (var i = 0; i < _makes.Count; i++) { var m = _makes[i]; if (m.Side != Side.Humans || m.Made == Made.Research || m.Where is not { } where) continue; for (var j = 0; j < where.Count; j++) _lineKinds.Add(where[j]); }
        }
        return _lineKinds.Contains(k.Name);
    }
    private readonly HashSet<string> _lineKinds = new(StringComparer.Ordinal); private IReadOnlyList<MakeInfo>? _lineKindsOf;

    partial void MusterPanel(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        if (b.Side != Side.Humans || b.Ruin || b.Built < 1 || !LineKind(k)) return;
        ui.Space(4); ui.Text("Make", Ui.Bone, 15); var queued = _war!.CopyQueue(b.Number, _queue);
        var making = -1; for (var i = 0; i < queued; i++) if ((uint)_queue[i].Make < (uint)_makes.Count && _makes[_queue[i].Make].Made != Made.Research) { making = _queue[i].Make; break; }
        var n = 0; var tiles = Tiles(ui); foreach (var m in _makes)
        {
            if (m.Side != Side.Humans || m.Made == Made.Research || !MadeAtKind(m, k.Name)) continue; ui.Call("make." + m.Name); var waits = 0; var last = -1; var loop = false;
            for (var i = 0; i < queued; i++) if (_queue[i].Make == m.Number) { waits++; last = i; loop |= _queue[i].Repeat; }
            var clicked = Tile(ui, n++, tiles, CostCard.MakePicture(m.Name), waits > 0 ? Waiting(m.Shown, waits) : m.Shown, m.Why != "" ? m.Why : null, m.Cost, m.Seconds, m.Means, m.Crew, m.Number == making);
            var u = ui as Ui; if (u is not null && loop) Loop(u, u.LastTile);
            if (clicked) MakeClicks(c, FewestWaiting(c, b.Number, k), m, waits, last, loop, true, u is { Shift: true }, false); // several chosen: the one with the fewest waiting
            if (u?.RightOnLastTile == true) MakeClicks(c, b.Number, m, waits, last, loop, false, false, true); // the right click is this one's (its repeat, its last one back)
        }
        Queue(c, ui, b, false); if (k.Does == Purpose.Hangar) return; /* v0.3.10 (v0310-hand): an aircraft lives where it is made */ ui.Space(4); ui.Call("rally"); if (ui.Button(_rally ? "Click on the ground" : "Meeting point", 180)) _rally = !_rally;
    }

    /// <summary>Of the chosen buildings of this kind, the one with the fewest people waiting (this one when it is alone or ties). Of hangars, one with a bay left for it before any that is full.</summary>
    private int FewestWaiting(PlayContext c, int number, BuildingInfo k)
    {
        var hangar = k.Does == Purpose.Hangar; var best = number; var least = hangar ? BayTurn(c, number) : Waits(number); foreach (var n in Chosen(c)) { if (n == number || !_war!.Building(n, out var o) || o.Ruin || o.Built < 1 || KindOf(o)?.Name != k.Name) continue; var w = hangar ? BayTurn(c, n) : Waits(n); if (w < least) { least = w; best = n; } }
        return best;
    }

    /// <summary>v0.3.10 (v0310-hand): how soon a hangar could begin one more: what waits there while a bay is left for it, far behind when none is (it would wait till an aircraft is lost), last when it comes down. The one being
    /// made is in the queue and its bay has no aircraft yet, so both count it.</summary>
    private int BayTurn(PlayContext c, int number)
    {
        const int full = 1000; var w = Waits(number); if (!StripBook.Of(c).Hangar(_war!, number, out var h)) return w; if (_war!.Building(number, out var b) && b.Doomed) return int.MaxValue;
        var bays = (h.Left.Craft < 0 ? 1 : 0) + (h.Right.Craft < 0 ? 1 : 0); return w < bays ? w : full + w - bays;
    }

    private readonly QueueNow[] _waitsQueue = new QueueNow[32];
    private int Waits(int number) { var n = _war!.CopyQueue(number, _waitsQueue); var c = 0; for (var i = 0; i < n; i++) if ((uint)_waitsQueue[i].Make < (uint)_makes.Count && _makes[_waitsQueue[i].Make].Made != Made.Research) c++; return c; }
}
