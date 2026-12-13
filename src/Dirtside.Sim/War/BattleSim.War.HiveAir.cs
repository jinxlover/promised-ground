using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

/// <summary>A place where our aircraft killed its bugs (v0310-minds). At: the tick + 1 of the last (0: nothing here). Lost: how many.</summary>
internal struct AirHit { public int At, Lost; public float X, Z; }
/// <summary>An aircraft as the bugs last saw it: where, and which way it flew (metres a second). Kept by its place in the list.</summary>
internal struct CraftTrack { public bool On; public float X, Z, DX, DZ; }
/// <summary>A strip an attack has been at, by its Number (never used again), and the tick + 1 it left.</summary>
internal struct StripVisit { public int Number, At; }
/// <summary>The household that went for planks. Nest1: its place + 1 (0: none is out). Sent, Came: ticks + 1 (0: not yet). X, Z: where it waits. Went: the tick + 1 its order
/// reached it, by messenger most often (0: not yet); Far: metres it had to go then.</summary>
internal struct PlankParty { public int Nest1, Sent, Came, Next; public float X, Z; public int Went; public float Far; }
/// <summary>The attack the Hive runs now, as far as our aircraft matter to it. Attack: its number + 1. Waits: the tick + 1 from which it waits for the dark. Target, Came: the strip it is at, and since when (tick + 1).</summary>
internal struct AirPush { public int Attack, Waits, Target, Came; }
/// <summary>A place the bugs had better not be seen at now: a marked line (Long, Wide, its way DX, DZ) or the ground round a Billygoat (Long 0).</summary>
internal struct AirDanger { public bool Goat; public float X, Z, DX, DZ, Long, Wide; }

// v0.3.10 (v0310-minds, issue 85; docs/v0310/20-aircraft-plan.md 6.6 and 6.8): what the bugs do about our aircraft. No new lesson. The Hive knows only what its linked bugs see; nothing here tells it where an airstrip is.
// What it learns: where its bugs were bombed (AirStruck), the ground it saw of an airstrip, piece by piece (StripSpotted), aircraft that stand in the open (CraftSpotted), and the way one flew off (CraftTracks).
// What it does (the computer's Hive): goes for hangars and strips (AirWorth, AirDone), by ground and with Bomber bugs (RaidPull, ParkedMark); sends a nest for the planks (StepPlanks); saves up for a Rocket bug after a bombing
// (SnufferSaves); scouts the way one flew home (FollowsHome); waits for the dark with a push that was bombed lately, and gathers under trees by day (AirWaits, UnderTrees).
// What any bug does by itself, a person's too: a nest that waits beside an open hole goes down it while a line is marked over it or a Billygoat is there (HideNests); Glue bugs throw smoke over their own (GlueHides); whoever is near
// an aircraft on the ground bites it (BattleSim.War.CraftBitten.cs).
// One thread (StepWoods, StepHive), except where it says "any thread". Nothing is made while the war runs but two lists by household, once.
public sealed partial class BattleSim
{
    private BattleData.HiveAirData Ha => _d.HiveAir;
    private readonly AirHit[] _airHits = new AirHit[16];
    private readonly CraftTrack[] _craftTrack = new CraftTrack[MostCraft];
    private readonly StripVisit[] _stripVisits = new StripVisit[MostStrips];
    private PlankParty _planks; private AirPush _push;
    /// <summary>The way the last aircraft flew out of their sight: where, which way (radians), and the tick + 1 (0: none).</summary>
    private float _trailX, _trailZ, _trailYaw; private int _trailAt;
    /// <summary>The tick + 1 of the bombing it saves up for a Rocket bug after (0: none yet). It starts at SavesFrom.</summary>
    private int _airSaves;
    /// <summary>By household: the hole it hides in (a pair's place * 2 + its end, + 1; 0: none), and the tick until which it stays down; with no hole: until which it doesn't hide again, because an order brought it up.</summary>
    private int[] _hideHole = [], _hideUntil = [];
    [Save.Made("made again once a second")] private readonly AirDanger[] _airDanger = new AirDanger[24];
    [Save.Made("made again once a second")] private int _airDangerN, _airGoats, _hiding;

