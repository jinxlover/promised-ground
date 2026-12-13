using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Cheats, and the player's hand on the bugs. The switches are asked where the rules act (Fight, Fires, Houses); what can be done all at once is done here.
// New bodies go into places kept free from the beginning (BattleSetup.SpareMen, SpareBugs), so nothing else has to know that a battle can grow.
public sealed partial class BattleSim : ICheatable
{
    private uint _on; private const int MostTodo = 256; private readonly List<Cheat> _todo = new(MostTodo); private BattleEnd _called; private int _houseUsed, _squadLast = -1, _houseLast = -1;
    private static readonly (string Name, string Kind, Side Side)[] Puts =
    [
        ("Blade bugs", "bug_hurrier", Side.Bugs), ("Shield bugs", "bug_shoveller", Side.Bugs), ("Tunnel bugs", "bug_bier", Side.Bugs), ("Psybugs", "bug_beadle", Side.Bugs), ("Glue bugs", "bug_censer", Side.Bugs), ("Basket bugs", "bug_porter", Side.Bugs), ("Bugs, mixed", "", Side.Bugs),
        ("Riflemen", "soldier_rifle", Side.Humans), ("Machine gunners", "soldier_gunner", Side.Humans), ("Rocket soldiers", "soldier_rifle", Side.Humans), ("Medics", "soldier_rifle", Side.Humans), ("Soldiers, mixed", "", Side.Humans),
        ("Flame bugs", "bug_taper", Side.Bugs), // last, so the numbers above (and saved recordings) keep their meaning
        ("Flame bugs, crude-fed", "bug_taper", Side.Bugs), // the hotter fire (shell "crude"), so the owner can compare the two from F12
        ("Biters", "bug_biter", Side.Bugs), // v0.1.2 (defences W3, B10 6): the wire-cutters
        ("Flamers", "soldier_flame", Side.Humans), ("Marksmen", "soldier_marksman", Side.Humans), ("Short guns", "soldier_shortgun", Side.Humans), // v0.1.5 (fp): the kit soldiers, so each can be put and looked at; none stand at the start of a war
        ("Medbugs", "bug_chrism", Side.Bugs), // v0.3.1 (v031-medbug): the bugs' Chrism
        ("Pit bugs", "bug_lych", Side.Bugs), ("Hill bugs", "bug_verger", Side.Bugs), ("Bomber bugs", "bug_mourner", Side.Bugs), // v0.3.3 (contract): v033-pit, v033-hill, v033-bomber
        ("Rocket bugs", "bug_snuffer", Side.Bugs), // v0.3.10 (contract; v0310-rocket-bug)
    ];
    private static readonly Role[] PutRoles = [Role.Swarm, Role.Shield, Role.Bier, Role.Beadle, Role.Censer, Role.Porter, Role.Swarm, Role.Rifleman, Role.Gunner, Role.Launcher, Role.Medic, Role.Rifleman, Role.Taper, Role.Taper, Role.Biter, Role.Flamer, Role.Marksman, Role.Shortgun, Role.Chrism, Role.Lych, Role.Verger, Role.Mourner, Role.Snuffer]; private const int CrudeFed = 13; private const int MixedBugs = 6, MixedMen = 11;

    /// <summary>Asked before anything from outside is let in.</summary>
    public IDoor? Door { get => _door; set => _door = _stage is { } st ? Behind(st, value) : value; }
    [Save.Made("belongs to the window")] private IDoor? _door;
    /// <summary>v0.1.5 (spectate): in a spectate battle every door stands behind the script's own (BattleSim.War.Spectate.cs).</summary>
    private static IDoor Behind(SpectateStage st, IDoor? door) { if (!ReferenceEquals(door, st)) st.Inner = door; return st; }
    public IReadOnlyList<(string Name, string Kind, Side Side)> Puttable => Puts;
    public bool On(CheatKind switched) => switched < CheatKind.AllOff && (_on & 1u << (int)switched) != 0;

