using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

/// <summary>v034-sky (B03, B17): one crewed post: a Sky gun's or a Gun nest's crew and its gun. Kind: 0 never used, 1 a Sky gun, 2 a Gun nest (MountView's Kind). Missing: no building has
/// it now (its men, if any are left, walk back aboard the ship). Broken: the crew broke and ran (they don't rally by nerve until quiet). X, Z, Yaw: where the building stands and faces.
/// First, Count: its squad's bodies. Rounds: ready rounds by the gun (a Sky gun's rounds; a Gun nest's cartridges not yet in belts). Building, Slot: the building's Number and its place in
/// the war's list. BugAt: the tick a seen bug was last near; ShotAt: its last shot. RallyX, RallyZ: where a broken crew runs. Mount: the gun's turning mount (a nest's gun turns on it too).</summary>
internal sealed class Post
{
    public byte Kind; public bool Missing = true, Broken; public float X, Z, Yaw; public int First, Count, Rounds, Building = -1, Slot = -1, BugAt = -100000, ShotAt = -100000; public float RallyX, RallyZ;
    public SkyMount Mount = new();
    /// <summary>v0.3.5 (v035-orders, C11): Crew it again. Owed: a new crew is paid for and waits for free places in the list; OwedFood: what was paid (given back if the post falls first);
    /// Coming: the new crew walks out from the ship (they run at recrew.walk); Refused, RefusedAt: why the last Crew it again was refused (1 still crewed, 2 needs homes, 3 not enough food) and when.</summary>
    public bool Owed, Coming; public int OwedFood; public byte Refused; public int RefusedAt = -100000;
}

// v034-sky (B03, B17): the post-crew list (the Sky guns' and Gun nests' crews, squads after the gangs), posting, crew work, supply. Made by the v0.3.4 contract with the answers that change
// nothing; owned by v034-sky from then on.
// - war.json crews.posts squads of crews.postSize men are raised in MusterWar after the gangs (Trade.Crew, Order.Guns), each with a Post. A finished Sky gun or Gun nest takes the first
//   post nobody holds (every man of it dead and gone) and its crew stand up there, as a gun pit's do (SetGun). A fallen one frees its post: the men left walk back aboard the ship.
// - They see with the side's eyes, break and run and rescue their wounded by the gun crews' rules (FootCrews.cs: CrewNerve, CrewRescueAt).
// - A Sky gun's crew stand under its hood at posts that turn with it (war.json skyGun.posts, in the mount's frame): the layer at the hand wheels, the loader at the clips, the spotter at
//   the slot. While the building stands, the hood hides them from the Mourners' eyes (HoodHides), takes the stones its fire calls down (HoodFired: the hood goes in the ports ring) and
//   most of a blast (HoodShield). A Gun nest's crew are open to the sky: its gunner works the gun (BattleSim.War.Nest.cs), its loader feeds the belts.
// - Supply: the stack by the gun (row holds) is filled by a crewman's runs from a store within supply.gunStackFrom, as a gun pit's; each Shells good is skyGun.perShell rounds for the
//   Sky gun, each Cartridges good supply.roundsPerCrate rounds of belts for the nest.
// Nothing here allocates once the war runs.
public sealed partial class BattleSim
{
    private const byte PostSky = 1, PostNest = 2;
    /// <summary>The posts (crews.posts of them in a war; a battle has none). Saved.</summary>
    private Post[] _posts = [];
    /// <summary>The post in the player's hands (a Sky gun by hand, a Gun nest by hand), or -1.</summary>
    [Save.Made("the player's hands: held state")] private int _steerPost = -1;
    private const string PostNoRoom = "No room for more posts", PostNoCrew = "No crew", PostCrewComing = "Crew coming", /* v0.3.5 (v035-orders, C11) */ PostCrewRan = "Crew ran", PostNoCartridges = "No cartridges near", PostWaitingCartridges = "Waiting for cartridges";
    /// <summary>"Most posts: n of m", made once for each m (CanBuild asks it from the window every frame).</summary>
    private static string?[] s_postsFull = [];

