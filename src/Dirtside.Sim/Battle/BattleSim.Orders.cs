using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The player's hand. An order says where; the squad's own thinking (BattleSim.Squads.cs, Men.cs) works out how. Orders come between steps and are part of the battle and its number.
// Groups are numbered: squads, then the howitzers, then the mortars, then the households.
public sealed partial class BattleSim
{
    private ulong _told; private int _lookTurn;

    public void Give(in Told order)
    {
        if (order.Kind == OrderKind.Detach) { DetachOrder(order); return; } // Build 5: loose men split off (BattleSim.Detach.cs), in battles and wars alike
        if (order.Kind is OrderKind.Join or OrderKind.Part) { if (order.Group >= 0 && float.IsFinite(order.X + order.Z)) { if (_w is not null) TakeBack(order); GiveBand(order); } return; } // bands: before the war-only orders (BattleSim.Bands.cs)
        var o = order; var ofWar = o.Kind >= OrderKind.Build; if (!float.IsFinite(o.X + o.Z + o.ToX + o.ToZ) || (ofWar ? _w is null || o.Group < -1 : o.Group < 0) || Door is { } door && !door.Pass(_tick, o)) return; if (_w is not null) TakeBack(o); /* any order from outside takes its squad back from the AI commander (War/BattleSim.War.Aide.cs) */ var bugs = Infantry + _batteries.Length; if (!ofWar && o.Group >= bugs && (o.Group >= bugs + _houses.Length || !On(CheatKind.CommandBugs))) return;
        _told = Dice.Mix(_told ^ (ulong)_tick << 32 ^ (ulong)o.Kind << 24 ^ (ulong)(o.What & 255) << 16 ^ (ulong)(o.Group + 1)); _told = Dice.Mix(_told ^ BitConverter.SingleToUInt32Bits(o.X) ^ (ulong)BitConverter.SingleToUInt32Bits(o.Z) << 32); _told = Dice.Mix(_told ^ BitConverter.SingleToUInt32Bits(o.ToX) ^ (ulong)BitConverter.SingleToUInt32Bits(o.ToZ) << 32);
        if (o.Shape != Formation.Line || o.Then) _told = Dice.Mix(_told ^ (ulong)o.Shape << 8 ^ (o.Then ? 1UL : 0)); if (ofWar) { GiveWarBand(o); return; }
        if (o.Group >= bugs) { GiveHouse(_houses[o.Group - bugs], o); return; } if (o.Group >= Infantry) { GiveGuns(_batteries[o.Group - Infantry], o); return; }
        var q = _squads[o.Group]; if (_steerI >= 0 && _steerMode == SteerMode.Man && (o.Group == _steerGroup || q.Band >= 0 && q.Band == _squads[_steerGroup].Band)) _steerStay = true; // the driven man's squad sent away (steer-look): it stops following him
        if (q.Band >= 0) { if (o.Kind == OrderKind.Post) PostBand(q.Band, o); else GiveToBand(_squads[q.Band], o); return; } // a band: every member takes it (BattleSim.Bands.cs)
        GiveSquad(q, o);
    }