    partial void MindClears(KeptBy what, int at, int from)
    {
        if (what == KeptBy.Craft) { if ((uint)at < (uint)_craftTrack.Length) _craftTrack[at] = default; if ((uint)at < (uint)_humans.CalmAt.Length) _humans.CalmAt[at] = 0; }
        if (what != KeptBy.House) return; DropMail(at, true); /* the dead nest's letters */ if ((uint)at < (uint)_hideHole.Length) _hideHole[at] = _hideUntil[at] = 0; if (_planks.Nest1 == at + 1) _planks = new PlankParty { Next = _planks.Next };
    }

    private int AirTicks(float seconds) => (int)(MathF.Max(0, seconds) * ISimView.TicksPerSecond);
    private bool AirLately(int at, float seconds) => at > 0 && _tick + 1 - at <= AirTicks(seconds);

    /// <summary>Every tick, from StepWoods (its one hook in the step), while the bugs aren't frozen.</summary>
    private void StepHiveAir()
    {
        var m = _hive; if (m.PlaceOf.Length != _houses.Length) return; var second = _tick % ISimView.TicksPerSecond; FindCraftDown();
        if (second % 10 == 3) CraftTracks(); /* right after SeeCraft */ if (second == 6) { AirDangers(); HideNests(); } if (second == 12 && !HiveMinded && _w!.WokenAt >= 0 && !_w.Hive.Ruin) StepPlanks(); if (_hiding > 0 && (_tick & 1) == 0) HidesIn();
    }

    // ---- What it learns

    /// <summary>FarKilled: one of its bugs was killed by something our aircraft dropped or fired. Only a household the Hive still hears tells it.</summary>
    private void AirStruck(in Body b)
    {
        if ((uint)b.Group >= (uint)_houses.Length || !Linked(_houses[b.Group])) return; var now = (int)_tick + 1; var at = -1; var old = 0; var near = Ha.Within;
        for (var k = 0; k < _airHits.Length; k++) { if (_airHits[k].At > 0 && Dist(_airHits[k].X, _airHits[k].Z, b.X, b.Z) < near) { at = k; break; } if (_airHits[k].At < _airHits[old].At) old = k; }
        if (at < 0) _airHits[at = old] = new AirHit { X = b.X, Z = b.Z }; ref var h = ref _airHits[at]; h.At = now; h.Lost++;
        if (!_airSeen) { _airSeen = true; _airSince = now; _airX = b.X; _airZ = b.Z; } // it needn't have seen the aircraft to know there is one
        if (_airSaves == 0 || _snufferRaised > _airSaves || (now - SavesFrom()) * Dt > Sn.Every) _airSaves = now;
    }

    /// <summary>It was bombed within near metres of x, z lately.</summary>
    private bool BombedLately(float x, float z, float near) { foreach (ref readonly var h in _airHits.AsSpan()) if (AirLately(h.At, Ha.Remember) && Dist(h.X, h.Z, x, z) < near) return true; return false; }
    private bool BombedLately() { foreach (ref readonly var h in _airHits.AsSpan()) if (AirLately(h.At, Ha.Remember)) return true; return false; }

    /// <summary>The tick + 1 from which it saves: the bombing, or when the next Rocket bug may be grown, if that is later (the first some time after an aircraft was first seen, the others snuffer.every after the last). Counted from the bombing
    /// alone, the time to save was over before there was anything to save for.</summary>
    private int SavesFrom()
    {
        var from = _airSaves; if (_snufferRaised > 0) from = Math.Max(from, _snufferRaised + AirTicks(Sn.Every)); return NestMakeOf(NestSnuffer) is { } make ? Math.Max(from, _airSince + AirTicks(make.Seconds)) : from;
    }

    /// <summary>GrowHive: an ordinary nest would take what it saves for a Rocket bug. Only for a while (SavesFrom), only if it was bombed since it grew the last one, never while it couldn't grow one
    /// anyway for another reason than goods (SnufferMay), and only for goods an ordinary nest takes: what that doesn't cost isn't saved by holding it back.</summary>
    private bool SnufferSaves(in Cost nest)
    {
        if (_airSaves == 0 || _snufferRaised > _airSaves || !AirLately(SavesFrom(), Ha.Saves) || !SnufferMay(out var make)) return false;
        var c = make.Cost; for (var g = 1; g < WarState.Goods; g++) if (nest[(Good)g] > 0 && c[(Good)g] > 0 && Stored(Side.Bugs, (Good)g) < nest[(Good)g] + c[(Good)g]) return true; return false;
    }