    /// <summary>The first post squad (they are the last squads of all).</summary>
    private int FirstPostSquad => _squads.Length - _postSquads;
    /// <summary>A post crew's squad (Infantry + tubes + gangs .. + _postSquads).</summary>
    private bool IsPostCrew(Squad q) => _postSquads > 0 && q.I >= FirstPostSquad && q.I < _squads.Length;
    /// <summary>The post of a squad number, or -1.</summary>
    private int PostOfGroup(int group) { var k = group - FirstPostSquad; return _postSquads > 0 && (uint)k < (uint)_posts.Length && group < _squads.Length ? k : -1; }
    /// <summary>A post crew broken as one (CrewBroken's mirror).</summary>
    private bool PostBroken(Squad q) { var k = IsPostCrew(q) ? PostOfGroup(q.I) : -1; return k >= 0 && _posts[k].Broken; }
    /// <summary>The post in the player's hands is k.</summary>
    private bool SteeredPost(int k) => _steerI >= 0 && k >= 0 && _steerPost == k && _steerMode is SteerMode.Sky or SteerMode.Nest;

    /// <summary>The building a post serves, standing or not (null: none).</summary>
    private Structure? PostBuilding(Post p)
    {
        if (_w is not { } w || p.Missing || p.Building < 0) return null; var list = w.Buildings;
        if ((uint)p.Slot < (uint)list.Count && list[p.Slot].Number == p.Building) return list[p.Slot];
        for (var k = 0; k < list.Count; k++) if (list[k].Number == p.Building) { p.Slot = k; return list[k]; }
        return null;
    }
    private bool PostStands(Post p) => PostBuilding(p) is { Stands: true };

    /// <summary>His job at the post: how many able men stand before him in the crew (Sky gun: layer, loader, spotter; Gun nest: gunner, loader); more stand behind the last.</summary>
    private int PostJob(Post p, int i) { var n = 0; for (var m = p.First; m < i && m < p.First + p.Count; m++) if (_b[m].Able) n++; return n; }
    /// <summary>How many of the post's crew are able and not running; first: the first of them (the layer, the gunner), or -1.</summary>
    private int PostCrewAble(Post p, out int first)
    {
        var n = 0; first = -1; for (var i = p.First; i < p.First + p.Count; i++) { ref readonly var b = ref _b[i]; if (!b.Able || b.Broken || b.Role != Role.Crew) continue; n++; if (first < 0) first = i; }
        return n;
    }
    /// <summary>The way the post's gun points now (the Sky gun's hood, the nest's gun): the frame its men's posts turn in.</summary>
    private static float PostYaw(Post p) => float.IsFinite(p.Mount.Yaw) ? p.Mount.Yaw : p.Yaw;
    /// <summary>Where job stands at post p and which way he faces (war.json skyGun.posts, gunNest.posts: [left, ahead, turn degrees] in the gun's frame, as the gun crews' posts).</summary>
    private (float X, float Z, float Yaw) PostSpot(Post p, int job)
    {
        var posts = p.Kind == PostSky ? _d.SkyGun.Posts : _d.GunNest.Posts; var many = posts?.Length ?? 0; var extra = many > 0 && job >= many ? job - many + 1 : 0;
        var row = many > 0 ? posts![Math.Clamp(job, 0, many - 1)] : null;
        float left = row is { Length: > 0 } ? row[0] : 0, ahead = (row is { Length: > 1 } ? row[1] : -1) - extra * 0.8f, turn = row is { Length: > 2 } ? row[2] * (MathF.PI / 180) : 0;
        var yaw = PostYaw(p); var (s, c) = MathF.SinCos(yaw); return (p.X + left * c + ahead * s, p.Z - left * s + ahead * c, yaw + turn);
    }

    // ---- Posting (Finish, Wreck, CanBuild)

