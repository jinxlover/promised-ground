namespace Dirtside.Sim.Battle;

/// <summary>What our side knows of the planet: which land somebody has seen, what is being watched now, where each nest was last seen. Part of the war, so it is saved with it and the same on every PC.</summary>
internal sealed class Sight(float half, int nests)
{
    public const int Side = IWar.SeenSide, Square = 64;
    /// <summary>The whole map in 256 x 256 squares, rows from the lowest z: 0 nobody has been near .. 255 seen.</summary>
    public readonly byte[] Seen = new byte[Side * Side]; public int Version;
    /// <summary>By nest. Able 0: not known.</summary>
    public readonly KnownBugs[] Bugs = new KnownBugs[nests];
    /// <summary>Squares of 64 m that are watched since the last look, and those of the look before.</summary>
    private readonly int _n = (int)MathF.Ceiling(2 * half / Square); private readonly byte[] _eye = new byte[(int)MathF.Ceiling(2 * half / Square) * (int)MathF.Ceiling(2 * half / Square)]; private readonly List<int> _used = new(4096);

    public void Begin() { foreach (var c in _used) _eye[c] = 0; _used.Clear(); }

    /// <summary>Somebody of ours is here. Land: how far he sees the land; enemies: how far he sees bodies.</summary>
    public void Eye(float x, float z, float land, float enemies)
    {
        See(x, z, land); int x0 = At(x - enemies), x1 = At(x + enemies), z0 = At(z - enemies), z1 = At(z + enemies); var r = (enemies + Square * 0.5f) * (enemies + Square * 0.5f); for (var j = z0; j <= z1; j++) for (var i = x0; i <= x1; i++)
        {
            var c = j * _n + i; if (_eye[c] != 0) continue; float dx = (i + 0.5f) * Square - half - x, dz = (j + 0.5f) * Square - half - z; if (dx * dx + dz * dz > r) continue; _eye[c] = 1; _used.Add(c);
        }
    }
    private int At(float v) => Math.Clamp((int)((v + half) / Square), 0, _n - 1);
    public bool Watched(float x, float z) => _eye[At(z) * _n + At(x)] != 0;

    public void See(float x, float z, float far)
    {
        float cell = 2 * half / Side, ci = (x + half) / cell, cj = (z + half) / cell, r = far / cell; int i0 = Math.Max(0, (int)(ci - r)), i1 = Math.Min(Side - 1, (int)(ci + r)), j0 = Math.Max(0, (int)(cj - r)), j1 = Math.Min(Side - 1, (int)(cj + r));
        for (var j = j0; j <= j1; j++) for (var i = i0; i <= i1; i++) { var d = MathF.Sqrt((i + 0.5f - ci) * (i + 0.5f - ci) + (j + 0.5f - cj) * (j + 0.5f - cj)); var v = (byte)(Math.Clamp((r - d) / 1.5f + 0.4f, 0, 1) * 255); ref var s = ref Seen[j * Side + i]; if (v > s) { s = v; Version++; } }
    }
    public bool SeenAt(float x, float z) { int i = (int)((x / half + 1) * Side / 2), j = (int)((z / half + 1) * Side / 2); return (uint)i < Side && (uint)j < Side && Seen[j * Side + i] > 100; }
}

// Our eyes, for the map and for what the window shows of the enemy. Whom a squad shoots at is another matter: that is its own line of sight.
public sealed partial class BattleSim
{
    /// <summary>For the window's developer panel and for tests: the bugs nobody sees are shown too.</summary>
    [Save.Made("belongs to the window")] public bool ShowAll { get; set; }