    public string Do(in Cheat cheat)
    {
        var c = cheat; if (_online is not null) return "Not in an online war"; /* v0.3: refused at the door */ if (!float.IsFinite(c.X + c.Z + c.Size)) return "Nowhere"; if (Door is { } d && !d.Pass(_tick, c)) return "Not now: a recording is playing";
        _told = Dice.Mix(_told ^ 0xC4EA7UL << 40 ^ (ulong)_tick << 8 ^ (ulong)c.Kind); _told = Dice.Mix(_told ^ (ulong)(uint)c.What << 32 ^ (uint)c.Many); _told = Dice.Mix(_told ^ BitConverter.SingleToUInt32Bits(c.X) ^ (ulong)BitConverter.SingleToUInt32Bits(c.Z) << 32); _told = Dice.Mix(_told ^ BitConverter.SingleToUInt32Bits(c.Size));
        if (c.Kind < CheatKind.AllOff) { var bit = 1u << (int)c.Kind; if (c.What != 0) _on |= bit; else { _on &= ~bit; if (c.Kind == CheatKind.CommandBugs) LetGo(); } return c.What != 0 ? "On" : "Off"; }
        var edge = _g.Half - 4; c = c with { X = Math.Clamp(c.X, -edge, edge), Z = Math.Clamp(c.Z, -edge, edge), Size = MathF.Max(0, c.Size) };
        switch (c.Kind)
        {
            case CheatKind.AllOff: _on = 0; LetGo(); return "All cheats are off";
            case CheatKind.Put: return (uint)c.What >= Puts.Length ? "Nobody is called that" : PutIn(c.What, Math.Clamp(c.Many, 1, 1000), c.X, c.Z);
            case CheatKind.Burst or CheatKind.Kill or CheatKind.Hurt: // these make things happen that the picture must hear of, so they wait for the step
            {
                if (_todo.Count >= MostTodo) return "Too many at once: let the battle go on a little"; var n = c.Kind == CheatKind.Burst ? 0 : Around(c.X, c.Z, c.Size); _todo.Add(c); return c.Kind switch { CheatKind.Burst => "Boom", CheatKind.Kill => $"{n} killed", _ => $"{n} hurt" };
            }
            case CheatKind.Heal: return $"{HealAll(c.X, c.Z, c.Size)} healed";
            case CheatKind.Bring: return BringTo(c.What, c.X, c.Z);
            case CheatKind.ClearDead: { var n = 0; foreach (ref var b in _b.AsSpan()) { if (b.Gone || b.Act != Act.Dead) continue; if (b.Carrier >= 0) { _b[b.Carrier].Carries = -1; _b[b.Carrier].Load = 0; b.Carrier = -1; } b.Gone = true; n++; } return $"{n} dead taken away"; }
            case CheatKind.Teach: return Teach(c.What);
            case CheatKind.AgeUp or CheatKind.HiveGrows: { var said = ""; AgesCheat(c.Kind, ref said); return said.Length > 0 ? said : "Not built yet"; } // v0.3.3 (contract; v033-ages, BattleSim.V033.cs)
            case CheatKind.Airfield: return AirfieldCheat(c.X, c.Z); // v0.3.10 (v0310-hand)
            case CheatKind.Win: _called = BattleEnd.SaidWon; return "Won"; case CheatKind.Lose: _called = BattleEnd.SaidLost; return "Lost"; // v0.1.2 (app): a cheat end has its own value, never the real war-won one
        }
        return "Nothing like that";
    }

    private int Around(float x, float z, float r) { var n = 0; foreach (ref var b in _b.AsSpan()) if (b.Alive && !b.Gone && Within(b, x, z, r)) n++; return n; }
    private static bool Within(in Body b, float x, float z, float r) { float dx = b.X - x, dz = b.Z - z; return dx * dx + dz * dz <= r * r; }

    // ---- In the step

    /// <summary>At the start of a step: what was asked for since the last one.</summary>
    private void Obey()
    {
        foreach (var c in _todo)
        {
            if (c.Kind == CheatKind.Burst) { Launch(Howitzer, c.X, c.Z, 0, 0, MathF.Max(0.05f, c.Size)); continue; }
            for (var i = 0; i < _b.Length; i++)
            {
                ref var b = ref _b[i]; if (!b.Alive || b.Gone || !Within(b, c.X, c.Z, c.Size)) continue; var up = new Vector3(0, 3, 0); if (c.Kind == CheatKind.Kill) { Kill(i, up, 0.1f, 0.2f); continue; }
                _h.Add(new Happening(HappeningKind.Hit, 0.2f, b.Id, -1, (ushort)(b.Side == Side.Humans ? 255 : 7), b.X, b.Z, 1, up, 0.5f)); if (b.Side == Side.Humans) { HurtPerson(i, b.Full * 0.6f, up, 0, 0.2f, 1, 0, LossCause.Other); continue; } b.Hurt = 1; b.Hp -= b.Full * 0.5f; if (b.Hp <= 0 && !Spared(ref b)) Kill(i, up, 0, 0.2f);
            }
        }
        _todo.Clear();
    }

