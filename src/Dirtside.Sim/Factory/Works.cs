using System.Runtime.InteropServices;

namespace Dirtside.Sim.Factory;

/// <summary>Anything built or planned by humans. Dir: 0 east, 1 south, 2 west, 3 north.</summary>
public struct Thing
{
    public int Building, Slot, Place, Group, Param; public short X, Z; public byte W, H, Dir; public bool Live, Gone;
    /// <summary>Parts on the site, and parts on their way there, per kind it costs.</summary>
    public Four Got, Coming;
    public float Work;
    /// <summary>The other end of a bridge.</summary>
    public int Partner;
}

public enum Holder : byte { None, Belt, Machine, Store, Extractor, Engine }
public readonly record struct Spot(Holder Kind, int Slot);

/// <summary>
/// The human factory: belts, arms, machines, stores, power and pipes on the <see cref="Map"/>. It knows nothing of people or plans.
/// Everything is planned first (<see cref="Plan"/>), then gets its parts (<see cref="Deliver"/>) and work (<see cref="Labour"/>), then lives.
/// </summary>
public sealed partial class Works
{
    public readonly World World; public readonly Catalog Cat; public readonly Map Map; public readonly Ledger Ledger;
    private readonly List<Thing> _things = []; private readonly List<string> _why = []; private bool _dirty, _postsDirty, _pipesDirty; private readonly bool[] _spoil; private int _shown;
    private int _armTicks; private readonly int _postReach, _postCover; public readonly int BridgeReach;
    /// <summary>A war yard (Build 4): power comes from the war's net (<see cref="SetRunPower"/>, <see cref="Arm.Power"/>), not from posts of its own; what it spares (items on a belt taken up,
    /// an arm's load) goes into <see cref="Returned"/> for the war to take home, not into a store of its own.</summary>
    public readonly bool Yard;
    /// <summary>A war yard: by item, what it has given back and the war has not yet taken.</summary>
    public readonly int[] Returned;
    /// <summary>Ticks of an arm's swing (out and back); the war sets it from its numbers.</summary>
    public int ArmTicks { get => _armTicks; set => _armTicks = Math.Max(2, value); }
    public Span<Thing> Things => CollectionsMarshal.AsSpan(_things);
    public int Count => _things.Count;
    public Building Of(int thing) => Cat.Buildings[_things[thing].Building];
    /// <summary>Why somebody wanted it. <see cref="Explain"/> adds what it is fed by and feeds.</summary>
    public string Why(int thing) => _why[thing];
    /// <summary>Raised by study.</summary>
    public float DigBonus = 1, MachineBonus = 1;
    public bool[] Allowed { get; }
    public int LiveCount { get; private set; }
    public int Beds { get; private set; }

    public Works(World world, Catalog cat, Map map, bool yard = false)
    {
        World = world; Cat = cat; Map = map; Yard = yard; Ledger = new Ledger(cat.Items.Count); Allowed = new bool[cat.Recipes.Count]; Returned = new int[cat.Items.Count];
        _armTicks = cat.ArmTicks; _postReach = cat.PostReach; _postCover = cat.PostCover; BridgeReach = cat.BridgeReach; _spoil = new bool[cat.Items.Count]; foreach (var i in cat.Spoils) _spoil[i] = true;
        _belt = new int[map.N * map.N]; _cover = yard ? [] : new ushort[map.N * map.N]; Array.Fill(_wheel, -1); _water = cat.Items.IndexOf("Water");
        foreach (var r in cat.Recipes) Allowed[r.Index] = cat.StartRecipes.Contains(r.Name);
    }
    public bool Spoil(int item) => _spoil[item];

    /// <summary>True when the spot is free. Pipes only mind other pipes and solid buildings.</summary>
    public bool Fits(Building b, int x, int z, int dir)
    {
        var (w, h) = Size(b, dir); if (b.Does == Does.Splitter) return Over(x, z, dir) && Over(x + w - 1, z + h - 1, dir); if (b.Does != Does.Pipe) return Map.Clear(x, z, w, h);
        if (!Map.In(x, z)) return false; var t = Map.At(x, z); if (Map.PipeAt[t] != 0 || Map.Water[t]) return false; var top = Map.Top[t]; return top == 0 || !Of(top - 1).Solid;
    }
    /// <summary>A splitter may be put into a belt that is already there.</summary>
    private bool Over(int x, int z, int dir) { if (Map.Clear(x, z, 1, 1)) return true; if (!Map.In(x, z)) return false; var t = Map.Top[Map.At(x, z)] - 1; return t >= 0 && Of(t).Does == Does.Belt && _things[t].Dir == dir; }
    private static (int W, int H) Size(Building b, int dir) => (dir & 1) == 0 ? (b.W, b.H) : (b.H, b.W);