    /// <summary>One squad's order, after <see cref="Give"/> has asked the door and mixed it into the battle's number.</summary>
    private void GiveSquad(Squad q, in Told o)
    {
        if (Standing(q) == 0) return; if (_w is not null && q.Trade is Trade.Engineers or Trade.Plough && o.Kind is not (OrderKind.HoldFire or OrderKind.Post)) { q.Hand = o.Kind is OrderKind.Hold or OrderKind.Stop ? 2 : 1; q.Site = -1; } /* build: Engineers sent by hand are the player's until they have stood a while; told to hold, until told otherwise */ var edge = _g.Half - 6; float x = Math.Clamp(o.X, -edge, edge), z = Math.Clamp(o.Z, -edge, edge);
        if (o.What == 1 && o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol && o.Shape != Formation.Ring) { x = Math.Clamp((o.X + o.ToX) / 2, -edge, edge); z = Math.Clamp((o.Z + o.ToZ) / 2, -edge, edge); } // a drawn line: they go to its middle
        if (q.Trade == Trade.Armed && SowerOrder(q, o)) return; // Build 5: the Sower: a fire mission, Cease (BattleSim.War.Armed.cs)
        if (q.Trade == Trade.GunTank && GunTankOrder(q, o)) return; // a howitzer tank: G puts its shells on a spot (BattleSim.War.GunTank.cs)
        if (GiveHands(q, o, x, z)) return; // Move, Attack, Hold, Back, Stop, Face, Post, Patrol, Follow, the queue: BattleSim.Hands.cs
        switch (o.Kind)
        {
            case OrderKind.HoldFire: q.HoldFire = o.What != 0; if (!q.HoldFire) q.Suspended = false; break;
            case OrderKind.Auto: if (_w is not null) { HandOver(q, o); break; } /* in a war: handed to the AI commander */ if (!q.Player) return; q.Player = q.Away = q.Quick = false; var node = _g.NodeOn(q.X, q.Z); if (node != Footing.Nowhere && _g.Line[node] < 2) Give(q, Order.Hold, node); else Give(q, Order.Reinforce, NodeNear(0, 0, Math.Clamp(q.Z, -_field.SectorHalf, _field.SectorHalf))); break;
        }
    }

