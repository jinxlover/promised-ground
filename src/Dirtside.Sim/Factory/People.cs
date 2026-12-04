namespace Dirtside.Sim.Factory;

public enum Job : byte { Unassigned, FieldHand, Miner, Minder, Builder, Researcher, Medic, Crew, Soldier, Gunner, FlameTrooper, Signaller }
public enum Doings : byte { Nothing, Walking, Eating, Sleeping, Resting, Tending, Fetching, Bringing, Building, Studying, Guarding, Drilling, Healing, Waiting, ToDressing, ToHurt, ToDead, ToGrave, Burying }

/// <summary>One colonist. Jobs, needs and friends decide what they do; nobody is given orders one by one.</summary>
public sealed class Person
{
    public int Body, Home = -1, Age, MealsDue, Friend = -1; public string Name = "", Habit = ""; public Job Job; public long JobSince; public Doings Doing = Doings.Nothing; public bool Dead, Rifle, Kit, NightWatch, Hurt, Buried;
    /// <summary>0..100 each: food and health, safety, rest, company, peace.</summary>
    public float Food = 80, Safety = 70, Rest = 80, Company = 60, Peace = 75;
    public float Skill = 1, Timer, Speed; public readonly int[] Tends = [-1, -1, -1]; public int Tending;
    public readonly int[] Path = new int[64]; public int PathCount, PathAt; public int LastMeal = -1;
    /// <summary>What they are fetching or bringing, from where, to where (store numbers, or a building site when ToSite).</summary>
    public int Item, Amount, From = -1, To = -1, Site = -1; public bool ToSite;
    /// <summary>The grave dug for this one, who is seeing to this one (dead or hurt), whom this one is seeing to, and the post piece this one guards (-1 none).</summary>
    public int Grave = -1, Helper = -1, Helps = -1, Post = -1; public long PostSince; public float Look;
    /// <summary>Their days worth keeping, newest last.</summary>
    public readonly List<(int Day, string What)> Memory = [];
    public float Mood => 0.6f * (Food + Safety + Rest + Company + Peace) / 5 + 0.4f * Math.Min(Math.Min(Math.Min(Food, Safety), Math.Min(Rest, Company)), Peace);
    /// <summary>70% to 115%.</summary>
    public float Work => Skill * (0.70f + 0.45f * Math.Clamp(Mood / 100, 0, 1));
    public void Remember(int day, string what) { Memory.Add((day, what)); if (Memory.Count > 10) Memory.RemoveAt(0); }
}

/// <summary>The people of one colony: their days, their legs and their hands. Everything carried by hand is carried here.</summary>
public sealed class People
{
    public readonly List<Person> All = []; private readonly World _world; private readonly Works _w; private readonly Catalog _c; private readonly Map _m; private readonly PathFinder _find; private Dice _d;
    private readonly int _bread, _rifle, _kit, _rounds, _kindWorker, _kindSoldier, _carry; private readonly float _walk; private readonly float _dawn, _noon, _noonEnd, _dusk, _night; private readonly double _accident;
    private readonly int[] _comingToSites; public Blueprint? Plans; public int FirstOpen; public const int Window = 220;
    /// <summary>Set by the steward: called with a pack that a researcher has just used up.</summary>
    public Action<int>? PackUsed; public Func<int>? PackWanted;
    public long Fetched, BuiltByHand; public int Deaths; public readonly List<string> Chronicle = [];
    private (int X, int Z) _square;

    public People(World world, Works w)
    {
        _world = world; _w = w; _c = w.Cat; _m = w.Map; _find = new PathFinder(_m.N, _m.Cost, Map.Street); _d = world.DiceFor("people"); _bread = _c.Item("Bread"); _dressing = _c.Item("Dressing"); _rifle = _c.Item("Service rifle"); _kit = _c.Item("Infantry kit"); _rounds = _c.Item("Service rounds");
        _kindWorker = _c.Kind("colonist"); _kindSoldier = _c.Kind("soldier_rifle"); var p = _c.Works.GetProperty("people"); _carry = p.GetProperty("carry").GetInt32(); _walk = p.GetProperty("walk").GetSingle(); _accident = p.GetProperty("accident_a_day").GetDouble();
        var d = _c.Works.GetProperty("day"); float F(string k) => d.GetProperty(k).GetSingle(); _dawn = F("dawn"); _noon = F("noon"); _noonEnd = F("noon_end"); _dusk = F("dusk"); _night = F("night"); _comingToSites = new int[_c.Items.Count];
    }
    public const int DaySeconds = 2400;
    public int Day => (int)(_world.Tick / (DaySeconds * World.Second)) + 1;
    public float Hour => _world.Tick % (DaySeconds * World.Second) * World.Dt;
    public int Living { get; private set; }
    public void Square(int x, int z) => _square = (x, z);

