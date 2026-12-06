using System.Runtime.InteropServices;

namespace Dirtside.Sim.Factory;

// Power: posts within reach of each other are one grid; whatever stands near a post is on it. Every half second each grid weighs what its engines can give
// against what was asked, and everything on it runs at that share. Pipes: everything joined holds one liquid in common, as a level; long nets flow slower.
// The grid and share rules live in PowerGrid (below) and are shared with the war's map-wide power net (War/BattleSim.War.Power.cs, Build 4): one set of rules, two nets.

/// <summary>The rules of a power grid, shared by the factory's posts (<see cref="Works"/>) and the war's poles (Build 4): poles joined by reach are one grid (a union of roots),
/// each grid runs at its supply share (brownout), and its engines work as hard as the grid asks of them. No allocation.</summary>
public static class PowerGrid
{
    /// <summary>The root of a pole's grid while grids are being joined (halves the way as it goes).</summary>
    public static int Root(Span<int> up, int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
    /// <summary>Joins two poles' grids.</summary>
    public static void Join(Span<int> up, int a, int b) { a = Root(up, a); b = Root(up, b); if (a != b) up[Math.Max(a, b)] = Math.Min(a, b); }
    /// <summary>The share everything on a grid runs at: what its engines give against what was asked (1 when nothing was asked; 0 when nothing is given).</summary>
    public static float Share(float supply, float asked) => asked <= 0.01f ? 1 : Math.Min(1, supply / asked);
    /// <summary>How hard the engines of a grid work, 0..1: what was asked of them against what they could give.</summary>
    public static float Load(float asked, float made) => made <= 0 ? 0 : Math.Clamp(asked / made, 0, 1);
}

public sealed partial class Works
{
    private struct Grid { public float Supply, Asked, Share, Lander; }
    private struct Net { public int Liquid, Amount, Cap, Size; }
    private readonly List<int> _posts = [], _pipes = [], _pipeNet = [], _tanks = []; private readonly List<Grid> _grids = []; private readonly List<Net> _nets = []; private readonly ushort[] _cover; private readonly int _water;
    public float PowerSupply { get; private set; }
    public float PowerAsked { get; private set; }
    /// <summary>0 dark .. 1 everything asked for.</summary>
    public float PowerShare { get; private set; } = 1;

    // ---- power ----
    private void SettlePosts()
    {
        Array.Clear(_cover); var n = _posts.Count; var up = new int[n]; for (var i = 0; i < n; i++) up[i] = i; int Root(int i) => PowerGrid.Root(up, i);
        for (var i = 0; i < n; i++) for (var j = i + 1; j < n; j++)
        {
            Thing a = _things[_posts[i]], b = _things[_posts[j]]; int dx = Math.Max(0, Math.Max(a.X - (b.X + b.W - 1), b.X - (a.X + a.W - 1))), dz = Math.Max(0, Math.Max(a.Z - (b.Z + b.H - 1), b.Z - (a.Z + a.H - 1)));
            if (dx * dx + dz * dz <= _postReach * _postReach) up[Root(i)] = Root(j);
        }
        _grids.Clear(); var name = new Dictionary<int, int>();
        for (var i = 0; i < n; i++)
        {
            if (!name.TryGetValue(Root(i), out var g)) { name[Root(i)] = g = _grids.Count; _grids.Add(new Grid { Share = 1 }); }
            var t = _things[_posts[i]]; var b = Of(_posts[i]); var c = b.Cover > 0 ? b.Cover : _postCover; if (b.Does == Does.Store) CollectionsMarshal.AsSpan(_grids)[g].Lander += b.Supply;
            for (var z = Math.Max(0, t.Z - c); z < Math.Min(Map.N, t.Z + t.H + c); z++) for (var x = Math.Max(0, t.X - c); x < Math.Min(Map.N, t.X + t.W + c); x++) _cover[Map.At(x, z)] = (ushort)(g + 1);
        }
    }
    private int GridAt(in Thing t) { for (var z = t.Z; z < t.Z + t.H; z++) for (var x = t.X; x < t.X + t.W; x++) { var g = _cover[Map.At(x, z)]; if (g > 0) return g - 1; } return -1; }
    private void LinkPower()
    {
        foreach (ref var m in Machines) m.Grid = GridAt(_things[m.Thing]); foreach (ref var e in Extractors) e.Grid = GridAt(_things[e.Thing]); foreach (ref var e in Engines) e.Grid = GridAt(_things[e.Thing]);
    }
    /// <summary>For tests.</summary>
    public bool FreePower;
    /// <summary>Asks a grid for power for a while (kW times ticks) and says what share it gets.</summary>
    private float Power(int grid, float kwTicks) { if (kwTicks <= 0 || FreePower) return 1; if (grid < 0) return 0; ref var g = ref CollectionsMarshal.AsSpan(_grids)[grid]; g.Asked += kwTicks / Slice; return g.Share; }

