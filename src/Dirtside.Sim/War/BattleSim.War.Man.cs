using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.9, v039-posts: manning defences and going after seen bugs. The contract made this file with the numbers only; the track fills its hooks (Battle/BattleSim.V039.cs) here.
public sealed partial class BattleData
{
    /// <summary>tactics.json "manning". Idle squads man an empty defence within Reach m when a bug is within Near m; WallGap: m between squads on one wall; Back: s of calm before they walk back.
    /// SeenLeash: m from their spot they go for bugs they see; SeenPer: not into more than this many bugs a man; SeenCrowd: bugs this close together (m) count as one crowd.</summary>
    public sealed record ManningData(float Near = 120, float Reach = 40, float WallGap = 15, float Back = 30, float SeenLeash = 110, float SeenPer = 1.5f, float SeenCrowd = 30);
    public ManningData Manning = new();
}

// Manning defences (docs/v039/plan-v039-posts.md; the owner's Q4, Q14, A).
// - A rifle squad right-clicked onto a Gun nest with no crew mans it: one man fires the gun, the rest take cover round it. It leaves when the crew is back, the nest falls or it is sent elsewhere.
// - Idle squads near an empty bunker, gun tower, wall or Gun nest man it by themselves, but only when bugs come near, and walk back to where they stood once it has been calm a while.
// The gun's belts are kept by squad, beside his own ammunition, and are in his hands only while he works the gun (ManWork): his rifle's rounds and his pack are never touched.
// Who mans what is settled once a second on one thread (ManTick); the man at the gun writes only himself, his squad's belts and the post's mount, and nobody else works that gun meanwhile.
public sealed partial class BattleSim
{
    /// <summary>By squad. GoX, GoZ: where manning sent it (sent anywhere else since, by anyone: manning is over; arriving changes Squad.Since, so that can't tell). CalmAt: when bugs were last near.
    /// Gunner: the man who works the gun of Squad.ManPost, or -1. Belt, Spare, Change: the rounds in the gun's belt, the spare belts and the seconds left of a belt change.</summary>
    private float[] _manGoX = [], _manGoZ = [], _manChange = []; private int[] _manCalmAt = [], _manGunner = [], _manBelt = [], _manSpare = [];

    private const int MostDefences = 128; private const byte DfBunker = 0, DfNest = 1, DfWall = 2;
    /// <summary>Our defences that could be manned: the place in the war's list, the kind (Df*), and whether a squad has it or is on its way. -1 found: not looked yet this second.</summary>
    [Save.Made("worked out again every second")] private readonly int[] _dfAt = new int[MostDefences]; [Save.Made("worked out again every second")] private readonly byte[] _dfKind = new byte[MostDefences];
    [Save.Made("worked out again every second")] private readonly bool[] _dfTaken = new bool[MostDefences]; [Save.Made("worked out again every second")] private int _dfN;

    private void ManSize()
    {
        var n = Infantry; if (_manGoX.Length == n) return; _manGoX = new float[n]; _manGoZ = new float[n]; _manChange = new float[n]; _manCalmAt = new int[n]; _manGunner = new int[n]; _manBelt = new int[n]; _manSpare = new int[n];
        Array.Fill(_manGoX, float.NaN); Array.Fill(_manGunner, -1);
    }

    private void Manned(Squad q) { _manGoX[q.I] = q.GoX; _manGoZ[q.I] = q.GoZ; }
    private bool SentOff(Squad q) => q.GoX != _manGoX[q.I] || q.GoZ != _manGoZ[q.I];
    private bool Steered(Squad q) => _steerI >= 0 && (q.I == _steerGroup || q.Band >= 0 && _steerGroup >= 0 && _squads[_steerGroup].Band == q.Band);

    // ---- The Gun nest

    /// <summary>One of the nest's own crew is at it. From where they stood as the tick began, so any thread may ask and all get the same answer.</summary>
    private bool CrewAt(Post p)
    {
        for (var i = p.First; i < p.First + p.Count; i++) { ref readonly var s = ref _s[i]; if (s.Alive && !s.Down && !s.Gone && (s.X - p.X) * (s.X - p.X) + (s.Z - p.Z) * (s.Z - p.Z) < 2.5f * 2.5f) return true; }
        return false;
    }