    private int Standing(Squad q) { var n = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able) n++; return n; }

    private void Send(Squad q, Order order, float x, float z) => Send(q, order, x, z, default);
    /// <summary>The squad goes: its posts from <see cref="PostsFor"/> (in a trench near there, else in cover), or the very places the player saw (Post, this tick).</summary>
    private void Send(Squad q, Order order, float x, float z, in Told o)
    {
        q.Player = true; q.Quick = order == Order.Reinforce; q.GoX = x; q.GoZ = z; q.Fetcher = -1; if (_w is null) q.Own ??= new bool[_g.C * _g.C]; else SetOut(q);
        Give(q, order, -1); PostsFor(q, order, x, z, o);
        for (var i = 0; i < q.Count; i++) if (q.PendAt[i] == _tick) { q.PostX[i] = q.PendX[i]; q.PostZ[i] = q.PendZ[i]; q.PostYaw[i] = q.PendYaw[i]; var n = _g.NodeOn(q.PendX[i], q.PendZ[i]); q.PostNode[i] = n == Footing.Nowhere ? -1 : n; q.Anchor = -1; }
    }

    /// <summary>The nearest trench line behind a squad; from the last one, the store.</summary>
    private Vector2 Behind(Squad q)
    {
        if (_w is not null) return BackTo(q); var at = new Vector2(q.X, q.Z); var here = _g.NodeOn(q.X, q.Z); var least = here != Footing.Nowhere && _g.Line[here] < 2 ? 12 : -2; var best = -1; var bd = 1e9f;
        for (var i = 0; i < _g.Nodes; i++) { if (_g.Line[i] > (HasSecondLine ? 1 : 0) || _g.Node[i].X < q.X + least) continue; var d = Vector2.DistanceSquared(_g.Node[i], at); if (d < bd) { bd = d; best = i; } }
        return best >= 0 ? _g.Node[best] : new Vector2(_dumpX + 4, _dumpZ + 5);
    }

    /// <summary>A line of men across the way they face, each in the best hole or behind the best bank near his place.</summary>
    private Vector2 PostsInCover(Squad q, float x, float z, Order order)
    {
        var c = _d.Commands; float dx = x - q.X, dz = z - q.Z, d = MathF.Sqrt(dx * dx + dz * dz); var face = _faceAs != Vector2.Zero ? _faceAs : order == Order.Counter && d > 8 ? new Vector2(dx / d, dz / d) : q.SeenN > 0 ? new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc)) : _w is null ? new Vector2(-1, 0) : d > 8 ? new Vector2(dx / d, dz / d) : FaceNow(q, x, z); var side = new Vector2(-face.Y, face.X); q.Anchor = -1; var edge = _g.Half - 5;
        for (var i = 0; i < q.Count; i++)
        {
            var r = i - (q.Count - 1) / 2f; var p = new Vector2(x, z) + side * (r * c.Space) - face * (MathF.Abs(r) * 0.4f + (i & 1) * 1.2f); var best = p; var bs = -1e9f;
            for (var k = 0; k < 17; k++)
            {
                var a = k * 0.785398f; var t = k == 0 ? p : p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (k <= 8 ? c.Cover * 0.5f : c.Cover); t = Vector2.Clamp(t, new Vector2(-edge), new Vector2(edge)); if (_g.Stuck(t.X, t.Y) || _g.Lip(t.X, t.Y)) continue; // v0.1.1 item 18: never on a trench's lip
                var score = Score(t.X, t.Y, face) - 0.14f * Vector2.Distance(t, p); // the one cover score (BattleSim.Score.cs): lip of ground, walls and buildings, a dug trench
                for (var o = 0; o < i; o++) if (Vector2.DistanceSquared(new Vector2(q.PostX[o], q.PostZ[o]), t) < 1.7f) score -= 1.5f; for (var o = 0; o < _takenN; o++) if (Vector2.DistanceSquared(_taken[o], t) < 1.7f) score -= 1.5f; if (score > bs) { bs = score; best = t; }
            }
            var node = _g.NodeOn(best.X, best.Y); q.PostNode[i] = node == Footing.Nowhere ? -1 : node; if (node != Footing.Nowhere) best = _g.Node[node]; q.PostX[i] = best.X; q.PostZ[i] = best.Y;
        }
        return face;
    }

    private bool[]? OwnEyes(Squad q) => q.Away && q.OwnAt >= 0 ? q.Own : null;

    /// <summary>One squad away from the line looks about: which squares it sees from where it is. Runs while nobody moves.</summary>
    private void LookAbout()
    {
        for (var n = 0; n < Infantry; n++)
        {
            _lookTurn = (_lookTurn + 1) % Infantry; var q = _squads[_lookTurn]; if (!q.Away || q.Able == 0 || q.Own is null) continue; var y = _g.Walk(q.X, q.Z) + (_b[q.Leader].InTrench ? 0.5f : 1.4f);
            for (var c = 0; c < q.Own.Length; c++) { var m = _g.CellMiddle(c); float dx = m.X - q.X, dz = m.Y - q.Z; q.Own[c] = dx * dx + dz * dz < 150 * 150 && _g.Clear(q.X, y, q.Z, m.X, _g.Walk(m.X, m.Y) + 0.9f, m.Y, 2.5f); }
            q.OwnAt = _tick; return;
        }
    }

    /// <summary>Whether any squad sees a place now.</summary>
    private bool Watched(float x, float z)
    {
        var mask = _g.Seen(x, z); for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Able == 0) continue; float dx = q.X - x, dz = q.Z - z; if (dx * dx + dz * dz > 14 * 14 && !(OwnEyes(q) is { } own ? own[_g.CellAt(x, z)] : (mask & EyeBit(q)) != 0)) continue; if (_cloudN == 0 || !Smoked(q.X, q.Z, x, z)) return true;
        }
        return false;
    }

    public int GroupOf(int body)
    {
        body = SlotOf(body); if (body < 0) return -1; ref var b = ref _b[body]; if (b.Side == Side.Humans && b.Group >= Infantry + _tubes.Length) return -1; if (b.Side == Side.Bugs) return Infantry + _batteries.Length + b.Group; if (b.Group < Infantry) return _squads[b.Group].Band >= 0 ? _squads[b.Group].Band : b.Group; /* a band member's man: the band's head */ return Infantry + (_batteries.Length > 1 && _tubes[b.Group - Infantry].Mortar ? 1 : 0);
    }

    public int CopyGroups(Span<GroupInfo> into)
    {
        var n = 0; for (var k = 0; k < Infantry && n < into.Length; k++)
        {
            var q = _squads[k]; if (q.Spare && q.Used == 0 || q.Band >= 0 && q.Band != k) continue; if (q.Band == k) { into[n++] = BandInfo(q); continue; } var men = Standing(q); var going = men > 0 && q.Order is Order.Reinforce or Order.Counter or Order.FallBack; float tx = q.X, tz = q.Z; if (going) { tx = q.PostX[0]; tz = q.PostZ[0]; if (q.Player && q.Anchor < 0) { tx = q.GoX; tz = q.GoZ; } }
            var (level, toNext, kits, asleep) = MenOf(q);
            into[n++] = new GroupInfo(k, Side.Humans, GroupKind.Squad, q.X, q.Z, tx, tz, men, q.Spare ? q.Used : q.Count, men == 0 ? 0 : Math.Clamp(q.Ammo, 0, 1), men == 0 ? 0 : Math.Clamp(q.Nerve / _d.People.Nerve, 0, 1), q.Player && q.Aide == 0, Doing(q, men), _w is null ? 0 : Seasoned(q), _w is not null && Officered(q), q.HoldFire, _w is null ? _d.Squads.FireFrom : OpensFrom(q)); if (q.Trade == Trade.Engineers) into[n - 1] = into[n - 1] with { Kind = GroupKind.Engineers }; else if (q.Trade == Trade.Armed) into[n - 1] = into[n - 1] with { Kind = GroupKind.Vehicle, Ammo = q.Truck >= 0 && _w is not null ? Math.Clamp(_w.Rides[q.Truck - FirstTruck].RocketsLeft / (float)Math.Max(1, _d.RocketTruck.Rockets), 0, 1) : 0 }; /* the Sower: its rockets */ else if (q.Trade == Trade.Plough) into[n - 1] = into[n - 1] with { Kind = GroupKind.Plough }; else if (q.Trade == Trade.GunTank) into[n - 1] = into[n - 1] with { Kind = GroupKind.Vehicle, Ammo = q.Truck >= 0 && _w is not null ? Math.Clamp(_w.Rides[q.Truck - FirstTruck].Shells / (float)Math.Max(1, _d.GunTank.Shells), 0, 1) : 0 }; /* the howitzer tank: a vehicle; its truck body's kind is howitzer_tank */ else if (q.Trade == Trade.Tank) into[n - 1] = into[n - 1] with { Kind = GroupKind.Vehicle, Ammo = OxShells(q) }; /* the Ox (BattleSim.War.Tank.cs): its truck body's kind is battle_tank */ if (q.QueueN > 0 || q.Suspended) into[n - 1] = into[n - 1] with { Queued = q.QueueN, Suspended = q.Suspended && q.HoldFire };
            into[n - 1] = into[n - 1] with { Squads = 1, Level = level, ToNext = toNext, Kits = kits, Aide = q.Aide, Asleep = asleep };
        }
        for (var k = 0; k < _batteries.Length && n < into.Length; k++)
        {
            var y = _batteries[k]; float x = 0, z = 0, nerve = 0; int men = 0, full = 0, rounds = 0; var guns = 0; for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; if (t.Missing) continue; guns++; x += t.X; z += t.Z; rounds += t.Rounds; full += t.Count; for (var m = t.First; m < t.First + t.Count; m++) if (_b[m].Able) { men++; nerve += _b[m].Nerve; } }
            if (guns == 0 && _w is not null) continue; x /= guns; z /= guns; var most = guns * (y.Mortar ? _d.Mortar.Rounds : _d.Howitzer.Rounds);
            into[n++] = new GroupInfo(Infantry + k, Side.Humans, y.Mortar ? GroupKind.Mortars : GroupKind.Howitzers, x, z, y.Firing ? y.Plan.Mid.X : x, y.Firing ? y.Plan.Mid.Y : z, men, full, Math.Clamp(rounds / (float)Math.Max(1, most), 0, 1), men == 0 ? 0 : Math.Clamp(nerve / men / _d.People.Nerve, 0, 1), y.Player, Doing(y, men, rounds));
        }
        var told = On(CheatKind.CommandBugs); foreach (var h in _houses) { if (n == into.Length) break; if (h.Spare && h.Used == 0) continue; into[n++] = new GroupInfo(Infantry + _batteries.Length + h.I, Side.Bugs, GroupKind.Household, h.X, h.Z, told ? h.GoX : h.X, told ? h.GoZ : h.Z, h.Able, h.Spare ? h.Used : h.Count, 1, 1, h.Player, told ? Doing(h) : "?"); }
        return n;
    }

    /// <summary>What a squad's men carry between them: the mean veterancy of the able ones (rounded) and how far towards the next, a bit for each kit kind, and how many lie asleep from gas.</summary>
    private (int Level, float ToNext, uint Kits, int Asleep) MenOf(Squad q) { float xp = 0, level = 0; var able = 0; uint kits = 0; var asleep = 0; AddMen(q, ref xp, ref level, ref able, ref kits, ref asleep); return MenOf(xp, level, able, kits, asleep); }

    /// <summary>Adds up a squad's men for <see cref="MenOf(Squad)"/>; a band adds up all its members'.</summary>
    private void AddMen(Squad q, ref float xp, ref float level, ref int able, ref uint kits, ref int asleep)
    {
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (b.Gone || b.Act == Act.Dead) continue; if (b.Asleep) asleep++; if (!b.Able) continue; able++; xp += b.Xp; level += b.Level;
        }
        kits |= KitsOf(q); // a bit for each kit kind its living men carry: the same kits the fitting hall counts (BattleSim.War.Kit.cs)
    }

    private (int Level, float ToNext, uint Kits, int Asleep) MenOf(float xp, float level, int able, uint kits, int asleep)
    {
        if (able == 0) return (0, 0, kits, asleep); var l = Math.Clamp((int)MathF.Round(level / able), 0, 3); var steps = _d.Veterancy.Levels; if (steps is null || l >= steps.Length) return (l, 0, kits, asleep);
        float from = l == 0 ? 0 : steps[l - 1].Xp, to = steps[l].Xp; return (l, to > from ? Math.Clamp((xp / able - from) / (to - from), 0, 1) : 0, kits, asleep);
    }

    private string Doing(Squad q, int men)
    {
        if (men == 0) return "Lost"; if (q.Able == 0) return "Running"; if (q.Fit * 2 < q.Able) return "Pinned down"; if (q.Trade == Trade.Armed && q.Truck >= 0 && _w is not null) return Driving(q); if (q.Trade == Trade.Plough && q.Truck >= 0 && _w is not null) return Ploughing(q); if (q.Trade == Trade.GunTank && _w is not null) return GunTankDoing(q); if (q.Trade == Trade.Tank && _w is not null) return OxDoing(q); if (q.Enter >= 0 && _w is not null) return "In the bunker"; if (q.Truck >= 0) return LiftOf(q) switch { Lift.Driving => "Riding", Lift.Boarding => "Getting in", _ => "Waiting for a truck" }; var shooting = _tick - q.Opened < 60;
        if (q.Forced && q.Order is Order.Reinforce or Order.Counter or Order.FallBack) return "Running (forced)"; // Build 5 (men): a double right-click
        return q.Order switch { Order.Reinforce => "Moving", Order.Counter => shooting ? "Attacking, firing" : "Attacking", Order.FallBack => "Falling back", Order.Outpost => shooting ? "On watch, firing" : "On watch", Order.Reserve => "In reserve", _ => shooting ? "Firing" : "Holding" };
    }

    private string Doing(Battery y, int men, int rounds)
    {
        if (men < 2) return "Lost"; if (!y.Firing) { if (y.Player) return rounds == 0 ? _w is null ? "No shells" : NoShells(_tubes[y.First].X, _tubes[y.First].Z) : "Ready"; for (var i = y.First; i < y.First + y.Count; i++) if (_tubes[i].Busy) return "Firing"; return rounds == 0 ? "No shells" : "Looking for a target"; }
        return y.Salvo == 0 && !y.Shot ? "Laying" : y.Smoke ? "Firing smoke" : y.Salvo <= 1 && y.Land - _tick * Dt > 0 && (y.Salvo == 0 || y.Down > _tick * Dt) ? "First salvo in the air" : "Firing";
    }
}
