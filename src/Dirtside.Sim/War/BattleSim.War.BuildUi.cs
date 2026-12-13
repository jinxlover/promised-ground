using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.2 (ui-build W4; plan B5 item 1, B13 gaps 45-47). OWNER: the ui-build track. The rules behind the build bar's new tools:
// Turn: R over one of our outlines not yet begun turns it a quarter (it must still fit, leaving itself out).
// Unmark: Ctrl+Z after a Deconstruct box takes its marks off what has not begun to come down.
// Repeat: a make at the ship goes round again when made, and waits at the head of its line while goods are short (it never stops by itself).
// Improve: a better kind of the same job (war.json "improves") is built over one of ours where it stands; the old one works until the new one is finished, then comes down.
// One thread (orders and the step), except CanImprove, which only reads.
public sealed partial class BattleSim
{
    /// <summary>The most a headquarters' line holds (Make refuses past it; a repeat waits for room).</summary>
    private const int MostQueued = 40;

    /// <summary>R over an outline: turned a quarter on (way &gt; 0) or back. Only ours, not begun (Built 0), not a drawn line, and only where it still fits.</summary>
    private void TurnOrder(Structure s, int way)
    {
        if (s.Side != Side.Humans || s.Ruin || s.Built > 0 || s.Long > 0 || Fixed(s) /* v0.3.3 (v033-ages) */ || way == 0) return; var d = KindOf(s); if (Lined(d) || IsHangar(d) /* v0.3.10 (v0310-hand): it faces its strip */) return;
        var yaw = s.Yaw + MathF.Sign(way) * MathF.PI / 2; yaw = MathF.IEEERemainder(yaw, MathF.Tau);
        if (!CanBuild(new Told(OrderKind.Build, -1, s.X, s.Z, s.X + MathF.Sin(yaw) * 10, s.Z + MathF.Cos(yaw) * 10, s.Kind), s.Number).Can) return;
        s.Yaw = yaw; s.Version++;
    }

    /// <summary>Ctrl+Z after a Deconstruct box: the marks come off what lies in the box X, Z to ToX, ToZ and has not begun to come down (no work on it yet). Outlines a box cancelled are gone
    /// for good (their price came back).</summary>
    private void UnmarkOrder(in Told o)
    {
        if (_w is not { } w || !float.IsFinite(o.X + o.Z + o.ToX + o.ToZ)) return;
        float lx = MathF.Min(o.X, o.ToX) - 0.25f, hx = MathF.Max(o.X, o.ToX) + 0.25f, lz = MathF.Min(o.Z, o.ToZ) - 0.25f, hz = MathF.Max(o.Z, o.ToZ) + 0.25f;
        foreach (var s in w.Buildings)
        {
            if (!s.Doomed || s.Undo > 0 || s.Ruin && !OpenHole(s)) continue;
            if (OpenHole(s) ? s.X < lx || s.X > hx || s.Z < lz || s.Z > hz : s.Side != Side.Humans || !Inside(s, lx, hx, lz, hz) && !Over(s, o.X, o.Z)) continue; Unmark(s);
        }
        for (var r = 0; r < w.Wrecks.Length; r++) { ref var wr = ref w.Wrecks[r]; if (wr.Used && wr.Doomed && wr.Work <= 0 && wr.X >= lx && wr.X <= hx && wr.Z >= lz && wr.Z <= hz) wr.Doomed = false; }
    }

    /// <summary>Repeat at the ship (a right click on its make tile): on, it is queued if none waits and goes round again each time it is made; off, the one waiting is made and no more.
    /// Research never repeats.</summary>
    private void RepeatOrder(Structure? s, int make)
    {
        if (s is null || s.Side != Side.Humans || !HasLine(KindOf(s)) || (uint)make >= (uint)_d.Makes.Length || !MakesAt(_d.Makes[make], KindOf(s)) || _d.Makes[make].Made == Made.Research) return; // v0.3.4 (contract; v034-garrison): any building with a line
        if (s.Repeats.Remove(make)) return; if (!Unlocked(_d.Makes[make].Needs) || s.Repeats.Count >= _d.Makes.Length) return;
        s.Repeats.Add(make); if (!s.Queue.Contains(make) && s.Queue.Count < MostQueued) { s.Queue.Add(make); s.For.Add(-1); }
    }