    private void StepPower()
    {
        var grids = CollectionsMarshal.AsSpan(_grids); foreach (ref var g in grids) g.Supply = g.Lander;
        foreach (ref var e in Engines)
        {
            if (Cat.Liquid[_water] && e.Water < 400) { if (e.N0 >= 0) e.Water += Draw(e.N0, _water, 400 - e.Water); if (e.Water < 400 && e.N1 >= 0) e.Water += Draw(e.N1, _water, 400 - e.Water); }
            if (e.FuelKj <= 0 && e.Fuel > 0) { e.Fuel--; e.FuelKj += Cat.FuelKj[e.FuelItem]; Ledger.Burned[e.FuelItem]++; }
            if (e.Grid >= 0 && e.FuelKj > 0 && e.Water >= 10) grids[e.Grid].Supply += Of(e.Thing).Supply;
        }
        PowerSupply = PowerAsked = 0; var worst = 1f;
        foreach (ref var g in grids) { g.Share = PowerGrid.Share(g.Supply, g.Asked); PowerSupply += g.Supply; PowerAsked += g.Asked; if (g.Asked > 1) worst = Math.Min(worst, g.Share); }
        PowerShare = worst;
        foreach (ref var e in Engines)
        {
            e.Load = 0; if (e.Grid < 0 || e.FuelKj <= 0 || e.Water < 10) continue; ref var g = ref grids[e.Grid]; var made = g.Supply - g.Lander; if (made <= 0) continue;
            e.Load = PowerGrid.Load(g.Asked - g.Lander, made); e.FuelKj -= (int)(Of(e.Thing).Supply * e.Load * Slice * World.Dt) + 1; var w = (int)(8 * e.Load); e.Water -= w; Ledger.Used[_water] += w;
        }
        foreach (ref var g in grids) g.Asked = 0;
    }