    /// <summary>Finish: a Sky gun or a Gun nest of ours gets its crew: the first post nobody holds (as SetGun gives a pit its tube).</summary>
    partial void PostFinished(Structure s)
    {
        if (_w is null || s.Side != Side.Humans) return; var d = KindOf(s); if (d.Does is not (Purpose.SkyGun or Purpose.GunNest) || s.Post >= 0) return;
        var k = -1; for (var n = 0; n < _posts.Length && k < 0; n++) if (_posts[n].Missing && Empty(_posts[n].First, _posts[n].Count)) k = n;
        if (k < 0) { s.Why = PostNoRoom; return; }
        var p = _posts[k]; var sky = d.Does == Purpose.SkyGun; var m = _d.SkyGun.M;
        p.Kind = sky ? PostSky : PostNest; p.Missing = false; p.Broken = false; p.X = s.X; p.Z = s.Z; p.Yaw = s.Yaw; p.Building = s.Number; p.Slot = s.Slot; p.Rounds = 0; p.BugAt = p.ShotAt = -100000; p.RallyX = p.RallyZ = float.NaN;
        p.Mount = new SkyMount { Yaw = s.Yaw, Pitch = sky ? Math.Clamp(30, m.Least, m.Most) * (MathF.PI / 180) : 0, Barrels = (byte)Math.Clamp(sky ? m.Barrels : 1, 1, 8) };
        s.Post = k; s.Crew = 0; p.Owed = p.Coming = false; p.OwedFood = 0; p.Refused = 0; StandCrew(k, s, false);
    }