    /// <summary>The building a better kind would be built over at X, Z: one of ours of the kind it improves, standing, not marked, nothing already being built over it. Null: none.</summary>
    private Structure? ImprovedAt(BattleData.BuildingData d, float x, float z)
    {
        if (d.Improves is not { Length: > 0 } from || _w is not { } w) return null; Structure? best = null; var least = 4f * 4f;
        foreach (var s in w.Buildings)
        {
            if (!s.Stands || s.Side != Side.Humans || s.Doomed || KindOf(s).Name != from) continue; var d2 = (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z); if (d2 >= least) continue;
            var taken = false; foreach (var t in w.Buildings) if (t.Improves == s.Number && !t.Ruin) { taken = true; break; } if (!taken) { least = d2; best = s; }
        }
        return best;
    }

    /// <summary>Whether the better kind What can be built over one of ours near X, Z (any thread: reads only). The window asks with Force set.</summary>
    private BuildGuess CanImprove(in Told o)
    {
        if (_w is null || (uint)o.What >= (uint)_d.Buildings.Length || !float.IsFinite(o.X + o.Z)) return new BuildGuess(false, "Nothing like that", -1, 0, false); var d = _d.Buildings[o.What];
        if (d.Improves is not { Length: > 0 }) return new BuildGuess(false, "That can't be built over another", -1, 0, false); if (Lined(d)) return PlatingRow(d) ? CanPlate(o) : new BuildGuess(false, "That can't be built over another", -1, 0, false); // v0.3.5 (v035-siege, C14): a line that improves a wall plates it (BattleSim.War.Plating.cs)
        if (ImprovedAt(d, o.X, o.Z) is not { } old) return new BuildGuess(false, "Nothing here to improve", -1, d.Seconds, CanPay(d.Whose, d.Cost));
        return CanBuild(new Told(OrderKind.Build, o.Group, old.X, old.Z, old.X + MathF.Sin(old.Yaw) * 10, old.Z + MathF.Cos(old.Yaw) * 10, o.What), old.Number, over: true);
    }

    /// <summary>Improve: the better kind's outline over the old one, facing as it does; it waits for goods and builders like any order, and is the chosen Engineers' if they are in hand.</summary>
    private void ImproveOrder(in Told o)
    {
        if ((uint)o.What < (uint)_d.Buildings.Length && Lined(_d.Buildings[o.What])) { PlateOrder(o); return; } // v0.3.5 (v035-siege, C14): plating a wall (BattleSim.War.Plating.cs)
        if (!CanImprove(o).Can) return; var d = _d.Buildings[o.What]; if (ImprovedAt(d, o.X, o.Z) is not { } old || !Room()) return;
        var s = Place(o.What, old.X, old.Z, old.Yaw, 0); if (s is null) return; if (!_aideGives) _lastPlaced = s.Number; // v0.3.2 (v032-workers, review): Labour Dir 2 after an Improve
        s.Improves = old.Number; s.Waiting = !Free(d.Cost); s.Short = Good.None; s.Why = "Waiting for Engineers"; s.Asked = !_aideGives; s.RallyX = old.RallyX; s.RallyZ = old.RallyZ; s.RallyOn = old.RallyOn;
        if (TeamOf(o.Group) is { } q) { if (q.Trade == Trade.Plough) s.Why = WaitingForPlough; if (!(o.Then && QueueSite(q, s))) { if (!o.Then) q.QueueN = 0; q.Site = s.Number; q.SiteAt = s.Slot; q.Hand = 0; SetAnchor(q, s.X, s.Z); JobTaken(q); } }
        else if (s.Asked) SendFar(s);
    }

    /// <summary>Finished over an old building (Improve): the old one comes down now, before the new one takes its ground (its share comes back as piles, as any taken down).</summary>
    private void Improved(Structure s)
    {
        if (Lined(KindOf(s))) { PlatingDone(s); return; } // v0.3.5 (v035-siege, C14): a plating outline is done by Lay before Finish; should one ever reach here, the same end
        var number = s.Improves; s.Improves = -1; if (Find(number) is not { Ruin: false, Side: Side.Humans } old || Fixed(old) /* v0.3.3 (v033-ages) */) return; MoveGarrison(old, s); /* v0.3.4 (v034-garrison, B27): the squad inside a bunker stays in (BattleSim.War.Muster.cs) */ TakeDown(old, _d.Builders.TakenDown);
    }
}