    public Person Arrive(double x, double z, Job job)
    {
        var first = _c.Names.GetProperty("first"); var last = _c.Names.GetProperty("last"); var habits = _c.Names.GetProperty("habits"); var look = (byte)job;
        var p = new Person
        {
            Body = _world.Bodies.Add((ushort)_kindWorker, Side.Humans, x, z, look), Name = first[_d.Below(first.GetArrayLength())].GetString() + " " + last[_d.Below(last.GetArrayLength())].GetString(), Habit = habits[_d.Below(habits.GetArrayLength())].GetString()!,
            Age = 18 + _d.Below(38), Job = job, JobSince = _world.Tick, Skill = _d.Range(0.9f, 1.12f), Speed = _walk * _d.Range(0.92f, 1.1f), Timer = _d.Range(0, 8),
        };
        if (All.Count > 0) p.Friend = _d.Below(All.Count); p.Remember(Day, "landed here"); All.Add(p); Living++; return p;
    }
    public void SetJob(Person p, Job job)
    {
        if (p.Job == job) return; p.Job = job; p.JobSince = _world.Tick; ref var b = ref _world.Bodies.Of(p.Body); b.Look = job == Job.Soldier && p.Rifle ? (byte)0 : (byte)job; b.Kind = (ushort)(job == Job.Soldier && p.Rifle ? _kindSoldier : _kindWorker);
        for (var k = 0; k < 3; k++) p.Tends[k] = -1; if (p.Doing is Doings.Tending or Doings.Studying or Doings.Guarding or Doings.Drilling) Stop(p);
    }
    private static void Stop(Person p) { p.Doing = Doings.Nothing; p.Timer = 0; p.PathCount = p.PathAt = 0; }

    public void Step()
    {
        for (var i = 0; i < All.Count; i++)
        {
            var p = All[i]; if (p.Dead) continue; ref var b = ref _world.Bodies.Of(p.Body);
            if (b.Act == Act.Dead) { Died(p, "killed"); continue; }
            if (_world.Bodies.HandOf(p.Body) != World.Hand.Factory) continue; b.ActTime += World.Dt;
            if (p.PathAt < p.PathCount) { Walk(p, ref b); continue; }
            p.Timer -= World.Dt; if (p.Timer <= 0) Think(p, ref b);
            if ((_world.Tick + i * 7) % 400 == 0) Feel(p);
        }
    }

    private void Walk(Person p, ref BodyView b)
    {
        var t = p.Path[p.PathAt]; double tx = _m.Wx(t % _m.N + 0.5), tz = _m.Wx(t / _m.N + 0.5); if (p.PathAt == p.PathCount - 1) { tx += (p.Body * 37 % 11 - 5) * 0.06; tz += (p.Body * 53 % 11 - 5) * 0.06; }
        double dx = tx - b.X, dz = tz - b.Z, d = Math.Sqrt(dx * dx + dz * dz); var step = p.Speed * (p.Hurt ? 0.5f : 1) * World.Dt;
        if (d <= step) { b.X = tx; b.Z = tz; p.PathAt++; if (p.PathAt >= p.PathCount) { b.Velocity = default; Do(ref b, Act.Idle); p.Timer = 0; } return; }
        b.X += dx / d * step; b.Z += dz / d * step; b.Velocity = new((float)(dx / d) * p.Speed, (float)(dz / d) * p.Speed); Do(ref b, b.Load.Any || p.Doing == Doings.ToGrave ? Act.Carry : Act.Walk); if (p.Doing == Doings.ToGrave) { ref var c = ref _world.Bodies.Of(All[p.Helps].Body); c.X = b.X; c.Z = b.Z; c.Yaw = b.Yaw; }
        var want = MathF.Atan2((float)dx, (float)dz); var turn = MathF.IEEERemainder(want - b.Yaw, MathF.Tau); b.Yaw += Math.Clamp(turn, -6 * World.Dt, 6 * World.Dt) + (Math.Abs(turn) > 1.5f ? turn * 0.2f : 0); b.AimYaw = b.Yaw;
    }
    private static void Do(ref BodyView b, Act a) { if (b.Act != a) { b.Act = a; b.ActTime = 0; } }

    /// <summary>Sets out for the nearest free tile beside a thing (or for a tile). False when there is no way.</summary>
    private bool Go(Person p, in BodyView b, int thing)
    {
        var t = _w.Things[thing]; int px = _m.Tx(b.X), pz = _m.Tx(b.Z), best = -1, bd = int.MaxValue;
        void Try(int x, int z) { if (!_m.In(x, z) || _m.Cost[_m.At(x, z)] == 0) return; var d = Math.Abs(x - px) + Math.Abs(z - pz) + _m.Cost[_m.At(x, z)] / 3; if (d < bd) { bd = d; best = _m.At(x, z); } }
        for (var x = t.X - 1; x <= t.X + t.W; x++) { Try(x, t.Z - 1); Try(x, t.Z + t.H); } for (var z = t.Z; z < t.Z + t.H; z++) { Try(t.X - 1, z); Try(t.X + t.W, z); }
        return best >= 0 && GoTile(p, b, best % _m.N, best / _m.N);
    }
    private bool GoTile(Person p, in BodyView b, int x, int z)
    {
        // Into something solid leads no way, and looking for one costs a whole map: the nearest free spot beside it will do.
        x = Math.Clamp(x, 1, _m.N - 2); z = Math.Clamp(z, 1, _m.N - 2); if (_m.Cost[_m.At(x, z)] == 0) { var found = false; for (var r = 1; r < 6 && !found; r++) for (var j = -r; j <= r && !found; j++) for (var i = -r; i <= r && !found; i++) if (Math.Max(Math.Abs(i), Math.Abs(j)) == r && _m.In(x + i, z + j) && _m.Cost[_m.At(x + i, z + j)] != 0) { x += i; z += j; found = true; } if (!found) { p.PathCount = 0; return false; } }
        p.PathAt = 0; p.PathCount = _find.Find(_m.Tx(b.X), _m.Tx(b.Z), Math.Clamp(x, 1, _m.N - 2), Math.Clamp(z, 1, _m.N - 2), p.Path); return p.PathCount > 0;
    }
    private void Face(ref BodyView b, int thing) { var t = _w.Things[thing]; b.Yaw = b.AimYaw = MathF.Atan2((float)(_m.Wx(t.X + t.W * 0.5) - b.X), (float)(_m.Wx(t.Z + t.H * 0.5) - b.Z)); }