    /// <summary>At the start of a step: those who want for nothing get what they used in the last one.</summary>
    private void Grant()
    {
        bool ammo = On(CheatKind.EndlessAmmo), load = On(CheatKind.NoReload), calm = On(CheatKind.NoPanic), firm = On(CheatKind.NoStun), guns = On(CheatKind.ArtilleryNow);
        if (ammo || load || calm || firm) foreach (ref var b in _b.AsSpan())
        {
            if (b.Gone || b.Act == Act.Dead || b.Side != Side.Humans) continue; var w = WeaponOf(b);
            if (ammo) { b.Mags = Math.Max(b.Mags, w.Magazines); if (b.Role != Role.Crew) b.Grenades = Math.Max(b.Grenades, _d.Grenade.Each); if (b.Role == Role.Launcher) b.Mounds = Math.Max(b.Mounds, _d.Launcher.Magazines); }
            if (load && !b.Down) { b.Rounds = w.Magazine; b.Reload = 0; if (b.Role == Role.Launcher) b.Wait = MathF.Min(b.Wait, 0.6f); } if (calm) { b.Nerve = MathF.Max(b.Nerve, _d.People.Nerve); b.Broken = false; } if (firm) b.Press = 0;
        }
        if (calm || firm) foreach (var h in _houses) { h.Shock = 0; if (calm) { h.AbleThen = h.Fighters; h.Start = Math.Min(h.Start, h.Fighters); } }
        if (ammo && _w is null) _dump = Math.Max(_dump, _d.Squads.DumpLoads);
        for (var k = 0; k < _tubes.Length; k++) { var t = _tubes[k]; var mine = guns && _batteries[t.Mortar ? 1 : 0].Player; if (!ammo && !mine) continue; t.Rounds = Math.Max(t.Rounds, t.Mortar ? _d.Mortar.Rounds : _d.Howitzer.Rounds); if (mine) t.Cool = 0; }
    }

    private bool Frozen(Side s) => _on != 0 && On(s == Side.Bugs ? CheatKind.FreezeBugs : CheatKind.FreezeOurs);
    private float Mighty(float damage, float left) => On(CheatKind.OneHit) ? MathF.Max(damage, left + 1) : damage;
    /// <summary>One who would die now, but whose side can't.</summary>
    private bool Spared(ref Body b) { if (_on == 0 || !On(b.Side == Side.Humans ? CheatKind.OursLive : CheatKind.TheirsLive)) return false; if (b.Down) b.Bleed = 30; else { b.Bleed = 0; b.Hp = MathF.Max(b.Hp, b.Full * 0.5f); } return true; }

    // ---- Between steps

    private int HealAll(float x, float z, float r)
    {
        var n = 0; for (var i = 0; i < _b.Length; i++)
        {
            ref var b = ref _b[i]; if (!b.Alive || b.Gone || !Within(b, x, z, r)) continue; n++; b.Hp = b.Full; b.Bleed = b.Press = b.Chip = 0; b.PartsLost = 0; if (b.Side != Side.Humans) continue; b.Nerve = MathF.Max(b.Nerve, _d.People.Nerve); b.Broken = false; b.Asleep = false; b.Gassed = 0;
            if (!b.Down) continue; if (b.Carrier >= 0) { _b[b.Carrier].Carries = -1; _b[b.Carrier].Load = 0; b.Carrier = -1; } b.Down = b.Stable = false; b.Downs = 0; b.Work = 0; Do(ref b, Act.Idle);
        }
        return n;
    }

    /// <summary>A body stands somewhere else, knowing nothing of the way.</summary>
    private void Stand(ref Body b, float x, float z, int node)
    {
        var edge = _g.Half - 4; b.X = b.LastX = Math.Clamp(x, -edge, edge); b.Z = b.LastZ = Math.Clamp(z, -edge, edge); b.VX = b.VZ = b.Climb = b.SinceMoved = b.Held = b.Stuck = 0; b.Node = node; b.InTrench = node >= 0; if (b.Where == WhereIs.Aircraft) OffCraft(ref b); /* v0.3.10 (v0310-craft) */ if (b.Riding && b.Side == Side.Humans) { b.Riding = false; b.Carrier = -1; } b.Target = b.Threat = -1;
    }

