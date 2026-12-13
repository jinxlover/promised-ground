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

    public void Begin() { foreach (var c in _used) _eye[c] = 0; _used.Clear(); Looked++; }
    /// <summary>Build 5 (fog): the watched squares, for the picture (liquid shows its live flow only there), and how many times they were worked out.</summary>
    public ReadOnlySpan<byte> Eyes => _eye; public int EyesSide => _n; [Save.Made("counts the looks for the picture only; the eyes are worked out again twice a second")] public int Looked;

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
        if (i1 < i0) return; for (var j = j0; j <= j1; j++)
        {
            // v0.3.11 (frame): what is wholly seen (255) can't be seen better: passed over a row at a time. Every eye worked out every square round it twice a second, 2 to 3 ms in one tick.
            var row = Seen.AsSpan(j * Side + i0, i1 - i0 + 1); for (var at = row.IndexOfAnyExcept((byte)255); at >= 0;) { See(j, i0 + at); if (++at >= row.Length) break; var next = row[at..].IndexOfAnyExcept((byte)255); if (next < 0) break; at += next; }
        }
        void See(int j, int i) { var d = MathF.Sqrt((i + 0.5f - ci) * (i + 0.5f - ci) + (j + 0.5f - cj) * (j + 0.5f - cj)); var v = (byte)(Math.Clamp((r - d) / 1.5f + 0.4f, 0, 1) * 255); ref var s = ref Seen[j * Side + i]; if (v > s) { s = v; Version++; } }
    }
    public bool SeenAt(float x, float z) { int i = (int)((x / half + 1) * Side / 2), j = (int)((z / half + 1) * Side / 2); return (uint)i < Side && (uint)j < Side && Seen[j * Side + i] > 100; }
}

// Our eyes, for the map and for what the window shows of the enemy. Whom a squad shoots at is another matter: that is its own line of sight.
public sealed partial class BattleSim
{
    /// <summary>For the window's developer panel and for tests: the bugs nobody sees are shown too.</summary>
    [Save.Made("belongs to the window")] public bool ShowAll { get; set; }

