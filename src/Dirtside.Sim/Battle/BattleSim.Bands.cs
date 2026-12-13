using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Bands: squads of one kind that fight as one (owner, 5 Dec 2026: any number of squads of the same type; kit and XP stay on the man). TRACK "bands" OWNS THIS FILE.
// A band moves nobody between squads: each member keeps its own block of bodies, eyes, ammo runner and engineer. Squad.Band names the head (the head names itself); -1 alone.
// To the player it is one group: GroupOf gives the head, CopyGroups one line, and every order to it goes to every member. A move lays one shape over all the members' able men (LayBand),
// through CopyPosts, so the ghosts and the posts are one answer.
public sealed partial class BattleSim
{
    /// <summary>A band's posts for an order given without the player's ghosts: CopyPosts' answer, then handed to each man (Pend*). Empty between steps.</summary>
    [Save.Made("scratch of a band's order, empty between steps")] private readonly PostGuess[] _bandPosts = new PostGuess[2048];

    /// <summary>Whether a squad may fight in the band of another: the same trade, and only a trade that fights on foot as a squad (Soldiers with Soldiers, Engineers with Engineers).
    /// Never gun trucks (Armed), Ploughs, crews, trucks or workers. The one place to let lone specialists (a lone machine gunner, say) into a regular squad once they exist.</summary>
    internal static bool CanJoin(Squad head, Squad other) => head.Trade == other.Trade && head.Trade is Trade.Soldiers or Trade.Engineers or Trade.Medics;

    /// <summary>Join (Group = the band's head or any member, What = the squad that joins; if that squad is in a band already, its whole band comes) and Part (Group = any member: the band falls apart).
    /// Nobody moves: each member keeps where it is and what it was doing until the next order.</summary>
    private void GiveBand(in Told o)
    {
        if (o.Group >= Infantry) return; var q = _squads[o.Group];
        if (o.Kind == OrderKind.Part) { if (q.Band >= 0) Part(q.Band); return; }
        if (o.What < 0 || o.What >= Infantry || o.What == o.Group) return; var head = q.Band >= 0 ? q.Band : q.I; var other = _squads[o.What]; var was = other.Band;
        if (was == head || Standing(_squads[head]) == 0 || Standing(other) == 0 || !CanJoin(_squads[head], other)) return;
        // v0.1.3 (orders, playtest #41; the owner: "If theres too many men it forms as many squads of 60 as it can"): joins given together (one tick, one head) fill one band to
        // squads.most, men split off the next squad to top it up, and the rest go on into the next band; the last band keeps what is left.
        if (_joinAt == _tick && _joinFrom == head && _joinInto >= 0 && _squads[_joinInto].Band is var ib && (ib < 0 ? _joinInto : ib) is var into && Standing(_squads[into]) > 0) head = into;
        else { _joinAt = _tick; _joinFrom = head; _joinInto = head; _joinedN = 0; Joined(head); }
        if (was == head || was >= 0 && was == _squads[head].Band) return; _bandWhy = "";
        var room = MostInSquad - BandAble(_squads[head]);
        if (BandAble(other) > room)
        {
            if (room > 0) TopUp(head, other, room); // the full band
            var rest = other.Band >= 0 ? other.Band : other.I; _joinInto = rest; Joined(rest); return; // what is left heads the next band
        }
        if (was >= 0) { for (var k = 0; k < Infantry; k++) if (_squads[k].Band == was) _squads[k].Band = head; } else other.Band = head;
        _squads[head].Band = head;
    }

    [Save.Made("joins given together in one tick, between steps")] private int _joinAt = -1, _joinFrom = -1, _joinInto = -1, _joinedN;
    /// <summary>The bands the last joins made or filled (their heads), for the hands to select.</summary>
    [Save.Made("the answer to the last joins, read by the hands in the same frame")] private readonly int[] _joined = new int[64];
    private void Joined(int head) { for (var k = 0; k < _joinedN; k++) if (_joined[k] == head) return; if (_joinedN < _joined.Length) _joined[_joinedN++] = head; }
    /// <inheritdoc cref="ICommanded.CopyJoined"/>
    public int CopyJoined(Span<int> into)
    {
        var n = 0; if (_joinAt < 0) return 0; for (var k = 0; k < _joinedN && n < into.Length; k++) { var h = _joined[k]; if ((uint)h >= (uint)Infantry || Standing(_squads[h]) == 0) continue; var b = _squads[h].Band; into[n++] = b >= 0 ? b : h; }
        return n;
    }