    /// <summary>Post k is a standing Gun nest with nobody to work it: no crewman fit, none on the way, no other squad on it.</summary>
    private bool NestFree(int k, int squad)
    {
        if ((uint)k >= (uint)_posts.Length) return false; var p = _posts[k]; if (p.Missing || p.Kind != PostNest || p.Coming || !PostStands(p) || PostCrewAble(p, out _) > 0 && !p.Broken || CrewAt(p)) return false;
        for (var o = 0; o < Infantry; o++) if (o != squad && _squads[o].ManPost == k) return false; return true;
    }

    /// <summary>The crewless Gun nest of ours whose walls (and a metre round them) hold the point, or -1.</summary>
    private int NestAt(float x, float z, int squad)
    {
        var list = _w!.Buildings;
        for (var n = 0; n < list.Count; n++)
        {
            var s = list[n]; if (s.Post < 0 || s.Side != Side.Humans || !s.Stands || s.Doomed) continue; var d = KindOf(s); if (d.Does != Purpose.GunNest) continue;
            float c = MathF.Cos(s.Yaw), e = MathF.Sin(s.Yaw), dx = x - s.X, dz = z - s.Z; if (MathF.Abs(dx * c - dz * e) <= d.HalfWide + 1 && MathF.Abs(dx * e + dz * c) <= d.HalfDeep + 1 && NestFree(s.Post, squad)) return s.Post;
        }
        return -1;
    }

    /// <summary>The squad leaves the nest's gun: the belts it has left go back to the post.</summary>
    private void LeaveNest(Squad q)
    {
        var k = q.ManPost; q.ManPost = -1; if (_manGunner.Length != Infantry) return; var left = _manBelt[q.I] + _manSpare[q.I] * Math.Max(1, _d.GunNest.Magazine); _manGunner[q.I] = -1; _manBelt[q.I] = _manSpare[q.I] = 0; _manChange[q.I] = 0;
        if ((uint)k >= (uint)_posts.Length || _posts[k] is not { Missing: false, Kind: PostNest } p) return; p.Rounds += left; p.Mount.Firing = false;
    }

    partial void MountAt(Squad q, in Told o, ref bool took)
    {
        ManSize(); q.Manning = false; var k = o.What == 0 && q.Trade == Trade.Soldiers ? NestAt(o.X, o.Z, q.I) : -1; if (k != q.ManPost) LeaveNest(q); if (k < 0) return;
        var edge = _g.Half - 6; q.Patrols = false; q.Follows = -1; q.QueueN = 0; Obey(q, o, Math.Clamp(o.X, -edge, edge), Math.Clamp(o.Z, -edge, edge)); q.ManPost = k; Manned(q); took = true; // as any order there: into cover round it; one of them takes the gun
    }

    /// <summary>Once a second: the man for the gun (a machine gunner, else a rifleman, the first fit one), and his belts from the post's rounds as the crew's loader gives them (NestFeed).</summary>
    private void NestMan(Squad q, Post p)
    {
        var best = -1; var gunner = false;
        for (var i = q.First; i < q.First + q.Count && !gunner; i++)
        {
            ref readonly var b = ref _b[i]; if (!b.Able || b.Broken || b.Riding || b.Within >= 0 || b.Load != 0 || b.Carries >= 0 || i == q.Fetcher || i == _steerI || (b.PartsLost & 1) != 0 || IsAlone(i)) continue;
            if (b.Role == Role.Gunner) { best = i; gunner = true; } else if (b.Role == Role.Rifleman && best < 0) best = i;
        }
        if (best != _manGunner[q.I] || _tick - p.ShotAt > ISimView.TicksPerSecond) p.Mount.Firing = false; _manGunner[q.I] = best; if (best < 0) return;
        var mag = Math.Max(1, _d.GunNest.Magazine);
        if (_manSpare[q.I] < 1 && p.Rounds >= mag) { p.Rounds -= mag; _manSpare[q.I]++; }
        else if (_manSpare[q.I] == 0 && _manBelt[q.I] == 0 && p.Rounds > 0) { _manBelt[q.I] = p.Rounds; p.Rounds = 0; }
    }

