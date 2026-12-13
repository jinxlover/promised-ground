using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Build 4, the research track: research works like Factorio's tree. The queue is the ship's own queue (Structure.Queue, saved already): its research entries in order, the first
// goes on (StepLine in BattleSim.War.Build.cs). Here: adding a research also queues the prerequisites it still lacks, in front of it; moving one to the front brings its missing
// prerequisites with it; taking one out also takes out what waits on it. A research whose prerequisites are not all known never starts (WhyNot), and is never left at the head.
// v0.3.2 (v032-workers, G20): each research keeps its own progress and its paid price (WarState.ResearchPart, ResearchPaid, by make number). Moved behind another, it waits with both
// and goes on from there when its turn comes. Taken out of the queue (or with what it waited on), its price comes back and its progress is lost (ForgetResearch).
public sealed partial class BattleSim
{
    /// <summary><see cref="OrderKind.Research"/>: What = the research's make number. X = 0: add it at the end of the queue (with its missing prerequisites before it); 1: move it to the
    /// front (with them); -1: take it out (and whatever in the queue waits on it).</summary>
    private void ResearchOrder(in Told o)
    {
        var w = _w!; if ((uint)o.What >= (uint)_d.Makes.Length || _d.Makes[o.What].Made != Made.Research || _d.Makes[o.What].Hidden /* v0310-hangar */ || w.Ship is not { Ruin: false } ship || _d.Makes[o.What].At != KindOf(ship).Name) return;
        if (o.X < 0) { var at = ship.Queue.IndexOf(o.What); if (at < 0) return; ForgetResearch(o.What); ship.Queue.RemoveAt(at); if (at < ship.For.Count) ship.For.RemoveAt(at); DropOrphans(ship); }
        else
        {
            if (w.Known.Contains(_d.Makes[o.What].Name)) return; Span<int> chain = stackalloc int[_d.Makes.Length]; Span<bool> seen = stackalloc bool[_d.Makes.Length]; var n = 0; Chain(o.What, chain, seen, ref n, 0);
            if (o.X == 0) { foreach (var m in chain[..n]) if (!ship.Queue.Contains(m) && ship.Queue.Count < 40) { ship.Queue.Add(m); ship.For.Add(-1); } }
            else
            {
                // the research entries in their new order: the chain, then the rest as they were. Only research moves; people and trucks keep their places in their own line.
                Span<int> rest = stackalloc int[ship.Queue.Count]; var r = 0; for (var i = 0; i < ship.Queue.Count; i++) { var m = ship.Queue[i]; if (_d.Makes[m].Made == Made.Research && chain[..n].IndexOf(m) < 0) rest[r++] = m; }
                for (var i = ship.Queue.Count - 1; i >= 0; i--) if (_d.Makes[ship.Queue[i]].Made == Made.Research) { ship.Queue.RemoveAt(i); if (i < ship.For.Count) ship.For.RemoveAt(i); }
                foreach (var m in chain[..n]) if (ship.Queue.Count < 40) { ship.Queue.Add(m); ship.For.Add(-1); }
                foreach (var m in rest[..r]) if (ship.Queue.Count < 40) { ship.Queue.Add(m); ship.For.Add(-1); }
            }
        }
    }

    /// <summary>v0.3.2 (v032-workers, G20): the progress arrays have a place for every make (sized once; an old save's are empty until then).</summary>
    private void ResearchSized()
    {
        var w = _w!; var n = _d.Makes.Length; if (w.ResearchPart.Length < n) Array.Resize(ref w.ResearchPart, n); if (w.ResearchPaid.Length < n) Array.Resize(ref w.ResearchPaid, n);
    }

    /// <summary>v0.3.2 (v032-workers, G20): a research leaves the queue unfinished: what was paid for it comes back (into the supply depots, as before), and its progress is lost.</summary>
    private void ForgetResearch(int make)
    {
        if ((uint)make >= (uint)_d.Makes.Length) return; ResearchSized(); var w = _w!; if (w.ResearchPaid[make]) PayBack(Side.Humans, _d.Makes[make].Cost); w.ResearchPaid[make] = false; w.ResearchPart[make] = 0; AgeForgot(make); // v0.3.3 (contract; v033-ages): its kept spot goes
    }