    // ---- deciding ----
    private void Think(Person p, ref BodyView b)
    {
        if (Finish(p, ref b)) return; p.Doing = Doings.Nothing; var h = Hour; var meal = (Day - 1) * 2 + (h >= _dusk ? 1 : 0);
        if (b.Load.Any && p.To < 0 && p.Site < 0) { PutAway(p, ref b); return; }
        if (p.Hurt && p.Helper >= 0) { Do(ref b, Act.Idle); p.Timer = 4; p.Doing = Doings.Waiting; return; } if (p.Post >= 0 && p.Job != Job.Soldier) p.Post = -1;
        if (_unburied > 0 && p.Job is Job.Unassigned or Job.Builder && !p.Hurt && h < _night - 200 && Fetches(p, ref b)) return;
        var soldier = p.Job == Job.Soldier;
        if (soldier && !p.Rifle && Arm(p, ref b)) return;
        if ((h < _noon || h >= _dusk && h < _night) && p.LastMeal < meal) { p.LastMeal = meal; if (Eat(p, ref b)) return; }
        if (h >= _night - 60 && !(soldier && p.NightWatch)) { Sleep(p, ref b); return; }
        if (h < _dawn * 0.5f || h >= _dusk || h >= _noon && h < _noonEnd && (p.Body & 1) == 0 || p.Hurt) { Relax(p, ref b); return; }
        switch (p.Job)
        {
            case Job.Minder or Job.Miner or Job.FieldHand: if (Tend(p, ref b)) return; break;
            case Job.Builder: if (Build(p, ref b)) return; break;
            case Job.Researcher: if (Study(p, ref b)) return; break;
            case Job.Medic: if (Mend(p, ref b)) return; if (Place(p, ref b, Does.Aid, Doings.Waiting, Act.Idle, 15)) return; break;
            case Job.Soldier: Guard(p, ref b); return;
        }
        if (Haul(p, ref b) || Build(p, ref b)) return; Relax(p, ref b);
    }

