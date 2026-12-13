using System.Numerics;
using Dirtside.Places;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (comments-talk; docs/v0310/21-comments-plan.md 2 and 8): what can be seen of our men close up, looked over some times a second (look.comments.look). Who is in view, what each was
// doing at the last look, his squad, and the bugs our side sees, sorted into squares of 4 m so that nobody is ever measured against every bug. It reads what the window shows and nothing else:
// the list of bodies already leaves out what our side can't see. It decides nothing (CommentPart does). Fixed lists; nothing is made while playing.

/// <summary>Something that lasts (pinned, digging, quiet): the dice are thrown once when it begins, and again only after Next. Passed: he may say it, as long as it lasts. Held: the last look at which it
/// did.</summary>
internal struct Throw { public float Next; public bool Passed; public int Held; }

/// <summary>One of ours in view at this look. Born names him (his Id changes with his squad); Place: where he is in the list of bodies now, a hint later. Had: his place in the last look's
/// list, -1: he has just come into view, so nothing about him is news. Squad: <see cref="CommentWatch.Squads"/>' place. Mute: never speaks himself (driven by hand).</summary>
internal struct SeenMan
{
    public int Born, Id, Place, Group, Squad, Had, Within, Killer; public float X, Z, Far, Speed, Health; public Vector2 Head; public Act Act; public BodyMarks Marks; public BodyJob Job; public ushort PartsLost;
    public byte Role, Level, Rank, Where, Charge; public bool Broken, Down, Asleep, Loaded, Mute, Tended, Crowded, Both;
    // Kept from look to look, by Born.
    public Throw Pinned, Rounds, Way; public float ActAt, InRoom; public bool Cleared;

    /// <summary>On his feet, awake, himself, and not in a bug's jaws.</summary>
    public readonly bool Fit => !Down && !Asleep && !Broken && !Mute && Killer < 0;
    public readonly bool Cares => Act is Act.Tend or Act.Compress or Act.DragMan;
    public readonly bool Shoots => Act is Act.Fire or Act.BlindFire or Act.PopUp or Act.LeanLeft or Act.LeanRight;
}

/// <summary>One squad of ours (as the player sees squads), all labourers together, or one gun's crew. Cleared whole when its number is used again or none of it was in view at the last look.</summary>
internal struct SeenSquad
{
    public int Listed, Index, Team; public GroupKind Kind;
    /// <summary>At this look: how many of it are in view and their middle; the nearest bug to it within look.comments.bugsSeen (its place among <see cref="CommentWatch.BugPlace"/>, -1 none) and how far. New: none of it was in view at the last look, so what was kept is cleared and nothing is news.</summary>
    public int Men, Bug, Flankers, Diggers; public float X, Z, BugFar; public bool Hand, New;
    /// <summary>Kept: the last look that saw any of it; when a bug was last near, when this fight began, when it last had nothing to do; shots fired in this fight; men lost and able men then. Strong: able men at the last look.</summary>
    public int Seen, Lost, Able, Strong; public float BugAt, FightFrom, RestedAt; public bool Fought, Whole;
    public Throw Swarm, Hold, Turns, Back, Dig, Haul, Quiet;
}

internal sealed class CommentWatch
{
    public const int MostMen = 512, Groups = 512, Hands = Groups, FirstGun = Hands + 1, Guns = 16, Loose = FirstGun + Guns, MostSquads = Loose + 1;
    private const int Cells = 128, Cell = 4, MostBugs = 4096, MostBig = 64, MostDead = 64, Slots = 2048;
    private const float Half = Cells * Cell / 2f;
    private const byte RoleHand = 14, RoleDriver = 15;

