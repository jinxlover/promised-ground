using System.Numerics;

namespace Dirtside.Sim.Battle;

// Who is there when it begins, and where.
public sealed partial class BattleSim
{
    private KindInfo[] MakeKinds()
    {
        var shells = _d.Shells.Select(s => s.Name).ToArray();
        var kinds = _d.Kinds.Select(k => new KindInfo(k.Name, k.Side == "bugs" ? Side.Bugs : Side.Humans, false, k.Radius, k.Height, k.Side == "bugs" ? shells : ["standard"], k.Side == "bugs" ? _d.BugParts : [])).ToList();
        kinds.Add(new KindInfo("gun_howitzer", Side.Humans, true, 2.2f, 2f, ["standard"], [])); kinds.Add(new KindInfo("gun_mortar", Side.Humans, true, 0.6f, 1.1f, ["standard"], [])); kinds.Add(new KindInfo("store_shells", Side.Humans, true, 2, 1.2f, ["standard"], []));
        foreach (var name in _field.Blocks.Select(b => b.Kind).Distinct().Where(n => n != "store_shells")) { var b = _field.Blocks.First(b => b.Kind == name); kinds.Add(new KindInfo(name, Side.Humans, true, b.HalfWide, b.Height, ["standard"], [])); }
        return kinds.ToArray();
    }

    private PlaceView[] MakePlaces()
    {
        var p = new List<PlaceView>(); ushort Kind(string n) => (ushort)Array.FindIndex(_kinds, k => k.Name == n && k.IsPlace);
        void Add(string kind, float x, float z, float yaw, Cargo holds = default) => p.Add(new PlaceView { Id = p.Count, Kind = Kind(kind), Side = Side.Humans, X = x, Z = z, Yaw = yaw, Built = 1, Health = 1, Full = 1, Holds = holds });
        foreach (var t in _tubes) Add(t.Mortar ? "gun_mortar" : "gun_howitzer", t.X, t.Z, t.Yaw);
        Add("store_shells", _dumpX, _dumpZ, 0, new Cargo(1, (ushort)_dump)); foreach (var b in _field.Blocks) { Add(b.Kind, b.X, b.Z, b.Yaw, b.Item == 0 ? default : new Cargo(b.Item, (ushort)(b.Full * 100))); p[^1] = p[^1] with { Busy = b.Busy, Full = b.Full, Built = b.Built, Health = b.Health }; } return p.ToArray();
    }

    private float FrontX(float z) { var best = 0f; var bd = 1e9f; for (var i = 0; i < _g.Nodes; i++) if (_g.Line[i] == 0 && MathF.Abs(_g.Node[i].Y - z) < bd) { bd = MathF.Abs(_g.Node[i].Y - z); best = _g.Node[i].X; } return best; }
    private bool HasSecondLine { get { for (var i = 0; i < _g.Nodes; i++) if (_g.Line[i] == 1 && _g.Node[i].X > FrontX(_g.Node[i].Y) + 35) return true; return false; } }
    private (float, float) DumpSpot() { var x = FrontX(0) + (HasSecondLine ? 72 : 48); return (x, 4); }