    /// <summary>What comes after arriving somewhere or after some time at it. True when the same task goes on.</summary>
    private bool Finish(Person p, ref BodyView b)
    {
        switch (p.Doing)
        {
            case Doings.Walking: p.Doing = Doings.Nothing; return false;
            case Doings.Eating:
                if (p.To < 0) return false; { var s = _w.Stores[p.To]; p.To = -1; s.Promised[_bread]--; if (s.Take(_bread, 1) == 1) { _w.Ledger.Eaten[_bread]++; p.Food = Math.Min(100, p.Food + 45); } Do(ref b, Act.Feed); p.Timer = _d.Range(30, 60); p.Company = Math.Min(100, p.Company + 12); return true; }
            case Doings.Fetching:
            {
                var s = _w.Stores[p.From]; s.Promised[p.Item] -= p.Amount; var got = s.Take(p.Item, p.Amount); if (p.ToSite) _comingToSites[p.Item] -= p.Amount - got; else _w.Stores[p.To].Coming[p.Item] -= p.Amount - got;
                p.Amount = got; p.From = -1; if (got == 0) { p.To = p.Site = -1; return false; }
                b.Load = new Cargo((ushort)p.Item, (ushort)got); Do(ref b, Act.Lift); p.Doing = Doings.Bringing; Fetched += got; var ok = p.ToSite ? NextSite(p, ref b) : Go(p, b, _w.Stores[p.To].Thing);
                if (!ok) { Drop(p); return false; } return true;
            }
            case Doings.Bringing:
                if (!p.ToSite) { var s = _w.Stores[p.To]; s.Coming[p.Item] -= p.Amount; s.Put(p.Item, p.Amount); p.To = -1; b.Load = default; Do(ref b, Act.Lift); p.Timer = 1; p.Doing = Doings.Nothing; return true; }
                Unload(p, ref b); if (p.Amount > 0 && NextSite(p, ref b)) return true; Drop(p); return false;
            case Doings.ToDressing: { var s = _w.Stores[p.From]; s.Promised[p.Item]--; p.From = -1; if (s.Take(p.Item, 1) == 0) { LetGo(p); return false; } b.Load = new Cargo((ushort)p.Item, 1); Do(ref b, Act.Lift); p.Doing = Doings.ToHurt; return true; }
            case Doings.ToHurt:
            {
                var q = All[p.Helps]; if (q.Dead || !q.Hurt) { LetGo(p); return false; } ref var qb = ref _world.Bodies.Of(q.Body); if (Math.Abs(qb.X - b.X) + Math.Abs(qb.Z - b.Z) > 3.2 && GoTile(p, b, _m.Tx(qb.X), _m.Tx(qb.Z))) return true;
                b.Yaw = b.AimYaw = MathF.Atan2((float)(qb.X - b.X), (float)(qb.Z - b.Z)); Do(ref b, Act.Work); p.Timer = 14; p.Doing = Doings.Healing; return true;
            }
            case Doings.Healing: { var q = All[p.Helps]; if (b.Load.Any) { _w.Ledger.Eaten[b.Load.Item] += b.Load.Amount; b.Load = default; } q.Hurt = false; if (!q.Dead) { _world.Bodies.Of(q.Body).Health = 1; q.Remember(Day, $"mended by {p.Name}"); } LetGo(p); return false; }
            case Doings.ToDead: { var q = All[p.Helps]; if (!_world.Bodies.Here(q.Body)) { LetGo(p); return false; } _world.Bodies.Of(q.Body).Carrier = p.Body; Do(ref b, Act.Lift); p.Doing = Doings.ToGrave; if (Go(p, b, q.Grave)) return true; LetGo(p); return false; }
            case Doings.ToGrave: { var q = All[p.Helps]; q.Buried = true; _world.Bodies.Remove(q.Body); Face(ref b, q.Grave); Do(ref b, Act.Work); p.Timer = 25; p.Doing = Doings.Burying; Chronicle.Add($"day {Day}: {q.Name} is buried by {p.Name}"); p.Remember(Day, $"buried {q.Name}"); return true; }
            case Doings.Burying: p.Helps = -1; return false;
            case Doings.Building: return Labour(p, ref b);
            case Doings.Studying: return StudyOn(p, ref b);
            default: return false;
        }
    }
    /// <summary>Lets go of a promise to bring something. What is in the hands is put away next.</summary>
    private void Drop(Person p) { if (p.ToSite) _comingToSites[p.Item] -= p.Amount; else if (p.To >= 0) _w.Stores[p.To].Coming[p.Item] -= p.Amount; p.To = p.Site = -1; p.ToSite = false; p.Doing = Doings.Nothing; }
    private void PutAway(Person p, ref BodyView b)
    {
        var best = -1; var bd = double.MaxValue; for (var s = 0; s < _w.Stores.Count; s++) { var q = _w.Stores[s]; if (q.Only > 0 && q.Only != b.Load.Item || q.Total + b.Load.Amount > q.Cap || _w.Of(q.Thing).Does != Does.Store) continue; var d = Far(b, q.Thing); if (d < bd) { bd = d; best = s; } }
        if (best < 0) { _w.Ledger.Lost[b.Load.Item] += b.Load.Amount; b.Load = default; return; }
        p.Item = b.Load.Item; p.Amount = b.Load.Amount; p.To = best; p.ToSite = false; _w.Stores[best].Coming[p.Item] += p.Amount; p.Doing = Doings.Bringing; if (!Go(p, b, _w.Stores[best].Thing)) { b.X = _m.Wx(_square.X); b.Z = _m.Wx(_square.Z); p.Timer = 2; }
    }
    private double Far(in BodyView b, int thing) { var t = _w.Things[thing]; return Math.Abs(_m.Wx(t.X + t.W * 0.5) - b.X) + Math.Abs(_m.Wx(t.Z + t.H * 0.5) - b.Z); }
    private int Nearest(in BodyView b, int item, int least, bool shops = false)
    {
        var best = -1; var bd = double.MaxValue;
        for (var s = 0; s < _w.Stores.Count; s++) { var q = _w.Stores[s]; if (q.Spare(item) < least || q.Want[item] > 0 && !shops) continue; var d = Far(b, q.Thing) - Math.Min(40, q.Spare(item)); if (d < bd) { bd = d; best = s; } }
        return best;
    }