    /// <summary>Twice a second, one thread.</summary>
    private void StepSight()
    {
        if (_tick % 10 != 5) return; var w = _w!; var s = w.Sight; var d = _d.Sight; s.Begin(); for (var k = 0; k < _squads.Length; k++)
        {
            var q = _squads[k]; if (q.Used == 0) continue; if (q.Trade is not (Trade.Trucks or Trade.Workers)) { if (q.Able > 0) s.Eye(q.X, q.Z, d.Far, d.Bugs); continue; }
            if (q.Trade == Trade.Trucks) for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (b.Act != Act.Dead && !b.Gone) s.Eye(b.X, b.Z, d.Far * 0.6f, d.Bugs * 0.6f); }
        }
        foreach (var b in w.Buildings) if (b.Side == Side.Humans && b.Stands) { var post = KindOf(b).Does == Purpose.Post; s.Eye(b.X, b.Z, post ? MathF.Max(d.Building, KindOf(b).Reach) : d.Building, post ? MathF.Max(d.Bugs, KindOf(b).Reach) : d.Bugs); } // build: a listening post sees as far as its reach
        // What stands is known once somebody has been near enough to see it. Nests: where they are while somebody sees them, where they were when nobody does, and forgotten when we look there and nobody is.
        foreach (var b in w.Buildings) if (!b.Known && (b.Side == Side.Humans || s.Watched(b.X, b.Z))) { b.Known = true; if (b.Side == Side.Bugs && KindOf(b).Does is Purpose.Headquarters or Purpose.Tower) Tell(NewsKind.Good, $"Found: {KindOf(b).Shown.ToLowerInvariant()}", b.X, b.Z); }
        for (var i = 0; i < _houses.Length; i++)
        {
            var h = _houses[i]; ref var b = ref s.Bugs[i]; var now = h.Able > 0 && h.Used > 0 && s.Watched(h.X, h.Z); if (now) b = new KnownBugs(FirstHousehold + i, h.Able, h.X, h.Z, _tick, true); else if (b.Able > 0) { b = b with { Now = false }; if (s.Watched(b.X, b.Z)) b = default; }
        }
    }

    private bool Hidden(in Body b) => !ShowAll && !_w!.Sight.Watched(b.X, b.Z);

    public ReadOnlySpan<byte> Seen => _w is { } w ? w.Sight.Seen : default;
    public int SeenVersion => _w?.Sight.Version ?? 0;
    public bool SeenAt(float x, float z) => _w is null || ShowAll || _w.Sight.SeenAt(x, z);
    public bool WatchedAt(float x, float z) => _w is null || ShowAll || _w.Sight.Watched(x, z);
    public int CopyKnownBugs(Span<KnownBugs> into) { if (_w is null) return 0; var n = 0; foreach (ref readonly var b in _w.Sight.Bugs.AsSpan()) if (b.Able > 0 && n < into.Length) into[n++] = b; return n; }

    // ---- Build 4 (tunnels): what our side feels of the bugs' tunnels. Not where the head is: a rough mark near it, put again every so often. Fair both ways.

    /// <summary>Once a second for a tunnel being dug or heaving: felt within tunnel.tremor of any squad or building of ours (a mark up to tunnel.tremorBlur off, put again every 5 s), or heard
    /// by a listening post within tunnel.postHears (up to tunnel.postBlur off, every 2 s). The first time a tunnel is felt the player is told. One thread.</summary>
    private void FeelTunnel(ref Tunnel t)
    {
        var w = _w!; var td = Td; var near = td.Tremor * td.Tremor; var hears = td.PostHears * td.PostHears; bool felt = false, post = false;
        for (var k = 0; k < _squads.Length && !felt; k++) { var q = _squads[k]; if (q.Used > 0 && q.Able > 0 && (q.X - t.X) * (q.X - t.X) + (q.Z - t.Z) * (q.Z - t.Z) < near) felt = true; }
        foreach (var b in w.Buildings)
        {
            if (b.Side != Side.Humans || !b.Stands) continue; var d = (b.X - t.X) * (b.X - t.X) + (b.Z - t.Z) * (b.Z - t.Z); if (KindOf(b).Does == Purpose.Post && d < hears) { felt = post = true; break; } if (d < near) felt = true;
        }
        if (!felt) { t.Felt = false; return; }
        var every = (post ? 2 : 5) * ISimView.TicksPerSecond; if (!t.Felt || t.Post != post || _tick - t.MarkAt >= every)
        {
            var blur = post ? td.PostBlur : td.TremorBlur; float a = _dice.Range(0, MathF.Tau), r = blur * MathF.Sqrt(_dice.Unit()); t.MarkX = t.X + r * MathF.Sin(a); t.MarkZ = t.Z + r * MathF.Cos(a); t.MarkR = MathF.Max(2, blur); t.MarkAt = _tick;
        }
        t.Felt = true; t.Post = post; if (!t.Told) { t.Told = true; Tell(NewsKind.Alarm, post ? "A listening post hears digging under the ground here" : "The ground is shaking here", t.MarkX, t.MarkZ); }
    }

    /// <summary>The tremor marks our side feels now (the developer panel's "show all" also shows every head where it truly is).</summary>
    public int CopyTremors(Span<TremorView> into)
    {
        if (_w is null) return 0; var n = 0; foreach (ref readonly var t in _hive.Tunnels.AsSpan())
        {
            if (n == into.Length) break; if (t.State is not (TunnelDigging or TunnelWaiting)) continue;
            if (ShowAll) into[n++] = new TremorView(t.X, t.Z, 2, 1); else if (t.Felt) into[n++] = new TremorView(t.MarkX, t.MarkZ, t.MarkR, t.Post ? 1 : 0.6f);
        }
        return n;
    }
}