    /// <summary>Our men in view, the first <see cref="N"/>; <see cref="Was"/>: the same at the last look.</summary>
    public SeenMan[] Men = new SeenMan[MostMen], Was = new SeenMan[MostMen]; public int N; private int _wasN;
    public readonly SeenSquad[] Squads = new SeenSquad[MostSquads];
    /// <summary>The living bugs our side sees round the view (<see cref="BugPlace"/>: their places in the list of bodies, for this look only), and the big ones among them.</summary>
    public int BugsN; public readonly int[] BugPlace = new int[MostBugs]; public readonly float[] BugX = new float[MostBugs], BugZ = new float[MostBugs]; public readonly Vector2[] BugWay = new Vector2[MostBugs];
    /// <summary>Big ones: which bug, its number in <see cref="CommentLines.BigBugs"/>, its Born and Id; Close: within look.comments.bigBug of one of ours in view.</summary>
    public int BigN; public readonly (int Bug, int Kind, int Born, int Id, bool Close)[] Big = new (int, int, int, int, bool)[MostBig]; private readonly int[] _bigHad = new int[MostBig]; private int _bigHadN;
    /// <summary>A living bug is in the view itself.</summary>
    public bool BugsInView; public int Look { get; private set; }
    /// <summary>Where the camera stands, in map metres (Y as the ground's).</summary>
    public Vector3 Eye { get; private set; }
    /// <summary>Squads whose number is used again since the last look: what was kept of them elsewhere goes too. More than fit: all.</summary>
    public readonly int[] Gone = new int[32]; public int GoneN;

    private readonly int[] _cell = new int[Cells * Cells], _next = new int[MostBugs]; private readonly Vector2[] _dead = new Vector2[MostDead]; private int _deadN;
    private int[] _byBorn = new int[Slots], _wasBorn = new int[Slots]; private readonly int[] _byId = new int[Slots]; private float _left, _top; private int[] _bigOf = [];
    private readonly (int Number, int Look, float X, float Z)[] _guns = new (int, int, float, float)[Guns]; private bool _fresh = true; private int _far;

    /// <summary>Nothing is known any more: the next look only looks (zoomed in, the view jumped, another way of playing).</summary>
    public void Clear()
    {
        Array.Clear(Men); Array.Clear(Was); Array.Clear(_byBorn); Array.Clear(_wasBorn); Array.Clear(_byId); N = _wasN = 0; Array.Clear(Squads); Array.Clear(_guns); BugsN = BigN = _bigHadN = _deadN = GoneN = 0; BugsInView = false; _fresh = true;
    }

