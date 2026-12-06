using System.Runtime.InteropServices;
using System.Text;

namespace Dirtside.Sim.Factory;

/// <summary>What a machine is up to, and if it stands still, why.</summary>
public enum Doing : byte { Nothing, Working, Starved, Full, NoFuel, NoPower }

/// <summary>Chests, sheds, heaps, the lander, and the stock of the mess hall, study house, armoury and aid post.</summary>
public sealed class Store(int thing, int only, int cap, int items)
{
    public readonly int Thing = thing, Only = only, Cap = cap; public readonly int[] Has = new int[items];
    /// <summary>Promised to somebody who is on the way to fetch it, and what carriers are bringing.</summary>
    public readonly int[] Promised = new int[items], Coming = new int[items];
    /// <summary>How much the steward wants carried here by hand.</summary>
    public readonly int[] Want = new int[items];
    public int Total, Limit = cap;
    /// <summary>A war building's store in a yard (Build 4): its arrays are the building's own (Has, and Going as Promised, and Coming), so trucks and arms read and change one number.
    /// What it takes and gives is <see cref="Room"/> and <see cref="Gives"/>, which the war sets each second.</summary>
    public Store(int thing, int[] has, int[] going, int[] coming) : this(thing, -1, 1, has.Length) { Has = has; Promised = going; Coming = coming; Room = new int[has.Length]; Gives = new bool[has.Length]; }
    /// <summary>A war building's store: how many of each item it has room for in all (0: it takes none), and which it gives out. Null: a plain store (Total against Limit; gives anything).</summary>
    public readonly int[]? Room; public readonly bool[]? Gives;
    public bool Wants(int item) => Room is { } r ? Has[item] + Coming[item] < r[item] : (Only <= 0 || Only == item) && Total < Limit;
    /// <summary>Whether an arm may take this item out.</summary>
    public bool Out(int item) => Gives is not { } g || g[item];
    public int Spare(int item) => Has[item] - Promised[item];
    public void Put(int item, int n) { Has[item] += n; Total += n; }
    public int Take(int item, int n) { n = Math.Min(n, Has[item]); Has[item] -= n; Total -= n; return n; }
    public int Most() { if (Only > 0) return Only; var m = 0; for (var i = 1; i < Has.Length; i++) if (Has[i] > Has[m]) m = i; return m; }
}

public struct Machine
{
    public int Thing, Recipe, Progress, Fuel, FuelItem, FuelKj, Grid; public Six In; public Four Out; public long MindedUntil, Worked, Starved, Full, Dark; public Doing State; public float Speed, Skill;
    /// <summary>The steward has shut it: it doesn't run and takes nothing in.</summary>
    public bool Shut;
    /// <summary>Pipe nets at its five mouths: two ducts that run through it north to south, three on the east face. -1 none.</summary>
    public int N0, N1, N2, N3, N4;
}
public struct Extractor { public int Thing, Item, Buffer, Cursor, Out, Grid, Net; public float Progress, Speed, Skill; public long MindedUntil, Worked, Blocked, Dark; public Doing State; public bool Spent; }
public struct Engine { public int Thing, Fuel, FuelItem, FuelKj, Water, Grid, N0, N1; public float Load; }
/// <summary>Power: in a war yard, the share of its power the war's net gives it (set every half second). Gone: taken away; it sleeps for good.</summary>
public struct Arm { public int Thing, Filter, Holding, Next; public Spot From, To; public byte Lane, Misses; public bool Idle, Back; public int Grid; public float Power; public bool Gone; }

public sealed partial class Works
{
    /// <summary>Machines think every half second.</summary>
    public const int Slice = 10; private const int Wheel = 64;
    private readonly List<Machine> _machines = []; private readonly List<Extractor> _extractors = []; private readonly List<Engine> _engines = []; private readonly List<Arm> _arms = []; private readonly List<Store> _stores = [];
    private readonly int[] _wheel = new int[Wheel];
    public Span<Machine> Machines => CollectionsMarshal.AsSpan(_machines);
    public Span<Extractor> Extractors => CollectionsMarshal.AsSpan(_extractors);
    public Span<Engine> Engines => CollectionsMarshal.AsSpan(_engines);
    public Span<Arm> Arms => CollectionsMarshal.AsSpan(_arms);
    public List<Store> Stores => _stores;