    // ---- food, rest, friends ----
    private bool Eat(Person p, ref BodyView b)
    {
        var mess = -1; for (var s = 0; s < _w.Stores.Count; s++) if (_w.Of(_w.Stores[s].Thing).Does == Does.Mess && _w.Stores[s].Spare(_bread) > 0) mess = s; if (mess < 0) mess = Nearest(b, _bread, 1, true);
        if (mess < 0) { p.Food = Math.Max(0, p.Food - 8); return false; }
        _w.Stores[mess].Promised[_bread]++; p.To = mess; p.Doing = Doings.Eating; if (Go(p, b, _w.Stores[mess].Thing)) return true; _w.Stores[mess].Promised[_bread]--; p.To = -1; p.Doing = Doings.Nothing; return false;
    }
    private void Sleep(Person p, ref BodyView b)
    {
        if (p.Home < 0) p.Home = FindBed(); p.Doing = Doings.Sleeping; if (p.Home >= 0 && Far(b, p.Home) > 12 && Go(p, b, p.Home)) { p.Doing = Doings.Walking; return; }
        p.Rest = Math.Min(100, p.Rest + (p.Home >= 0 ? 12 : 5)); Do(ref b, Act.Idle); p.Timer = Hour < _dawn ? 5 : _d.Range(60, 90);
    }
    private readonly Dictionary<int, int> _sleepers = [];
    private int FindBed()
    {
        _sleepers.Clear(); foreach (var q in All) if (!q.Dead && q.Home >= 0) _sleepers[q.Home] = _sleepers.GetValueOrDefault(q.Home) + 1; var best = -1;
        for (var t = 0; t < _w.Count; t++) { if (!_w.Things[t].Live || _w.Of(t).Beds == 0 || _sleepers.GetValueOrDefault(t) >= _w.Of(t).Beds) continue; if (best < 0 || _w.Of(t).Does == Does.House) best = t; if (_w.Of(t).Does == Does.House) break; }
        return best;
    }
    /// <summary>When a new house stands, people move out of the lander.</summary>
    public void MoveHouse() { foreach (var p in All) if (!p.Dead && (p.Home < 0 || _w.Of(p.Home).Does != Does.House)) p.Home = -1; foreach (var p in All) if (!p.Dead && p.Home < 0) p.Home = FindBed(); }
    private void Relax(Person p, ref BodyView b)
    {
        p.Doing = Doings.Walking; Person? f = p.Friend >= 0 ? All[p.Friend] : null; int x, z;
        if (f is { Dead: false } && _world.Bodies.Here(f.Body) && _d.Chance(0.4f)) { ref var fb = ref _world.Bodies.Of(f.Body); x = _m.Tx(fb.X) + _d.Below(3) - 1; z = _m.Tx(fb.Z) + _d.Below(3) - 1; } else { x = _square.X + _d.Below(26) - 13; z = _square.Z + _d.Below(9) - 4; }
        p.Company = Math.Min(100, p.Company + 2); p.Rest = Math.Min(100, p.Rest + 2); if (_m.In(x, z) && _m.Cost[_m.At(x, z)] != 0 && _d.Chance(0.5f) && GoTile(p, b, x, z)) return; Do(ref b, Act.Idle); p.Timer = _d.Range(12, 40); p.Doing = Doings.Resting;
    }

    // ---- standing at things ----
    private bool Tend(Person p, ref BodyView b)
    {
        var n = 0; for (var k = 0; k < 3; k++) if (p.Tends[k] >= 0) n++; if (n == 0) return false; do p.Tending = (p.Tending + 1) % 3; while (p.Tends[p.Tending] < 0);
        var until = _world.Tick + 150 * World.Second; for (var k = 0; k < 3; k++) { var t = p.Tends[k]; if (t < 0) continue; var s = _w.Things[t].Slot; if (_w.Of(t).Does == Does.Machine) { _w.Machines[s].MindedUntil = until; _w.Machines[s].Skill = p.Work; } else if (_w.Of(t).Does == Does.Extractor) { _w.Extractors[s].MindedUntil = until; _w.Extractors[s].Skill = p.Work; } }
        var at = p.Tends[p.Tending]; p.Rest = Math.Max(0, p.Rest - 0.8f); if (Far(b, at) > 9 && Go(p, b, at)) { p.Doing = Doings.Walking; p.Tending = (p.Tending + 2) % 3; return true; }
        p.Doing = Doings.Tending; Face(ref b, at); Do(ref b, Act.Work); p.Timer = _d.Range(25, 55); return true;
    }
    private bool Place(Person p, ref BodyView b, Does does, Doings doing, Act act, float time)
    {
        for (var t = 0; t < _w.Count; t++) { if (!_w.Things[t].Live || _w.Of(t).Does != does) continue; if (Far(b, t) > 14) { p.Doing = Doings.Walking; return Go(p, b, t); } p.Doing = doing; Face(ref b, t); Do(ref b, act); p.Timer = time; return true; }
        return false;
    }
    /// <summary>The medic fetches a dressing and takes it to whoever is hurt, where they are.</summary>
    private bool Mend(Person p, ref BodyView b)
    {
        for (var i = 0; i < All.Count; i++)
        {
            var q = All[i]; if (!q.Hurt || q.Dead || q.Helper >= 0 || q == p) continue; var s = Nearest(b, _dressing, 1, true); if (s < 0) return false; p.Item = _dressing; p.From = s; p.Helps = i; q.Helper = p.Body; _w.Stores[s].Promised[_dressing]++; p.Doing = Doings.ToDressing;
            if (Go(p, b, _w.Stores[s].Thing)) return true; _w.Stores[s].Promised[_dressing]--; p.From = -1; LetGo(p); return false;
        }
        return false;
    }
    private readonly int _dressing;
    /// <summary>Goes for one of ours who lies dead and has a grave ready, carries them there and lays them in it.</summary>
    private bool Fetches(Person p, ref BodyView b)
    {
        for (var i = 0; i < All.Count; i++) { var q = All[i]; if (!q.Dead || q.Buried || q.Grave < 0 || q.Helper >= 0 || !_world.Bodies.Here(q.Body)) continue; p.Helps = i; q.Helper = p.Body; p.Doing = Doings.ToDead; ref var d = ref _world.Bodies.Of(q.Body); if (GoTile(p, b, _m.Tx(d.X), _m.Tx(d.Z))) return true; LetGo(p); return false; }
        return false;
    }
    /// <summary>Stops seeing to somebody; another may.</summary>
    private void LetGo(Person p)
    {
        if (p.Helps >= 0) { var q = All[p.Helps]; if (q.Helper == p.Body) q.Helper = -1; if (q.Dead && !q.Buried && _world.Bodies.Here(q.Body)) _world.Bodies.Of(q.Body).Carrier = -1; } p.Helps = -1; p.Doing = Doings.Nothing;
    }
    private bool Study(Person p, ref BodyView b)
    {
        if (PackWanted is null || PackWanted() is var want && want <= 0) return false; if (!Place(p, ref b, Does.Study, Doings.Studying, Act.Work, 46)) return false; return true;
    }
    private bool StudyOn(Person p, ref BodyView b)
    {
        var want = PackWanted?.Invoke() ?? 0; if (want <= 0) return false; foreach (var s in _w.Stores) if (_w.Of(s.Thing).Does == Does.Study && s.Spare(want) > 0) { s.Take(want, 1); _w.Ledger.Used[want]++; PackUsed?.Invoke(want); p.Rest = Math.Max(0, p.Rest - 0.6f); return false; }
        return false;
    }