    /// <summary>Everything anew. at: the middle of the view on the map; reach: men and bugs no further than this can be in view (in direct control: be heard).</summary>
    public void Take(PlayContext c, Ui ui, Ui.Projection project, BattleData.CommentsLook k, float now, Vector2 at, float reach, float inView)
    {
        Look++; (Men, Was) = (Was, Men); (_byBorn, _wasBorn) = (_wasBorn, _byBorn); _wasN = N; N = 0; _far = -1; Array.Clear(_byBorn); Array.Clear(_byId); Array.Clear(_cell); _left = at.X - Half; _top = at.Y - Half; GoneN = 0;
        _bigHadN = 0; for (var i = 0; i < BigN; i++) if (Big[i].Close) _bigHad[_bigHadN++] = Big[i].Born; BugsN = BigN = _deadN = 0; BugsInView = false; Eye = c.Camera.Position(c.Live.Aspect) + new Vector3((float)c.Live.OriginX, 0, (float)c.Live.OriginZ);
        if (_bigOf.Length != c.Battle.Kinds.Count) { _bigOf = new int[c.Battle.Kinds.Count]; for (var i = 0; i < _bigOf.Length; i++) _bigOf[i] = CommentLines.BugOf(c.Battle.Kinds[i].Name); }
        Listed(c, now); Crews(c, at, reach); var bodies = c.Battle.Bodies; var r2 = reach * reach; var v2 = inView * inView; var size = ui.Size;
        for (var i = 0; i < bodies.Length; i++)
        {
            ref readonly var b = ref bodies[i]; float dx = (float)b.X - at.X, dz = (float)b.Z - at.Y, d2 = dx * dx + dz * dz;
            if (b.Side == Side.Bugs)
            {
                if (b.Act == Act.Dead) { if (d2 < r2 && _deadN < MostDead) _dead[_deadN++] = new((float)b.X, (float)b.Z); continue; } if (MathF.Abs(dx) >= Half || MathF.Abs(dz) >= Half || BugsN == MostBugs) continue;
                var n = BugsN++; BugPlace[n] = i; BugX[n] = (float)b.X; BugZ[n] = (float)b.Z; BugWay[n] = b.Velocity; var h = CellOf(BugZ[n], _top) * Cells + CellOf(BugX[n], _left); _next[n] = _cell[h]; _cell[h] = n + 1; if (d2 < v2) BugsInView = true;
                if (b.Kind < _bigOf.Length && _bigOf[b.Kind] is >= 0 and var big && BigN < MostBig) Big[BigN++] = (n, big, b.Born, b.Id, false); continue;
            }
            if (d2 >= r2 || b.Side != Side.Humans || b.Act == Act.Dead || b.Role == RoleDriver || !Shown(c, b) || !HeadOf(c, project, b, out var head) || head.X < 0 || head.Y < 0 || head.X > size.X || head.Y > size.Y) continue;
            Add(c, b, i, head, d2);
        }
        // Who he was at the last look, and his squad.
        for (var i = 0; i < N; i++)
        {
            ref var m = ref Men[i]; Put(_byBorn, m.Born, i); Put(_byId, m.Id, i); m.Had = Find(_wasBorn, Was, _wasN, m.Born, false);
            if (m.Had >= 0) { ref var w = ref Was[m.Had]; m.Pinned = w.Pinned; m.Rounds = w.Rounds; m.Way = w.Way; m.ActAt = w.Act == m.Act ? w.ActAt : now; m.InRoom = w.Where == m.Where && w.Within == m.Within ? w.InRoom : now; m.Cleared = w.Cleared && w.Where == m.Where && w.Within == m.Within; } else { m.ActAt = m.InRoom = now; m.Cleared = true; }
            ref var q = ref Squads[m.Squad]; if (q.Men++ == 0) { q.X = q.Z = 0; } q.X += m.X; q.Z += m.Z; if (m.Job == BodyJob.Flanking) q.Flankers++; if (m.Act == Act.Dig) q.Diggers++;
            if (BugsN > 0) Crowd(ref m, k);
        }
        for (var i = 0; i < BigN; i++) { ref var b = ref Big[i]; for (var j = 0; j < N && !b.Close; j++) { float dx = Men[j].X - BugX[b.Bug], dz = Men[j].Z - BugZ[b.Bug]; b.Close = dx * dx + dz * dz < k.BigBug * k.BigBug; } }
        for (var i = 0; i < N; i++) { ref var m = ref Men[i]; if (!m.Cares) continue; var p = Patient(m); if (p >= 0) Men[p].Tended = true; }
        for (var s = 0; s < MostSquads; s++) { ref var q = ref Squads[s]; if (q.Men == 0) continue; q.X /= q.Men; q.Z /= q.Men; q.Bug = Nearest(q.X, q.Z, k.BugsSeen, out q.BugFar); Kept(ref q, now); }
        _fresh = false;
    }

    /// <summary>A squad that has just come into view: nothing is kept of it. Bugs that are near it already are no news.</summary>
    private void Kept(ref SeenSquad q, float now)
    {
        q.New = q.Seen == 0 || q.Seen != Look - 1; q.Seen = Look; if (!q.New) return;
        q.Lost = q.Able = 0; q.BugAt = q.Bug >= 0 ? now : -1e9f; q.FightFrom = now; if (q.RestedAt != now) q.RestedAt = -1e9f; q.Fought = q.Whole = false; q.Swarm = q.Hold = q.Turns = q.Back = q.Dig = q.Haul = q.Quiet = default;
    }