    // ---- arms ----
    private void Wake(int arm, int ticks) { var b = (int)((World.Tick + Math.Clamp(ticks, 1, Wheel - 1)) % Wheel); Arms[arm].Next = _wheel[b]; _wheel[b] = arm; }
    private void LinkArm(int i)
    {
        ref var a = ref Arms[i]; var t = _things[a.Thing]; var reach = Of(a.Thing).Reach; int here = Map.At(t.X, t.Z), to = here, from = here; for (var k = 0; k < reach; k++) { to = Ahead(to, t.Dir); from = Ahead(from, (t.Dir + 2) & 3); }
        a.From = SpotAt(from); a.To = SpotAt(to); if (a.To.Kind == Holder.Belt) a.Lane = (byte)FarLane(a.To.Slot, t.Dir); a.Grid = Yard ? -1 : GridAt(t);
    }
    private void StepArms()
    {
        var b = (int)(World.Tick % Wheel); var i = _wheel[b]; _wheel[b] = -1; var arms = Arms;
        while (i >= 0)
        {
            ref var a = ref arms[i]; var next = a.Next; if (a.Gone) { i = next; continue; } var power = Yard ? a.Power : Power(a.Grid, Of(a.Thing).Kw * 0.5f); var half = power < 0.05f ? 0 : (int)(_armTicks / 2 / power);
            if (half == 0 || a.From.Kind == Holder.None || a.To.Kind == Holder.None) { a.Idle = true; Wake(i, 40); }
            else if (a.Holding == 0)
            {
                var got = TakeFrom(a.From, a.Filter, a.To);
                if (got > 0) { a.Holding = got; a.Idle = false; a.Misses = 0; Wake(i, half); } else { a.Idle = true; if (a.Misses < 10) a.Misses++; Wake(i, a.From.Kind == Holder.Belt ? 3 + a.Misses : 5 + a.Misses * 2); }
            }
            else if (GiveTo(a.To, a.Holding, a.Lane)) { a.Holding = 0; a.Misses = 0; Wake(i, half); }
            else { a.Idle = true; if (a.Misses < 10) a.Misses++; Wake(i, 3 + a.Misses); }
            i = next;
        }
    }

    private bool Wants(Spot to, int item)
    {
        switch (to.Kind)
        {
            case Holder.Belt: return true;
            case Holder.Store: return _stores[to.Slot].Wants(item);
            case Holder.Engine: { ref var e = ref Engines[to.Slot]; return Cat.FuelKj[item] > 0 && e.Fuel < 8 && (e.Fuel == 0 || e.FuelItem == item); }
            case Holder.Machine:
            {
                ref var m = ref Machines[to.Slot]; if (m.Recipe >= 0) { var r = Cat.Recipes[m.Recipe].In; for (var k = 0; k < r.Length; k++) if (r[k].Item == item) { if (m.In[k] < r[k].Count * 2 + 1) return true; break; } }
                return Of(m.Thing).Burn > 0 && Cat.FuelKj[item] > 0 && m.Fuel < 4 && (m.Fuel == 0 || m.FuelItem == item);
            }
            default: return false;
        }
    }
    private bool GiveTo(Spot to, int item, int lane)
    {
        if (to.Kind == Holder.Belt) return PutOnBelt(to.Slot, lane, item); if (!Wants(to, item)) return false;
        switch (to.Kind)
        {
            case Holder.Store: _stores[to.Slot].Put(item, 1); return true;
            case Holder.Engine: { ref var e = ref Engines[to.Slot]; e.FuelItem = item; e.Fuel++; return true; }
            default:
            {
                ref var m = ref Machines[to.Slot]; if (m.Recipe >= 0) { var r = Cat.Recipes[m.Recipe].In; for (var k = 0; k < r.Length; k++) if (r[k].Item == item && m.In[k] < r[k].Count * 2 + 1) { m.In[k]++; return true; } }
                m.FuelItem = item; m.Fuel++; return true;
            }
        }
    }
    private int TakeFrom(Spot from, int filter, Spot to)
    {
        switch (from.Kind)
        {
            case Holder.Belt: return TakeFromBelt(from.Slot, filter, to);
            case Holder.Machine:
            {
                ref var m = ref Machines[from.Slot]; if (m.Recipe < 0) return 0; var r = Cat.Recipes[m.Recipe].Out;
                for (var k = 0; k < r.Length; k++) if (m.Out[k] > 0 && !Cat.Liquid[r[k].Item] && (filter <= 0 || filter == r[k].Item) && Wants(to, r[k].Item)) { m.Out[k]--; return r[k].Item; }
                return 0;
            }
            case Holder.Store: { var s = _stores[from.Slot]; if (filter > 0) return s.Spare(filter) > 0 && s.Out(filter) && Wants(to, filter) ? s.Take(filter, 1) * filter : 0; for (var i = 1; i < s.Has.Length; i++) if (s.Spare(i) > 0 && s.Out(i) && Wants(to, i)) return s.Take(i, 1) * i; return 0; }
            case Holder.Extractor: { ref var e = ref Extractors[from.Slot]; if (e.Buffer <= 0 || !Wants(to, e.Item)) return 0; e.Buffer--; return e.Item; }
            default: return 0;
        }
    }