    /// <summary>Marks out something to be built. Param: recipe for machines, the only item for stores and arms (-1 any), what an extractor digs.</summary>
    public int Plan(Building b, int x, int z, int dir, int param, int group, string why)
    {
        if (!Fits(b, x, z, dir)) throw new InvalidOperationException($"{b.Name} doesn't fit at {x},{z}: {why}");
        var (w, h) = Size(b, dir); var id = _things.Count;
        _things.Add(new Thing
        {
            Building = Cat.Buildings.IndexOf(b), X = (short)x, Z = (short)z, W = (byte)w, H = (byte)h, Dir = (byte)dir, Param = param, Group = group, Slot = -1, Partner = -1,
            Place = World.Places.Add((ushort)b.Kind, Side.Humans, Map.Wx(x + w * 0.5), Map.Wx(z + h * 0.5), YawOf(dir), 0),
        });
        _why.Add(why); if (b.Does != Does.Pipe) World.Clears?.Invoke(Map.Wx(x + w * 0.5), Map.Wx(z + h * 0.5), Math.Max(w, h) * Map.Tile * 0.5f + 1);
        for (var j = z; j < z + h; j++) for (var i = x; i < x + w; i++) { var t = Map.At(i, j); if (b.Does == Does.Pipe) Map.PipeAt[t] = id + 1; else if (Map.Top[t] == 0) Map.Top[t] = id + 1; }
        return id;
    }
    /// <summary>In the picture's sense: 0 looks to +Z (south), growing towards +X (east).</summary>
    public static float YawOf(int dir) => dir switch { 0 => MathF.PI / 2, 1 => 0, 2 => -MathF.PI / 2, _ => MathF.PI };
    public void Pair(int up, int down) { Things[up].Partner = down; Things[down].Partner = up; }

    public bool HasParts(int thing) { ref var t = ref Things[thing]; var c = Of(thing).Cost; for (var k = 0; k < c.Length; k++) if (t.Got[k] < c[k].Count) return false; return true; }
    /// <summary>Puts parts on the site. Returns how many it took.</summary>
    public int Deliver(int thing, int item, int n)
    {
        ref var t = ref Things[thing]; var c = Of(thing).Cost;
        for (var k = 0; k < c.Length; k++) if (c[k].Item == item) { var take = Math.Min(n, c[k].Count - t.Got[k]); t.Got[k] += take; return take; }
        return 0;
    }
    /// <summary>Work done on the site by hand. True when it stands.</summary>
    public bool Labour(int thing, float seconds)
    {
        ref var t = ref Things[thing]; if (t.Live || t.Gone) return true; if (!HasParts(thing)) return false; var b = Of(thing); t.Work += seconds;
        World.Places.Of(t.Place).Built = Math.Min(0.99f, t.Work / Math.Max(0.1f, b.Work)); if (t.Work < b.Work) return false; Finish(thing); return true;
    }
    /// <summary>Stands at once, without parts or work: for the landing and for speed tests.</summary>
    public void Finish(int thing)
    {
        ref var t = ref Things[thing]; if (t.Live) return; var b = Of(thing); t.Live = true; LiveCount++; _dirty = true;
        for (var k = 0; k < b.Cost.Length; k++) Ledger.BuiltIn[b.Cost[k].Item] += t.Got[k];
        ref var p = ref World.Places.Of(t.Place); p.Built = 1; p.Version++; World.Say(HappeningKind.Built, p.X, p.Z, -1, t.Place, b.Kind, Math.Max(t.W, t.H) * Map.Tile);
        if (b.Does != Does.Pipe)
        {
            var cost = b.Solid ? (byte)0 : b.Does is Does.Grave or Does.Post or Does.Watch ? Map.Free : Map.Step;
            for (var j = t.Z; j < t.Z + t.H; j++) for (var i = t.X; i < t.X + t.W; i++) Map.Cost[Map.At(i, j)] = cost;
        }
        if (b.Does == Does.Splitter) for (var j = t.Z; j < t.Z + t.H; j++) for (var i = t.X; i < t.X + t.W; i++) { var was = Map.Top[Map.At(i, j)] - 1; if (was != thing && was >= 0) Replace(was); Map.Top[Map.At(i, j)] = thing + 1; }
        switch (b.Does)
        {
            case Does.Belt or Does.Splitter or Does.BridgeIn or Does.BridgeOut: AddBelt(thing); break;
            case Does.Arm: t.Slot = _arms.Count; _arms.Add(new Arm { Thing = thing, Filter = t.Param, Next = -1, Idle = true }); Wake(t.Slot, 1 + t.Slot % 20); break;
            case Does.Post: t.Slot = _posts.Count; _posts.Add(thing); _postsDirty = true; break;
            case Does.Pipe: t.Slot = _pipes.Count; _pipes.Add(thing); _pipeNet.Add(-1); _pipesDirty = true; break;
            case Does.Machine: t.Slot = _machines.Count; _machines.Add(new Machine { Thing = thing, Recipe = t.Param, Skill = 1 }); _pipesDirty = true; break;
            case Does.Extractor: t.Slot = _extractors.Count; _extractors.Add(new Extractor { Thing = thing, Item = t.Param, Net = -1, Skill = 1 }); _pipesDirty = true; break;
            case Does.Engine: t.Slot = _engines.Count; _engines.Add(new Engine { Thing = thing }); _pipesDirty = true; break;
            case Does.Tank: t.Slot = _tanks.Count; _tanks.Add(thing); _pipesDirty = true; break;
        }
        Beds += b.Beds;
        if (b.Holds > 0 && b.Does != Does.Tank) { t.Slot = _stores.Count; _stores.Add(new Store(thing, b.Does == Does.Store ? t.Param : -1, b.Holds, Cat.Items.Count)); }
        if (b.Supply > 0 && b.Does == Does.Store) { _posts.Add(thing); _postsDirty = true; }
    }