    // ---- soldiers, in quiet times ----
    private bool Arm(Person p, ref BodyView b)
    {
        var s = Nearest(b, _rifle, 1, true); if (s < 0) return false; if (Far(b, _w.Stores[s].Thing) > 16) { p.Doing = Doings.Walking; return Go(p, b, _w.Stores[s].Thing); }
        _w.Stores[s].Take(_rifle, 1); _w.Ledger.Eaten[_rifle]++; p.Rifle = true; b.Kind = (ushort)_kindSoldier; b.Look = 0; var k = Nearest(b, _kit, 1, true); if (k >= 0) { _w.Stores[k].Take(_kit, 1); _w.Ledger.Eaten[_kit]++; p.Kit = true; }
        p.Remember(Day, "took a rifle"); p.Timer = 3; return true;
    }
    /// <summary>The short walls of bags that stand: one guard to each.</summary>
    public readonly List<int> PostThings = []; private int _postsSeen;
    private void Guard(Person p, ref BodyView b)
    {
        for (; _postsSeen < _w.Count; _postsSeen++) if (_w.Of(_postsSeen) is { Does: Does.Watch, Name: "trench_bags" }) _postPlans.Add(_postsSeen); for (var i = _postPlans.Count - 1; i >= 0; i--) if (_w.Things[_postPlans[i]].Live) { PostThings.Add(_postPlans[i]); _postPlans.RemoveAt(i); }
        if (Hour is > 300 and < 520 && !p.NightWatch)   // drill, in ranks on the square
        {
            p.Post = -1; int x = _square.X - 24 + p.Body % 6 * 2, z = _square.Z + 2 + p.Body / 6 % 4 * 2; if (Math.Abs(_m.Wx(x) - b.X) + Math.Abs(_m.Wx(z) - b.Z) > 3 && GoTile(p, b, x, z)) { p.Doing = Doings.Walking; return; }
            p.Doing = Doings.Drilling; b.Yaw = b.AimYaw = -MathF.PI / 2; Do(ref b, (int)(Hour / 12) % 3 == 0 ? Act.Aim : Act.Idle); p.Timer = 4; return;
        }
        if (p.Post < 0 && PostThings.Count > 0 || p.Post >= 0 && _world.Tick - p.PostSince > 600 * World.Second) // a place nobody has; after a while somebody else's turn
        {
            p.Post = -1; p.PostSince = _world.Tick; var from = _d.Below(Math.Max(1, PostThings.Count)); for (var k = 0; k < PostThings.Count && p.Post < 0; k++) { var t = PostThings[(from + k) % PostThings.Count]; var free = true; foreach (var q in All) if (q.Post == t && !q.Dead && q != p) { free = false; break; } if (free) p.Post = t; }
        }
        if (p.Post < 0) { if (PostThings.Count > 0 && _d.Chance(0.6f)) { var t = _w.Things[PostThings[_d.Below(PostThings.Count)]]; int tx = t.X + 4 + _d.Below(4), tz = t.Z - 4 + _d.Below(9); if (_m.In(tx, tz) && _m.Cost[_m.At(tx, tz)] != 0 && GoTile(p, b, tx, tz)) { p.Doing = Doings.Walking; return; } } Relax(p, ref b); return; }   // walks the round behind the posts
        var wall = _w.Things[p.Post]; double px = _m.Wx(wall.X + 1.15), pz = _m.Wx(wall.Z + 1); if (Math.Abs(px - b.X) + Math.Abs(pz - b.Z) > 2.2 && GoTile(p, b, wall.X + 1, wall.Z)) { p.Doing = Doings.Walking; return; }
        b.X += (px - b.X) * 0.5; b.Z += (pz - b.Z) * 0.5; p.Doing = Doings.Guarding; p.Look += Math.Clamp(_d.Range(-0.9f, 0.9f) - p.Look, -0.35f, 0.35f); b.Yaw = b.AimYaw = -MathF.PI / 2 + p.Look; Do(ref b, Act.Idle); p.Timer = _d.Range(2, 6); p.Rest = Math.Max(0, p.Rest - 0.06f);   // looks slowly from side to side
    }
    private readonly List<int> _postPlans = [];