    // ---- machines ----
    private void StepMachines()
    {
        var all = Machines;
        for (var i = (int)(World.Tick % Slice); i < all.Length; i += Slice)
        {
            ref var m = ref all[i]; if (m.Recipe < 0) continue; if (m.Shut && m.Progress == 0) { m.State = Doing.Nothing; continue; } var r = Cat.Recipes[m.Recipe]; var b = Of(m.Thing); if (r.In.Length > 0) Pipes(ref m, r);
            if (m.Progress == 0)
            {
                var room = true; for (var k = 0; k < r.Out.Length; k++) if (m.Out[k] >= r.Out[k].Count * 2 + (Cat.Liquid[r.Out[k].Item] ? 800 : 2)) room = false;
                if (!room) { m.State = Doing.Full; m.Full += Slice; continue; }
                var ready = Allowed[m.Recipe]; for (var k = 0; k < r.In.Length; k++) if (m.In[k] < r.In[k].Count) ready = false;
                if (!ready) { m.State = Doing.Starved; m.Starved += Slice; continue; }
                for (var k = 0; k < r.In.Length; k++) { m.In[k] -= r.In[k].Count; Ledger.Used[r.In[k].Item] += r.In[k].Count; }
                m.Progress = 1;
            }
            var speed = (m.MindedUntil > World.Tick ? m.Skill : 0.5f) * MachineBonus;
            if (b.Burn > 0)
            {
                if (m.FuelKj <= 0) { if (m.Fuel == 0) { m.State = Doing.NoFuel; m.Dark += Slice; continue; } m.Fuel--; m.FuelKj += Cat.FuelKj[m.FuelItem]; Ledger.Burned[m.FuelItem]++; }
                m.FuelKj -= (int)(b.Burn * speed * Slice * World.Dt) + 1;
            }
            if (b.Kw > 0) { var p = Power(m.Grid, b.Kw * Slice); if (p < 0.02f) { m.State = Doing.NoPower; m.Dark += Slice; continue; } speed *= p; }
            m.State = Doing.Working; m.Speed = speed; m.Worked += Slice; m.Progress += (int)(speed * Slice * 256); if (m.Progress < r.Ticks * 256) continue;
            m.Progress = 0; for (var k = 0; k < r.Out.Length; k++) { m.Out[k] += r.Out[k].Count; Ledger.Made[r.Out[k].Item] += r.Out[k].Count; }
        }
    }

    /// <summary>Whether a machine would start now: room for what it makes, and everything it needs at hand.</summary>
    public bool CouldRun(int machine)
    {
        ref var m = ref Machines[machine]; if (m.Recipe < 0 || !Allowed[m.Recipe]) return false; var r = Cat.Recipes[m.Recipe]; for (var k = 0; k < r.Out.Length; k++) if (m.Out[k] >= r.Out[k].Count * 2 + (Cat.Liquid[r.Out[k].Item] ? 800 : 2)) return false;
        for (var k = 0; k < r.In.Length; k++) if (m.In[k] < r.In[k].Count) return false; return true;
    }