    /// <summary>A belt tile makes way for a splitter. What rode on it, and unused parts, go to the first store.</summary>
    private void Replace(int thing)
    {
        ref var t = ref Things[thing]; var c = Of(thing).Cost; if (t.Live) DropBelt(t.Slot); else for (var k = 0; k < c.Length; k++) if (t.Got[k] > 0) Spare(c[k].Item, t.Got[k]);
        t.Gone = true; World.Places.Remove(t.Place);
    }
    private void Spare(int item, int n) { if (Yard) Returned[item] += n; else if (_stores.Count > 0) _stores[0].Put(item, n); else Ledger.Lost[item] += n; }

    /// <summary>Takes something away for good, built or not (Build 4: the war's take-up order, a blast, a war building that fell). Made from <see cref="Replace"/>: a belt drops what rode on it
    /// (<see cref="Spare"/>), an arm what it held; its tiles are free again, and arms and belts round it are linked again at the next step. A store's goods stay where they are
    /// (a war building's are its own). False: it was gone already.</summary>
    public bool Remove(int thing)
    {
        if ((uint)thing >= (uint)_things.Count) return false; ref var t = ref Things[thing]; if (t.Gone) return false; var b = Of(thing); var live = t.Live;
        if (live && b.Does == Does.Arm) { ref var a = ref CollectionsMarshal.AsSpan(_arms)[t.Slot]; if (a.Holding > 0) Spare(a.Holding, 1); a.Holding = 0; a.Gone = true; a.Idle = true; }
        if (live && b.Does is Does.Belt or Does.BridgeIn or Does.BridgeOut) Replace(thing);
        else { if (!live) { var c = b.Cost; for (var k = 0; k < c.Length; k++) if (t.Got[k] > 0) Spare(c[k].Item, t.Got[k]); } t.Gone = true; World.Places.Remove(t.Place); }
        for (var j = t.Z; j < t.Z + t.H; j++) for (var i = t.X; i < t.X + t.W; i++) { if (!Map.In(i, j)) continue; var tile = Map.At(i, j); if (Map.Top[tile] == thing + 1) { Map.Top[tile] = 0; Map.Cost[tile] = Map.Free; } if (Map.PipeAt[tile] == thing + 1) Map.PipeAt[tile] = 0; }
        if (live) { LiveCount--; _dirty = true; } return true;
    }