    private int NodeNear(int line, float x, float z) { var best = -1; var bd = 1e9f; for (var i = 0; i < _g.Nodes; i++) { if (line >= 0 && _g.Line[i] != line) continue; float dx = _g.Node[i].X - x, dz = _g.Node[i].Y - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = i; } } return best; }

    /// <summary>Where eyes are: along both lines, at the outposts and on the open flanks.</summary>
    private Vector3[] MakeLookouts()
    {
        var l = new List<Vector3>(); var half = _field.SectorHalf;
        void Add(float x, float z, float up) { if (l.Count < 64) l.Add(new Vector3(x, _g.Walk(x, z) + up, z)); }
        for (var i = 0; i < 26; i++) { var n = NodeNear(0, FrontX(-half + i * half * 2 / 25), -half + i * half * 2 / 25); Add(_g.Node[n].X, _g.Node[n].Y, 0.5f); }
        _frontLookouts = l.Count; foreach (var s in _squads) if (s.Order is Order.Outpost) Add(s.PostX[0], s.PostZ[0], 1.2f);
        for (var i = 0; i < 16; i++) { var z = -half + i * half * 2 / 15; if (HasSecondLine) { var n = NodeNear(1, 60, z); Add(_g.Node[n].X, _g.Node[n].Y, 0.5f); } else Add(FrontX(z) + 42, z, 1.2f); }
        foreach (var t in _tubes) Add(t.X, t.Z, 1.4f);
        return l.ToArray();
    }
    private int _frontLookouts;

    private (Squad[], Tube[], Household[], Body[]) Muster(BattleSetup setup)
    {
        var q = _d.Squads; var bodies = new List<Body>(); var squads = new List<Squad>(); var tubes = new List<Tube>(); var id = 0; var half = _field.SectorHalf;
        var big = setup.Men >= 120 ? q.Howitzers : setup.Men >= 60 ? 1 : 0; var tubeCount = big + (setup.Men >= 120 ? q.Mortars : big); var inSquads = setup.Men - tubeCount * q.Crew; var many = Math.Max(1, (int)MathF.Round(inSquads / (float)q.Size)); var outposts = many >= 8 ? q.Outposts : 0;
        var reserve = many >= 5 ? Math.Max(1, (int)MathF.Round(many * q.ReserveShare)) : 0; var front = many - outposts - reserve; var second = HasSecondLine; var back = FrontX(0) + (second ? 105 : 85);
        for (var s = 0; s < many; s++)
        {
            var size = (s + 1) * inSquads / many - s * inSquads / many; var sq = new Squad(size) { I = s, First = bodies.Count, Count = size, Leader = bodies.Count, OldLeader = bodies.Count, Nerve = 1 }; squads.Add(sq);
            for (var m = 0; m < size; m++)
            {
                var role = m switch { 0 => Role.Leader, 1 => Role.Gunner, 2 => Role.Assistant, 3 => Role.Launcher, 4 => Role.Medic, _ => Role.Rifleman }; var skill = _dice.Range(_d.People.SkillLeast, _d.People.SkillMost);
                bodies.Add(Person(id++, s, m, role, skill));
            }
            if (s < front) { var z = -half + (s + 0.5f) * 2 * half / front; sq.Order = Order.Hold; sq.Anchor = NodeNear(0, FrontX(z), z); PostsInTrench(sq, sq.Anchor, 1); }
            else if (s < front + outposts)
            {
                var z = ((s - front) - (outposts - 1) / 2f) * half * 0.72f; var x = FrontX(z) - q.OutpostAhead; sq.Order = Order.Outpost;
                var best = new Vector2(x, z); var bh = 1e9f; foreach (var c in _field.OldCraters) { var dd = MathF.Abs(c.X - x) + MathF.Abs(c.Y - z) * 1.2f - c.Z * 3; if (dd < bh) { bh = dd; best = new Vector2(c.X, c.Y); } }
                PostsInOpen(sq, best.X + 1, best.Y, 2.6f); sq.Anchor = NodeNear(0, FrontX(z), z);
            }
            else
            {
                var r = s - front - outposts; var z = (r - (reserve - 1) / 2f) * 2 * half / Math.Max(1, reserve) * 0.85f; sq.Order = Order.Reserve;
                if (second) { sq.Anchor = NodeNear(1, 60, z); PostsInTrench(sq, sq.Anchor, 1); } else { PostsInOpen(sq, FrontX(z) + 42, z, 2.2f); sq.Anchor = -1; }
            }
            sq.RearX = back; sq.RearZ = Math.Clamp(sq.PostZ[0], -half * 0.8f, half * 0.8f);
        }
        // Places kept free for soldiers put in later: squads of nobody.
        for (var s = many; s < Math.Min(64, many + setup.SpareMen / Math.Max(1, q.Size)); s++)
        {
            var sq = new Squad(q.Size) { I = s, First = bodies.Count, Count = q.Size, Leader = bodies.Count, OldLeader = bodies.Count, Order = Order.Reserve, Nerve = 1, Spare = true, RearX = back }; squads.Add(sq); for (var m = 0; m < q.Size; m++) { sq.PostNode[m] = -1; bodies.Add(Nobody(id++, s, m, Side.Humans)); }
        }
        for (var t = 0; t < tubeCount; t++)
        {
            var mortar = t >= big; var k = mortar ? t - big : t; var per = mortar ? tubeCount - big : big; var z = mortar ? (k - (per - 1) / 2f) * 9 + 30 : (k - (per - 1) / 2f) * 15 - 25;
            var tube = new Tube { Mortar = mortar, X = FrontX(0) + (mortar ? 118 : 165), Z = z, Yaw = -MathF.PI / 2, Rounds = mortar ? _d.Mortar.Rounds : _d.Howitzer.Rounds, First = bodies.Count, Count = q.Crew }; tubes.Add(tube);
            var sq = new Squad(q.Crew) { I = squads.Count, First = bodies.Count, Count = q.Crew, Leader = bodies.Count, OldLeader = bodies.Count, Order = Order.Guns, Nerve = 1 }; squads.Add(sq);
            for (var m = 0; m < q.Crew; m++) { bodies.Add(Person(id++, sq.I, m, Role.Crew, 1)); var a = m * 1.7f; sq.PostX[m] = tube.X + 1.2f + (mortar ? 0.8f : 1.8f) * MathF.Cos(a); sq.PostZ[m] = z + (mortar ? 1.1f : 2.4f) * MathF.Sin(a); sq.PostNode[m] = -1; }
            sq.RearX = tube.X + 60; sq.RearZ = z;
        }
        var men = bodies.Count; var houses = Houses(setup, bodies, ref id); var all = bodies.ToArray();
        for (var i = 0; i < men; i++) { ref var b = ref all[i]; var sq = squads[b.Group]; b.X = sq.PostX[b.Slot]; b.Z = sq.PostZ[b.Slot]; if (sq.PostNode[b.Slot] >= 0) { b.InTrench = true; b.Node = sq.PostNode[b.Slot]; b.Up = b.Slot % 3 == 0; } }
        return (squads.ToArray(), tubes.ToArray(), houses, all);
    }

    private Body Person(int id, int group, int slot, Role role, float skill)
    {
        var w = role == Role.Gunner ? _d.Gun : _d.Rifle; var k = role == Role.Gunner ? GunnerKind : Rifleman;
        return new Body { Id = id, Group = group, Slot = slot, Kind = (byte)k, Role = role, Side = Side.Humans, Act = Act.Idle, Hp = _d.Kinds[k].Health, Full = _d.Kinds[k].Health, Pace = _dice.Range(0.9f, 1.08f), Skill = skill, Nerve = _d.People.Nerve + (skill - 1) * 30, Target = -1, Carrier = -1, Carries = -1, Node = -1,
            Yaw = -MathF.PI / 2, AimYaw = -MathF.PI / 2, Dice = new Dice(Dice.Mix(Seed ^ (ulong)id * 7919)), Rounds = w.Magazine, Mags = w.Magazines, Mounds = role == Role.Launcher ? _d.Launcher.Magazines : 0, Threat = -1, Grenades = role == Role.Crew ? 0 : _d.Grenade.Each, ActTime = _dice.Range(0, 3), Think = _dice.Range(0, 0.2f) };
    }

    /// <summary>A place in a group where nobody is yet.</summary>
    private static Body Nobody(int id, int group, int slot, Side side) => new() { Id = id, Group = group, Slot = slot, Side = side, Kind = (byte)(side == Side.Humans ? Rifleman : Hurrier), Act = Act.Dead, Gone = true, Full = 1, Node = -1, Target = -1, Threat = -1, Carrier = -1, Carries = -1 };

    private Body Insect(int id, Household h, int slot, Role role, int shell, float ahead, float aside)
    {
        var kind = role switch { Role.Bier => BierKind, Role.Shield => Shoveller, Role.Beadle => BeadleKind, Role.Censer => CenserKind, Role.Porter => PorterKind, _ => Hurrier }; var k = _d.Kinds[kind]; var sh = _d.Shells[shell];
        var b = new Body { Ahead = ahead, Aside = aside, Id = id, Group = h.I, Slot = slot, Kind = (byte)kind, Shell = (byte)shell, Role = role, Side = Side.Bugs, Act = Act.Idle, Full = k.Health * sh.Health, Pace = sh.Speed * _dice.Range(0.9f, 1.1f), Skill = 1, Target = -1, Threat = -1, Carrier = -1, Carries = -1, Node = -1,
            X = h.HomeX + ahead, Z = h.HomeZ + aside, Yaw = MathF.PI / 2 + _dice.Range(-0.8f, 0.8f), Dice = new Dice(Dice.Mix(Seed ^ 0xB06UL ^ (ulong)(id + 1) * 104729)), ActTime = _dice.Range(0, 3), Think = _dice.Range(0, 0.3f) };
        b.Hp = b.Full; b.AimYaw = b.Yaw; return b;
    }

    private void PostsInTrench(Squad s, int anchor, int every)
    {
        // The squad's men spread along the trench from the anchor, near ones first, by walking the net both ways.
        var n = 0; s.Anchor = anchor; s.PostNode[n++] = anchor; int a = anchor, b = anchor, pa = -1, pb = -1; var line = _g.Line[anchor]; var guard = 0;
        while (n < s.Count && guard++ < 200)
        {
            for (var k = 0; k < every; k++) { a = Along(a, ref pa, pb, line, true); } if (a >= 0 && n < s.Count) s.PostNode[n++] = a; for (var k = 0; k < every; k++) { b = Along(b, ref pb, pa, line, false); } if (b >= 0 && n < s.Count) s.PostNode[n++] = b;
            if (a < 0 && b < 0) break;
        }
        while (n < s.Count) { s.PostNode[n] = s.PostNode[n % Math.Max(1, n)]; n++; }
        for (var i = 0; i < s.Count; i++) { s.PostX[i] = _g.Node[s.PostNode[i]].X; s.PostZ[i] = _g.Node[s.PostNode[i]].Y; }
    }

    /// <summary>The next point of the same trench line, up or down its numbering.</summary>
    private int Along(int node, ref int before, int _, byte line, bool up)
    {
        if (node < 0) return -1; before = node; var want = node + (up ? 1 : -1); if (want < 0 || want >= _g.Nodes || _g.Line[want] != line) return -1; for (var k = 0; k < 4; k++) if (_g.Links[node * 4 + k] == want) return want; return -1;
    }

    private static void PostsInOpen(Squad s, float x, float z, float space)
    {
        for (var i = 0; i < s.Count; i++) { var r = i - (s.Count - 1) / 2f; s.PostX[i] = x + MathF.Abs(r) * 0.5f + (i & 1) * 1.2f; s.PostZ[i] = z + r * space; s.PostNode[i] = -1; } s.Anchor = -1;
    }

    private Household[] Houses(BattleSetup setup, List<Body> bodies, ref int id)
    {
        var hd = _d.Household; var many = Math.Max(1, (int)MathF.Round(setup.Bugs / (float)hd.Size)); var houses = new Household[many + setup.SpareBugs / Math.Max(1, hd.Size)]; _houseUsed = many; var half = _field.HalfSize; var wide = MathF.Min(half - 25, _field.SectorHalf * 1.35f + many * 1.2f); var rows = Math.Max(1, (int)MathF.Ceiling(many * 44f / (wide * 2)));
        for (var h = 0; h < many; h++)
        {
            var size = (int)((h + 1L) * setup.Bugs / many - (long)h * setup.Bugs / many); var row = h % rows; var col = h / rows; var cols = (many + rows - 1) / rows; var depth = MathF.Min(30, (half - 190) / Math.Max(1, rows - 0.5f));
            var seamName = hd.Seams[_dice.Below(hd.Seams.Length)]; var seam = Array.FindIndex(_d.Shells, s => s.Name == seamName); var house = new Household
            {
                I = h, First = bodies.Count, Count = size, Start = size, HomeX = -half + 18 + row * depth + _dice.Range(-4, 4), HomeZ = (col + 0.5f + (row & 1) * 0.5f) * 2 * wide / cols - wide + _dice.Range(-6, 6), Seam = (byte)seam, Boldness = _dice.Unit(), Patience = _dice.Range(2, 22),
            };
            house.HomeZ = Math.Clamp(house.HomeZ, -half + 20, half - 20); house.Nerve = _d.Bugs.NerveLeast + (_d.Bugs.NerveMost - _d.Bugs.NerveLeast) * house.Boldness; house.GoX = house.MassX = house.HomeX; house.GoZ = house.MassZ = house.HomeZ; if (seam == 2) house.Signal = _d.Shells[2].Signal; houses[h] = house;
            int Share(float s, int least) => Math.Min(size, Math.Max(least, (int)MathF.Round(size * s))); int biers = size >= 60 ? (int)MathF.Round(size * hd.Biers) : 0, shields = Share(hd.Shovellers, 1), beadles = Share(hd.Beadles, 1), censers = Share(hd.Censers, 0), porters = Share(hd.Porters, 0);
            for (var m = 0; m < size; m++)
            {
                var left = m; Role role; if (left < biers) role = Role.Bier; else if ((left -= biers) < shields) role = Role.Shield; else if ((left -= shields) < beadles) role = Role.Beadle; else if ((left -= beadles) < censers) role = Role.Censer; else if ((left -= censers) < porters) role = Role.Porter; else role = Role.Swarm;
                var shell = role == Role.Beadle ? 2 : role == Role.Porter ? 0 : _dice.Chance(role == Role.Swarm ? hd.SeamShare : 0.75f) ? seam : 0; var (ahead, aside) = Rank(role, left, size, shields, biers); bodies.Add(Insect(id++, house, m, role, shell, ahead, aside));
            }
            // Biers take riders from the swarm: the last ones.
            for (var r = 0; r < biers * _d.Kinds[BierKind].Riders && r < size / 2; r++) { var i = bodies.Count - 1 - r; var b = bodies[i]; b.Riding = true; b.Carrier = house.First + r / _d.Kinds[BierKind].Riders; bodies[i] = b; }
        }
        for (var h = many; h < houses.Length; h++)
        {
            houses[h] = new Household { I = h, First = bodies.Count, Count = hd.Size, HomeX = -half + 18, Plan = Plan.Leave, Spare = true }; for (var m = 0; m < hd.Size; m++) bodies.Add(Nobody(id++, h, m, Side.Bugs));
        }
        return houses;
    }

    /// <summary>Where each kind stands when a household gathers, in metres ahead and aside of the middle: shields in front, the swarm close behind them, great bodies and bearers at the back.</summary>
    private (float, float) Rank(Role role, int n, int size, int shields, int biers)
    {
        float Row(int k, int wide, float gap) => (k % wide - (wide - 1) / 2f) * gap; var j = _dice.Range(-0.3f, 0.3f); switch (role)
        {
            case Role.Shield: { var wide = Math.Max(1, Math.Min(shields, 10)); return (6.5f - n / wide * 4.2f, Row(n, wide, 4.4f) + j); }
            case Role.Bier: return (-11, Row(n, Math.Max(1, biers), 24)); case Role.Beadle: return (-4.5f - n % 2 * 4, Row(n, 4, 10)); case Role.Censer: return (-5.5f, Row(n, 6, 6) + 2); case Role.Porter: return (-12.5f - n / 8 * 2, Row(n, 8, 2.6f)); default: return (2.5f - n / 24 * 1.7f + j, Row(n, 24, 1.75f) + j);
        }
    }

    /// <summary>Puts every household on ground no lookout sees: at home, or, when they have gathered already, in the nearest fold with room.</summary>
    private void Settle(bool gathered)
    {
        foreach (var h in _houses)
        {
            if (h.Spare) continue; float ox = h.HomeX, oz = h.HomeZ; var best = _g.CellAt(ox, oz); var bs = 1e9f; var c0 = _g.C; for (var cz = 3; cz < c0 - 3; cz++) for (var cx = 3; cx < c0 - 3; cx++)
            {
                var c = cz * c0 + cx; var m = _g.CellMiddle(c); var front = FrontOf(m.Y) - m.X; if (front < (gathered ? 60 : 180) || _g.Rough[c] > 120) continue; float seen = 0; for (var z = -3; z <= 3; z++) for (var x = -2; x <= 2; x++) seen += MathF.Min(6, BitOperations.PopCount(_g.SeenBy[c + z * c0 + x]));
                var score = seen * 1.3f + MathF.Abs(m.Y - oz) * (gathered ? 1 : 1.2f) + (gathered ? front * 0.6f : MathF.Abs(m.X - ox)); foreach (var o in _houses) { if (o.I >= h.I) break; float dx = MathF.Abs(o.GoX - m.X), dz = MathF.Abs(o.GoZ - m.Y); if (dx < 32 && dz < 34) score += (1 - dx / 34) * (36 - dz) * 12; } if (score < bs) { bs = score; best = c; }
            }
            var p = _g.CellMiddle(best); h.GoX = h.MassX = h.X = p.X; h.GoZ = h.MassZ = h.Z = p.Y; if (!gathered) { h.HomeX = p.X; h.HomeZ = p.Y; } var edge = _g.Half - 4; for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; b.X = Math.Clamp(p.X + b.Ahead, -edge, edge); b.Z = Math.Clamp(p.Y + b.Aside, -edge, edge); }
            if (!gathered) continue; for (var k = 0; k < _g.Lookout.Length; k++) if (MathF.Abs(_g.Lookout[k].Z - h.Z) < 70) h.Gun[k] = 0.35f + 0.5f * _dice.Unit(); h.Plan = Plan.Mass; h.Accord = 0.3f + 0.45f * h.Boldness * h.Boldness; h.Probes = 1; h.Goal = best; h.Target = NearLookout(h.X, h.Z, 0); h.Say = new Say { Plan = Plan.Mass, Target = h.Target, Goal = best, Able = h.Count, Beadles = 1, Breach = -1, X = h.X, Z = h.Z, Signal = h.Signal, Accord = h.Accord };
        }
    }
}