    // ---- digging ----
    private void StepExtractors()
    {
        var all = Extractors;
        for (var i = (int)(World.Tick % Slice); i < all.Length; i += Slice)
        {
            ref var e = ref all[i]; var t = _things[e.Thing]; var b = Of(e.Thing); Empty(ref e, t);
            if (e.Spent) { e.State = Doing.Nothing; continue; } var liquid = Cat.Liquid[e.Item]; if (e.Buffer >= (liquid ? 600 : 8)) { e.State = Doing.Full; e.Blocked += Slice; continue; }
            var speed = (e.MindedUntil > World.Tick ? e.Skill : 0.5f) * DigBonus; if (b.Kw > 0) { var p = Power(e.Grid, b.Kw * Slice); if (p < 0.02f) { e.State = Doing.NoPower; e.Dark += Slice; continue; } speed *= p; }
            e.State = Doing.Working; e.Speed = speed; e.Worked += Slice; e.Progress += speed * Cat.Raws[e.Item].PerMinute / 60f * Slice * World.Dt * (liquid ? 100 : 1);
            while (e.Progress >= 1)
            {
                var n = liquid ? (int)e.Progress : 1; e.Progress -= n; if (b.Runs is not ("Field plot" or "Pump") && !DigOne(ref e, t, b.Reach)) { e.Spent = true; break; }
                e.Buffer += n; Ledger.Dug[e.Item] += n;
            }
            Empty(ref e, t);
        }
    }
    private void Empty(ref Extractor e, in Thing t)
    {
        if (e.Buffer == 0) return; if (Cat.Liquid[e.Item]) { if (e.Net >= 0) e.Buffer -= Pour(e.Net, e.Item, e.Buffer); return; }
        var q = _belt[e.Out] - 1; if (q < 0) return; while (e.Buffer > 0 && PutOnBelt(q, FarLane(q, t.Dir), e.Item)) e.Buffer--;
    }
    private bool DigOne(ref Extractor e, in Thing t, int reach)
    {
        int w = t.W + reach * 2, h = t.H + reach * 2, n = w * h;
        for (var k = 0; k < n; k++) { e.Cursor = (e.Cursor + 1) % n; int x = t.X - reach + e.Cursor % w, z = t.Z - reach + e.Cursor / w; if (!Map.In(x, z)) continue; var tile = Map.At(x, z); if (Map.Ore[tile] == e.Item && Map.Dig(tile)) return true; }
        return false;
    }
    /// <summary>How much an extractor put here could dig in all.</summary>
    public long OreUnder(Building b, int x, int z, int item)
    {
        long sum = 0; for (var j = z - b.Reach; j < z + b.H + b.Reach; j++) for (var i = x - b.Reach; i < x + b.W + b.Reach; i++) if (Map.In(i, j) && Map.Ore[Map.At(i, j)] == item) sum += Map.OreLeft[Map.At(i, j)];
        return sum;
    }

    private string Riding(int slot)
    {
        var r = _tiles[slot].Run; if (r < 0) return "nothing"; string a = _lanes[r * 2].Count > 0 ? Cat.Items[_item[r * 2 * Lane + _lanes[r * 2].Head]] : "", b = _lanes[r * 2 + 1].Count > 0 ? Cat.Items[_item[(r * 2 + 1) * Lane + _lanes[r * 2 + 1].Head]] : ""; return a == b ? a == "" ? "nothing just now" : a : a == "" ? b : b == "" ? a : a + " and " + b;
    }

    // ---- why is that there ----
    /// <summary>In words: why it was wanted, what it is fed by, what it feeds, how it is doing.</summary>
    public string Explain(int thing)
    {
        var s = new StringBuilder(Of(thing).Name).Append(": ").Append(Why(thing)); var t = _things[thing]; if (!t.Live) return s.Append(" (being built)").ToString();
        var spot = Of(thing).Does is Does.Arm or Does.Post or Does.Pipe or Does.House or Does.Grave or Does.Tank or Does.Splitter ? default : SpotAt(Map.At(t.X, t.Z));
        if (Of(thing).Does == Does.Arm) { var a = Arms[t.Slot]; return s.Append($" [{Name(a.From)} > {Name(a.To)}]").ToString(); }
        if (spot.Kind is Holder.Machine or Holder.Store or Holder.Engine)
        {
            var from = new SortedSet<string>(); var to = new SortedSet<string>(); foreach (ref var a in Arms) { if (a.To == spot) from.Add(Name(a.From)); if (a.From == spot) to.Add(Name(a.To)); }
            if (from.Count > 0) s.Append("; fed by ").AppendJoin(", ", from); if (to.Count > 0) s.Append("; feeds ").AppendJoin(", ", to);
        }
        if (spot.Kind == Holder.Machine) { var m = Machines[spot.Slot]; s.Append($"; {m.State}, worked {100.0 * m.Worked / Math.Max(1, m.Worked + m.Starved + m.Full + m.Dark):F0}%"); }
        if (spot.Kind == Holder.Extractor) { var e = Extractors[spot.Slot]; s.Append($"; {e.State}"); }
        return s.ToString();
        string Name(Spot p) { var id = ThingOf(p); return id < 0 ? "nothing yet" : p.Kind == Holder.Belt ? "a belt of " + Riding(p.Slot) : Of(id).Does == Does.Store ? "the " + Cat.Items[Math.Max(0, Things[id].Param)] + " " + Of(id).Name : Of(id).Does == Does.Machine ? Cat.Recipes[_things[id].Param].Name + " " + Of(id).Name : Of(id).Name; }
    }
}