    /// <summary>Twice a second: the way each aircraft flies while they see it; one that leaves their sight on its way off leaves that way behind.</summary>
    private void CraftTracks()
    {
        for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; ref var t = ref _craftTrack[k]; if (c.Number == 0) continue;
            if (Aloft(c) && CraftKnown(k)) { t = new CraftTrack { On = true, X = c.X, Z = c.Z, DX = (c.X - c.WasX) / Dt, DZ = (c.Z - c.WasZ) / Dt }; continue; }
            if (!t.On) continue; var was = t; t = default; if (c.Doing == CraftDoing.Falling || Math.Sqrt(was.DX * was.DX + was.DZ * was.DZ) < Ha.TrailFast || NearestPlace(was.X, was.Z) is not (var p and >= 0)) continue;
            var q = _hive.Places[p]; if (was.DX * (was.X - q.X) + was.DZ * (was.Z - q.Z) <= 0) continue; // it flies at them, not home
            _trailX = was.X; _trailZ = was.Z; _trailYaw = MathF.Atan2(was.DX, was.DZ); _trailAt = (int)_tick + 1;
        }
    }

    /// <summary>Scouts: the next nest that goes to look follows the way the last aircraft flew off, as long as no hangar and no strip is known.</summary>
    private bool FollowsHome(out float x, out float z)
    {
        x = z = 0; if (!AirLately(_trailAt, Ha.Trail)) return false; foreach (var k in _hive.Mind.Buildings) if (!k.Gone && AirMark(k.Kind)) return false;
        x = _trailX + MathF.Sin(_trailYaw) * Ha.Follow; z = _trailZ + MathF.Cos(_trailYaw) * Ha.Follow; return true;
    }

    /// <summary>HiveEyes, for an airstrip: it is hundreds of metres long, so it is known by the pieces they see, and kept as the place of one whose planks lie there whole.</summary>
    private void StripSpotted(Structure s, int slot)
    {
        ref readonly var t = ref _strips[slot]; if (t.Laid == 0) return; var q = _w!.Squares; var cur = -1; foreach (var h in _hive.Saw.Buildings) if (h.Number == s.Number) { StripFrom(t, h.X, h.Z, out var at, out _, out _); cur = Math.Clamp((int)(at / MathF.Max(1, t.Piece)), 0, StripPieces - 1); break; }
        var any = -1; var seer = -1; var whole = false; float ax = 0, az = 0; for (var p = 0; p < StripPieces; p++)
        {
            if ((t.Laid >> p & 1) == 0) continue; StripPlace(t, (p + 0.5f) * t.Piece, 0, out var x, out _, out var z); if (!q.BugsNear(q.At(x, z)) || SeerOf(x, z, _d.Airstrip.Wide / 2) is not (var by and >= 0)) continue; var sound = (t.Broken >> p & 1) == 0;
            if (any < 0 || sound && (!whole || p == cur)) { any = p; seer = by; whole = sound; ax = x; az = z; }
        }
        if (any < 0) return; var stamp = StampOf(_houses[seer]); Know(s, stamp); Moved(_hive.Saw.Buildings); if (stamp == 0) Moved(_hive.Mind.Buildings);
        void Moved(List<HiveKnows> list) { for (var k = 0; k < list.Count; k++) if (list[k].Number == s.Number) { list[k] = list[k] with { X = ax, Z = az }; return; } }
    }

    /// <summary>HiveEyes: aircraft of ours that stand where its bugs see them, outside their hangars, count as a few of ours and something on wheels.</summary>
    private void CraftSpotted()
    {
        var q = _w!.Squares; for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (!InTheOpen(c) || !q.BugsNear(q.At(c.X, c.Z))) continue; var seer = SeerOf(c.X, c.Z, CraftKindOf(c).Long / 2); if (seer >= 0) Spotted(c.X, c.Z, Math.Max(1, Ha.Parked), true, StampOf(_houses[seer]));
        }
    }
    /// <summary>It stands on the ground, in one piece, and not under a hangar's roof. Any thread.</summary>
    private bool InTheOpen(in CraftSlot c) => c.Number != 0 && c.Hp > 0 && !Aloft(c) && !Downed(c.Doing) && !(HangarAt(c.Hangar) is var h and >= 0 && InBay(c, _hangars[h]));

    // ---- Hangars and strips in its attacks

    private bool AirMark(int kind) => (uint)kind < (uint)_d.Buildings.Length && _d.Buildings[kind].Does is Purpose.Airstrip or Purpose.Hangar;
    private bool StripLeft(in HiveKnows k) { foreach (ref readonly var v in _stripVisits.AsSpan()) if (v.Number == k.Number && AirLately(v.At, Ha.Again)) return true; return false; }

    /// <summary>WorthOf: what a hangar or an airstrip it knows is worth to it; more while a bombing is fresh. A strip it has just been at: nothing for a while.</summary>
    private void AirWorth(in HiveKnows k, ref float worth)
    {
        if (!AirMark(k.Kind) || StripLeft(k)) return; worth = (_d.Buildings[k.Kind].Does == Purpose.Hangar ? Ha.HangarWorth : Ha.StripWorth) + (BombedLately() ? Ha.BombedWorth : 0);
    }

    /// <summary>RaidPoint: a flight of Bomber bugs goes for a hangar or a strip it knows before a gun as far off (a share of the distance, squared).</summary>
    private float RaidPull(int kind) => AirMark(kind) ? Math.Clamp(Ha.RaidPull, 0.01f, 1) : 1;

    /// <summary>Look: an aircraft of ours on the ground that this Bomber bug sees: the stone falls on it. Any thread.</summary>
    private bool ParkedMark(float x, float eye, float z, float sight2, bool round, ref WingState w)
    {
        var best = -1; var bd = sight2; for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (!InTheOpen(c)) continue; var d = (c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z); if (d >= bd || round && InSkyRing(c.X, c.Z) || !_g.Clear(x, eye, z, c.X, c.Y, c.Z)) continue; bd = d; best = k;
        }
        if (best < 0) return false; w.Target = -2 - _craft[best].Number; w.TargetX = _craft[best].X; w.TargetZ = _craft[best].Z; return true;
    }

    /// <summary>RunAttack: nobody can bring a whole strip down, so an attack at one is done when no sound planks lie round its aim (its Biters carry them off: PlankRaid), or when it has held the place for air.stay seconds.</summary>
    private void AirDone(HiveAttack a, ref bool done)
    {
        if (done || a.Target < 0) return; if (StripAt(a.Target) is not (var k and >= 0)) { StripGoneThere(a, ref done); return; } var now = (int)_tick + 1; if (_push.Attack != _hive.Attacks + 1 || _push.Target != a.Target) _push = new AirPush { Attack = _hive.Attacks + 1, Waits = _push.Attack == _hive.Attacks + 1 ? _push.Waits : 0, Target = a.Target, Came = now };
        ref readonly var t = ref _strips[k]; var sound = false; for (var p = 0; p < StripPieces && !sound; p++) { if (((t.Laid & ~t.Broken) >> p & 1) == 0) continue; StripPlace(t, (p + 0.5f) * t.Piece, 0, out var x, out _, out var z); sound = Dist(x, z, a.X, a.Z) < Ha.AimNear; }
        if (sound && (now - _push.Came) * Dt < Ha.Stay) return; done = true; var old = 0; for (var n = 0; n < _stripVisits.Length; n++) { if (_stripVisits[n].Number == a.Target) { old = n; break; } if (_stripVisits[n].At < _stripVisits[old].At) old = n; } _stripVisits[old] = new StripVisit { Number = a.Target, At = now };
    }
    /// <summary>The attack stands where it knew a strip, and there is none any more: it was taken down. So it is told, and the attack goes on.</summary>
    private void StripGoneThere(HiveAttack a, ref bool done)
    {
        var list = _hive.Mind.Buildings; for (var n = 0; n < list.Count; n++) if (list[n].Number == a.Target && _d.Buildings[list[n].Kind].Does == Purpose.Airstrip) { list[n] = list[n] with { Gone = true }; done = true; } if (!done) return;
        list = _hive.Saw.Buildings; for (var n = 0; n < list.Count; n++) if (list[n].Number == a.Target) list[n] = list[n] with { Gone = true };
    }
    /// <summary>This household is in an attack that has struck at an airstrip: its Biters may go for the planks, as those of a nest at rest do. (PlankErrands still asks that nobody of ours is near.)</summary>
    private bool PlankRaid(Household h) => _hive.Now is { Phase: HiveAttack.Striking, Target: >= 0 } a && StripAt(a.Target) >= 0 && a.Nests.Contains(h.I) && !Wild(h);
    private bool PlankBarred(Household h) => !PlankRaid(h) && SalvageBarred(h);

    // ---- A push that was bombed

    /// <summary>RunAttack: its nests have gathered. Bombed there or at the aim lately, it waits for the dark, if that comes soon; once, and never longer than air.waitDark seconds.</summary>
    private void AirWaits(HiveAttack a, ref bool wait)
    {
        if (wait || _dark >= Ha.Dark || !BombedLately(a.X, a.Z, Ha.Near) && !BombedLately(a.GX, a.GZ, Ha.Near) || DayTime.Night(_tick + AirTicks(Ha.WaitDark), Day) < Ha.Dark) return;
        if (_push.Attack != _hive.Attacks + 1) { _push = new AirPush { Attack = _hive.Attacks + 1, Waits = (int)_tick + 1 }; Think($"Attack {_hive.Attacks}: their aircraft were here, so it waits for the dark", a.X, a.Z); } wait = AirLately(_push.Waits, Ha.WaitDark);
    }

    /// <summary>Gather: by day, bombed lately, the nests wait under trees, if there are any near where they would gather.</summary>
    private void UnderTrees(ref float x, ref float z)
    {
        if (_dark >= Ha.Dark || !BombedLately() || Woodland is null || TreesHide(x, z)) return; const int Ways = 12; var step = (float)ILand.TreeCell; var edge = _g.Half - 60;
        for (var r = step; r <= Ha.Woods; r += step) for (var n = 0; n < Ways; n++)
        {
            var a = n * MathF.Tau / Ways + r; float px = x + MathF.Sin(a) * r, pz = z + MathF.Cos(a) * r; if (MathF.Abs(px) > edge || MathF.Abs(pz) > edge || !TreesHide(px, pz) || _g.Water(px, pz) > 0 || _g.Stuck(px, pz) || MenNear(px, pz, Ha.Woods, Stale, out _, out _) > 0) continue; x = px; z = pz; return;
        }
    }

    // ---- Planks

    /// <summary>Once a second, the computer's Hive: a nest with Biters walks to a strip it knows, waits a little way off, and its Biters carry the planks home (PlankErrands: nobody of ours near). Seen off or done, it goes home.</summary>
    private void StepPlanks()
    {
        var m = _hive; var now = (int)_tick + 1; ref var p = ref _planks;
        if (p.Nest1 > 0)
        {
            var h = _houses[p.Nest1 - 1]; if (h.Used == 0 || h.Able == 0 && !Held(h.I) || m.Doing[h.I] != HiveMind.Robbing) { p.Nest1 = 0; p.Next = now + AirTicks(Ha.PlankEvery); return; } // dead, or the Hive or a fight has given it other work
            if (h.Able == 0) return; /* all of it underground, on its way or hiding: once it is up */ if (p.Came == 0 && Dist(h.X, h.Z, p.X, p.Z) < Ha.AimNear) p.Came = now; var over = p.Came > 0 ? !AirLately(p.Came, Ha.PlankStay) : p.Went > 0 ? !AirLately(p.Went, MathF.Max(Ha.PlankWalk, p.Far / MathF.Max(1, h.March) * 1.5f)) : !AirLately(p.Sent, Ha.PlankOrder) || !OrderOut(h.I); /* not off yet: its messenger was killed, or never came */ if (!over && !(h.StungAt > 0 && _tick - h.StungAt < 2 * ISimView.TicksPerSecond)) return;
            GoHome(h, true); p.Nest1 = 0; p.Next = now + AirTicks(Ha.PlankEvery); return;
        }
        if (now < p.Next) return; p.Next = now + AirTicks(Ha.PlankEvery) / 10; float x = 0, z = 0; var found = false; foreach (var k in m.Mind.Buildings) if (!k.Gone && _d.Buildings[k.Kind].Does == Purpose.Airstrip && MenNear(k.X, k.Z, Ha.PlankClear, Stale, out _, out _) == 0) { x = k.X; z = k.Z; found = true; break; } if (!found) return;
        Household? pick = null; var pd = float.MaxValue; foreach (var h in _houses)
        {
            if (!Free(h) || h.Plan == Plan.Attack || KeptOut(h) || Held(h.I)) continue; var biters = 0; for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Role == Role.Biter && _b[i].Able) biters++; var d = Dist(h.X, h.Z, x, z); if (biters < Math.Max(1, Ha.PlankBiters) || d >= pd) continue; pd = d; pick = h;
        }
        if (pick is null) return; var off = MathF.Min(Ha.PlankFar, pd); p = new PlankParty { Nest1 = pick.I + 1, Sent = now, X = x + (pick.X - x) / MathF.Max(1, pd) * off, Z = z + (pick.Z - z) / MathF.Max(1, pd) * off };
        SetDoing(pick.I, HiveMind.Robbing); Decide(pick, new Told(OrderKind.Move, 0, p.X, p.Z)); Think("A nest goes for the planks of their airstrip", x, z);
    }

    /// <summary>GiveNest: the nest that is to go for planks has its order now: its time on the way counts from here, not from when the Hive decided.</summary>
    private void PlanksGo(Household h, in Told o) { ref var p = ref _planks; if (p.Nest1 == h.I + 1 && p.Went == 0 && o.Kind == OrderKind.Move && o.X == p.X && o.Z == p.Z) { p.Went = (int)_tick + 1; p.Far = Dist(h.X, h.Z, p.X, p.Z); } }

    // ---- Under a marked line, or a Billygoat

    /// <summary>Once a second: the lines whose orange smoke stands, and the Billygoats they see in the air.</summary>
    private void AirDangers()
    {
        _airDangerN = _airGoats = 0; var now = _tick * Dt; for (var j = 0; j < _calls.Length && _airDangerN < _airDanger.Length; j++)
        {
            ref readonly var c = ref _calls[j]; if (!c.On || !OurLine(c) || c.Stage is not ((byte)CallStage.Coming or (byte)CallStage.Landing) || now > c.Until) continue; var len = LineWay(c, out var dx, out var dz);
            _airDanger[_airDangerN++] = new AirDanger { X = (c.X + c.ToX) / 2, Z = (c.Z + c.ToZ) / 2, DX = dx, DZ = dz, Long = len / 2 + Ha.LineNear, Wide = MathF.Max(1, LoadRow(CraftLoad.Bombs)?.Wide ?? 1) / 2 + Ha.LineNear }; // a line is a line to them, smoke too: they can't tell what will fall, and what a nest does must not tell the person who plays them
        }
        for (var k = 0; k < _craft.Length && _airDangerN < _airDanger.Length; k++) { ref readonly var c = ref _craft[k]; if (c.Number == 0 || c.Kind != CraftKind.Billygoat || !Aloft(c) || c.Doing == CraftDoing.Falling || !CraftKnown(k)) continue; _airDanger[_airDangerN++] = new AirDanger { Goat = true, X = c.X, Z = c.Z, Wide = Cv.Circle + Ha.LineNear }; _airGoats++; }
    }
    /// <summary>x, z lies under one of those (goats: only the Billygoats count). Any thread.</summary>
    private bool UnderAir(float x, float z, bool goats)
    {
        for (var n = 0; n < _airDangerN; n++) { ref readonly var d = ref _airDanger[n]; float ox = x - d.X, oz = z - d.Z; if (d.Goat ? ox * ox + oz * oz < d.Wide * d.Wide : !goats && MathF.Abs(ox * d.DX + oz * d.DZ) < d.Long && MathF.Abs(ox * d.DZ - oz * d.DX) < d.Wide) return true; } return false;
    }

    /// <summary>Once a second: nests that stand and wait beside an open hole go down it while one of those is over them, and come up again air.holeStay seconds after it has passed. An order ends it at once (HideEnds).</summary>
    private void HideNests()
    {
        var m = _hive; if (m.InBody.Length == 0) return; if (_hideHole.Length != _houses.Length) { _hideHole = new int[_houses.Length]; _hideUntil = new int[_houses.Length]; } _hiding = 0;
        foreach (var h in _houses)
        {
            var n = h.I; if (_hideHole[n] > 0)
            {
                if (h.Able == 0 && InTunnel(n) == 0) { _hideHole[n] = 0; continue; } /* dead */ if (h.Able > 0 && (h.Forced || h.Plan is not (Plan.Mass or Plan.Rest))) { HideEnds(n); continue; }
                var (hx, hz) = HoleXZ(_hideHole[n] - 1); if (UnderAir(hx, hz, false) || UnderAir(h.X, h.Z, false)) { _hideUntil[n] = (int)_tick + AirTicks(Ha.HoleStay) + ISimView.TicksPerSecond; StaysDown(n); } else if (_tick >= _hideUntil[n]) { HideEnds(n); continue; } _hiding++; continue;
            }
            if (_airDangerN == 0 || _tick < _hideUntil[n] || h.Used == 0 || h.Able == 0 || RegroupOf(n) >= 0 || h.Forced || h.Plan is not (Plan.Mass or Plan.Rest) || Wild(h) || KeptOut(h) || m.Deep[n] || m.RouteN[n] != 0 || InTunnel(n) > 0 || Dist(h.X, h.Z, h.GoX, h.GoZ) > Ha.HoleNear || !UnderAir(h.X, h.Z, false)) continue;
            var best = -1; var bd = Ha.HoleNear; for (var k = 0; k < m.Tunnels.Length; k++)
            {
                ref readonly var t = ref m.Tunnels[k]; if (t.State != TunnelOpen || m.InN[k] >= m.Inside) continue; for (var e = 0; e < 2; e++) { var (x, z) = HoleXZ(k * 2 + e); var d = Dist(h.X, h.Z, x, z); if (d < bd) { bd = d; best = k * 2 + e; } }
            }
            if (best < 0) continue; _hideHole[n] = best + 1; _hideUntil[n] = (int)_tick + AirTicks(Ha.HoleStay) + ISimView.TicksPerSecond; _hiding++;
        }
    }

    /// <summary>LegHole: the hole a hiding nest goes down. Any thread.</summary>
    private bool HideHole(int nest, out float x, out float z) { x = z = 0; if ((uint)nest >= (uint)_hideHole.Length || _hideHole[nest] <= 0) return false; (x, z) = HoleXZ(_hideHole[nest] - 1); return true; }
    /// <summary>It hides in a hole now, some of it or all. Such a nest takes orders, also while all of it is below: HideEnds brings it up for them. Any thread.</summary>
    private bool Hides(int nest) => (uint)nest < (uint)_hideHole.Length && _hideHole[nest] > 0;

    /// <summary>The danger has passed; or GiveHouse: whatever a hiding nest is told (by the person, the Hive, its place, a sting) ends the hiding. Who still runs for the hole turns back; of those below one climbs out now, so there is somebody to take the
    /// order, and the rest follow one after another. Told to stay where it is, it may go down again air.holeStay seconds later. One thread.</summary>
    private void HideEnds(int n)
    {
        if (!Hides(n)) return; var m = _hive; var leg = _hideHole[n] - 1; var k = leg / 2; _hideHole[n] = 0; _hideUntil[n] = (int)_tick + AirTicks(Ha.HoleStay); Free(n, ErrandIn); if (InTunnel(n) == 0 || m.Tunnels[k].State != TunnelOpen) return;
        var at = k * m.Inside; var gap = PourGap; var due = (int)_tick; var last = due; for (var j = 0; j < m.InN[k]; j++) { if (m.InOut[at + j] != leg % 2) continue; if (_b[m.InBody[at + j]].Group == n) { m.InDue[at + j] = due; due += gap; } last = Math.Max(last, m.InDue[at + j]); }
        m.InLast[leg] = last; Pour(ref m.Tunnels[k], k); Muster(_houses[n]); // counted now, or it would pass for a nest underground until its next thought, and an order due then would be lost
    }
    /// <summary>Ticks between two that come out of a hole (tunnel.pour a second).</summary>
    private int PourGap => Math.Max(1, (int)MathF.Round(ISimView.TicksPerSecond / MathF.Max(0.05f, Td.Pour)));

    /// <summary>It is alive inside a hole or a tunnel now. Any thread.</summary>
    private bool Below(int body) => Errand(body) == ErrandInside && _b[body].Gone && _b[body].Act != Act.Dead;
    /// <summary>A nest's fighters, with those inside a hole or a tunnel: they are away, not lost (the books of an attack).</summary>
    private int FightersIn(Household h)
    {
        if (!Held(h.I)) return h.Able > 0 ? h.Fighters : 0; var n = 0; for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Role is not (Role.Porter or Role.Chrism) && (_b[i].Able || Below(i))) n++; return n;
    }

    /// <summary>Every other tick: those of a hiding nest near the hole walk to it, and those in its mouth go under. They are due out of the same hole (Pour brings them up, one after another). A hole that is blown in while they
    /// are down treats them as anybody inside (Cut). A basket on its back goes down and comes up with it.</summary>
    private void HidesIn()
    {
        var m = _hive; var mouth = MathF.Max(0.5f, Td.Hole) + 1.5f; var gap = PourGap;
        for (var n = 0; n < _hideHole.Length; n++)
        {
            if (_hideHole[n] <= 0) continue; var leg = _hideHole[n] - 1; var k = leg / 2; var h = _houses[n]; if (h.Used == 0 || Wild(h) || m.Tunnels[k].State != TunnelOpen) { _hideHole[n] = 0; Free(n, ErrandIn); continue; }
            var (hx, hz) = HoleXZ(leg); var at = k * m.Inside; for (var i = h.First; i < h.First + h.Used; i++)
            {
                ref var b = ref _b[i]; if (!b.Able || b.Riding || b.Where != 0) continue; var e = Errand(i); if (e is not (ErrandNone or ErrandIn)) continue; var d = Dist(b.X, b.Z, hx, hz);
                if (e == ErrandNone) { if (d < Ha.HoleNear && b.Climb <= 0 && b.Threat < 0 && b.Carries < 0 && !(b.Role == Role.Bier && BierBusy(i)) /* chosen for a tunnel, its order on the way: underground it would be taken for gone (TunnelGoes) */) _errand[i] = ErrandIn; continue; } if (d > mouth || m.InN[k] >= m.Inside) continue;
                b.InTrench = false; b.Threat = -1; b.VX = b.VZ = 0; b.Gone = true; b.Under = -1; b.Climb = 0; _errand[i] = ErrandInside; var due = Math.Max(_hideUntil[n], m.InLast[leg] + gap); m.InLast[leg] = due;
                m.InBody[at + m.InN[k]] = i; m.InDue[at + m.InN[k]] = due; m.InOut[at + m.InN[k]] = (byte)(leg % 2); m.InN[k]++; Inside(i, 1);
            }
        }
    }
    /// <summary>It isn't over yet: those of this nest who are down come up later.</summary>
    private void StaysDown(int n)
    {
        var m = _hive; var leg = _hideHole[n] - 1; var k = leg / 2; var at = k * m.Inside; var gap = PourGap; var due = _hideUntil[n];
        for (var j = 0; j < m.InN[k]; j++) if (m.InOut[at + j] == leg % 2 && _b[m.InBody[at + j]].Group == n) { m.InDue[at + j] = due; due += gap; } m.InLast[leg] = Math.Max(m.InLast[leg], due);
    }

    /// <summary>A Glue bug with a Billygoat over its nest throws smoke over its own, if none stands there. It hides them; it can't hurt an aircraft, and one that flies low blows it away. Any thread: itself and a deed. True: that was
    /// its tick.</summary>
    private bool GlueHides(int i, ref Body b, Household h, ref Task t, FxList fx)
    {
        if (b.Role != Role.Censer || !h.Awake) return false; if (t.Duty != Duty.Attack && b.Act == Act.Fire && b.ActTime < 1.1f) { Move(i, ref b, 0, 0, false); return true; }
        if (_airGoats == 0 || b.Cool > 0 || b.InTrench || !UnderAir(b.X, b.Z, true) || InCloud(b.X, b.Z) || !b.Dice.Chance(2f / ISimView.TicksPerSecond) /* not all at once; one that rests is asked more seldom (Still) */) return false; var s = _d.Spray;
        b.Cool = MathF.Max(1, Ha.SmokeEvery) * b.Dice.Range(0.8f, 1.3f); Move(i, ref b, 0, 0, false); b.Act = Act.Fire; b.ActTime = 0; ref var f = ref fx.Add(FxKind.Spray, i); f.X = b.X + Bell(ref b.Dice) * s.Spread; f.Z = b.Z + Bell(ref b.Dice) * s.Spread; f.At = 0.3f; f.W = 0; return true;
    }
}