    /// <summary>v0.1.3 (orders, #41): so many able men of a squad (or of its band's members) split off into free squad slots that join the band of head. Men who can't be split off
    /// (CantDetach) stay. No free slot: as many as fit.</summary>
    private void TopUp(int head, Squad other, int room)
    {
        var n = 0; var from = other.Band; var size = Math.Max(1, _d.Squads.Size);
        for (var k = 0; k < Infantry && n < room && n < _detachTake.Length; k++)
        {
            var m = _squads[k]; if (from >= 0 ? m.Band != from : m != other) continue;
            for (var i = m.Count - 1; i >= 0 && n < room && n < _detachTake.Length; i--) { var j = m.First + i; if (_b[j].Able && CantDetach(j) is null) _detachTake[n++] = j; }
        }
        for (var at = 0; at < n;)
        {
            var k = FreeSquad(); if (k < 0) { _bandWhy = "No room for another squad"; return; } var q = _squads[k]; var take = Math.Min(Math.Min(size, q.Count), n - at); if (take <= 0) return;
            NewSquad(q, _squads[_b[_detachTake[at]].Group], _detachTake.AsSpan(at, take)); at += take; q.Band = head; _squads[head].Band = head;
        }
    }

    /// <summary>v0.1.2 (squads W4): the most men a squad (a band counts as one) may have, tactics squads.most, and the words when a join or a split would pass it.</summary>
    public int MostInSquad => Math.Max(1, _d.Squads.Most);
    private string MostWords => $"{MostInSquad} men at most in a squad";
    [Save.Made("the answer to the last join, read by the hands in the same frame")] private string _bandWhy = "";
    /// <summary>Why the last join was refused, or "" when it went through.</summary>
    public string BandWhy => _bandWhy;

    /// <summary>Whether these squads (and the bands they are in) may join: the same trade. Null: they may; otherwise why not.</summary>
    public string? JoinRefused(ReadOnlySpan<int> groups)
    {
        Squad? first = null; // v0.1.3 (orders, #41): too many men no longer refuses: they form as many squads of squads.most as they can (GiveBand)
        foreach (var g in groups) { if ((uint)g >= (uint)Infantry) return "Only squads join"; var q = _squads[g]; if (first is null) first = q; else if (!CanJoin(first, q)) return "Only squads of one kind join"; }
        return null;
    }

    private void Part(int head) { for (var k = 0; k < Infantry; k++) if (_squads[k].Band == head) { if (RealLead(_squads[k]) < 0) _squads[k].Split = true; /* v0.3.9 (v039-chain): parted by hand, it doesn't join up again by itself */ _squads[k].Band = -1; } }

    /// <summary>The groups fighting as one band with this one, itself included, lowest first; 0 if it stands alone.</summary>
    public int CopyBand(int group, Span<int> into)
    {
        if ((uint)group >= (uint)Infantry) return 0; var head = _squads[group].Band; if (head < 0) return 0; var n = 0; for (var k = 0; k < Infantry && n < into.Length; k++) if (_squads[k].Band == head) into[n++] = k; return n;
    }

    /// <summary>The able men of a band (or of a squad alone).</summary>
    private int BandAble(Squad q) { if (q.Band < 0) return Standing(q); var n = 0; for (var k = 0; k < Infantry; k++) if (_squads[k].Band == q.Band) n += Standing(_squads[k]); return n; }