    // ---- carrying ----
    private bool Haul(Person p, ref BodyView b)
    {
        int bestTo = -1, bestFrom = -1, bestItem = 0; var bs = 0.0;
        for (var s = 0; s < _w.Stores.Count; s++)
        {
            var q = _w.Stores[s]; if (_w.Of(q.Thing).Does is Does.Store) continue;
            for (var i = 1; i < q.Want.Length; i++)
            {
                if (q.Want[i] == 0) continue; var lack = q.Want[i] - q.Has[i] - q.Coming[i]; if (lack <= 0 || lack < Math.Min(8, q.Want[i] / 3)) continue; var from = Nearest(b, i, 1); if (from < 0 || _w.Stores[from].Spare(i) < Math.Min(lack, Math.Min(6, q.Want[i] / 3))) continue;
                var score = lack / (double)q.Want[i] * 100 / (20 + Far(b, _w.Stores[from].Thing)); if (score > bs) { bs = score; bestTo = s; bestFrom = from; bestItem = i; }
            }
        }
        if (bestTo < 0) return false; var d = _w.Stores[bestTo]; var n = Math.Min(Math.Min(_carry, _w.Stores[bestFrom].Spare(bestItem)), d.Want[bestItem] - d.Has[bestItem] - d.Coming[bestItem]);
        p.Item = bestItem; p.Amount = n; p.From = bestFrom; p.To = bestTo; p.ToSite = false; _w.Stores[bestFrom].Promised[bestItem] += n; d.Coming[bestItem] += n; p.Doing = Doings.Fetching; if (Go(p, b, _w.Stores[bestFrom].Thing)) return true;
        _w.Stores[bestFrom].Promised[bestItem] -= n; d.Coming[bestItem] -= n; p.From = p.To = -1; p.Doing = Doings.Nothing; return false;
    }

    // ---- building ----
    private bool Build(Person p, ref BodyView b)
    {
        var order = Plans?.Order; if (order is null) return false; while (FirstOpen < order.Count && (_w.Things[order[FirstOpen]].Live || _w.Things[order[FirstOpen]].Gone)) FirstOpen++;
        int end = Math.Min(order.Count, FirstOpen + Window), site = -1; var bd = double.MaxValue; Span<int> lack = stackalloc int[12]; Span<int> item = stackalloc int[12]; Span<int> first = stackalloc int[12]; var kinds = 0;
        for (var k = FirstOpen; k < end; k++)
        {
            var id = order[k]; ref var t = ref _w.Things[id]; if (t.Live || t.Gone) continue; var c = _w.Of(id).Cost; var all = true;
            for (var j = 0; j < c.Length; j++)
            {
                var n = c[j].Count - t.Got[j]; if (n <= 0) continue; all = false; var q = 0; while (q < kinds && item[q] != c[j].Item) q++; if (q == kinds) { if (kinds == 12) continue; item[kinds] = c[j].Item; lack[kinds] = 0; first[kinds++] = id; }
                lack[q] += n;
            }
            if (all && t.Coming[0] == 0) { var d = Far(b, id) + (k - FirstOpen) * 0.5; if (d < bd) { bd = d; site = id; } }
        }
        if (site >= 0) { p.Site = site; _w.Things[site].Coming[0] = p.Body + 1; p.Doing = Doings.Building; if (Far(b, site) < 7 || Go(p, b, site)) return true; _w.Things[site].Coming[0] = 0; p.Site = -1; p.Doing = Doings.Nothing; return false; }
        for (var q = 0; q < kinds; q++)
        {
            var need = lack[q] - _comingToSites[item[q]]; if (need <= 0) continue; var from = Nearest(b, item[q], Math.Min(need, 4)); if (from < 0) from = Nearest(b, item[q], 1); if (from < 0) continue;
            var n = Math.Min(Math.Min(_carry, need), _w.Stores[from].Spare(item[q])); p.Item = item[q]; p.Amount = n; p.From = from; p.ToSite = true; p.Site = first[q]; p.To = -1; _w.Stores[from].Promised[p.Item] += n; _comingToSites[p.Item] += n; p.Doing = Doings.Fetching;
            if (Go(p, b, _w.Stores[from].Thing)) return true; _w.Stores[from].Promised[p.Item] -= n; _comingToSites[p.Item] -= n; p.From = p.Site = -1; p.ToSite = false; p.Doing = Doings.Nothing;
        }
        return false;
    }
    /// <summary>The nearest site for what is in the hands, of the oldest plan that wants it: half-finished lines are no use to anybody.</summary>
    private bool NextSite(Person p, ref BodyView b)
    {
        var order = Plans!.Order; int best = -1, group = -1; var bd = double.MaxValue;
        for (int k = FirstOpen, end = Math.Min(order.Count, FirstOpen + Window); k < end; k++)
        {
            var id = order[k]; ref var t = ref _w.Things[id]; if (t.Live || t.Gone || group >= 0 && t.Group != group) continue; var c = _w.Of(id).Cost;
            for (var j = 0; j < c.Length; j++) if (c[j].Item == p.Item && t.Got[j] < c[j].Count) { group = t.Group; var d = Far(b, id); if (d < bd) { bd = d; best = id; } }
        }
        if (best < 0) return false; p.Site = best; return Far(b, best) < 7 || Go(p, b, best);
    }
    private void Unload(Person p, ref BodyView b)
    {
        var order = Plans!.Order; var group = _w.Things[p.Site].Group;
        for (int k = FirstOpen, end = Math.Min(order.Count, FirstOpen + Window); k < end && p.Amount > 0; k++)
        {
            var id = order[k]; if (_w.Things[id].Live || _w.Things[id].Gone || _w.Things[id].Group != group || Far(b, id) > 9 && id != p.Site) continue; var n = _w.Deliver(id, p.Item, p.Amount); p.Amount -= n; _comingToSites[p.Item] -= n;
        }
        b.Load = p.Amount > 0 ? new Cargo((ushort)p.Item, (ushort)p.Amount) : default; Do(ref b, Act.Lift); p.Timer = 1;
    }
    private bool Labour(Person p, ref BodyView b)
    {
        var site = p.Site; if (site < 0) return false; if (Far(b, site) > 14) { _w.Things[site].Coming[0] = 0; p.Site = -1; return false; }
        Face(ref b, site); Do(ref b, Act.Work); if (!_w.Things[site].Live && !_w.Things[site].Gone && !_w.Labour(site, 0.5f * p.Work)) { p.Timer = 0.5f; return true; }
        BuiltByHand++; _w.Things[site].Coming[0] = 0; p.Site = -1; p.Rest = Math.Max(0, p.Rest - 0.1f); return false;
    }