    /// <summary>The groups as they are now. One that wasn't there at the last look, is something else now, or has able men after having none (a squad wiped out stays in the list until its number
    /// is used again, in one step), is a new one: nothing is left of who had its number.</summary>
    private void Listed(PlayContext c, float now)
    {
        var groups = c.Sight!.Groups;
        for (var i = 0; i < groups.Length; i++)
        {
            ref readonly var g = ref groups[i]; if (g.Side != Side.Humans || (uint)g.Number >= Groups) continue; ref var q = ref Squads[g.Number];
            if (q.Listed != Look - 1 || q.Kind != g.Kind || q.Team != g.Team || q.Strong == 0 && g.Able > 0) { q = default; if (!_fresh) Goes(g.Number); } q.Listed = Look; q.Index = i; q.Kind = g.Kind; q.Team = g.Team; q.Strong = g.Able; q.Hand = c.Chosen.Contains(g.Number); if (g.Idle) q.RestedAt = now;
        }
        for (var s = 0; s < MostSquads; s++) { ref var q = ref Squads[s]; if (s < Groups && q.Listed != 0 && q.Listed != Look) { q = default; Goes(s); continue; } if (s >= Groups) q.Index = -1; q.Men = q.Flankers = q.Diggers = 0; q.Bug = -1; }
    }
    private void Goes(int squad) { if (GoneN < Gone.Length) Gone[GoneN] = squad; GoneN++; }

    /// <summary>The guns round the view: each crew is a squad of its own. A gun that is gone leaves its place, cleared.</summary>
    private void Crews(PlayContext c, Vector2 at, float reach)
    {
        var kinds = c.Sight!.Kinds;
        foreach (ref readonly var b in c.Sight.Buildings)
        {
            if (b.Side != Side.Humans || b.Ruin || b.Built < 1 || (uint)b.Kind >= (uint)kinds.Count || kinds[b.Kind].Does is not (Purpose.Gun or Purpose.SkyGun or Purpose.GunNest) || Vector2.Distance(new(b.X, b.Z), at) > reach + 10) continue;
            var slot = -1; for (var k = 0; k < Guns; k++) if (_guns[k].Number == b.Number && _guns[k].Look != 0) { slot = k; break; }
            for (var k = 0; k < Guns && slot < 0; k++) if (_guns[k].Look == 0 || _guns[k].Look < Look - 1) { slot = k; Squads[FirstGun + k] = default; Goes(FirstGun + k); } if (slot >= 0) _guns[slot] = (b.Number, Look, b.X, b.Z);
        }
    }
    private int CrewOf(float x, float z) { var best = Loose; var least = 81f; for (var k = 0; k < Guns; k++) { if (_guns[k].Look != Look || _guns[k].Look == 0) continue; float dx = _guns[k].X - x, dz = _guns[k].Z - z; if (dx * dx + dz * dz < least) { least = dx * dx + dz * dz; best = FirstGun + k; } } return best; }

    private void Add(PlayContext c, in BodyView b, int place, Vector2 head, float far)
    {
        var at = N; if (N < MostMen) N++; else
        {
            if (_far < 0) { _far = 0; for (var i = 1; i < N; i++) if (Men[i].Far > Men[_far].Far) _far = i; } if (far >= Men[_far].Far) return; at = _far; _far = -1; // full: the furthest from the middle gives way
        }
        var group = c.Battle.GroupOf(b.Id); ref var m = ref Men[at]; m = default;
        m.Born = b.Born; m.Id = b.Id; m.Place = place; m.Group = group; m.X = (float)b.X; m.Z = (float)b.Z; m.Far = far; m.Head = head; m.Within = b.Within; m.Killer = b.Move != 0 ? b.Killer : -1; m.Speed = b.Velocity.Length(); m.Health = b.Health; m.Act = b.Act; m.Marks = b.Marks;
        m.Job = (BodyJob)b.Job; m.PartsLost = b.PartsLost; m.Role = b.Role; m.Level = b.Level; m.Rank = b.Rank; m.Where = b.Where; m.Charge = b.Charge; m.Broken = b.Broken; m.Down = b.Downed; m.Asleep = b.Asleep; m.Loaded = b.Load.Any; m.Mute = b.Id == c.DirectBody;
        m.Squad = b.Role == RoleHand ? Hands : (uint)group < Groups && Squads[group].Listed == Look && Squads[group].Kind is not (GroupKind.Howitzers or GroupKind.Mortars) ? group : CrewOf(m.X, m.Z);
    }

