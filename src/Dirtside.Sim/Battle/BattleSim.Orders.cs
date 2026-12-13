using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The player's hand. An order says where; the squad's own thinking (BattleSim.Squads.cs, Men.cs) works out how. Orders come between steps and are part of the battle and its number.
// Groups are numbered: squads, then the howitzers, then the mortars, then the households.
public sealed partial class BattleSim
{
    private ulong _told; private int _lookTurn;

    /// <summary>The person's hand (IWar's door). v0.2.1 (playable bugs): in a war played as the bugs every order goes to the bug player's hand (War/BattleSim.War.BugHand.cs).
    /// The rules' own orders never come here: they call <see cref="GiveAny"/>.</summary>
    public void Give(in Told order) { if (BugWar) { BugGive(order); return; } GiveByHand(order); }

    /// <summary>Any order, as the person's hand gave it before v0.2.1: the rules' own callers (a squad's engineer sent to dig, a vehicle reversing, Spectate) come straight here.</summary>
    private void GiveAny(in Told order)
    {
        if (order.Kind == OrderKind.Fetch) _fetchWhy = "Can't fetch"; // v0.1.3 (orders review, #15): a Get crate stopped before FetchOrder never reads as sent, nor keeps the last one's words
        if (order.Kind is OrderKind.Give or OrderKind.Share) { KitOrder(order); return; } // v0.1.2 (sergeant W5): kit handed over or shared out (War/BattleSim.War.Inventory.cs)
        if (order.Kind == OrderKind.Waypoint) { EditQueue(order); return; } // v0.1.2 (rtsui; B13 gap 17): a queued order moved or struck out (BattleSim.Hands.cs)
        if (_w is not null && order.Kind == OrderKind.Move && float.IsFinite(order.X + order.Z) && GunMoveOrder(order)) return; // v0.1.2 (artillery W2): a battery's packed guns dragged, or a vehicle sent onto a packed gun tows it (War/BattleSim.War.Tow.cs)
        if (_w is not null && VehicleOrder(order)) return; // v0.1.2 (drive W3): Reverse, a vehicle's Face, a transport's Unload, boarding a squad too big; new orders to vehicles (War/BattleSim.War.TruckOrders.cs)
        if (order.Man >= 0 && order.Group == -1 && TruckOrder(order)) return; // v0.1.1 (owed-window): one cargo truck on the player's word (War/BattleSim.War.TruckOrders.cs)
        if (order.Kind == OrderKind.Detach) { DetachOrder(order); return; } // Build 5: loose men split off (BattleSim.Detach.cs), in battles and wars alike
        if (order.Kind is OrderKind.Join or OrderKind.Part) { if (order.Group >= 0 && float.IsFinite(order.X + order.Z)) { if (_w is not null) TakeBack(order); GiveBand(order); } return; } // bands: before the war-only orders (BattleSim.Bands.cs)
        var o = order; var ofWar = o.Kind >= OrderKind.Build && o.Kind is not (OrderKind.Entrench or OrderKind.Stance or OrderKind.FireAt); /* v0.1.2 (entrench W2, B6b critic): Entrench and Stance are squad orders, past Build in the list. v0.3.5 (contract; v035-orders, C10): so is FireAt */ if (o.Kind == OrderKind.Entrench && _w is null) return; /* dug in only in a war */ if (!float.IsFinite(o.X + o.Z + o.ToX + o.ToZ) || (ofWar ? _w is null || o.Group < -1 : o.Group < 0) || Door is { } door && !door.Pass(_tick, o)) return; if (_w is not null) TakeBack(o); /* any order from outside takes its squad back from the AI commander (War/BattleSim.War.Aide.cs) */ if (_w is not null && CrateHeard(o)) return; /* v0.1.2 (crates W2): Get crate, Unload, a crate's switches; Stop or an order to a carrier alone sets a crate down (War/BattleSim.War.Crates.cs) */ var bugs = Infantry + _batteries.Length; if (!ofWar && o.Group >= bugs && (o.Group >= bugs + _houses.Length || !HivePlayed)) return;
        _told = Dice.Mix(_told ^ (ulong)_tick << 32 ^ (ulong)o.Kind << 24 ^ (ulong)(o.What & 255) << 16 ^ (ulong)(o.Group + 1)); _told = Dice.Mix(_told ^ BitConverter.SingleToUInt32Bits(o.X) ^ (ulong)BitConverter.SingleToUInt32Bits(o.Z) << 32); _told = Dice.Mix(_told ^ BitConverter.SingleToUInt32Bits(o.ToX) ^ (ulong)BitConverter.SingleToUInt32Bits(o.ToZ) << 32);
        if (o.Shape != Formation.Line || o.Then) _told = Dice.Mix(_told ^ (ulong)o.Shape << 8 ^ (o.Then ? 1UL : 0)); if (ofWar) { GiveWarBand(o); return; }
        if (o.Man >= 0 && o.Group < Infantry && GiveMan(o)) return; // v0.1.1 (A3.1): one man takes it alone and stays in his squad
        if (o.Group >= bugs) { GiveHouse(_houses[o.Group - bugs], o); return; } if (o.Group >= Infantry) { GiveGuns(_batteries[o.Group - Infantry], o); return; }
        var q = _squads[o.Group]; if (_steerI >= 0 && _steerMode == SteerMode.Man && (o.Group == _steerGroup || q.Band >= 0 && q.Band == _squads[_steerGroup].Band)) _steerStay = true; // the driven man's squad sent away (steer-look): it stops following him
        if (q.Band >= 0) { if (o.Kind == OrderKind.Post) PostBand(q.Band, o); else GiveToBand(_squads[q.Band], o); return; } // a band: every member takes it (BattleSim.Bands.cs)
        GiveSquad(q, o);
    }