    // ---- how they feel ----
    private void Feel(Person p)
    {
        p.Food = Math.Max(0, p.Food - 0.55f); p.Company = Math.Max(0, p.Company - 0.25f); p.Rest = Math.Max(0, p.Rest - 0.25f); p.Peace = Math.Clamp(p.Peace + (_unburied > 0 ? -0.05f * _unburied : 0.08f), 0, 90); var target = 55 + Math.Min(35, _armed * 2); p.Safety += (target - p.Safety) * 0.05f;
        if (p.Job is Job.Minder or Job.Miner or Job.Builder && p.Doing is Doings.Tending or Doings.Building && _d.Chance((float)(_accident * 20 / DaySeconds * (p.Rest < 25 ? 4 : 1) * 1.7)))
        {
            ref var b = ref _world.Bodies.Of(p.Body); if (_d.Chance(0.2f)) { _world.Kill(p.Body); Died(p, "killed in an accident"); return; }
            p.Hurt = true; b.Health = 0.5f; Chronicle.Add($"day {Day}: {p.Name}, {p.Job}, was hurt at work"); p.Remember(Day, "hurt at work");
        }
    }
    private int _unburied, _armed;
    public void Count() { _unburied = 0; _armed = 0; foreach (var p in All) { if (p.Dead && !p.Buried) _unburied++; if (!p.Dead && p.Rifle) _armed++; } }
    private void Died(Person p, string how)
    {
        if (p.Dead) return; p.Dead = true; Living--; Deaths++; Chronicle.Add($"day {Day}: {p.Name}, {p.Job}, {how}"); ref var b = ref _world.Bodies.Of(p.Body); _world.Claim(p.Body);
        if (p.Doing == Doings.Eating && p.To >= 0) _w.Stores[p.To].Promised[_bread]--; if (p.Doing == Doings.Fetching) { _w.Stores[p.From].Promised[p.Item] -= p.Amount; if (p.ToSite) _comingToSites[p.Item] -= p.Amount; else _w.Stores[p.To].Coming[p.Item] -= p.Amount; } else if (p.Doing == Doings.Bringing) Drop(p);
        if (p.Doing == Doings.ToDressing && p.From >= 0) _w.Stores[p.From].Promised[_dressing]--; if (p.Helps >= 0) LetGo(p); p.Helper = -1; p.Post = -1; if (p.Doing == Doings.Building && p.Site >= 0) _w.Things[p.Site].Coming[0] = 0; if (b.Load.Any) { _w.Ledger.Lost[b.Load.Item] += b.Load.Amount; b.Load = default; } p.Doing = Doings.Nothing;
        foreach (var q in All) if (!q.Dead) { var near = q.Friend >= 0 && All[q.Friend] == p; q.Peace = Math.Max(0, q.Peace - (near ? 30 : 3)); if (near) q.Remember(Day, $"lost {p.Name}"); }
    }
    public void Tally(long[] held) { foreach (var p in All) if (!p.Dead) { var l = _world.Bodies.Of(p.Body).Load; if (l.Any) held[l.Item] += l.Amount; } }
    public (long Searches, long Opened) Paths => (_find.Searches, _find.Opened);
}