    /// <summary>Once a second, one thread: members with nobody standing leave the band; a band whose head has fallen goes on under its lowest standing member; a band of one is none.</summary>
    private void TidyBands()
    {
        for (var h = 0; h < Infantry; h++)
        {
            if (_squads[h].Band != h) continue; var head = -1; var left = 0; for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != h) continue; if (Standing(m) == 0) { m.Band = -1; continue; } if (head < 0) head = k; left++; }
            if (Standing(_squads[h]) > 0) head = h; // a head that stands stays head: the player's card keeps its number (a member joined from a lower slot is not a new head)
            for (var k = 0; k < Infantry; k++) if (_squads[k].Band == h) _squads[k].Band = left > 1 ? head : -1;
        }
    }

    /// <summary>A squad slot raised anew (<see cref="RaiseSquad"/>) belongs to no band. If it headed one, the band goes on under its lowest member, or ends if one is left.</summary>
    private void LeaveBand(Squad q)
    {
        var h = q.Band; q.Band = -1; if (h < 0) return; var head = -1; var left = 0;
        for (var k = 0; k < Infantry; k++) if (_squads[k].Band == h) { if (head < 0) head = k; left++; }
        if (h != q.I && left > 1) return; // it was only a member: the band goes on as it was
        for (var k = 0; k < Infantry; k++) if (_squads[k].Band == h) _squads[k].Band = left > 1 ? head : -1;
    }

    /// <summary>An order to a band: a move lays one shape over all its men (unless the player's ghosts were sent for them this tick), then every member takes the order.
    /// Going into a bunker or a truck isn't laid: each member goes in as a squad would, and those who don't fit take cover around (the bunkers' rule).</summary>
    private void GiveToBand(Squad head, in Told o)
    {
        if (o.Kind == OrderKind.Follow && (uint)o.What < (uint)Infantry && _squads[o.What].Band == head.I) return; // not after itself
        if (o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol && !(o.What == 2 && _w is not null && EnterTarget(o.X, o.Z, out _, out _)) && !Pending(head.I)) LayPend(head, o);
        for (var k = 0; k < Infantry; k++) if (_squads[k].Band == head.I) GiveSquad(_squads[k], o with { Group = k });
        if (o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol && !o.Then && o.What != 2) BandFrame(head, o); // v0.1.2 (entrench W2): each member keeps its part of the band's shape
    }

    /// <summary>v0.1.2 (entrench W2, B6 3): the band's one shape (as <see cref="LayBand"/> lays it) is each member's frame, each from its own first place, so Entrench digs one trench
    /// for the band, each squad its part.</summary>
    private void BandFrame(Squad head, in Told o)
    {
        var edge = _g.Half - 6; var (_, x, z) = Target(head, o, Math.Clamp(o.X, -edge, edge), Math.Clamp(o.Z, -edge, edge)); if (o.What == 1 && o.Shape != Formation.Ring) { x = Math.Clamp((o.X + o.ToX) / 2, -edge, edge); z = Math.Clamp((o.Z + o.ToZ) / 2, -edge, edge); }
        float mx = 0, mz = 0; var squads = 0; for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head.I || Standing(m) == 0) continue; mx += m.X; mz += m.Z; squads++; } if (squads == 0) return;
        var f = FrameOf(head, mx / squads, mz / squads, x, z, o, BandAble(head)); var n = 0;
        for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head.I) continue; KeepFrame(m, f, n); n += Standing(m); }
    }

    /// <summary>Whether any man of the band was sent a place this tick (the player's ghosts, OrderKind.Post).</summary>
    private bool Pending(int head)
    {
        for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head) continue; for (var i = 0; i < m.Count; i++) if (m.PendAt[i] == _tick) return true; }
        return false;
    }

    /// <summary>Each man of the band gets the place CopyPosts shows for this order, as if the player had sent the ghosts.</summary>
    private void LayPend(Squad head, in Told o)
    {
        var ask = o with { Group = head.I }; var n = CopyPosts(ask, _bandPosts); var j = 0;
        for (var k = 0; k < Infantry && j < n; k++)
        {
            var m = _squads[k]; if (m.Band != head.I) continue;
            for (var i = 0; i < m.Count && j < n; i++) { ref var b = ref _b[m.First + i]; if (!b.Able || _bandPosts[j].Body != b.Id) continue; var g = _bandPosts[j++]; m.PendX[i] = g.X; m.PendZ[i] = g.Z; m.PendYaw[i] = g.Yaw; m.PendAt[i] = _tick; }
        }
    }

    /// <summary>One man's place (What: his number among the band's able men, members lowest first, as CopyPosts answered): given to the member he is in.</summary>
    private void PostBand(int head, in Told o)
    {
        var left = o.What; if (left < 0) return;
        for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head) continue; var able = Standing(m); if (left < able) { GiveSquad(m, o with { Group = k, What = left }); return; } left -= able; }
    }

    /// <summary>The war's orders: Mend to a band goes to every member; Build sends the band's other Engineers to the same site (each counts as a team, item 12). Everything else as before.</summary>
    private void GiveWarBand(in Told o)
    {
        var head = o.Kind is OrderKind.Mend or OrderKind.Build && (uint)o.Group < (uint)Infantry ? _squads[o.Group].Band : -1; if (head < 0) { GiveWar(o); return; }
        if (o.Kind == OrderKind.Mend) { for (var k = 0; k < Infantry; k++) if (_squads[k].Band == head) GiveWar(o with { Group = k }); return; }
        var lead = _squads[o.Group]; var was = lead.Site; GiveWar(o); if (lead.Site < 0 || lead.Site == was) return;
        for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head || m == lead || m.Trade != Trade.Engineers || m.Able == 0) continue; m.Site = lead.Site; m.SiteAt = lead.SiteAt; m.Hand = 0; JobTaken(m); }
    }

    /// <summary>A band's line for the player: men summed, the middle of its members, ammunition and nerve weighed by the men, its veterancy and kits from every man.</summary>
    private GroupInfo BandInfo(Squad h)
    {
        int men = 0, full = 0, squads = 0, able = 0, asleep = 0; float x = 0, z = 0, ammo = 0, nerve = 0, xp = 0, level = 0; uint kits = 0; var officer = false; float fireX = float.NaN, fireZ = float.NaN;
        for (var k = 0; k < Infantry; k++)
        {
            var m = _squads[k]; if (m.Band != h.I) continue; squads++; if (_w is not null && float.IsNaN(fireX)) FireHereAt(m, ref fireX, ref fireZ); /* v0.3.5 (v035-orders, C10): the first member firing here gives the band its cross */ var s = Standing(m); men += s; full += m.Spare ? m.Used : m.Count; x += m.X; z += m.Z;
            ammo += Math.Clamp(m.Ammo, 0, 1) * s; nerve += Math.Clamp(m.Nerve / _d.People.Nerve, 0, 1) * s; AddMen(m, ref xp, ref level, ref able, ref kits, ref asleep); if (_w is not null && Officered(m)) officer = true;
        }
        x /= Math.Max(1, squads); z /= Math.Max(1, squads); var going = men > 0 && h.Order is Order.Reinforce or Order.Counter or Order.FallBack; float tx = x, tz = z; if (going) { tx = h.PostX[0]; tz = h.PostZ[0]; if (h.Player && h.Anchor < 0) { tx = h.GoX; tz = h.GoZ; } }
        var (l, toNext, kit, sleep) = MenOf(xp, level, able, kits, asleep);
        return new GroupInfo(h.I, Side.Humans, h.Trade == Trade.Engineers ? GroupKind.Engineers : h.Trade == Trade.Medics ? GroupKind.Medics : GroupKind.Squad, x, z, tx, tz, men, full, men == 0 ? 0 : ammo / men, men == 0 ? 0 : nerve / men, h.Player && h.Aide == 0, Doing(h, men),
            _w is null ? 0 : Seasoned(h), officer, h.HoldFire, _w is null ? _d.Squads.FireFrom : OpensFrom(h), FiresBack(h) /* v0.3.9 (v039-orders) */, h.QueueN, squads, l, toNext, kit, h.Aide, sleep, Stance: h.Stance, HoldFire: h.HoldFire) { Carrying = BandCarriesCrate(h.I), FireX = fireX, FireZ = fireZ, Craft = CraftOf(h) /* v0.3.10 (contract) */ }; // v0.1.2 (crates W2): Unload lit
    }

    /// <summary>One shape over every able man of the band (<see cref="Lay"/>'s places, counted across the members, lowest first), written into each member's posts.
    /// Each man takes the best cover near his place, clear of the places of the members laid before his (through <see cref="_taken"/>, put back after).</summary>
    private void LayBand(Squad head, float x, float z, in Told o)
    {
        float mx = 0, mz = 0; var squads = 0; for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head.I || Standing(m) == 0) continue; mx += m.X; mz += m.Z; squads++; }
        if (squads == 0) { mx = head.X; mz = head.Z; } else { mx /= squads; mz /= squads; }
        var f = FrameOf(head, mx, mz, x, z, o, BandAble(head)); var t0 = _takenN; var n = 0;
        if (_w is not null && o.Shape is not (Formation.Ring or Formation.Column) && (o.What == 0 || o.What == 1)) // v0.1.4 (orders, note 11): a band clicked on a dug trench, or dragged along one, fills it as one
        {
            FillClear(); FillAdd(head); var p = new Vector2(x, z); if (o.What == 1 ? FillTrench(f.A, f.B, f.Face, false) : FillTrench(p, p, Vector2.Zero, false)) return;
        }
        try
        {
            for (var k = 0; k < Infantry; k++)
            {
                var m = _squads[k]; if (m.Band != head.I) continue; Array.Fill(m.PostYaw, float.NaN); m.Anchor = -1; LayInto(m, f, ref n); LayRest(m, x, z); m.Face = o.Shape == Formation.Ring ? float.NaN : MathF.Atan2(f.Face.X, f.Face.Y);
                for (var i = 0; i < m.Count; i++) if (_b[m.First + i].Able && _takenN < _taken.Length) _taken[_takenN++] = new Vector2(m.PostX[i], m.PostZ[i]);
            }
        }
        finally { _takenN = t0; }
    }

    // ---- v0.1.2 (squads W4): many squads, one click. The rules' one answer for where several squads go from one plain click (rtsui gives these orders as they are).

    /// <inheritdoc cref="ICommanded.LineUp"/>
    public int LineUp(ReadOnlySpan<int> groups, in Told click, Span<Told> into)
    {
        var many = Math.Min(Math.Min(groups.Length, into.Length), 128); if (many == 0) return 0;
        var walks = click.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol && click.What == 0 && float.IsFinite(click.X + click.Z);
        if (!walks || many == 1) { for (var k = 0; k < many; k++) into[k] = click with { Group = groups[k] }; return many; }
        Span<float> wide = stackalloc float[many], gx = stackalloc float[many], gz = stackalloc float[many]; Span<int> order = stackalloc int[many]; float mx = 0, mz = 0; var placed = 0;
        for (var k = 0; k < many; k++)
        {
            order[k] = k; var g = groups[k]; wide[k] = 8; gx[k] = float.NaN; gz[k] = float.NaN; if ((uint)g >= (uint)Infantry) continue; var q = _squads[g];
            float x = 0, z = 0; var n = 0; if (q.Band >= 0) for (var m = 0; m < Infantry; m++) { var o = _squads[m]; if (o.Band != q.Band || Standing(o) == 0) continue; x += o.X; z += o.Z; n++; } // a band: the middle of its members
            if (n == 0) { x = q.X; z = q.Z; n = 1; } gx[k] = x / n; gz[k] = z / n; mx += gx[k]; mz += gz[k]; placed++; wide[k] = WidthOf(q.Trade is Trade.Soldiers or Trade.Engineers or Trade.Medics ? BandAble(q) : 1, click.Shape);
        }
        var to = new Vector2(click.X, click.Z); var mid = placed > 0 ? new Vector2(mx / placed, mz / placed) : to; var way = to - mid;
        var on = way.Length() >= 8 ? Vector2.Normalize(way) : (uint)groups[0] < (uint)Infantry ? FaceNow(_squads[groups[0]], to.X, to.Y) : new Vector2(0, 1); var along = new Vector2(on.Y, -on.X); // a line along `along` faces `on` (FrameOf)
        for (var k = 0; k < many; k++) if (float.IsNaN(gx[k])) { gx[k] = mid.X; gz[k] = mid.Y; }
        // v0.1.3 (orders, playtest #37): the squads form the chosen formation together, never a block of rows, and each takes the place on its own side so their paths don't cross:
        // Line / Loose (Auto is a line): one line across the way, a stretch for each squad, sorted across the way. Column: one column along the way, the squad furthest ahead in front.
        // Ring: one ring round the click, every squad given the same ring (CopyPosts lays it as one shape, LayShared), sorted round it by where each stands now.
        // Others (guns, trucks, vehicles in the same hand) keep a point each in a row behind the shape.
        var gap = MathF.Max(0, _d.Squads.LineGap); var edge = _g.Half - 8; var lo = new Vector2(-edge); var hi = new Vector2(edge);
        var shape = click.Shape is Formation.Column or Formation.Ring ? click.Shape : Formation.Line; var foot = 0; Span<bool> squad = stackalloc bool[many];
        // v0.1.4 (orders, note 11; the owner: squads ordered into a long trench lined up across it): a click on (or within commands.trenchNear of) a dug trench keeps the plain click for
        // every squad, and CopyPosts fills the trench with all of them as one (LayTrenchShared).
        var trench = shape == Formation.Line && _w is not null && _d.Commands.TrenchNear > 0 && TrenchNear(Math.Clamp(to.X, -edge, edge), Math.Clamp(to.Y, -edge, edge), _d.Commands.TrenchNear, default, out _, out _) >= 0;
        // v0.3.9 (v039-orders, Q4): a wall's fire step the same way: every squad keeps the plain click, and each takes the step places still free (TrenchPosts, Held).
        if (!trench && shape == Formation.Line && _w is not null && _d.Commands.TrenchNear > 0) { _netKind = Purpose.Wall; try { trench = TrenchNear(Math.Clamp(to.X, -edge, edge), Math.Clamp(to.Y, -edge, edge), _d.Commands.TrenchNear, default, out _, out _) >= 0; } finally { _netKind = Purpose.Trench; } }
        for (var k = 0; k < many; k++) { squad[k] = (uint)groups[k] < (uint)Infantry && _squads[groups[k]].Trade is Trade.Soldiers or Trade.Engineers or Trade.Medics; if (squad[k]) order[foot++] = k; }
        var rest = foot; for (var k = 0; k < many; k++) if (!squad[k]) order[rest++] = k;
        Span<float> key = stackalloc float[many]; var men = 0;
        for (var n = 0; n < foot; n++) { var k = order[n]; var p = new Vector2(gx[k], gz[k]); key[k] = shape switch { Formation.Column => -Vector2.Dot(p, on), Formation.Ring => Turn(p - to), _ => Vector2.Dot(p, along) }; men += BandAble(_squads[groups[k]]); }
        for (var a = 1; a < foot; a++) { var v = order[a]; var b = a - 1; while (b >= 0 && key[order[b]] > key[v]) { order[b + 1] = order[b]; b--; } order[b + 1] = v; }
        var made = 0;
        if (shape == Formation.Ring && foot > 0)
        {
            var st = _d.Steady; var r = MathF.Max(st.Ring, Math.Max(1, men) * MathF.Max(_d.Commands.Space, _d.Squads.PostGap) / MathF.Tau); var c0 = Vector2.Clamp(to, lo, hi); var rim = c0 + new Vector2(0, r);
            for (var n = 0; n < foot; n++) into[made++] = click with { Group = groups[order[n]], X = c0.X, Z = c0.Y, ToX = rim.X, ToZ = rim.Y, What = 1 };
        }
        else if (shape == Formation.Column)
        {
            var back = 0f; var space = MathF.Max(_d.Commands.Space, _d.Squads.PostGap);
            for (var n = 0; n < foot; n++) { var k = order[n]; var head = Vector2.Clamp(to - on * back, lo, hi); var tail = head - on; into[made++] = click with { Group = groups[k], X = tail.X, Z = tail.Y, ToX = head.X, ToZ = head.Y, What = 1 }; back += (Math.Max(1, BandAble(_squads[groups[k]])) - 1) / 2 * space + space + gap; }
        }
        else if (trench) { for (var n = 0; n < foot; n++) into[made++] = click with { Group = groups[order[n]] }; }
        else
        {
            var total = 0f; for (var n = 0; n < foot; n++) total += wide[order[n]] + (n > 0 ? gap : 0); var cx = -total / 2;
            for (var n = 0; n < foot; n++) { var k = order[n]; var half = MathF.Max(0.5f, wide[k] / 2); var p = Vector2.Clamp(to + along * (cx + half), lo, hi); cx += wide[k] + gap; var a = p - along * half; var b = p + along * half; into[made++] = click with { Group = groups[k], X = a.X, Z = a.Y, ToX = b.X, ToZ = b.Y, What = 1 }; }
        }
        // Guns, trucks and vehicles in the same hand: a point each.
        var behind = shape == Formation.Ring ? 0 : 14f; var others = many - foot; var o0 = -(others - 1) * 14f / 2;
        for (var n = foot; n < many; n++) { var k = order[n]; var p = shape == Formation.Column ? to - on * (14f * (n - foot + 1)) + along * 14f : to - on * behind + along * (o0 + (n - foot) * 14f); /* beside a column, behind a line, across a ring's middle */ into[made++] = click with { Group = groups[k], X = Math.Clamp(p.X, -edge, edge), Z = Math.Clamp(p.Y, -edge, edge) }; }
        return many;
    }

    /// <summary>The angle of a place round a ring's middle, as <see cref="PlaceOf"/> counts its places: from +Z towards +X, 0 to 2 pi.</summary>
    private static float Turn(Vector2 d) { var t = MathF.Atan2(d.X, d.Y); return t < 0 ? t + MathF.Tau : t; }

    /// <summary>How wide so many men stand in a shape for a click (as <see cref="FrameOf"/> lays them).</summary>
    private float WidthOf(int men, Formation shape)
    {
        men = Math.Max(1, men); var c = _d.Commands; var st = _d.Steady; var space = MathF.Max(c.Space, _d.Squads.PostGap);
        return shape switch { Formation.Ring => 2 * MathF.Max(st.Ring, men * space / MathF.Tau), Formation.Column => 2 * space, Formation.Loose => (men - 1) * MathF.Max(st.Loose, _d.Squads.PostGap), _ => (men - 1) * space };
    }
}