    partial void ManWork(int i, ref Body b, Squad q, FxList fx, ref bool took)
    {
        if ((uint)q.I >= (uint)_manGunner.Length || _manGunner[q.I] != i || (uint)q.ManPost >= (uint)_posts.Length || SentOff(q)) return; var p = _posts[q.ManPost]; if (p.Missing || p.Kind != PostNest || CrewAt(p)) return;
        took = true; var (px, pz, face) = PostSpot(p, 0); var kind = _d.Kinds[b.Kind]; b.Job = BodyJob.Crew; var far = (b.X - px) * (b.X - px) + (b.Z - pz) * (b.Z - pz) > 16;
        if (!GoTo(i, ref b, px, pz, -1, (far ? kind.Run : kind.Walk) * b.Pace, 0.25f)) { Do(ref b, b.Climb > 0 ? Act.Emerge : far ? Act.Run : Act.Walk); return; }
        b.VX = b.VZ = 0; if (HoldsFire(q)) { b.Target = -1; b.Burst = 0; b.Up = false; p.Mount.Firing = false; b.Yaw = b.AimYaw = Turn(b.Yaw, face, 3 * Dt); Do(ref b, Act.AtPost); return; } // told Hold fire: at the gun, silent until they are attacked
        var (rounds, mags, reload) = (b.Rounds, b.Mags, b.Reload); b.Rounds = _manBelt[q.I]; b.Mags = _manSpare[q.I]; b.Reload = _manChange[q.I]; // the gun's belts in his hands, his own put by
        NestGunner(i, ref b, q, p, fx);
        _manBelt[q.I] = b.Rounds; _manSpare[q.I] = b.Mags; _manChange[q.I] = b.Reload; b.Rounds = rounds; b.Mags = mags; b.Reload = reload;
    }

    /// <summary>The squad that works post k's gun, or -1.</summary>
    private int ManningSquad(int k) { if (_manGunner.Length == Infantry) for (var n = 0; n < Infantry; n++) if (_squads[n].ManPost == k && _manGunner[n] >= 0) return n; return -1; }

    // ---- Empty defences, when bugs come near (one thread)

