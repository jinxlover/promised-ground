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
    internal static bool CanJoin(Squad head, Squad other) => head.Trade == other.Trade && head.Trade is Trade.Soldiers or Trade.Engineers;

    /// <summary>Join (Group = the band's head or any member, What = the squad that joins; if that squad is in a band already, its whole band comes) and Part (Group = any member: the band falls apart).
    /// Nobody moves: each member keeps where it is and what it was doing until the next order.</summary>
    private void GiveBand(in Told o)
    {
        if (o.Group >= Infantry) return; var q = _squads[o.Group];
        if (o.Kind == OrderKind.Part) { if (q.Band >= 0) Part(q.Band); return; }
        if (o.What < 0 || o.What >= Infantry || o.What == o.Group) return; var head = q.Band >= 0 ? q.Band : q.I; var other = _squads[o.What]; var was = other.Band;
        if (was == head || Standing(_squads[head]) == 0 || Standing(other) == 0 || !CanJoin(_squads[head], other)) return;
        if (was >= 0) { for (var k = 0; k < Infantry; k++) if (_squads[k].Band == was) _squads[k].Band = head; } else other.Band = head;
        _squads[head].Band = head;
    }

    private void Part(int head) { for (var k = 0; k < Infantry; k++) if (_squads[k].Band == head) _squads[k].Band = -1; }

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
        for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head || m == lead || m.Trade != Trade.Engineers || m.Able == 0) continue; m.Site = lead.Site; m.SiteAt = lead.SiteAt; m.Hand = 0; }
    }

    /// <summary>A band's line for the player: men summed, the middle of its members, ammunition and nerve weighed by the men, its veterancy and kits from every man.</summary>
    private GroupInfo BandInfo(Squad h)
    {
        int men = 0, full = 0, squads = 0, able = 0, asleep = 0; float x = 0, z = 0, ammo = 0, nerve = 0, xp = 0, level = 0; uint kits = 0; var officer = false;
        for (var k = 0; k < Infantry; k++)
        {
            var m = _squads[k]; if (m.Band != h.I) continue; squads++; var s = Standing(m); men += s; full += m.Spare ? m.Used : m.Count; x += m.X; z += m.Z;
            ammo += Math.Clamp(m.Ammo, 0, 1) * s; nerve += Math.Clamp(m.Nerve / _d.People.Nerve, 0, 1) * s; AddMen(m, ref xp, ref level, ref able, ref kits, ref asleep); if (_w is not null && Officered(m)) officer = true;
        }
        x /= Math.Max(1, squads); z /= Math.Max(1, squads); var going = men > 0 && h.Order is Order.Reinforce or Order.Counter or Order.FallBack; float tx = x, tz = z; if (going) { tx = h.PostX[0]; tz = h.PostZ[0]; if (h.Player && h.Anchor < 0) { tx = h.GoX; tz = h.GoZ; } }
        var (l, toNext, kit, sleep) = MenOf(xp, level, able, kits, asleep);
        return new GroupInfo(h.I, Side.Humans, h.Trade == Trade.Engineers ? GroupKind.Engineers : GroupKind.Squad, x, z, tx, tz, men, full, men == 0 ? 0 : ammo / men, men == 0 ? 0 : nerve / men, h.Player && h.Aide == 0, Doing(h, men),
            _w is null ? 0 : Seasoned(h), officer, h.HoldFire, _w is null ? _d.Squads.FireFrom : OpensFrom(h), h.Suspended && h.HoldFire, h.QueueN, squads, l, toNext, kit, h.Aide, sleep, Stance: h.Stance, HoldFire: h.HoldFire) { Carrying = BandCarriesCrate(h.I) }; // v0.1.2 (crates W2): Unload lit
    }

    /// <summary>One shape over every able man of the band (<see cref="Lay"/>'s places, counted across the members, lowest first), written into each member's posts.
    /// Each man takes the best cover near his place, clear of the places of the members laid before his (through <see cref="_taken"/>, put back after).</summary>
    private void LayBand(Squad head, float x, float z, in Told o)
    {
        float mx = 0, mz = 0; var squads = 0; for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head.I || Standing(m) == 0) continue; mx += m.X; mz += m.Z; squads++; }
        if (squads == 0) { mx = head.X; mz = head.Z; } else { mx /= squads; mz /= squads; }
        var f = FrameOf(head, mx, mz, x, z, o, BandAble(head)); var t0 = _takenN; var n = 0;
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
}