    /// <summary>v0.1.2 (sergeant W5): Give (Group: the man's body Id; What: the item; Man: the other side, KitPlace; X: how many, less than 0 taken) and Share (Group: the squad;
    /// What: the item). Only in a war; through the door and into the battle's number like every order.</summary>
    private void KitOrder(in Told o)
    {
        if (_w is null || !float.IsFinite(o.X + o.Z) || Door is { } door && !door.Pass(_tick, o)) return;
        _told = Dice.Mix(_told ^ (ulong)_tick << 32 ^ (ulong)o.Kind << 24 ^ (ulong)(o.What & 255) << 16 ^ (ulong)(uint)o.Group); _told = Dice.Mix(_told ^ (ulong)(uint)o.Man ^ (ulong)BitConverter.SingleToUInt32Bits(o.X) << 32);
        if (o.Kind == OrderKind.Give) GiveKit(o); else ShareKit(o);
    }

    /// <summary>One squad's order, after <see cref="Give"/> has asked the door and mixed it into the battle's number.</summary>
    private void GiveSquad(Squad q, in Told o)
    {
        if (Standing(q) == 0) return; if (o.Kind == OrderKind.FireAt) { if (_w is not null) FireHereOrder(q, o); return; } IntoOver(q, o); /* v0310-fix-lift */ if (_w is not null) SquadTold(q, o); OrderedBy(q, o); /* v0.3.9 (v039-think) */ if (_w is not null && _byHand) { ChainTold(q, o); IntentTold(q, o); LiftTold(q, o); /* v0310-lift */ TeamTold(q, o); /* v0310-medics-lifter */ } /* v0.3.9 (contract): a person's own order */ /* v0.3.5 (contract; v035-orders, C10): Fire here; any other order may end it (BattleSim.V035.cs) */ if (o.Kind is not (OrderKind.Post or OrderKind.Stance)) Rejoin(q, o.Kind == OrderKind.HoldFire); /* v0.1.1 (A3.1): an order to the whole squad brings its men told alone back into it */ if (_w is not null && q.Trade is Trade.Engineers or Trade.Plough && o.Kind is not (OrderKind.HoldFire or OrderKind.Post or OrderKind.Stance) && !Queued(q, o)) { q.Hand = o.Kind is OrderKind.Hold or OrderKind.Stop or OrderKind.Entrench ? 2 : 1; q.Site = -1; } /* build: Engineers sent by hand are the player's until they have stood a while; told to hold, until told otherwise */ var edge = _g.Half - 6; float x = Math.Clamp(o.X, -edge, edge), z = Math.Clamp(o.Z, -edge, edge);
        if (o.What == 1 && o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol && o.Shape != Formation.Ring) { x = Math.Clamp((o.X + o.ToX) / 2, -edge, edge); z = Math.Clamp((o.Z + o.ToZ) / 2, -edge, edge); } // a drawn line: they go to its middle
        if (q.Trade == Trade.Armed && SowerOrder(q, o)) return; // Build 5: the Sower: a fire mission, Cease (BattleSim.War.Armed.cs)
        if (q.Trade == Trade.GunTank && GunTankOrder(q, o)) return; // a howitzer tank: G puts its shells on a spot (BattleSim.War.GunTank.cs)
        if (q.Trade == Trade.Thatch && ThatchOrder(q, o)) return; // v0.3.4 (v034-thatch): the Thatch fires only at flyers (War/BattleSim.War.Thatch.cs)
        if (q.Trade == Trade.Tank && OxOrder(q, o)) return; // v0.1.2 (armour W4): the Ox: an attack on a bug, fire at a spot (BattleSim.War.Tank.cs)
        if (GiveHands(q, o, x, z)) return; // Move, Attack, Hold, Back, Stop, Face, Post, Patrol, Follow, the queue: BattleSim.Hands.cs
        switch (o.Kind)
        {
            case OrderKind.HoldFire: q.HoldFire = o.What != 0; if (!q.HoldFire) q.Suspended = false; break; // v0.1.2 (the owner): it lasts through every move until switched off
            case OrderKind.Stance: SetStance(q, o.What); break; // v0.1.2 (entrench W2): stand, crouch, lie down (BattleSim.Hooks.Entrench.cs)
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
                var reach = MathF.Min(c.Cover, MathF.Max(0, c.FormLeash) * c.Space); // v0.1.4 (orders, note 1): never further from his place than formLeash of the gap to the next man
                var a = k * 0.785398f; var t = k == 0 ? p : p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (k <= 8 ? reach * 0.5f : reach); t = Vector2.Clamp(t, new Vector2(-edge), new Vector2(edge)); if (_g.Stuck(t.X, t.Y) || _g.Lip(t.X, t.Y)) continue; // v0.1.1 item 18: never on a trench's lip
                var score = Score(t.X, t.Y, face) - 0.14f * Vector2.Distance(t, p); // the one cover score (BattleSim.Score.cs): lip of ground, walls and buildings, a dug trench
                for (var o = 0; o < i; o++) if (Vector2.DistanceSquared(new Vector2(q.PostX[o], q.PostZ[o]), t) < 1.7f) score -= 1.5f; for (var o = 0; o < _takenN; o++) if (Vector2.DistanceSquared(_taken[o], t) < 1.7f) score -= 1.5f; if (score > bs) { bs = score; best = t; }
            }
            var node = _g.NodeOn(best.X, best.Y); q.PostNode[i] = node == Footing.Nowhere ? -1 : node; if (node != Footing.Nowhere) best = _g.Node[node]; q.PostX[i] = best.X; q.PostZ[i] = best.Y;
        }
        var men = Standing(q); SetFrame(q, Formation.Line, new Vector2(x, z), -side, face, Math.Max(0, men - 1) * c.Space, men, 0); // v0.1.2 (B6b critic): a clicked Line or Auto, Hold and Fall back: Entrench digs this row
        return face;
    }

    private bool[]? OwnEyes(Squad q) => q.Away && q.OwnAt >= 0 ? q.Own : null;

    /// <summary>One squad away from the line looks about: which squares it sees from where it is. Runs while nobody moves.</summary>
    private void LookAbout()
    {
        for (var n = 0; n < Infantry; n++)
        {
            _lookTurn = (_lookTurn + 1) % Infantry; var q = _squads[_lookTurn]; if (!q.Away || q.Able == 0 || q.Own is null) continue; var y = _g.Walk(q.X, q.Z) + (_b[q.Leader].InTrench ? TrenchEye : 1.4f);
            for (var c = 0; c < q.Own.Length; c++) { var m = _g.CellMiddle(c); float dx = m.X - q.X, dz = m.Y - q.Z; q.Own[c] = dx * dx + dz * dz < 150 * 150 && _g.Clear(q.X, y, q.Z, m.X, _g.Walk(m.X, m.Y) + 0.9f, m.Y, 2.5f); }
            q.OwnAt = _tick; return;
        }
    }

    /// <summary>Whether any squad sees a place now. v0.1.2 (defences W3, B10 2): at night only within the night's reach of the squad, or where light falls; a shining spotlight's pool is an
    /// eye of its own (its crew sees what it lights), so it is watched with nobody near: spotlights spot for the guns.</summary>
    private bool Watched(float x, float z)
    {
        if (_w is not null && _poolN > 0 && InPool(x, z)) return true; var mask = _g.Seen(x, z); var sight = _d.Kinds[Rifleman].Sight; for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Able == 0) continue; float dx = q.X - x, dz = q.Z - z, d2 = dx * dx + dz * dz; if (d2 > 14 * 14 && (!(OwnEyes(q) is { } own ? own[_g.CellAt(x, z)] : (mask & EyeBit(q)) != 0) || !NightSees(MathF.Sqrt(d2), sight, x, z))) continue; if (_cloudN == 0 || !Smoked(q.X, q.Z, x, z)) return true;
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
            var q = _squads[k]; if (q.Spare && q.Used == 0 || q.Band >= 0 && q.Band != k) continue; if (q.Band == k) { into[n++] = BandInfo(q); into[n - 1] = into[n - 1] with { Idle = IdleOf(into[n - 1]), Status = StatusOf(q) /* v0.3.9 (contract two) */ }; /* v0.3.6 (contract) */ continue; } var men = Standing(q); var going = men > 0 && q.Order is Order.Reinforce or Order.Counter or Order.FallBack; float tx = q.X, tz = q.Z; if (going) { tx = q.PostX[0]; tz = q.PostZ[0]; if (q.Player && q.Anchor < 0) { tx = q.GoX; tz = q.GoZ; } }
            var (level, toNext, kits, asleep) = MenOf(q);
            into[n++] = new GroupInfo(k, Side.Humans, GroupKind.Squad, q.X, q.Z, tx, tz, men, q.Spare ? q.Used : q.Count, men == 0 ? 0 : Math.Clamp(q.Ammo, 0, 1), men == 0 ? 0 : Math.Clamp(q.Nerve / _d.People.Nerve, 0, 1), q.Player && q.Aide == 0, Doing(q, men), _w is null ? 0 : Seasoned(q), _w is not null && Officered(q), q.HoldFire, _w is null ? _d.Squads.FireFrom : OpensFrom(q)); if (q.Trade == Trade.Engineers) into[n - 1] = into[n - 1] with { Kind = GroupKind.Engineers }; else if (q.Trade == Trade.Medics) into[n - 1] = into[n - 1] with { Kind = GroupKind.Medics }; /* v0.3.9 (contract two) */ else if (q.Trade == Trade.Armed) into[n - 1] = into[n - 1] with { Kind = GroupKind.Vehicle, Ammo = q.Truck >= 0 && _w is not null ? Math.Clamp(_w.Rides[q.Truck - FirstTruck].RocketsLeft / (float)Math.Max(1, _d.RocketTruck.Rockets), 0, 1) : 0 }; /* the Sower: its rockets */ else if (q.Trade == Trade.Plough) into[n - 1] = into[n - 1] with { Kind = GroupKind.Plough }; else if (q.Trade == Trade.GunTank) into[n - 1] = into[n - 1] with { Kind = GroupKind.Vehicle, Ammo = q.Truck >= 0 && _w is not null ? Math.Clamp(_w.Rides[q.Truck - FirstTruck].Shells / (float)Math.Max(1, _d.GunTank.Shells), 0, 1) : 0 }; /* the howitzer tank: a vehicle; its truck body's kind is howitzer_tank */ else if (q.Trade == Trade.Tank) into[n - 1] = into[n - 1] with { Kind = GroupKind.Vehicle, Ammo = OxShells(q) }; else if (q.Trade == Trade.Thatch) into[n - 1] = into[n - 1] with { Kind = GroupKind.Vehicle, Ammo = ThatchRounds(q) }; /* v0.3.4 (v034-thatch): the Thatch, its rounds */ /* the Ox (BattleSim.War.Tank.cs): its truck body's kind is battle_tank */ if (q.QueueN > 0 || FiresBack(q)) into[n - 1] = into[n - 1] with { Queued = q.QueueN, Suspended = FiresBack(q) /* v0.3.9 (v039-orders) */ };
            float fireX = float.NaN, fireZ = float.NaN; if (_w is not null) FireHereAt(q, ref fireX, ref fireZ); // v0.3.5 (contract; v035-orders, C10): where it fires here now (BattleSim.V035.cs)
            into[n - 1] = into[n - 1] with { Squads = 1, Level = level, ToNext = toNext, Kits = kits, Aide = q.Aide, Asleep = asleep, Team = q.Trade is Trade.Engineers or Trade.Medics ? q.Team : 0, Stance = q.Stance, HoldFire = q.HoldFire, Carrying = CarriesCrate(k), FireX = fireX, FireZ = fireZ, Craft = CraftOf(q) /* v0.3.10 (contract) */ }; into[n - 1] = into[n - 1] with { Idle = IdleOf(into[n - 1]), Status = StatusOf(q) /* v0.3.9 (contract two) */ }; /* v0.3.6 (contract): today's idle test, once (BattleSim.V036.cs) */ // v0.1.2 (crates W2): Unload is lit
        }
        for (var k = 0; k < _batteries.Length && n < into.Length; k++)
        {
            var y = _batteries[k]; float x = 0, z = 0, nerve = 0; int men = 0, full = 0, rounds = 0; var guns = 0; for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; if (t.Missing) continue; guns++; x += t.X; z += t.Z; rounds += t.Rounds; full += t.Count; for (var m = t.First; m < t.First + t.Count; m++) if (_b[m].Able) { men++; nerve += _b[m].Nerve; } }
            if (guns == 0 && _w is not null) continue; x /= guns; z /= guns; var most = guns * (y.Mortar ? _d.Mortar.Rounds : _d.Howitzer.Rounds);
            into[n++] = new GroupInfo(Infantry + k, Side.Humans, y.Mortar ? GroupKind.Mortars : GroupKind.Howitzers, x, z, y.Firing ? y.Plan.Mid.X : x, y.Firing ? y.Plan.Mid.Y : z, men, full, Math.Clamp(rounds / (float)Math.Max(1, most), 0, 1), men == 0 ? 0 : Math.Clamp(nerve / men / _d.People.Nerve, 0, 1), y.Player, Doing(y, men, rounds)) { Packed = _w is null ? 0 : PackedOf(y) }; // v0.1.2 (artillery W2)
        }
        var told = _online is null ? HivePlayed : BugEyes; /* v0.3: online, the nests' goals only to the bugs' own eyes */ foreach (var h in _houses) { if (n == into.Length) break; if (h.Spare && h.Used == 0) continue; into[n++] = new GroupInfo(Infantry + _batteries.Length + h.I, Side.Bugs, GroupKind.Household, h.X, h.Z, told ? h.GoX : h.X, told ? h.GoZ : h.Z, h.Able, h.Spare ? h.Used : h.Count, 1, 1, h.Player, told ? Doing(h) : "?", Flight: FlightHouse(h), Idle: told && _w is not null && HouseIdleOf(h)); /* v0.3.3 (contract; v033-bomber). v0.3.6 (contract): Idle (v036-bughand, D23), only where told */ }
        return FarAsking ? OwnGroupsOnly(into, n) : n; // v0.3: the far side's panel lists hold only its own groups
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
        if (men == 0) return "Lost"; if (q.InCraft != 0) return "Aboard Lifter Mach 1"; /* v0.3.10 (v0310-craft; its words v0310-hand, plan 5.7) */ if (_w is not null) { string? firing = null; FireHereWord(q, ref firing); if (firing is not null) return firing; } /* v0.3.5 (contract; v035-orders, C10): "Firing here" (BattleSim.V035.cs) */ if (_w is not null) { string? word = null; ChainWord(q, ref word); if (word is null) IntentWord(q, ref word); if (word is not null) return word; } /* v0.3.9 (contract; BattleSim.V039.cs) */ if (_w is not null && q.Truck >= 0 && ArmourSays(q.Truck) is { } broke) return broke; /* v0.1.2 (armour W4): On fire, Tracks broken, No driver... */ if (_w is not null && q.Truck >= 0 && DriveSays(q.Truck) is { } driving) return driving; /* v0.1.2 (drive W3): Reversing, Waiting, Can't get there... */ if (q.Able == 0) return "Running"; if (q.Fit * 2 < q.Able) return PinnedDrill(q) ?? "Pinned down"; /* v0.3.2 (v032-field review): the pinned rule's own drill shows while they are down (War/BattleSim.War.Drill.cs) */ if (_tick - q.StruckAt <= 2 * ISimView.TicksPerSecond) return "Hand to hand"; /* v0.3.2 (playtest, item 7): its men were struck by a bug in the last two seconds */ if (q.Trade == Trade.Armed && q.Truck >= 0 && _w is not null) return Driving(q); if (q.Trade == Trade.Plough && q.Truck >= 0 && _w is not null) return Ploughing(q); if (q.Trade == Trade.GunTank && _w is not null) return GunTankDoing(q); if (q.Trade == Trade.Tank && _w is not null) return OxDoing(q); if (q.Trade == Trade.Thatch && _w is not null) return ThatchDoing(q); /* v0.3.4 (v034-thatch) */ if (q.Enter >= 0 && _w is not null) return RoomsDoing(q) ?? "In the bunker"; /* v0.1.2 (rooms W4): Clearing 3 of 12, Holding the windows */ if (q.Truck >= 0) return LiftOf(q) switch { Lift.Driving => "Riding", Lift.Boarding => "Getting in", _ => "Waiting for a transport" }; var shooting = _tick - q.Opened < 60;
        if (q.Forced && q.Order is Order.Reinforce or Order.Counter or Order.FallBack) return "Running (forced)"; // Build 5 (men): a double right-click
        if (DrillWord(q, shooting) is { } drill) return drill; // v0.3.2 (v032-field, G14): the drill the sergeant runs (War/BattleSim.War.Drill.cs)
        if (_w is not null && q.Order == Order.Hold && HasFox(q.I)) return shooting ? "Firing" : "Digging in"; // v0.1.2 (entrench W2)
        return q.Order switch { Order.Reinforce => "Moving", Order.Counter => shooting ? "Attacking, firing" : "Attacking", Order.FallBack => "Falling back", Order.Outpost => shooting ? "On watch, firing" : "On watch", Order.Reserve => "In reserve", _ => shooting ? "Firing" : "Holding" };
    }

    private string Doing(Battery y, int men, int rounds)
    {
        if (men < 2) return "Lost"; if (_w is not null && GunMoveDoing(y, rounds) is { } moving) return moving; if (y.Player && HoldWords(y) is { } held) return held; /* v0.3.2 (v032-guns, G04): Holding a line, Walking fire, Ours inside (War/BattleSim.War.Guns032.cs) */ /* v0.1.2 (artillery W2): packing up, dragged, towed, setting up, short of crew (War/BattleSim.War.Tow.cs) */ if (!y.Firing) { if (y.Player) return rounds == 0 ? _w is null ? "No shells" : NoShells(_tubes[y.First].X, _tubes[y.First].Z) : "Ready"; for (var i = y.First; i < y.First + y.Count; i++) if (_tubes[i].Busy) return "Firing"; return rounds == 0 ? "No shells" : "Looking for a target"; }
        return y.Salvo == 0 && !y.Shot ? "Laying" : y.Smoke ? "Firing smoke" : y.Salvo <= 1 && y.Land - _tick * Dt > 0 && (y.Salvo == 0 || y.Down > _tick * Dt) ? "Salvo in the air" : "Firing";
    }

    // ---- v0.1.1 (A3.1, the owner): one man told alone. A click on one man selects him alone, and an order then goes to him alone: he is not split off, he stays a member of his
    // squad (counted on its card) and does what he was told until the next order given to his whole squad brings him back into its order. Riflemen and Engineers only.

    /// <summary>One man's own order. Go: 0 none (he follows his squad), 1 runs there, 2 goes there fighting, 3 holds there. Quiet: 0 as his squad, 1 holds fire, 2 fires at will.
    /// Yaw: the way he looks there (NaN: as his squad). Id: whose it is (a slot raised anew for another man is nobody's). Patrol: he walks between From and X, Z, fighting, until told
    /// otherwise. Follow: 1 + the squad he keeps up with (0: none).</summary>
    private struct Alone { public int Id, Node, Follow; public byte Go, Quiet; public bool Patrol; public float X, Z, Yaw, FromX, FromZ; /* v0.1.2 (entrench W2): told to dig a foxhole; its Number + 1 (0: not laid yet) and place */ public bool Dig; public int Fox, FoxSlot; }
    /// <summary>Each man's own order, by body slot; grown to the bodies at the first one-man order (between steps).</summary>
    private Alone[] _alone = [];

    /// <summary>This man (slot) was told alone and is not back in his squad's order.</summary>
    private bool IsAlone(int i) => (uint)i < (uint)_alone.Length && _alone[i].Go != 0 && _alone[i].Id == _b[i].Id;
    /// <summary>His own hold fire: 0 as his squad, 1 holds, 2 fires at will.</summary>
    private byte QuietOf(int i) => (uint)i < (uint)_alone.Length && _alone[i].Id == _b[i].Id ? _alone[i].Quiet : (byte)0;
    /// <summary>The way he looks while he holds: his own if told alone, else his squad's post.</summary>
    private float PostYawOf(int i, Squad q, int slot) => IsAlone(i) && !float.IsNaN(_alone[i].Yaw) ? _alone[i].Yaw : q.PostYaw[slot];

    public bool ManHoldsFire(int body)
    {
        var i = SlotOf(body); if (i < 0 || _b[i].Side != Side.Humans || _b[i].Group >= Infantry) return false; var quiet = QuietOf(i); return quiet == 1 || quiet == 0 && _squads[_b[i].Group].HoldFire;
    }

    /// <summary>An order with <see cref="Told.Man"/>: that man alone takes it. False: a kind he can't take alone, or a group that isn't riflemen or Engineers: the whole group takes it.</summary>
    private bool GiveMan(in Told o)
    {
        var i = SlotOf(o.Man); if (i < 0) return true; ref var b = ref _b[i]; if (b.Side != Side.Humans || b.Group >= Infantry) return true; var q = _squads[b.Group];
        if (q.I != o.Group && !(q.Band >= 0 && q.Band == o.Group)) return true; // not a man of that group: nothing
        if (q.Trade is not (Trade.Soldiers or Trade.Engineers or Trade.Medics) || o.Kind is not (OrderKind.Move or OrderKind.Attack or OrderKind.Patrol or OrderKind.Follow or OrderKind.Hold or OrderKind.Stop or OrderKind.Back or OrderKind.Face or OrderKind.HoldFire or OrderKind.Entrench)) return false; // v0.1.2: Entrench too (his foxhole)
        if (!b.Able || b.Broken || b.Within >= 0 || b.Riding) return true; // the fallen and the running take no order; in a bunker or on a truck he stays with his squad
        KitStop(i); // v0.1.2 (sergeant W5): what he was handing over is over
        if (_alone.Length < _b.Length) Array.Resize(ref _alone, _b.Length); ref var a = ref _alone[i]; if (a.Id != b.Id) a = new Alone { Id = b.Id, Node = -1, Yaw = float.NaN };
        var edge = _g.Half - 6; float x = Math.Clamp(o.X, -edge, edge), z = Math.Clamp(o.Z, -edge, edge); if (o.Kind is not (OrderKind.HoldFire or OrderKind.Face)) { a.Patrol = false; a.Follow = 0; a.Dig = false; }
        switch (o.Kind)
        {
            case OrderKind.HoldFire: a.Quiet = (byte)(o.What != 0 ? 1 : 2); return true;
            case OrderKind.Face: { float dx = o.X - b.X, dz = o.Z - b.Z; if (dx * dx + dz * dz < 0.25f) return true; a.Yaw = MathF.Atan2(dx, dz); if (a.Go == 0) { if (ToFly(i, q)) q.PostYaw[b.Slot] = a.Yaw; /* v0310-fix-lift: he turns and is fetched with the rest, as his squad is when it is told so */ else Here(ref a, b); } return true; }
            case OrderKind.Hold or OrderKind.Stop: Here(ref a, b); x = b.X; z = b.Z; break;
            case OrderKind.Entrench: Here(ref a, b); a.Dig = true; a.Fox = 0; x = b.X; z = b.Z; break; // v0.1.2 (board q23): a lone man digs a foxhole where he stands (BattleSim.War.DigInLone.cs)
            case OrderKind.Back: { var to = Behind(q); x = to.X; z = to.Y; Toward(ref a, x, z, 1); break; }
            case OrderKind.Follow: { if ((uint)o.What >= (uint)Infantry || Standing(_squads[o.What]) == 0) return true; var f = _squads[o.What]; x = f.X; z = f.Z; Toward(ref a, x, z, 1); a.Follow = o.What + 1; break; } // he keeps up with them (AloneTask)
            default:
                if (o.What == 1) { x = Math.Clamp((o.X + o.ToX) / 2, -edge, edge); z = Math.Clamp((o.Z + o.ToZ) / 2, -edge, edge); } // a drawn line: its middle (the hands lay single men out along it themselves)
                Toward(ref a, x, z, (byte)(o.Kind == OrderKind.Move ? 1 : 2)); a.Yaw = float.NaN; if (o.Kind == OrderKind.Patrol) { a.Patrol = true; a.FromX = b.X; a.FromZ = b.Z; } break; // patrol: back and forth (AloneTask)
        }
        if (q.Fetcher == i) q.Fetcher = -1; // a runner told elsewhere is no longer the runner (his run is given up: BattleSim.War.Haul.cs)
        Log(b.Id, false, Side.Humans, o.Kind is OrderKind.Hold or OrderKind.Stop or OrderKind.Entrench ? Choice.Hold : o.Kind == OrderKind.Back ? Choice.FallBack : Choice.Reinforce, Why.Ordered, x, z, -1); return true;
    }

    private static void Here(ref Alone a, in Body b) { a.Go = 3; a.X = b.X; a.Z = b.Z; a.Node = b.InTrench ? b.Node : -1; }
    private void Toward(ref Alone a, float x, float z, byte go) { var n = _g.NodeOn(x, z); a.Node = n == Footing.Nowhere ? -1 : n; if (a.Node >= 0) { x = _g.Node[n].X; z = _g.Node[n].Y; } a.X = x; a.Z = z; a.Go = go; }

    /// <summary>v0310-fix-lift: set while an older order than theirs is carried out for a whole squad (SendsSquad): who was told something alone meanwhile goes on with that, and gets no place in the building it goes into.</summary>
    [Save.Made("set and cleared within one order")] private bool _aloneStay;
    /// <summary>An order to the whole squad: its men told alone are back in its order (hold fire alone: only their own hold fire goes).</summary>
    private void Rejoin(Squad q, bool fireOnly)
    {
        if (_alone.Length == 0) return; for (var i = q.First; i < q.First + q.Count && i < _alone.Length; i++) { ref var a = ref _alone[i]; if (a.Id != _b[i].Id || _aloneStay && a.Go != 0) continue; if (fireOnly) a.Quiet = 0; else a = default; }
    }

    /// <summary>The squad's thinking for a man told alone: his own place and pace instead of the squad's post. Once there he holds. False: he follows his squad (or carries a man).</summary>
    private bool AloneTask(int i, ref Body b, ref Task t, Squad q)
    {
        if (!IsAlone(i) || b.Carries >= 0 && t.Duty == Duty.Help) return false; ref var a = ref _alone[i];
        if (a.Follow > 0) { var f = _squads[a.Follow - 1]; if (Standing(f) == 0) { a.Follow = 0; Here(ref a, b); } else { float fx = f.X - b.X, fz = f.Z - b.Z; if (fx * fx + fz * fz > 36) { a.X = f.X; a.Z = f.Z; a.Node = -1; a.Go = 1; } else if (a.Go != 3) Here(ref a, b); } } // following: he keeps within 6 m of them
        else if (a.Go is 1 or 2) { float dx = a.X - b.X, dz = a.Z - b.Z; if (a.Node >= 0 ? b.InTrench && b.Node == a.Node : dx * dx + dz * dz < 2.25f) { if (a.Patrol) { float bx = a.FromX, bz = a.FromZ; a.FromX = a.X; a.FromZ = a.Z; Toward(ref a, bx, bz, 2); } else a.Go = 3; } } // a patrol turns at each end
        if (LoneDig(i, ref t)) { if (i == q.Fetcher) q.Fetcher = -1; return true; } /* v0.1.2: digging his foxhole */ t.X = a.X; t.Z = a.Z; t.Node = a.Node; t.Other = -1; t.Why = Why.Ordered; t.Way = 0; t.Duty = a.Go switch { 1 => Duty.Fast, 2 => Duty.Go, _ => Duty.Hold }; if (i == q.Fetcher) q.Fetcher = -1; return true;
    }
}