    /// <summary>Whether he is drawn where one can see him: not in a truck or an aircraft, and in a bunker or a room only while it is drawn cut open.</summary>
    public bool Shown(PlayContext c, in BodyView b)
    {
        if (b.Where is 4 or WhereIs.Aircraft || b.Carrier >= 0 || b.Act == Act.Ride) return false; if (b.Where == WhereIs.Room) return CutAway.IsCut(b.Within) && CutAway.Room(b.Within, b.Lift, out _, out var above) && !above;
        return b.Where != 3 || CutAway.IsCut(b.Within) || Vector3.Distance(Eye, new Vector3((float)b.X, c.Battle.Ground(b.X, b.Z) + b.Lift, (float)b.Z)) < InterfaceData.Now.Bunker.RoofFrom;
    }

    /// <summary>Over his head on the window, where he is drawn between two steps. share: how far up him (1 his head, 0 his feet).</summary>
    public static bool HeadOf(PlayContext c, Ui.Projection project, in BodyView b, out Vector2 head, float share = 1)
    {
        var back = (1 - c.Live.Blend) / ISimView.TicksPerSecond; var at = new Vector2((float)b.X - b.Velocity.X * back, (float)b.Z - b.Velocity.Y * back); var lift = b.Lift;
        if (b.Where == WhereIs.Room && CutAway.Room(b.Within, b.Lift, out var floor, out _)) lift += floor - c.Battle.Ground(at.X, at.Y); return project(at, lift + Tall(b) * share, out head);
    }
    /// <summary>How high his words begin: over a standing man 2.1 m, lower when he kneels or lies.</summary>
    public static float Tall(in BodyView b) => b.Downed ? 0.9f : b.Pose == BodyPose.Prone || b.Act == Act.Crawl ? 0.8f
        : b.Pose == BodyPose.Crouch || b.Act is Act.TakeCover or Act.Tend or Act.Compress or Act.Lay or Act.Ears or Act.Loot or Act.BlindFire ? 1.6f : 2.1f;

    // ---- Finding

    private static int Hash(int key) => (int)((uint)key * 2654435761u >> 21); // 2,048 places
    private static void Put(int[] table, int key, int at) { var h = Hash(key); while (table[h] != 0) h = (h + 1) & (Slots - 1); table[h] = at + 1; }
    private static int Find(int[] table, SeenMan[] men, int n, int key, bool id) { for (var h = Hash(key); table[h] != 0; h = (h + 1) & (Slots - 1)) { var i = table[h] - 1; if (i < n && (id ? men[i].Id : men[i].Born) == key) return i; } return -1; }
    /// <summary>The man in view with this Born, or with this Id; -1: none.</summary>
    public int ByBorn(int born) => Find(_byBorn, Men, N, born, false);
    public int ById(int id) => id < 0 ? -1 : Find(_byId, Men, N, id, true);
    /// <summary>This big bug was close at the last look too.</summary>
    public bool BigHad(int born) => Array.IndexOf(_bigHad, born, 0, _bigHadN) >= 0;

    private static int CellOf(float v, float from) => Math.Clamp((int)((v - from) / Cell), 0, Cells - 1);