    partial void ManTick()
    {
        ManSize(); _dfN = -1; for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Manning || q.ManPost >= 0) StillMans(q); }
        if (_d.Manning.Near <= 0 || _d.Manning.Reach <= 0) return;
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (!MayMan(q) || !BugNear(q)) continue; if (_dfN < 0) Defences(); if (_dfN == 0) return; if (!InDefence(q)) ManNearest(q); }
    }

    /// <summary>A squad that mans something: the gun's man and belts, the end of it, and the walk back once it is calm.</summary>
    private void StillMans(Squad q)
    {
        if (Standing(q) == 0 || q.Aide != 0 || q.Trade != Trade.Soldiers || SentOff(q)) { LeaveNest(q); q.Manning = false; return; } // sent elsewhere, by a person or by the rules: that order stands
        if (q.ManPost >= 0) { if ((uint)q.ManPost < (uint)_posts.Length && _posts[q.ManPost] is { Missing: false, Kind: PostNest } p && PostStands(p) && !CrewAt(p)) NestMan(q, p); else LeaveNest(q); }
        if (!q.Manning) return; if (Steered(q) || BugNear(q)) { _manCalmAt[q.I] = (int)_tick; return; } if (_tick - _manCalmAt[q.I] < _d.Manning.Back * ISimView.TicksPerSecond) return;
        LeaveNest(q); q.Manning = false; DefendOrder(q, new Told(OrderKind.Move, q.I, q.ManX, q.ManZ)); q.Because = Why.CalmAgain; // out by the door, if it is in a bunker
    }

    /// <summary>A bug it sees, or one of the base's intruders of the last second, within manning.near.</summary>
    private bool BugNear(Squad q)
    {
        var r = _d.Manning.Near * _d.Manning.Near; for (var n = 0; n < q.SeenN; n++) { ref readonly var s = ref _s[q.Seen[n]]; if (s.Alive && (s.X - q.X) * (s.X - q.X) + (s.Z - q.Z) * (s.Z - q.Z) <= r) return true; }
        for (var n = 0; n < _intrudersN; n++) if (Vector2.DistanceSquared(_intruders[n], new Vector2(q.X, q.Z)) <= r) return true; return false;
    }

    /// <summary>An idle squad of the person's own that may go and man something by itself: one that may defend the base (Hold fire too: manning isn't shooting) and has nothing else to do.</summary>
    private bool MayMan(Squad q) => q.Order == Order.Hold && !q.Manning && q.ManPost < 0 && !q.Defending && q.LineState == 0 && q.RoutLeg == 0 && OwnWill(q) && !OnErrand(q.I) && !FireHereOn(q) && !WaitsForLift(q) /* v0310-fix-lift */;

    /// <summary>Our defences nobody is in or on his way to: bunkers, gun towers and Gun nests first, then walls.</summary>
    private void Defences()
    {
        _dfN = 0; var list = _w!.Buildings;
        for (var pass = 0; pass < 2; pass++) for (var n = 0; n < list.Count && _dfN < MostDefences; n++)
        {
            var s = list[n]; if (s.Side != Side.Humans || s.Ruin || s.Doomed) continue; byte kind;
            if (pass == 1) { if (!IsWallLine(s)) continue; kind = DfWall; }
            else { if (!s.Stands) continue; var does = KindOf(s).Does; if (does == Purpose.Bunker && s.Men is not null && s.Held == 0) kind = DfBunker; else if (does == Purpose.GunNest && NestFree(s.Post, -1)) kind = DfNest; else continue; if (InGas(s.X, s.Z)) continue; }
            _dfAt[_dfN] = n; _dfKind[_dfN] = kind; _dfTaken[_dfN++] = false;
        }
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Enter < 0) continue; for (var j = 0; j < _dfN; j++) if (_dfKind[j] == DfBunker && list[_dfAt[j]].Number == q.Enter) _dfTaken[j] = true; }
    }

    /// <summary>Half its fit men or more are in a trench, on a wall's step or in a building already.</summary>
    private bool InDefence(Squad q)
    {
        int men = 0, dug = 0; for (var i = q.First; i < q.First + q.Count; i++) { ref readonly var b = ref _b[i]; if (!b.Able) continue; men++; if (b.InTrench || b.Where == 1 || b.Within >= 0 || OnStep(b.X, b.Z)) dug++; }
        return dug * 2 >= men;
    }

    private bool OnStep(float x, float z)
    {
        var at = new Vector2(x, z); for (var j = 0; j < _dfN; j++) { if (_dfKind[j] != DfWall) continue; var s = _w!.Buildings[_dfAt[j]]; if (Vector2.DistanceSquared(WallStep(s, Math.Clamp(Vector2.Dot(at - LineStart(s), Along(s)), 0, s.Long)), at) < 2 * 2) return true; }
        return false;
    }

    /// <summary>The nearest defence within manning.reach that nobody has: in, onto the step or round the gun, as the player's own right-click there would send it (a band goes whole).</summary>
    private void ManNearest(Squad q)
    {
        var list = _w!.Buildings; var here = new Vector2(q.X, q.Z); var bd = _d.Manning.Reach; var best = -1; var to = Vector2.Zero;
        for (var j = 0; j < _dfN; j++)
        {
            if (_dfTaken[j]) continue; var s = list[_dfAt[j]]; if (_dfKind[j] == DfWall) { if (StepFree(q, s, here, bd, out var p)) { bd = Vector2.Distance(p, here); best = j; to = p; } continue; }
            var d = Vector2.Distance(new(s.X, s.Z), here); if (d >= bd || _dfKind[j] == DfBunker && !CanEnter(q.I, s.X, s.Z).Can) continue; bd = d; best = j; to = new(s.X, s.Z);
        }
        if (best < 0) return; var kind = _dfKind[best]; if (kind != DfWall) _dfTaken[best] = true; float x = q.X, z = q.Z;
        DefendOrder(q, new Told(OrderKind.Move, q.I, to.X, to.Y, What: kind == DfBunker ? 2 : 0)); if (kind == DfNest) q.ManPost = list[_dfAt[best]].Post;
        q.Manning = true; q.Because = Why.DefenceEmpty; /* v039-think */ q.ManX = x; q.ManZ = z; _manCalmAt[q.I] = (int)_tick; Manned(q);
    }

    /// <summary>The place on wall s's step nearest to here, nearer than most, with no other squad's man within manning.wallGap (looked for outwards from the nearest metre, half a gap at a time).</summary>
    private bool StepFree(Squad q, Structure s, Vector2 here, float most, out Vector2 at)
    {
        at = default; var mid = Math.Clamp(Vector2.Dot(here - LineStart(s), Along(s)), 0, s.Long); if (Vector2.Distance(WallStep(s, mid), here) >= most) return false;
        var gap = MathF.Max(1, _d.Manning.WallGap); var step = gap / 2; var found = false; FillClear(); FillAdd(q); _filling = true; // its own band's men don't count
        try
        {
            for (var k = 0; k * step <= most && !found; k++) for (var side = 0; side < (k == 0 ? 1 : 2); side++)
            {
                var t = mid + (side == 0 ? k : -k) * step; if (t < 0 || t > s.Long || !NearestCover(s, t, out var on) || InGateway(s, on)) continue; var p = WallStep(s, on);
                var d = Vector2.Distance(p, here); if (d >= most || InGas(p.X, p.Y) || PostNear(p, gap, q.I, -1)) continue; most = d; at = p; found = true;
            }
        }
        finally { _filling = false; FillClear(); }
        return found;
    }
}