    /// <summary>A war building in a yard (Build 4): marks its tiles (those still free) as a store that is not built yet; <see cref="FinishStore"/> opens it once the building stands.
    /// Tag: the war's number for it. Dir: which way it faces (as <see cref="Thing.Dir"/>). Never refused: tiles taken already stay with what has them.</summary>
    public int Adopt(int x, int z, int w, int h, int dir, int tag)
    {
        var b = Cat.Building(Catalog.WarStore); var id = _things.Count; int x1 = Math.Min(Map.N, x + Math.Max(1, w)), z1 = Math.Min(Map.N, z + Math.Max(1, h)); x = Math.Clamp(x, 0, Map.N - 1); z = Math.Clamp(z, 0, Map.N - 1); w = Math.Max(1, x1 - x); h = Math.Max(1, z1 - z);
        _things.Add(new Thing { Building = Cat.Buildings.IndexOf(b), X = (short)x, Z = (short)z, W = (byte)Math.Min(255, w), H = (byte)Math.Min(255, h), Dir = (byte)(dir & 3), Param = tag, Group = -1, Slot = -1, Partner = -1,
            Place = World.Places.Add((ushort)b.Kind, Side.Humans, Map.Wx(x + w * 0.5), Map.Wx(z + h * 0.5), YawOf(dir & 3), 0) });
        _why.Add(""); for (var j = z; j < z + h; j++) for (var i = x; i < x + w; i++) if (Map.In(i, j) && Map.Top[Map.At(i, j)] == 0) Map.Top[Map.At(i, j)] = id + 1;
        return id;
    }
    /// <summary>The war building stands: its tiles become a store whose arrays are the building's own (what is there, what trucks will fetch, what trucks bring), so arms and trucks see one number.</summary>
    public void FinishStore(int thing, int[] has, int[] going, int[] coming)
    {
        ref var t = ref Things[thing]; if (t.Live || t.Gone) return; Finish(thing); t.Slot = _stores.Count; _stores.Add(new Store(thing, has, going, coming));
    }
    /// <summary>Puts up to <paramref name="most"/> of an item on the belt in front of a thing's outlet (an electric mine's ore). How many went on.</summary>
    public int PushOut(int thing, int item, int most)
    {
        var t = _things[thing]; if (!t.Live || t.Gone || most <= 0) return 0; var o = OutTile(t); if ((uint)o >= (uint)_belt.Length) return 0; var q = _belt[o] - 1; if (q < 0) return 0; var n = 0;
        while (n < most && PutOnBelt(q, FarLane(q, t.Dir), item)) n++; return n;
    }
    /// <summary>Work done on the site, against a build time the caller gives (the war's numbers): true when it stands.</summary>
    public bool Labour(int thing, float seconds, float needs)
    {
        ref var t = ref Things[thing]; if (t.Live || t.Gone) return true; if (!HasParts(thing)) return false; t.Work += seconds;
        World.Places.Of(t.Place).Built = Math.Min(0.99f, t.Work / Math.Max(0.1f, needs)); if (t.Work < needs) return false; Finish(thing); return true;
    }

    /// <summary>One tick of everything that moves by itself.</summary>
    public void Step()
    {
        if (_dirty) Settle();
        StepBelts(); StepArms(); StepMachines(); StepExtractors(); if (!Yard && World.Tick % Slice == 0) StepPower();
        Show();
    }

    private void Settle()
    {
        _dirty = false; SettleBelts(); if (_postsDirty) { _postsDirty = false; SettlePosts(); }
        if (!Yard) LinkPower(); if (_pipesDirty) { _pipesDirty = false; SettlePipes(); }
        for (var a = 0; a < _arms.Count; a++) LinkArm(a);
        foreach (ref var x in CollectionsMarshal.AsSpan(_extractors)) x.Out = OutTile(_things[x.Thing]);
    }
    /// <summary>The tile in front of the middle of a thing's outlet side.</summary>
    public int OutTile(in Thing t) => t.Dir switch
    {
        0 => Map.At(t.X + t.W, t.Z + t.H / 2), 1 => Map.At(t.X + t.W / 2, t.Z + t.H), 2 => Map.At(t.X - 1, t.Z + t.H / 2), _ => Map.At(t.X + t.W / 2, t.Z - 1),
    };
    public Spot SpotAt(int tile)
    {
        var id = Map.Top[tile] - 1; if (id < 0) return default; var t = _things[id]; if (!t.Live) return default;
        return Of(id).Does switch
        {
            Does.Belt or Does.BridgeIn or Does.BridgeOut => new(Holder.Belt, t.Slot), Does.Machine => new(Holder.Machine, t.Slot), Does.Extractor => new(Holder.Extractor, t.Slot), Does.Engine => new(Holder.Engine, t.Slot),
            Does.Store or Does.Mess or Does.Study or Does.Armoury or Does.Aid => new(Holder.Store, t.Slot), _ => default,
        };
    }
    public int ThingOf(Spot s) => s.Kind switch
    {
        Holder.Belt => _tiles[s.Slot].Thing, Holder.Machine => _machines[s.Slot].Thing, Holder.Store => _stores[s.Slot].Thing, Holder.Extractor => _extractors[s.Slot].Thing, Holder.Engine => _engines[s.Slot].Thing, _ => -1,
    };