    /// <summary>The nearest bug our side sees within so many metres, -1 none. The squares are walked outward, so a crowd close by ends it at once.</summary>
    public int Nearest(float x, float z, float most, out float far)
    {
        var best = -1; var least = most * most; far = float.MaxValue; if (BugsN == 0) return -1;
        if (BugsN <= 64) { for (var i = 0; i < BugsN; i++) Nearer(i, x, z, ref best, ref least); if (best >= 0) far = MathF.Sqrt(least); return best; }
        int cx = CellOf(x, _left), cz = CellOf(z, _top), rings = (int)(most / Cell) + 1;
        for (var r = 0; r <= rings; r++)
        {
            if (r > 1 && (r - 1f) * (r - 1f) * Cell * Cell > least) break; int z0 = cz - r, z1 = cz + r, x0 = cx - r, x1 = cx + r;
            for (var j = Math.Max(0, z0); j <= Math.Min(Cells - 1, z1); j++)
            {
                var step = j == z0 || j == z1 || r == 0 ? 1 : 2 * r; for (var i = x0; i <= x1; i += step) if ((uint)i < Cells) for (var e = _cell[j * Cells + i]; e != 0; e = _next[e - 1]) Nearer(e - 1, x, z, ref best, ref least);
            }
        }
        if (best >= 0) far = MathF.Sqrt(least); return best;
    }
    private void Nearer(int i, float x, float z, ref int best, ref float least) { float dx = BugX[i] - x, dz = BugZ[i] - z, d = dx * dx + dz * dz; if (d < least) { least = d; best = i; } }

    /// <summary>How many bugs our side sees within so many metres, counted no further than enough.</summary>
    public int Count(float x, float z, float most, int enough)
    {
        var n = 0; var m2 = most * most; int x0 = CellOf(x - most, _left), x1 = CellOf(x + most, _left), z0 = CellOf(z - most, _top), z1 = CellOf(z + most, _top);
        for (var j = z0; j <= z1; j++) for (var i = x0; i <= x1; i++) for (var e = _cell[j * Cells + i]; e != 0; e = _next[e - 1]) { float dx = BugX[e - 1] - x, dz = BugZ[e - 1] - z; if (dx * dx + dz * dz <= m2 && ++n >= enough) return n; }
        return n;
    }

    /// <summary>Bugs all over him (his own square and those round it), and whether they come from two sides.</summary>
    private void Crowd(ref SeenMan m, BattleData.CommentsLook k)
    {
        var n = 0; Vector2 sum = default; var most = k.CrowdMetres; var m2 = most * most; int x0 = CellOf(m.X - most, _left), x1 = CellOf(m.X + most, _left), z0 = CellOf(m.Z - most, _top), z1 = CellOf(m.Z + most, _top);
        for (var j = z0; j <= z1; j++) for (var i = x0; i <= x1; i++) for (var e = _cell[j * Cells + i]; e != 0 && n < 32; e = _next[e - 1])
        {
            var d = new Vector2(BugX[e - 1] - m.X, BugZ[e - 1] - m.Z); var l = d.LengthSquared(); if (l > m2) continue; n++; if (l > 0.01f) sum += d / MathF.Sqrt(l);
        }
        m.Crowded = n >= k.CrowdBugs; m.Both = n >= 2 && sum.Length() < 0.5f * n;
    }

    /// <summary>The man down beside one who tends or drags, -1 none in view.</summary>
    public int Patient(in SeenMan m)
    {
        var best = -1; var least = 2.5f * 2.5f; for (var i = 0; i < N; i++) { ref var p = ref Men[i]; if (!p.Down || p.Born == m.Born) continue; float dx = p.X - m.X, dz = p.Z - m.Z, d = dx * dx + dz * dz; if (d < least) { least = d; best = i; } }
        return best;
    }

    public bool DeadNear(float x, float z, float most) { for (var i = 0; i < _deadN; i++) if (Vector2.DistanceSquared(_dead[i], new(x, z)) < most * most) return true; return false; }

    /// <summary>The body of this man now (the list may have changed since the last look), -1: he is gone. hint: where he was, kept up to date.</summary>
    public static int BodyOf(ReadOnlySpan<BodyView> bodies, int born, ref int hint)
    {
        if ((uint)hint < (uint)bodies.Length && bodies[hint].Born == born && bodies[hint].Side == Side.Humans) return hint; for (var i = 0; i < bodies.Length; i++) if (bodies[i].Born == born && bodies[i].Side == Side.Humans) return hint = i; return -1;
    }
}