    /// <summary>Twice a second, one thread. v0.1.2 (defences W3, B10 2): at night our eyes see the land night.land and bugs night.sight of their day reach (dusk and dawn blend); a
    /// listening post hears, so it keeps its reach. A shining spotlight's pool is an eye; a fire or a flash lights what is round it only for an eye of ours within the day's reach of it.
    /// (3-hour run, issue 3) A nest's sign shows only its bugs that stand in ground we watch now: their number and their middle; carriers count too, so a nest whose fighters are
    /// all dead is shown where its carriers are, and nowhere once nobody sees them.</summary>
    private void StepSight()
    {
        if (_tick % 10 != 5) return; var w = _w!; var s = w.Sight; var d = _d.Sight; MakeLit(); s.Begin(); var land = 1 + (Math.Clamp(Nd.Land, 0, 1) - 1) * _dark; float far = d.Far * land, bugs = d.Bugs * _sightNow; for (var k = 0; k < _squads.Length; k++)
        {
            var q = _squads[k]; if (q.Used == 0) continue; if (q.Trade is not (Trade.Trucks or Trade.Workers)) { if (q.Able > 0) s.Eye(q.X, q.Z, far, bugs); continue; }
            if (q.Trade == Trade.Trucks) for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (b.Act != Act.Dead && !b.Gone) s.Eye(b.X, b.Z, far * 0.6f, bugs * 0.6f); }
        }
        // v0.3.2 (playtest, item 7c): every one of ours out in the open sees what is at arm's length round him, day or night (war.json sight.close): labourers, the wounded, men strung
        // out and the last of a squad too, so nothing kills a man of ours unseen. A man inside a building or riding is the building's or the vehicle's eyes.
        // v0.3.3 (v033-perf C4): a man whose whole circle lies inside his own squad's eye (stamped just above, with this look's day or night reach) is passed over: a stamp only
        // raises a square and its value falls with distance, so a circle inside a larger one adds nothing. Labourers, the wounded and stragglers outside it still stamp.
        var close = d.Close; var inner = MathF.Min(far, bugs) - close - 1f; if (close > 0) for (var i = 0; i < FirstBug && i < _b.Length; i++)
        {
            ref readonly var m = ref _b[i]; if (m.Side != Side.Humans || m.Act == Act.Dead || m.Gone || m.Riding || m.Within >= 0) continue;
            if (inner > 0 && (uint)m.Group < (uint)_squads.Length && _squads[m.Group] is { Used: > 0, Able: > 0 } q && q.Trade is not (Trade.Trucks or Trade.Workers) && i >= q.First && i < q.First + q.Count
                && (m.X - q.X) * (m.X - q.X) + (m.Z - q.Z) * (m.Z - q.Z) <= inner * inner) continue;
            s.Eye(m.X, m.Z, close, close);
        }
        foreach (var b in w.Buildings) if (b.Side == Side.Humans && b.Stands) { var post = KindOf(b).Does == Purpose.Post; s.Eye(b.X, b.Z, post ? MathF.Max(d.Building, KindOf(b).Reach) : d.Building * land, post ? MathF.Max(d.Bugs, KindOf(b).Reach) : bugs); } // build: a listening post sees as far as its reach
        for (var c = 0; c < _litN; c++)
        {
            if (_litKind[c] == LitCrew) { CrewEyes(s, _litX[c], _litZ[c], _litR[c]); continue; } // v0.3.10 (v0310-cover): a Billygoat's crew
            if (_litKind[c] == LitPool) { s.Eye(_litX[c], _litZ[c], _litR[c], _litR[c]); continue; } // its own eye
            if (OursNear(_litX[c], _litZ[c], d.Bugs)) s.Eye(_litX[c], _litZ[c], _litR[c], _litR[c]); // a fire 700 m from anything of ours shows nothing to nobody
        }
        // What stands is known once somebody has been near enough to see it. Nests: where they are while somebody sees them, where they were when nobody does, and forgotten when we look there and nobody is.
        // Build 5 (item 14): a bug building is drawn as our side last saw it (Structure.Seen...): the copy is taken again only while somebody watches it.
        foreach (var b in w.Buildings)
        {
            if (b.Side == Side.Bugs) { if (!s.Watched(b.X, b.Z)) continue; Saw(b); } if (b.Known) continue;
            b.Known = true;
        }
        for (var i = 0; i < _houses.Length; i++)
        {
            var h = _houses[i]; ref var kb = ref s.Bugs[i]; var seen = 0; float sx = 0, sz = 0;
            if (h.Used > 0 && h.Able > 0) for (var j = h.First; j < h.First + h.Used; j++) { ref var b = ref _b[j]; if (!b.Able || b.Gone || !s.Watched(b.X, b.Z)) continue; seen++; sx += b.X; sz += b.Z; BugSeen(j, b.Id); /* v0.3.2 (playtest, item 7a): each bug once, for Records */ }
            // v0.3.2 (playtest, item 7b): where they were last seen stays war.json sight.forget seconds even when we look there and they are gone (our men stand on that spot); dead: forgotten
            if (seen > 0) kb = new KnownBugs(FirstHousehold + i, seen, sx / seen, sz / seen, _tick, true); else if (kb.Able > 0) { kb = kb with { Now = false }; if (h.Able == 0 || s.Watched(kb.X, kb.Z) && _tick - kb.Tick > d.Forget * ISimView.TicksPerSecond) kb = default; }
        }
        LayTreads(s); if (BugsSeated) StepBugSight(); /* v0.3: whenever a person plays the bugs, here or on another PC */ ReleaseGround(); // v0.3: held ground changes the far side now watches (BattleSim.Ground.cs) // v0.2.1: the bugs' own eyes, only in a war played as the bugs (BattleSim.War.SideSight.cs)
    }

    /// <summary>Something of ours (a squad that can see, a standing building) within so far of x, z. One thread.</summary>
    private bool OursNear(float x, float z, float far)
    {
        var f2 = far * far; for (var k = 0; k < _squads.Length; k++) { var q = _squads[k]; if (q.Used > 0 && q.Able > 0 && (q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z) <= f2) return true; }
        foreach (var b in _w!.Buildings) if (b.Side == Side.Humans && b.Stands && (b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z) <= f2) return true; return false;
    }

    private bool Hidden(in Body b) => !ShowAllNow && !ViewSight.Watched(b.X, b.Z); // v0.2.1: by the viewer's eyes

    // ---- Build 5 (item 14, fog W2): only what our side has seen is drawn.

    private void Saw(Structure b) { b.SeenAt = _tick; b.SeenX = b.X; b.SeenZ = b.Z; b.SeenBuilt = b.Built; b.SeenHp = b.Hp; b.SeenRuin = b.Ruin; }
    /// <summary>Drawn from the seen copy: a bug building, unless the window's "show all" is on. A found one stays as it was seen; a fallen one stands until it is seen fallen.</summary>
    /// <summary>v0.2.1: by the viewer's side: seen by the bugs, a building of ours is drawn from the bugs' copy (Structure.BugSeen...).</summary>
    private bool AsSeen(Structure s) => BugEyes ? s.Side == Side.Humans && !ShowAllNow && s.BugSeenAt >= 0 : s.Side == Side.Bugs && !ShowAllNow && s.SeenAt >= 0;
    private float BuiltSeen(Structure s) => AsSeen(s) ? BugEyes ? s.BugSeenBuilt : s.SeenBuilt : s.Built;
    private bool RuinSeen(Structure s) => AsSeen(s) ? BugEyes ? s.BugSeenRuin : s.SeenRuin : s.Ruin;
    private float HealthSeen(Structure s) => AsSeen(s) ? (BugEyes ? s.BugSeenRuin : s.SeenRuin) ? 0 : Math.Clamp((BugEyes ? s.BugSeenHp : s.SeenHp) / MathF.Max(1, FullHp(s)), 0, 1) : HealthOf(s); // v0.3.4 (contract; v034-garrison): FullHp
    private bool StandsSeen(Structure s) => BuiltSeen(s) >= 1 && !RuinSeen(s);

    /// <summary>Bugs walking where nobody watches leave their wear here (x, z, radius), laid on the ground when somebody next watches the place: the ground never shows a path we didn't see.
    /// Bounded: the oldest give way to the newest. Saved with the war.</summary>
    private const int MostTreads = 4096; private readonly float[] _treadX = new float[MostTreads], _treadZ = new float[MostTreads], _treadR = new float[MostTreads]; private int _treadN, _treadNext;
    private void Pend(float x, float z, float r)
    {
        for (var k = Math.Max(0, _treadN - 8); k < _treadN; k++) if ((_treadX[k] - x) * (_treadX[k] - x) + (_treadZ[k] - z) * (_treadZ[k] - z) < r * r) return; // a column treads the same ground
        var at = _treadN < MostTreads ? _treadN++ : _treadNext++ % MostTreads; _treadX[at] = x; _treadZ[at] = z; _treadR[at] = r;
    }
    /// <summary>Twice a second, after the eyes: the wear waiting under places somebody watches now is laid down.</summary>
    private void LayTreads(Sight s)
    {
        if (_field.Land is not { } e) return; e.Now = _tick;
        for (var k = 0; k < _treadN; k++) { if (!BugWar && !s.Watched(_treadX[k], _treadZ[k])) continue; /* v0.2.1: in a war played as the bugs their paths are their own, laid at once */ e.Trample(_treadX[k], _treadZ[k], _treadR[k], 0.4f); _treadN--; _treadX[k] = _treadX[_treadN]; _treadZ[k] = _treadZ[_treadN]; _treadR[k] = _treadR[_treadN]; k--; }
    }
    internal int TreadsWaiting => _treadN;

    /// <summary>A body by its id, if it is a bug's.</summary>
    private bool BugBody(int id) { var i = SlotOf(id); return i >= 0 && _b[i].Side == Side.Bugs; }

    public bool Hides(in Happening h)
    {
        if (_w is null || ShowAllNow || ViewSight.Watched((float)h.X, (float)h.Z)) return false;
        if (h.Kind is HappeningKind.Smoke or HappeningKind.Gas && h.Other == Happening.BlownAway || h.Kind == HappeningKind.Fire && h.Other == Happening.PutOut) return true; // v0.3.10 (v0310-cover): a cloud blown away by an aircraft's fans, a fire put out by a missile: for either side only where it watches
        if (BugEyes) return h.Kind switch // v0.2.1: seen by the bugs, what our men do where no bug watches is hidden; the bugs' own never
        {
            HappeningKind.Heave or HappeningKind.Spray or HappeningKind.Gas or HappeningKind.Moulted or HappeningKind.Ground => false,
            HappeningKind.Built or HappeningKind.Wrecked => h.What < _d.Buildings.Length && _d.Buildings[h.What].Whose == Side.Humans,
            HappeningKind.Shot or HappeningKind.Bolt when h.Body < 0 => true, // v0.3.10 (v0310-cover): an aircraft of ours fired it: where no bug watches, nobody tells them
            HappeningKind.Fire when h.Body < 0 && h.Other < 0 => true, // v0.3.10 (sound wiring): nobody's fire: our wreck or our building burns, which would tell them where (a bug's fire carries the bug)
            _ => ManBody(h.Body) || ManBody(h.Other) || h.Body <= -FirstCraft, // v0.3.10 (v0310-strike): a shot or a burst of an aircraft's carries its Number, below nought
        };
        if (h.Kind is HappeningKind.Shot or HappeningKind.Bolt or HappeningKind.Blast && h.Body <= -FirstCraft) return false; // v0.3.10 (v0310-cover): what our own aircraft fire, whichever bug it is meant for; and the burst of its rocket (v0310-strike), or that would fly on in the picture
        if (h.Kind == HappeningKind.Blast && h.What == SnufferDart && h.Body < 0) return true; // v0.3.10: a Rocket bug boils over as it dies, where nobody of ours watches: it would tell of a kill nobody saw (RocketDied)
        if (h.Kind == HappeningKind.Blast && h.What == SnufferDart && h.Body >= 0 && h.Lift > 3 && InOurs(h)) return false; // v0.3.10 (sound wiring): a missile into an aircraft of ours: its crew know, whoever watches the ground under it
        switch (h.Kind)
        {
            case HappeningKind.Heave or HappeningKind.Spray or HappeningKind.Gas or HappeningKind.Moulted: return true; // only bugs make these
            case HappeningKind.Built or HappeningKind.Wrecked: return h.What < _d.Buildings.Length && _d.Buildings[h.What].Whose == Side.Bugs; // Body is the building's number
            case HappeningKind.Ground: return false; // the ground is everybody's; craters show on it wherever they are
            default: return BugBody(h.Body) || BugBody(h.Other);
        }
    }

    /// <summary>v0.3.10 (sound wiring): it happened at one of our aircraft.</summary>
    private bool InOurs(in Happening h) { foreach (ref readonly var c in _craft.AsSpan()) if (c.Number != 0 && Dist(c.X, c.Z, (float)h.X, (float)h.Z) < 15) return true; return false; }

    // v0.2.1: all told from the viewer's eyes (ViewSight): ours, or the bugs' own in a war played as the bugs.
    ReadOnlySpan<byte> IWar.Watched => _w is not null ? ViewSight.Eyes : default;
    public int WatchedSide => _w is not null ? ViewSight.EyesSide : 0;
    public float WatchedSquare => Sight.Square;
    public int WatchedVersion => _w is not null ? ViewSight.Looked : 0;

    public ReadOnlySpan<byte> Seen => _w is not null ? ViewSight.Seen : default;
    public int SeenVersion => _w is not null ? ViewSight.Version : 0;
    public bool SeenAt(float x, float z) => _w is null || ShowAllNow || ViewSight.SeenAt(x, z);
    public bool WatchedAt(float x, float z) => _w is null || ShowAllNow || ViewSight.Watched(x, z);
    /// <summary>The enemy groups the viewer's side knows: nests for us (Group: FirstHousehold + nest), squads of men for the bugs (Group: the squad's number). Able: how many are seen.</summary>
    public int CopyKnownBugs(Span<KnownBugs> into) { if (_w is null) return 0; var n = 0; foreach (ref readonly var b in ViewSight.Bugs.AsSpan()) if (b.Able > 0 && n < into.Length) into[n++] = b; return n; }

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
        t.Felt = true; t.Post = post; if (!t.Told) { t.Told = true; Lost(); }
    }

    /// <summary>The tremor marks our side feels now (the developer panel's "show all" also shows every head where it truly is).</summary>
    public int CopyTremors(Span<TremorView> into)
    {
        if (_w is null) return 0; var n = 0; foreach (ref readonly var t in _hive.Tunnels.AsSpan())
        {
            if (n == into.Length) break; if (t.State is not (TunnelDigging or TunnelWaiting)) continue;
            if (ShowAllNow || BugEyes) into[n++] = new TremorView(t.X, t.Z, 2, 1); /* v0.2.1: the bugs know their own tunnels truly */ else if (t.Felt) into[n++] = new TremorView(t.MarkX, t.MarkZ, t.MarkR, t.Post ? 1 : 0.6f);
        }
        n = LychTremors(into, n); // v0.3.3 (v033-pit): and the Lychs digging in and travelling under ground, felt as tunnels are (BattleSim.War.Lych.cs)
        FeltTremors(into, ref n); return n; // v0.3.4 (contract; v034-hive): the Listening floors' felt rings (the bug player's eyes)
    }
}