    /// <summary>v0.3.2 (v032-workers, G20): how far a research is (0..1) and whether its price was paid; for the view.</summary>
    private (float Part, bool Paid) ResearchNow(int make) { var w = _w!; return (uint)make < (uint)w.ResearchPart.Length ? (w.ResearchPart[make], (uint)make < (uint)w.ResearchPaid.Length && w.ResearchPaid[make]) : (0, false); }

    /// <summary>The research <paramref name="make"/> and every prerequisite it still lacks, prerequisites first (deepest first), each once. Unknown names and loops are skipped.</summary>
    private void Chain(int make, Span<int> chain, Span<bool> seen, ref int n, int depth)
    {
        if (seen[make] || depth > 64) return; seen[make] = true; var m = _d.Makes[make];
        if (m.Needs is { } needs) foreach (var need in needs) { var p = MakeNamed(need); if (p >= 0 && _d.Makes[p].Made == Made.Research && !_w!.Known.Contains(need)) Chain(p, chain, seen, ref n, depth + 1); }
        chain[n++] = make;
    }

    private int MakeNamed(string name) { for (var i = 0; i < _d.Makes.Length; i++) if (_d.Makes[i].Name == name) return i; return -1; }

    /// <summary>Takes out of the queue every research that waits on something neither known nor waiting before it, until none is left.</summary>
    private void DropOrphans(Structure ship)
    {
        for (var changed = true; changed;)
        {
            changed = false; for (var i = 0; i < ship.Queue.Count && !changed; i++)
            {
                var m = _d.Makes[ship.Queue[i]]; if (m.Made != Made.Research || m.Needs is null) continue;
                foreach (var need in m.Needs)
                {
                    if (_w!.Known.Contains(need)) continue; var p = MakeNamed(need); if (p < 0) continue; var at = ship.Queue.IndexOf(p); if (at >= 0 && at < i) continue;
                    ForgetResearch(ship.Queue[i]); ship.Queue.RemoveAt(i); if (i < ship.For.Count) ship.For.RemoveAt(i); changed = true; break; // v0.3.2 (G20): its price back
                }
            }
        }
    }

    /// <summary>The research queue: make numbers in order, the first being researched.</summary>
    public int CopyResearch(Span<int> into)
    {
        if (_w?.Ship is not { } ship) return 0; var n = 0; foreach (var m in ship.Queue) if (n < into.Length && _d.Makes[m].Made == Made.Research) into[n++] = m; return n;
    }

    /// <summary>What knowing this research opens, in words: buildings, works' recipes, things the ship makes, kits. "" for nothing named. Asked by the panel, not each tick.</summary>
    public string Unlocks(int make)
    {
        if (_w is null || (uint)make >= (uint)_d.Makes.Length) return ""; var name = _d.Makes[make].Name; var s = "";
        foreach (var b in _d.Buildings) if (b.Needs == name && b.Whose == Side.Humans) s += (s == "" ? "" : ", ") + b.Shown;
        foreach (var r in _d.Recipes) if (r.Needs == name) s += (s == "" ? "" : ", ") + r.Shown;
        foreach (var m in _d.Makes) if (m.Made != Made.Research && !m.Hidden && m.Needs is { } needs && Array.IndexOf(needs, name) >= 0) s += (s == "" ? "" : ", ") + m.Shown;
        foreach (var k in _d.Kits) if (k.Needs == name) s += (s == "" ? "" : ", ") + "kit: " + k.Shown.ToLowerInvariant();
        foreach (var l in _d.CraftLoads) if (l.Needs == name) s += (s == "" ? "" : ", ") + "Sparrow: " + l.Shown.ToLowerInvariant(); // v0.3.10 (v0310-hand): the loads behind it
        // v0.3.3 (v033-ages): research behind it (an age step opens its age), calls behind it, and a step's section ("Lands: Quarters")
        foreach (var m in _d.Makes) if (m.Made == Made.Research && !m.Hidden /* v0310-hangar */ && m.Name != name && m.Needs is { } rn && Array.IndexOf(rn, name) >= 0) s += (s == "" ? "" : ", ") + (m.Shown.StartsWith("Research: ", StringComparison.Ordinal) ? m.Shown[10..] : m.Shown);
        foreach (var c in _d.Calls) if (c.Needs == name) s += (s == "" ? "" : ", ") + c.Shown;
        if (_d.Makes[make].Wing is { Length: > 0 } wing && BuildingKind(wing) is >= 0 and var wk) s += (s == "" ? "" : ", ") + "Lands: " + _d.Buildings[wk].Shown;
        return s;
    }
}