    /// <summary>A post's crew raised in its squad's places (they must be free: every body dead and gone): at the post (a new post, PostFinished), or v0.3.5 (v035-orders, C11) at the
    /// ship's side nearest the post, from where they run to it (Crew it again). One thread.</summary>
    private void StandCrew(int k, Structure s, bool atShip)
    {
        var p = _posts[k]; var d = KindOf(s); var sky = p.Kind == PostSky; var q = _squads[FirstPostSquad + k]; var crew = Math.Clamp(d.Crew, 1, q.Count); q.Used = crew; q.RallyX = q.RallyZ = float.NaN;
        float ox = 0, oz = 0, ax = 0, az = 0; if (atShip) { var ship = _w!.Ship; var sd = KindOf(ship); float dx = p.X - ship.X, dz = p.Z - ship.Z, dd = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz)); var reach = MathF.Max(sd.HalfWide, sd.HalfDeep) + 2; ox = ship.X + dx / dd * reach; oz = ship.Z + dz / dd * reach; ax = dz / dd; az = -dx / dd; }
        q.X = atShip ? ox : s.X; q.Z = atShip ? oz : s.Z;
        for (var j = 0; j < crew; j++)
        {
            var i = q.First + j; var (x, z, yaw) = PostSpot(p, j); q.PostX[j] = x; q.PostZ[j] = z; q.PostNode[j] = -1;
            _b[i] = Person(NewId(i), q.I, j, Role.Crew, 1); if (!sky && j == 0) { _b[i].Rounds = 0; _b[i].Mags = 0; } /* the nest's gunner: his belts come from the post (StepPosts) */
            if (atShip) { var off = (j - (crew - 1) * 0.5f) * 1.3f; Stand(ref _b[i], ox + ax * off, oz + az * off, -1); _b[i].Yaw = _b[i].AimYaw = MathF.Atan2(p.X - _b[i].X, p.Z - _b[i].Z); }
            else { Stand(ref _b[i], x, z, -1); _b[i].Yaw = _b[i].AimYaw = yaw; }
            SetPost(i);
        }
        Log(_b[q.First].Id, false, Side.Humans, Choice.Reinforce, Why.Ordered, s.X, s.Z, -1);
    }

    /// <summary>Wreck: the post is free again; whoever is left of its crew walks back aboard the ship (PostWork, StepPosts).</summary>
    partial void PostFell(Structure s)
    {
        if (s.Post < 0) return; var k = s.Post; s.Post = -1; if ((uint)k >= (uint)_posts.Length) return; var p = _posts[k];
        p.Missing = true; p.Rounds = 0; p.Broken = false; p.Mount.Firing = false; p.Mount.Target = -1; p.Building = -1; p.Slot = -1;
        if (p.Owed && p.OwedFood > 0) PayBack(Side.Humans, new Cost(0, 0, 0, p.OwedFood)); p.Owed = p.Coming = false; p.OwedFood = 0; // v0.3.5 (v035-orders, C11): a new crew paid for and not yet out: the food comes back
        for (var i = p.First; i < p.First + p.Count; i++) { ref var b = ref _b[i]; if (b.Able) { b.Broken = false; b.Target = -1; } }
    }

    /// <summary>CanBuild: every post taken: those standing and those being built ("Most posts: n of m").</summary>
    partial void PostsFull(BattleData.BuildingData d, ref string why)
    {
        if (why.Length > 0 || _w is not { } w || d.Does is not (Purpose.SkyGun or Purpose.GunNest)) return; var used = 0;
        foreach (var p in _posts) if (!p.Missing || !Empty(p.First, p.Count)) used++;
        foreach (var s in w.Buildings) if (s.Side == Side.Humans && !s.Ruin && s.Built < 1 && KindOf(s).Does is Purpose.SkyGun or Purpose.GunNest) used++;
        if (used < _posts.Length) return; var most = _posts.Length;
        var words = s_postsFull; if (words.Length <= most) { words = new string?[most + 1]; Array.Copy(s_postsFull, words, s_postsFull.Length); s_postsFull = words; }
        why = words[most] ??= $"Most posts: {most} of {most}";
    }

    // ---- The crew's work (Served, the body threads: writes only himself)

    /// <summary>Served, for a post crew's man: to his post, then his part of the work. A Gun nest's gunner fires the gun (NestGunner, BattleSim.War.Nest.cs).</summary>
    partial void PostWork(int i, ref Body b, Squad q, FxList fx)
    {
        var k = PostOfGroup(q.I); if (k < 0) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; } var p = _posts[k]; var kind = _d.Kinds[b.Kind];
        if (p.Missing || p.Kind == 0) { GoAboard(i, ref b); return; } // the post fell: back to the ship
        var job = PostJob(p, i); var (px, pz, face) = PostSpot(p, job); if ((uint)b.Slot < (uint)q.PostX.Length) { q.PostX[b.Slot] = px; q.PostZ[b.Slot] = pz; q.PostNode[b.Slot] = -1; }
        b.Job = BodyJob.Crew; var far = (b.X - px) * (b.X - px) + (b.Z - pz) * (b.Z - pz) > 16;
        if (!GoTo(i, ref b, px, pz, -1, (far ? kind.Run * (p.Coming ? Math.Clamp(_d.Recrew.Walk, 0.2f, 2) : 1) /* v0.3.5 (v035-orders, C11): a new crew from the ship */ : kind.Walk) * b.Pace, 0.25f)) { Do(ref b, far ? Act.Run : Act.Walk); return; }
        b.VX = b.VZ = 0;
        if (p.Kind == PostNest && job == 0) { NestGunner(i, ref b, q, p, fx); return; } // the gunner
        var act = Act.AtPost; var m = p.Mount; var on = m.Target >= 0 || m.Firing;
        if (p.Kind == PostSky) act = job switch { 0 => on ? Act.Lay : Act.AtPost, 1 => m.Firing ? Act.Load : Act.AtPost, _ => on ? Act.Spot : Act.AtPost };
        else { var g = p.First; while (g < p.First + p.Count && !_b[g].Able) g++; act = g < p.First + p.Count && g != i && _b[g].Reload > 0 ? Act.Work : Act.AtPost; } // the nest's loader: at the belt while the gunner changes it
        Do(ref b, act); b.Yaw = b.AimYaw = Turn(b.Yaw, face, 6 * Dt); if (p.Kind == PostSky && job >= 2) b.AimPitch = m.Pitch; // the spotter looks up along the guns
    }

    /// <summary>A man of a fallen post: back to the ship at a walk (StepPosts takes him aboard there).</summary>
    private void GoAboard(int i, ref Body b)
    {
        var ship = _w!.Ship; var d = KindOf(ship); b.Job = BodyJob.GoingHome; b.Target = -1;
        if (GoTo(i, ref b, ship.X, ship.Z, -1, _d.Kinds[b.Kind].Walk * b.Pace, MathF.Max(d.HalfWide, d.HalfDeep) + 3)) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); } else Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Walk);
    }

    // ---- Nerve and rescue (one thread)

    /// <summary>CrewTick's end, once a second: each post crew's nerve by the gun crews' rule.</summary>
    partial void PostCrewTick()
    {
        for (var k = 0; k < _posts.Length; k++)
        {
            var p = _posts[k]; var q = _squads[FirstPostSquad + k]; if (p.Missing || p.Kind == 0 || Standing(q) == 0) { p.Broken = false; continue; }
            CrewNerve(q, p.X, p.Z, ref p.Broken, ref p.BugAt, ref p.RallyX, ref p.RallyZ);
        }
    }

    /// <summary>CrewRescue for a post crew: one pulls a wounded mate out behind the post while it is quiet.</summary>
    partial void PostRescue(Squad q)
    {
        var k = PostOfGroup(q.I); if (k < 0) return; var p = _posts[k]; if (p.Missing || p.Kind == 0) return;
        CrewRescueAt(q, p.Mount.Firing || _tick - p.ShotAt < 60, p.Broken, p.BugAt, p.X, p.Z, p.Yaw);
    }

    // ---- Supply (one thread)

    /// <summary>MostOf for a Sky gun (shells) or a Gun nest (cartridges): its stack's room (its row's holds).</summary>
    private int PostRoom(Structure s, Good g) { var d = KindOf(s); return d.Does == Purpose.SkyGun ? g == Good.Shells ? Math.Max(0, d.Holds) : 0 : d.Does == Purpose.GunNest && g == Good.Cartridges ? Math.Max(0, d.Holds) : 0; }

    /// <summary>The supply step (once a second): the crew's count for the label, and the stack loads the gun (a Shells good is skyGun.perShell rounds; a Cartridges good supply.roundsPerCrate
    /// rounds of belts, while they fit under gunNest.rounds). Its word: why it is silent.</summary>
    partial void PostStack(Structure s)
    {
        if (s.Side != Side.Humans) return; if ((uint)s.Post >= (uint)_posts.Length) { s.Crew = 0; if (s.Why.Length == 0) s.Why = PostNoRoom; return; }
        var p = _posts[s.Post]; s.Crew = PostCrewAble(p, out _); var man = p.Kind == PostNest ? ManningSquad(s.Post) : -1; if (man >= 0) s.Crew++; /* v0.3.9 (v039-posts): a rifle squad's man works the gun */ var sky = p.Kind == PostSky; var g = sky ? Good.Shells : Good.Cartridges; var one = sky ? Math.Max(1, _d.SkyGun.PerShell) : Math.Max(1, _d.Supply.RoundsPerCrate);
        var most = sky ? Math.Max(one, _d.SkyGun.Rounds) : Math.Max(one, _d.GunNest.Rounds);
        if (p.Rounds + one <= most && s.Has[(int)g] - s.Going[(int)g] > 0) { s.Has[(int)g]--; _w!.Out[1, (int)g]++; p.Rounds += one; }
        var none = p.Rounds <= 0 && (sky || NestBelts(p) == 0 && (man < 0 || _manBelt[man] + _manSpare[man] == 0));
        s.Why = p.Owed || p.Coming ? PostCrewComing /* v0.3.5 (v035-orders, C11) */ : man >= 0 ? none && s.Has[(int)g] <= 0 ? PostNoCartridges : "" : Standing(_squads[FirstPostSquad + s.Post]) == 0 ? (p.Refused != 0 && _tick - p.RefusedAt < 5 * ISimView.TicksPerSecond ? RecrewRefused(p.Refused) : PostNoCrew) : p.Broken ? PostCrewRan : !none || s.Has[(int)g] > 0 ? "" : sky ? NoShells(s)
            : s.Coming[(int)Good.Cartridges] > 0 || Draw(s.X, s.Z, MathF.Max(0, _d.Supply.GunStackFrom), Good.Cartridges) is not null ? PostWaitingCartridges : PostNoCartridges;
    }

    /// <summary>A nest's rounds in belts with its crew now (the belt being fired and the spare ones).</summary>
    private int NestBelts(Post p) { var n = 0; for (var i = p.First; i < p.First + p.Count; i++) { ref readonly var b = ref _b[i]; if (b.Able && b.Role == Role.Crew) n += b.Rounds + b.Mags; } return n; }

    /// <summary>PlanRuns' end: a post's crewman fetches shells (a Sky gun) or cartridges (a nest) from a store within supply.gunStackFrom while its stack has room. Two stay at a Sky gun while
    /// it has rounds; a nest's last man goes himself only when nothing is left to fire.</summary>
    partial void PostRuns()
    {
        var h = _haul; var su = _d.Supply;
        for (var k = 0; k < _posts.Length; k++)
        {
            var p = _posts[k]; if (p.Missing || p.Kind == 0 || p.Broken) continue; var s = PostBuilding(p); if (s is null || !s.Stands || s.Doomed) continue; var g = p.Kind == PostSky ? Good.Shells : Good.Cartridges;
            var group = FirstPostSquad + k; if ((uint)group >= (uint)h.Runs.Length || h.Runs[group].Stage != 0) continue;
            var room = MostOf(s, g) - s.Has[(int)g] - s.Coming[(int)g]; var each = RunnerOf(g); if (each <= 0 || room <= 0) continue;
            if (Draw(s.X, s.Z, MathF.Max(0, su.GunStackFrom), g) is not { Doomed: false } from) continue; var many = Math.Min(Math.Min(each, room), from.Has[(int)g] - from.Going[(int)g]); if (many <= 0) continue;
            var q = _squads[group]; var able = 0; var man = -1; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && !_b[i].Broken && _b[i].Load == 0 && _b[i].Role == Role.Crew) { able++; man = i; } // the last of them goes
            if (man < 0 || InMelee(q)) continue;
            if (p.Kind == PostSky ? able <= 2 && (s.Has[(int)g] > 0 || p.Rounds > 0) : able <= 1 && (s.Has[(int)g] > 0 || p.Rounds > 0 || NestBelts(p) > 0)) continue;
            ref var r = ref h.Runs[group]; r = new Run { Stage = 1, Man = man, From = from.Number, FromSlot = from.Slot, To = s.Number, ToSlot = s.Slot }; Set(ref r, g, many); from.Going[(int)g] += many; s.Coming[(int)g] += many;
            r.Way = WayTo(man, from); _task[man].Way = r.Way;
        }
    }

    /// <summary>Haul's check of a run in flight (a gun crew's run goes to its own gun): a post's run goes to its own post's building.</summary>
    private bool PostRunTo(int group, Structure to) { var k = PostOfGroup(group); return k >= 0 && to.Post == k; }

    // ---- The hood (the Mourners' eyes and stones; blasts)

    /// <summary>A Sky gun crewman under its hood while the building stands: hidden from the Mourners' eyes (Look skips him).</summary>
    private bool HoodHides(int j)
    {
        if (_postSquads == 0 || (uint)j >= (uint)_b.Length) return false; ref readonly var b = ref _b[j]; if (b.Side != Side.Humans || b.Role != Role.Crew || !b.Alive) return false;
        var k = PostOfGroup(b.Group); if (k < 0) return false; var p = _posts[k]; if (p.Kind != PostSky || p.Missing) return false;
        var r = MathF.Max(0.5f, _d.SkyGun.Hood); return (b.X - p.X) * (b.X - p.X) + (b.Z - p.Z) * (b.Z - p.Z) <= r * r && PostStands(p);
    }

    /// <summary>Fired: a Sky gun crewman under the hood puts the hood in the ports ring (the stone falls on the hood, as on a bunker's roof); he himself is not marked.</summary>
    partial void HoodFired(int by, ref bool marked)
    {
        if (!HoodHides(by)) return; var p = _posts[PostOfGroup(_b[by].Group)]; if (PostBuilding(p) is not { } s) return;
        var slot = -1; for (var n = 0; n < _portNumber.Length; n++) if (_portAt[n] != 0 && _portNumber[n] == s.Number) { slot = n; break; } if (slot < 0) slot = _portN++ % _portNumber.Length;
        _portNumber[slot] = s.Number; _portX[slot] = s.X; _portZ[slot] = s.Z; _portAt[slot] = _tick; marked = true;
    }

    /// <summary>BlastBody: a Sky gun crewman under its hood, the building standing: the hood takes most of a blast (skyGun.hoodShare reaches him). Bites and flame still reach him.</summary>
    partial void HoodShield(int i, ref float shield) { if (HoodHides(i)) shield *= Math.Clamp(_d.SkyGun.HoodShare, 0, 1); }

    // ---- By hand (CanSteer, Take)

    /// <summary>CanSteer, a crewman: the post he serves by hand (a Sky gun: SteerMode.Sky, its layer; a Gun nest: SteerMode.Nest, its gunner), or why not; null: not a post crewman.</summary>
    private string? PostFor(int i, out SteerMode mode, out int at, out int group)
    {
        mode = SteerMode.None; at = group = -1; if (_w is null) return null; ref readonly var b = ref _b[i]; var k = PostOfGroup(b.Group); if (k < 0) return null; var p = _posts[k];
        if (p.Missing || p.Kind == 0 || p.Broken || !PostStands(p)) return SteerNoGunner; var able = PostCrewAble(p, out var first); if (first < 0 || p.Kind == PostSky && able < 2) return SteerNoGunner;
        mode = p.Kind == PostSky ? SteerMode.Sky : SteerMode.Nest; at = first; group = b.Group; return "";
    }

    /// <summary>Take (HoldGun): a post just taken by hand: its held state. False: not a post's man.</summary>
    private bool PostHold(int at)
    {
        var k = PostOfGroup(_b[at].Group); if (k < 0 || _steerMode is not (SteerMode.Sky or SteerMode.Nest)) { _steerPost = -1; return false; } var p = _posts[k]; _steerPost = k; _steerPort = _steerBunker = -1;
        if (p.Kind == PostSky) { _steer = _steer with { Yaw = p.Mount.Yaw, Pitch = p.Mount.Pitch }; _skyFuze = 0; return true; }
        _steerArcMid = p.Yaw; _steerArcHalf = MathF.Max(0.05f, _d.GunNest.Arc * MathF.PI / 360); _steer = _steer with { Yaw = PostYaw(p), Pitch = 0 }; return true;
    }

    // ---- The step (one thread, every tick)

    /// <summary>StepWar, every tick inside the humans' part: each Sky gun picks, lays and fires (BattleSim.War.SkyGun.cs); each Gun nest's gunner gets his belts; once a second the men of a
    /// fallen post who reached the ship go aboard.</summary>
    partial void StepPosts()
    {
        if (_w is not { } w || _posts.Length == 0) return; var second = _tick % 20 == 13;
        for (var k = 0; k < _posts.Length; k++)
        {
            var p = _posts[k]; if (p.Kind == 0) continue;
            if (p.Missing) { if (second) Aboard(p, w.Ship); continue; }
            var s = PostBuilding(p); if (s is null || !s.Stands) { p.Mount.Firing = false; continue; }
            if (second && (p.Owed || p.Coming)) { RecrewStep(k, p, s); if (p.Missing) continue; } // v0.3.5 (v035-orders, C11): moved to a free post: this one is a fallen one's now
            if (p.Kind == PostSky) SkyPost(k, p); else NestFeed(p);
        }
    }

    /// <summary>A fallen post's men who reached the ship go aboard: their places are free for a new crew.</summary>
    private void Aboard(Post p, Structure ship)
    {
        var d = KindOf(ship); var r = MathF.Max(d.HalfWide, d.HalfDeep) + 5;
        for (var i = p.First; i < p.First + p.Count; i++)
        {
            ref var b = ref _b[i]; if (b.Gone || !b.Able || b.Carries >= 0 || (b.X - ship.X) * (b.X - ship.X) + (b.Z - ship.Z) * (b.Z - ship.Z) > r * r) continue;
            TakeOff(i); b.Act = Act.Dead; b.Target = -1;
        }
    }

    /// <summary>A nest's gunner keeps one spare belt from the post's rounds (gunNest.magazine each); the last short belt goes in when he has nothing else.</summary>
    private void NestFeed(Post p)
    {
        var mag = Math.Max(1, _d.GunNest.Magazine); PostCrewAble(p, out var gunner); if (gunner < 0) return; ref var b = ref _b[gunner];
        if (b.Mags < 1 && p.Rounds >= mag) { p.Rounds -= mag; b.Mags++; }
        else if (b.Mags == 0 && b.Rounds == 0 && b.Reload <= 0 && p.Rounds > 0) { b.Rounds = p.Rounds; p.Rounds = 0; }
    }

    // ---- The ship's computer player

    private const int KeyPostDown = 10970;
    /// <summary>The ship's computer player (its Gun nests come from humanAi.defences and are refused by CanBuild while every post is taken): a post of ours standing with no crew left is
    /// crewed again (v0.3.5, v035-orders C11: Crew it again; before, it was taken down and built again), or taken down when there is no room for more people.</summary>
    partial void HumanPosts(HumanNameTable n)
    {
        for (var k = 0; k < _posts.Length; k++)
        {
            var p = _posts[k]; if (p.Missing || p.Kind == 0 || p.Owed || p.Coming || Standing(_squads[FirstPostSquad + k]) > 0) continue; var s = PostBuilding(p); if (s is null || !s.Stands || s.Doomed) continue;
            // v0.3.5 (v035-orders, C11): it crews it again; it takes it down only when there is no room for more people (a new one would wait the same); short of food it waits
            var crew = Math.Clamp(KindOf(s).Crew, 1, _squads[FirstPostSquad + k].Count); if (!PopRoom(crew)) { HumanDecide(KeyPostDown, new Told(OrderKind.Deconstruct, s.Number, s.X, s.Z)); return; }
            if (!HumanAfford(RecrewCost(crew))) continue; /* v0.3.5 review: the store less what its outlines are owed (shipai's HumanAfford), as every pay test of the computer player */ HumanDecide(KeyPostDown, new Told(OrderKind.Recrew, s.Number, s.X, s.Z)); return;
        }
    }

    // ---- The picture

    /// <summary>IWar.CopyMounts: each standing Sky gun's hood and barrels (Kind 1) and each Gun nest's gun (Kind 2), as laid now.</summary>
    partial void SkyMounts(Span<MountView> into, ref int n)
    {
        if (_w is null) return;
        for (var k = 0; k < _posts.Length && n < into.Length; k++)
        {
            var p = _posts[k]; if (p.Missing || p.Kind == 0 || p.Building < 0) continue; var m = p.Mount;
            into[n++] = new MountView(p.Building, p.Kind, PostYaw(p), m.Pitch, m.Firing);
        }
    }
}