    private string BringTo(int group, float x, float z)
    {
        var first = Infantry + _batteries.Length; if (group < 0 || group >= first + _houses.Length) return "Choose somebody first";
        if (group < Infantry)
        {
            var q = _squads[group]; if (Standing(q) == 0) return "Nobody of them is left"; Send(q, Order.Hold, x, z); for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able) { if (_b[i].Carries >= 0) Put(i); Stand(ref _b[i], q.PostX[_b[i].Slot], q.PostZ[_b[i].Slot], q.PostNode[_b[i].Slot]); SetPost(i); } q.X = x; q.Z = z; return "There";
        }
        if (group < first)
        {
            var y = _batteries[group - Infantry]; var mid = Vector2.Zero; for (var i = y.First; i < y.First + y.Count; i++) mid += new Vector2(_tubes[i].X, _tubes[i].Z) / y.Count; var by = new Vector2(x, z) - mid; var edge = _g.Half - 10;
            for (var i = y.First; i < y.First + y.Count; i++)
            {
                var t = _tubes[i]; float nx = Math.Clamp(t.X + by.X, -edge, edge), nz = Math.Clamp(t.Z + by.Y, -edge, edge), dx = nx - t.X, dz = nz - t.Z; t.X = nx; t.Z = nz; t.Error = -1; t.Busy = false; ref var p = ref _places[i]; p.X = nx; p.Z = nz; p.Version++; if (t.Missing) continue; var q = _squads[Infantry + i]; q.RearX += dx; q.RearZ += dz;
                for (var m = 0; m < q.Count; m++) { q.PostX[m] += dx; q.PostZ[m] += dz; ref var b = ref _b[q.First + m]; if (b.Able) { Stand(ref b, b.X + dx, b.Z + dz, -1); SetPost(q.First + m); } }
            }
            return "There";
        }
        var h = _houses[group - first]; Muster(h); if (h.Able == 0) return "Nobody of them is left"; for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (b.Able && !b.Riding) { if (b.Carries >= 0) Put(i); Stand(ref b, x + b.Ahead, z + b.Aside, -1); } }
        h.X = x; h.Z = z; h.FieldAt = -10000; if (h.Plan != Plan.Attack) { h.GoX = h.MassX = x; h.GoZ = h.MassZ = z; NewGoal(h, _g.CellAt(x, z)); } return "There";
    }

    public int Room(Side side)
    {
        var n = 0; if (side == Side.Humans) { foreach (var q in _squads) if (q.Spare) n += q.Count - q.Used; } else foreach (var h in _houses) if (h.Spare) n += h.Count - h.Used; return n;
    }

    private string PutIn(int what, int many, float x, float z)
    {
        var (name, _, side) = Puts[what]; var men = side == Side.Humans; var room = Room(side); if (room == 0) return "Full: no more fit into this battle"; var n = Math.Min(many, room); var left = n; var near = 0f; var heap = 0;
        while (left > 0)
        {
            // Into the newest group if it stands here and has room, else a new one, else wherever there is room.
            var g = men ? SquadFor(x, z) : HouseFor(x, z); var used = men ? _squads[g].Used : _houses[g].Used; var here = Math.Min(left, (men ? _squads[g].Count : _houses[g].Count) - used); left -= here;
            if (men) { float a = heap * 2.4f, off = 9 * MathF.Sqrt(heap); MenIn(_squads[g], what, used, here, x + off * MathF.Cos(a), z + off * MathF.Sin(a)); } else near = BugsIn(_houses[g], what, used, here, x, z, near); heap++;
        }
        return n == many ? $"{n} put here ({name.ToLowerInvariant()})" : $"Full: only {n} of {many} fitted";
    }

    private int SquadFor(float x, float z)
    {
        if (_squadLast >= 0 && _squads[_squadLast] is var l && l.Used < l.Count && l.Able > 0 && Vector2.Distance(new(l.X, l.Z), new(x, z)) < 25) return _squadLast;
        var any = -1; for (var i = 0; i < Infantry; i++) if (_squads[i].Spare && _squads[i].Used < _squads[i].Count) { any = i; if (_squads[i].Used == 0) break; } return _squadLast = any;
    }

    private int HouseFor(float x, float z)
    {
        if (_houseLast >= 0 && _houses[_houseLast] is var h && h.Used < h.Count && h.Able > 0 && Vector2.Distance(new(h.X, h.Z), new(x, z)) < 50) return _houseLast;
        var any = -1; for (var i = 0; i < _houses.Length; i++) if (_houses[i].Spare && _houses[i].Used < _houses[i].Count) { any = i; if (_houses[i].Used == 0) break; } return _houseLast = any;
    }

    private void MenIn(Squad q, int what, int used, int many, float x, float z)
    {
        if (used == 0)
        {
            var node = NodeNear(-1, x, z); if (node >= 0 && Vector2.Distance(_g.Node[node], new Vector2(x, z)) < _d.Commands.TrenchNear) { PostsInTrench(q, node, 1); q.Order = Order.Hold; } else { PostsInOpen(q, x, z, 2); q.Order = Order.Reserve; }
            q.X = x; q.Z = z; q.Since = q.Quiet = _tick; q.Nerve = 1; q.Leader = q.OldLeader = q.First; q.RearZ = Math.Clamp(z, -_g.Half + 10, _g.Half - 10);
        }
        for (var s = used; s < used + many; s++)
        {
            var i = q.First + s; var role = what == MixedMen ? s switch { 0 => Role.Leader, 1 => Role.Gunner, 2 => Role.Assistant, 3 => Role.Launcher, 4 => Role.Medic, _ => Role.Rifleman } : PutRoles[what];
            _b[i] = Person(NewId(i), q.I, s, role, _dice.Range(_d.People.SkillLeast, _d.People.SkillMost)); Stand(ref _b[i], q.PostX[s], q.PostZ[s], q.PostNode[s]); SetPost(i);
        }
        q.Used += many; q.Able += many; q.Fit += many; q.Ammo = 1;
    }

    private int ShellNamed(string name) { for (var k = 0; k < _d.Shells.Length; k++) if (_d.Shells[k].Name == name) return k; return 0; }

    private float BugsIn(Household h, int what, int used, int many, float x, float z, float near)
    {
        var fresh = used == 0; if (fresh)
        {
            _houseUsed = Math.Max(_houseUsed, h.I + 1); h.Boldness = _dice.Unit(); h.Nerve = _d.Bugs.NerveLeast + (_d.Bugs.NerveMost - _d.Bugs.NerveLeast) * h.Boldness; for (var k = 0; k < _burrows.Length; k++) if (MathF.Abs(_burrows[k].Z - z) < MathF.Abs(_burrows[h.Burrow].Z - z)) h.Burrow = k; h.HomeX = _burrows[h.Burrow].MouthX; h.HomeZ = _burrows[h.Burrow].MouthZ;
            h.X = h.GoX = h.MassX = x; h.Z = h.GoZ = h.MassZ = z; h.FieldAt = -10000; h.Target = _w is null ? NearLookout(x, z, 0) : -1;
        }
        for (var s = used; s < used + many; s++)
        {
            var i = h.First + s; var part = (s - used + 0.5f) / many; var hd = _d.Household; var role = what != MixedBugs ? PutRoles[what] : part < hd.Shovellers ? Role.Shield : part < hd.Shovellers + hd.Beadles ? Role.Beadle : part < hd.Shovellers + hd.Beadles + hd.Censers ? Role.Censer : Role.Swarm;
            _b[i] = Insect(NewId(i), h, s, role, role == Role.Beadle ? 2 : what == CrudeFed ? ShellNamed("crude") : 0, 0, 0); var r = _d.Kinds[_b[i].Kind].Radius * 1.2f; near += r * r; float a = s * 2.39996f, d = MathF.Sqrt(near) * 1.1f, px = x + d * MathF.Cos(a), pz = z + d * MathF.Sin(a); near += r * r;
            _b[i].Ahead = px - x; _b[i].Aside = pz - z; Stand(ref _b[i], px, pz, -1); _task[i] = new Task { Duty = Duty.Rest, X = px, Z = pz, Node = -1, Other = -1 };
        }
        h.Used += many; h.Start += many; h.Able += many; h.Fighters += many; h.AbleThen = h.Fighters; if (!fresh) return near;
        // They go for the nearest part of the line, or wait for the player's word.
        if (_w is not null) { Settled(h, x, z); return near; } h.Player = On(CheatKind.CommandBugs); h.Plan = h.Player ? Plan.Mass : Plan.Attack; h.Since = _tick; h.Breach = -1; NewGoal(h, h.Player ? _g.CellAt(x, z) : GoalCell(h)); Publish(h); return near;
    }

    // ---- The player's hand on the bugs

    private void LetGo() { if (_w is not null) return; foreach (var h in _houses) if (h.Player) { h.Player = false; h.Since = _tick; h.Plan = h.Able > 0 ? Plan.Agree : Plan.Leave; } }

    private void GiveHouse(Household h, in Told o)
    {
        HideEnds(h.I); /* v0.3.10 (v0310-minds): one that hides from our aircraft comes up for it (War/BattleSim.War.HiveAir.cs) */ Charged(h, o); /* v0.3.1 (v031-medbug, plan 06 B.2): a double right-click on a Move or Attack is a charge; every other order ends it (War/BattleSim.War.Chrism.cs) */ Muster(h); if (h.Able == 0) return; var edge = _g.Half - 6; float x = Math.Clamp(o.X, -edge, edge), z = Math.Clamp(o.Z, -edge, edge); if (h.Target < 0 && _w is null) h.Target = NearLookout(h.X, h.Z, 0); if (o.Kind is OrderKind.Hold or OrderKind.Stop) { x = h.X; z = h.Z; } /* v0.2.1: Stop is Hold for bugs */
        switch (o.Kind)
        {
            case OrderKind.Move or OrderKind.Hold or OrderKind.Stop: h.Player = true; h.GoX = h.MassX = x; h.GoZ = h.MassZ = z; NewGoal(h, _g.CellAt(x, z)); Set(h, Plan.Mass, null, 0, 0); Log(h.I, true, Side.Bugs, Choice.Mass, Why.Ordered, x, z, -1); break;
            case OrderKind.Attack:
                h.Player = h.Awake = true; h.GoX = x; h.GoZ = z; h.AbleThen = h.Fighters; NewGoal(h, _g.CellAt(x, z)); for (var i = h.First; i < h.First + h.Count; i++) _b[i].Rushed = h.Forced; /* v0.3.1 (plan 06 B.2): a charge is rushing from the first step */ Set(h, Plan.Attack, null, 0, 0); Log(h.I, true, Side.Bugs, Choice.Attack, Why.Ordered, x, z, -1); break;
            case OrderKind.Back: h.Player = true; Retreat(h, 0); h.MassX = h.GoX; h.MassZ = h.GoZ; Set(h, Plan.Back, null, 0, 0); Log(h.I, true, Side.Bugs, Choice.PullBack, Why.Ordered, h.GoX, h.GoZ, -1); break;
            case OrderKind.Auto: if (_w is not null) { BackToSwarm(h); break; } /* v0.2.1: a nest of a war is the swarm's again: home, answering stings by itself (War/BattleSim.War.BugHand.cs); never the battle's Agree */ if (h.Player) { h.Player = false; h.Since = _tick; h.Plan = Plan.Agree; } break;
        }
    }

    /// <summary>A nest's label word. v0.3.1 (contract): an instance method, in this order: "Lost", then v031-regroup's "Regrouping", v031-medbug's "Charging", v031-bugmove's mood word
    /// (each hook leaves the word null when it has nothing to say), then the plan.</summary>
    private string Doing(Household h) { if (h.Able == 0) return _w is not null && Held(h.I) ? "Underground" : "Lost"; /* v0.3.2 (v032-bugs): all of it in a tunnel or answering a summons: away, not dead */ string? word = null; SummonWord(h, ref word); /* v0.3.2 (v032-bugs): Summoning, Answering, Patrolling (BattleSim.War.Summon.cs) */ if (word is null) RegroupWord(h, ref word); if (word is null) ChargeWord(h, ref word); if (word is null) MoodWord(h, ref word); return word ?? PlanWord(h); }
    partial void SummonWord(Household h, ref string? word);
    partial void RegroupWord(Household h, ref string? word);
    partial void ChargeWord(Household h, ref string? word);
    partial void MoodWord(Household h, ref string? word);
    private static string PlanWord(Household h) => h.Able == 0 ? "Lost" : h.Plan switch { Plan.Rest => "Resting", Plan.Scout => "Scouting", Plan.Agree => "Making up their minds", Plan.Mass => "Gathering", Plan.Probe => "Trying the line", Plan.Attack => "Attacking", Plan.Back => "Falling back", Plan.Regroup => "Gathering again", _ => "Going home" };
}