    /// <summary>Counts everything the works hold into <paramref name="held"/>.</summary>
    public void Tally(long[] held)
    {
        foreach (ref var t in Things) if (!t.Live && !t.Gone) { var c = Cat.Buildings[t.Building].Cost; for (var k = 0; k < c.Length; k++) held[c[k].Item] += t.Got[k]; }
        CountBelts(held); foreach (ref var a in CollectionsMarshal.AsSpan(_arms)) if (a.Holding > 0) held[a.Holding]++;
        foreach (ref var m in CollectionsMarshal.AsSpan(_machines))
        {
            if (m.Recipe >= 0) { var r = Cat.Recipes[m.Recipe]; for (var k = 0; k < r.In.Length; k++) held[r.In[k].Item] += m.In[k]; for (var k = 0; k < r.Out.Length; k++) held[r.Out[k].Item] += m.Out[k]; }
            if (m.Fuel > 0) held[m.FuelItem] += m.Fuel;
        }
        foreach (ref var e in CollectionsMarshal.AsSpan(_extractors)) held[e.Item] += e.Buffer;
        foreach (ref var e in CollectionsMarshal.AsSpan(_engines)) { if (e.Fuel > 0) held[e.FuelItem] += e.Fuel; held[_water] += e.Water; }
        foreach (var s in _stores) for (var i = 0; i < held.Length; i++) held[i] += s.Has[i];
        foreach (ref var n in CollectionsMarshal.AsSpan(_nets)) if (n.Amount > 0) held[n.Liquid] += n.Amount;
    }

    /// <summary>Refreshes a twentieth of the places each tick, so every one is at most a second old.</summary>
    private void Show()
    {
        var things = Things; var n = things.Length; if (n == 0) return;
        for (var k = n / 20 + 1; k > 0; k--)
        {
            _shown = _shown + 1 >= n ? 0 : _shown + 1; ref var t = ref things[_shown]; if (!t.Live || t.Gone) continue; ref var p = ref World.Places.Of(t.Place);
            switch (Cat.Buildings[t.Building].Does)
            {
                case Does.Belt or Does.BridgeIn or Does.BridgeOut: ShowBelt(ref t, ref p); break;
                case Does.Arm: { ref var a = ref CollectionsMarshal.AsSpan(_arms)[t.Slot]; p.Busy = a.Idle ? 0 : 1; p.Holds = new Cargo((ushort)a.Holding, (ushort)(a.Holding > 0 ? 1 : 0)); break; }
                case Does.Machine:
                {
                    ref var m = ref CollectionsMarshal.AsSpan(_machines)[t.Slot]; if (m.Recipe < 0) break; var r = Cat.Recipes[m.Recipe]; var works = m.State == Doing.Working;
                    p.Busy = works ? m.Speed : 0; p.Full = works ? (float)m.Progress / (r.Ticks * 256f) : 0; p.Holds = new Cargo((ushort)r.Out[0].Item, (ushort)Math.Min(9999, m.Out[0])); break;
                }
                case Does.Extractor: { ref var e = ref CollectionsMarshal.AsSpan(_extractors)[t.Slot]; p.Busy = e.State == Doing.Working ? e.Speed : 0; p.Full = Math.Min(1, e.Buffer / 8f); p.Holds = new Cargo((ushort)e.Item, (ushort)Math.Min(9999, e.Buffer)); break; }
                case Does.Engine: { ref var e = ref CollectionsMarshal.AsSpan(_engines)[t.Slot]; p.Busy = e.Load; p.Full = e.Fuel / 10f; p.Holds = new Cargo((ushort)e.FuelItem, (ushort)e.Fuel); break; }
                case Does.Pipe: if (_pipeNet[t.Slot] >= 0) { ref var q = ref CollectionsMarshal.AsSpan(_nets)[_pipeNet[t.Slot]]; p.Full = q.Cap > 0 ? (float)q.Amount / q.Cap : 0; p.Holds = new Cargo((ushort)q.Liquid, (ushort)Math.Min(9999, q.Amount / 100)); } break;
                case Does.Store or Does.Mess or Does.Study or Does.Armoury or Does.Aid: { var s = _stores[t.Slot]; p.Full = Math.Min(1, s.Total / (float)s.Cap); p.Holds = new Cargo((ushort)s.Most(), (ushort)Math.Min(9999, s.Total)); break; }
            }
        }
    }
}