    // ---- pipes ----
    private void SettlePipes()
    {
        // Everything that can hold or pass a liquid: pipes, two ducts through and three mouths on each machine, the outlet of a pump, tanks.
        int p = _pipes.Count, ducts = _machines.Count * 5, eng = _engines.Count * 2, ext = _extractors.Count, n = p + ducts + eng + ext + _tanks.Count; var up = new int[n]; for (var i = 0; i < n; i++) up[i] = i;
        int Root(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; } void Join(int a, int b) { a = Root(a); b = Root(b); if (a != b) up[Math.Max(a, b)] = Math.Min(a, b); }
        int PipeOn(int x, int z) { if (!Map.In(x, z)) return -1; var id = Map.PipeAt[Map.At(x, z)] - 1; return id >= 0 && _things[id].Live ? _things[id].Slot : -1; }
        void Touch(int node, int x, int z) { var q = PipeOn(x, z); if (q >= 0) Join(q, node); }
        for (var i = 0; i < p; i++) { var t = _things[_pipes[i]]; Touch(i, t.X + 1, t.Z); Touch(i, t.X, t.Z + 1); }
        for (var i = 0; i < _machines.Count; i++) { var t = _things[_machines[i].Thing]; var d = p + i * 5; Ducts(d, t); Touch(d + 2, t.X + t.W, t.Z); Touch(d + 3, t.X + t.W, t.Z + 1); Touch(d + 4, t.X + t.W, t.Z + 2); }
        for (var i = 0; i < _engines.Count; i++) Ducts(p + ducts + i * 2, _things[_engines[i].Thing]);
        void Ducts(int d, in Thing t) { Touch(d, t.X + 2, t.Z - 1); Touch(d, t.X + 2, t.Z + t.H); Touch(d + 1, t.X, t.Z - 1); Touch(d + 1, t.X, t.Z + t.H); }
        void Round(int node, in Thing t) { for (var k = 0; k < t.W; k++) { Touch(node, t.X + k, t.Z - 1); Touch(node, t.X + k, t.Z + t.H); } for (var k = 0; k < t.H; k++) { Touch(node, t.X - 1, t.Z + k); Touch(node, t.X + t.W, t.Z + k); } }
        for (var i = 0; i < ext; i++) if (Cat.Liquid[_extractors[i].Item]) Round(p + ducts + eng + i, _things[_extractors[i].Thing]);
        for (var i = 0; i < _tanks.Count; i++) Round(p + ducts + eng + ext + i, _things[_tanks[i]]);

        var old = _nets.ToArray(); var given = new int[old.Length]; var named = new int[n]; Array.Fill(named, -1); _nets.Clear();
        int Name(int node) { var r = Root(node); if (named[r] < 0) { named[r] = _nets.Count; _nets.Add(new Net { Liquid = -1 }); } return named[r]; }
        for (var i = 0; i < p; i++)
        {
            var was = _pipeNet[i]; var g = Name(i); ref var net = ref CollectionsMarshal.AsSpan(_nets)[g]; net.Cap += 2000; net.Size++; _pipeNet[i] = g; if (was < 0 || old[was].Amount == 0) continue;
            var share = (int)((long)old[was].Amount / Math.Max(1, old[was].Size)); given[was] += share; Add(ref net, old[was].Liquid, share);
        }
        for (var i = 0; i < p; i++) { }   // what dividing left over goes to the first pipe that was in each net
        for (var w = 0; w < old.Length; w++) { var rest = old[w].Amount - given[w]; if (rest > 0) { var to = -1; for (var k = 0; k < _nets.Count && to < 0; k++) if (_nets[k].Liquid == old[w].Liquid) to = k; if (to >= 0) CollectionsMarshal.AsSpan(_nets)[to].Amount += rest; else Ledger.Lost[old[w].Liquid] += rest; } }
        void Add(ref Net net, int liquid, int amount) { if (net.Liquid < 0 || net.Amount == 0) net.Liquid = liquid; if (net.Liquid == liquid) net.Amount += amount; else Ledger.Lost[liquid] += amount; }
        for (var i = 0; i < _machines.Count; i++) { ref var m = ref Machines[i]; var d = p + i * 5; m.N0 = Reach(d); m.N1 = Reach(d + 1); m.N2 = Reach(d + 2); m.N3 = Reach(d + 3); m.N4 = Reach(d + 4); }
        for (var i = 0; i < _engines.Count; i++) { ref var e = ref Engines[i]; e.N0 = Reach(p + ducts + i * 2); e.N1 = Reach(p + ducts + i * 2 + 1); }
        for (var i = 0; i < ext; i++) Extractors[i].Net = Reach(p + ducts + eng + i);
        for (var i = 0; i < _tanks.Count; i++) { var g = Reach(p + ducts + eng + ext + i); if (g >= 0) CollectionsMarshal.AsSpan(_nets)[g].Cap += Of(_tanks[i]).Holds * 100; }
        int Reach(int node) => named[Root(node)];
    }
    private int Pour(int net, int liquid, int most)
    {
        ref var q = ref CollectionsMarshal.AsSpan(_nets)[net]; if (q.Liquid != liquid) { if (q.Amount > 0) return 0; q.Liquid = liquid; }
        var n = Math.Min(most, q.Cap - q.Amount); q.Amount += n; return n;
    }
    /// <summary>A fuller net flows better, and one of more than 200 pieces worse: that is what tanks and pumps are for.</summary>
    private int Draw(int net, int liquid, int want)
    {
        ref var q = ref CollectionsMarshal.AsSpan(_nets)[net]; if (q.Liquid != liquid || q.Amount == 0) return 0; var flow = 40 + q.Amount / Math.Max(1, q.Cap / 4000); if (q.Size > 200) flow = flow * 200 / q.Size;
        var n = Math.Min(Math.Min(want, q.Amount), flow); q.Amount -= n; return n;
    }
    private static int Mouth(in Machine m, int k) => k switch { 0 => m.N0, 1 => m.N1, 2 => m.N2, 3 => m.N3, 4 => m.N4, _ => -1 };
    private void Pipes(ref Machine m, Recipe r)
    {
        var liquids = 0;
        for (var k = 0; k < r.In.Length; k++)
        {
            var item = r.In[k].Item; if (!Cat.Liquid[item]) continue; liquids++; var need = r.In[k].Count * 2 - m.In[k];
            for (var j = 0; j < 5 && need > 0; j++) { var net = Mouth(m, j); if (net < 0) continue; var got = Draw(net, item, need); m.In[k] += got; need -= got; }
        }
        for (var k = 0; k < r.Out.Length; k++)
        {
            if (!Cat.Liquid[r.Out[k].Item]) continue; var net = Mouth(m, Math.Max(1, liquids++)); if (net >= 0 && m.Out[k] > 0) m.Out[k] -= Pour(net, r.Out[k].Item, m.Out[k]);
        }
    }
}
