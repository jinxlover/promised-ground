using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.2 (v032-field, G10; E:/Dirtside-data/v032-prep/plan-v032-field.md 1). Land mines: a third kind of piece in the DefenceBook, laid as a belt with the line tool like barbed wire
// (mines.every m along, mines.rows staggered rows mines.across m apart), built stretch by stretch by Engineers (Research: charges).
// - Hidden from the bugs: the bugs' eyes never see the belt (SideSight BugSaw, the Hive's Know skip it) and the bug player's picture gets only the mines they have found.
// - A bug of at least mines.leastMass that treads within mines.half of a live mine sets it off: our own burst (MineBlast, war.json mines kg, damage, pen), which never sets off or
//   breaks the next mine of the belt. Then the bugs know the rest of that belt within mines.tell m (Found). Biters never set one off: within mines.sniff m they find it.
// - Found mines are fetched (the bugs recycle): once a second the nearest free Biter within mines.fetchReach m of a found, unclaimed mine with no man of ours within mines.calm m
//   is sent on an errand (ErrandSalvage): it walks to it, works it loose for mines.dig s (its cut), lifts it in its jaws and carries it home, where it becomes mines.iron iron in the
//   Hive's store (the same delivery as every basket, HiveGrow.cs Toiled). The hole stays (Lifted) until Engineers mend the belt. Men coming near before it is out end the errand.
// - Shells and grenades break mines quietly (HurtPiece: Blown, no blast inside a blast).
// Bodies move on many threads: they read the book and write themselves and their deeds; what they do to a mine is a deed (FxKind.Wall, W = piece + 1), carried out on one thread.
public sealed partial class BattleSim
{
    private static readonly BattleData.MinesData NoMines = new();
    /// <summary>war.json mines.</summary>
    private BattleData.MinesData Mnd => _d.Mines ?? NoMines;

    /// <summary>By body: the mine (+1; 0 none) it stood on at its last step, so one tread sets one off once. Written by each body for itself.</summary>
    [Save.Made("where each body stands among the mines; found again at the next step")] private int[] _onMine = [];
    /// <summary>By body: the mine (+1; 0 none) a Biter on ErrandSalvage was sent to dig out. One thread writes it (MineErrands, Toiled, Regroup's Clean); the body reads it.</summary>
    private int[] _salvage = [];
    /// <summary>The found, live mines (piece numbers), made again once a second in MineErrands; at most 512 are fetched at once.</summary>
    [Save.Made("made again once a second from the book")] private readonly int[] _foundMines = new int[512]; [Save.Made("made again with the list")] private int _foundN;
    /// <summary>While a mine's own burst is under way (HurtPiece leaves the belt's other mines alone).</summary>
    [Save.Made("only within one burst")] private bool _mineBurst;
    /// <summary>Live mines in the book at the last count (once a second; a belt laid since is felt within the second). None: bodies skip the look.</summary>
    [Save.Made("counted again once a second")] private int _minesLive = 1;

    /// <summary>Once a tick before the hash (StepDefences): the mine arrays (an older save lacks them), the reach a mine is hashed by, the arrays by body. One thread.</summary>
    private void MinesStep(DefenceBook bk)
    {
        bk.MinesReady(); var reach = MathF.Max(1, MathF.Max(Mnd.Sniff, Mnd.Half + 1.5f)); if (bk.MineReach != reach) { bk.MineReach = reach; bk.Version++; }
        if (_onMine.Length != _b.Length) _onMine = new int[_b.Length]; if (_salvage.Length != _b.Length) { var was = _salvage; _salvage = new int[_b.Length]; Array.Copy(was, _salvage, Math.Min(was.Length, _salvage.Length)); }
    }

    /// <summary>A mine still in the ground (whole or hurt, its line standing).</summary>
    private bool LiveMine(DefenceBook bk, int p) => (uint)p < (uint)bk.N && bk.Kind[p] == DefenceBook.Mine && Standing(bk, p);
    private static Vector2 MineSpot(DefenceBook bk, int p) => new(bk.X[p] + bk.OffX[p], bk.Z[p] + bk.OffZ[p]);

    /// <summary>The nearest live mine within r of x, z (unfound only: those the bugs don't know yet), or -1. Any thread: reads only.</summary>
    private int MineAt(DefenceBook bk, float x, float z, float r, bool unfound)
    {
        Span<short> found = stackalloc short[32]; var n = bk.PiecesAt(bk.Key(x, z), found); var best = -1; var bd = r * r;
        for (var j = 0; j < n; j++)
        {
            var p = found[j]; if (bk.Kind[p] != DefenceBook.Mine || !Standing(bk, p) || unfound && bk.Found[p]) continue; float dx = bk.X[p] + bk.OffX[p] - x, dz = bk.Z[p] + bk.OffZ[p] - z, d = dx * dx + dz * dz;
            if (d <= bd) { bd = d; best = p; }
        }
        return best;
    }

    /// <summary>A bug's step among the mines (DefenceSlow, many threads: itself and its deeds). A Biter sniffs out a hidden one; any other bug of weight treads one off, once a tread.</summary>
    private void MineUnderfoot(int i, ref Body b, DefenceBook bk, FxList fx)
    {
        if (_minesLive == 0 || b.Air > 0.3f) { _onMine[i] = 0; return; } // none laid; in the air (a leap, thrown): nothing trodden
        if (b.Role == Role.Biter)
        {
            _onMine[i] = 0; if (Mnd.Sniff <= 0) return; var s = MineAt(bk, b.X, b.Z, Mnd.Sniff, true); if (s < 0) return;
            ref var g = ref fx.Add(FxKind.Wall, i); g.W = (ushort)(s + 1); g.V = ByFind; g.X = b.X; g.Z = b.Z; g.At = 0.5f; return;
        }
        var k = _d.Kinds[b.Kind]; if (k.Mass < Mnd.LeastMass) { _onMine[i] = 0; return; }
        var p = MineAt(bk, b.X, b.Z, MathF.Max(0.05f, Mnd.Half) + k.Radius * 0.5f, false);
        if (p >= 0 && _onMine[i] != p + 1) { ref var f = ref fx.Add(FxKind.Wall, i); f.W = (ushort)(p + 1); f.V = ByStep; f.X = b.X; f.Z = b.Z; f.At = 0.5f; }
        _onMine[i] = p + 1;
    }

    /// <summary>v0.3.3 (v033-hill): a heavy body's one foot at x, z (a Hill bug has four, far from its middle): a mine within mines.half + reach of it is trodden off, once a tread
    /// (the body's last mine is kept as for any bug). True: one went off under this foot. Many threads: itself and its deeds.</summary>
    private bool MineUnderfoot(int i, ref Body b, DefenceBook bk, FxList fx, float x, float z, float reach)
    {
        if (_minesLive == 0 || b.Air > 0.3f || _d.Kinds[b.Kind].Mass < Mnd.LeastMass) return false; var p = MineAt(bk, x, z, MathF.Max(0.05f, Mnd.Half) + MathF.Max(0, reach), false);
        if (p < 0 || _onMine[i] == p + 1) return false; ref var f = ref fx.Add(FxKind.Wall, i); f.W = (ushort)(p + 1); f.V = ByStep; f.X = x; f.Z = z; f.At = 0.5f; _onMine[i] = p + 1; return true;
    }

    /// <summary>A deed on a live mine (PieceStruck, one thread): trodden on, sniffed out, dug loose.</summary>
    private void MineDeed(DefenceBook bk, int p, in Fx f)
    {
        if (!LiveMine(bk, p)) return;
        if (f.V == ByStep) { MineGoesOff(bk, p, f.A, f.At); return; }
        if (f.V == ByFind) { bk.Found[p] = true; return; }
        if (f.V == ByLift) MineLifted(bk, p, f.A);
    }

    /// <summary>A mine goes off under a bug: our burst on its spot (the bug that trod on it takes all of it), and its belt within mines.tell m is known to the bugs. One thread.</summary>
    private void MineGoesOff(DefenceBook bk, int p, int by, float at)
    {
        var s = _w!.Buildings[bk.Line[p]]; var spot = MineSpot(bk, p); bk.State[p] = DefenceBook.Blown; bk.Hp[p] = 0; bk.Found[p] = false; bk.Claim[p] = 0;
        TellField(bk, p, spot); if ((uint)by >= (uint)_b.Length) by = 0;
        _mineBurst = true; try { Blast(spot.X, spot.Y, 0.1f, MineBlast, by, _b[by].Side == Side.Bugs ? by : -1, at); } finally { _mineBurst = false; }
        LineHealth(bk, s);
    }

    /// <summary>The other live mines of the same belt within mines.tell m of a burst are found.</summary>
    private void TellField(DefenceBook bk, int p, Vector2 spot)
    {
        var k = bk.Line[p]; if (k < 0 || Mnd.Tell <= 0) return; var r = Mnd.Tell * Mnd.Tell;
        for (var q = bk.First[k]; q < bk.First[k] + bk.Count[k] && q < bk.N; q++) if (q != p && LiveMine(bk, q) && Vector2.DistanceSquared(MineSpot(bk, q), spot) <= r) bk.Found[q] = true;
    }

    /// <summary>A Biter has worked a mine loose: it lifts it in its jaws (iron, mines.iron) and the hole stays. Only the Biter it was claimed for. One thread.</summary>
    private void MineLifted(DefenceBook bk, int p, int i)
    {
        if ((uint)i >= (uint)_b.Length) return; ref var b = ref _b[i]; if (!b.Able || b.Load != 0 || bk.Claim[p] != b.Id + 1 || Errand(i) != ErrandSalvage) return;
        var s = _w!.Buildings[bk.Line[p]]; var spot = MineSpot(bk, p); bk.State[p] = DefenceBook.Lifted; bk.Hp[p] = 0; bk.Found[p] = false; bk.Claim[p] = 0;
        b.Load = (byte)Good.Iron; b.Many = (ushort)Math.Clamp(Mnd.Iron, 1, 1000); b.Job = BodyJob.Salvaging; b.Wait = 0; Do(ref b, Act.Carry);
        Log(b.Id, false, Side.Bugs, Choice.Salvage, Why.FoundGap, spot.X, spot.Y, -1); LineHealth(bk, s);
    }

    /// <summary>Once a second (StepDefences, one thread): the found mines listed; errands that can't go on end (the Biter gone, the mine gone, men of ours come near before it is out);
    /// claims nobody holds are let go; each found, unclaimed mine with no man of ours within mines.calm gets the nearest free Biter within mines.fetchReach.</summary>
    private void MineErrands(DefenceBook bk)
    {
        if (_errand.Length != _b.Length || _salvage.Length != _b.Length) return; var calm = MathF.Max(0, Mnd.Calm);
        _foundN = 0; var live = 0; for (var p = 0; p < bk.N; p++) { if (!LiveMine(bk, p)) continue; live++; if (bk.Found[p] && _foundN < _foundMines.Length && !_w!.Buildings[bk.Line[p]].Ruin) _foundMines[_foundN++] = p; } _minesLive = live;
        for (var i = FirstBug; i < _b.Length; i++)
        {
            if (_errand[i] != ErrandSalvage) continue; ref var b = ref _b[i]; if (!b.Able || b.Gone || InRoom(b)) { EndSalvage(i, bk); continue; } if (b.Load != 0) continue; // carrying it home: Salvage and Toiled see it there
            var p = _salvage[i] - 1; if (!LiveMine(bk, p) || bk.Claim[p] != b.Id + 1) { p = -1; for (var j = 0; j < _foundN; j++) if (bk.Claim[_foundMines[j]] == b.Id + 1) { p = _foundMines[j]; break; } } // the book was packed tighter: find its mine again
            if (p < 0 || calm > 0 && CountNear(MineSpot(bk, p).X, MineSpot(bk, p).Y, calm, Side.Humans) > 0 || (uint)b.Group < (uint)_houses.Length && SalvageBarred(_houses[b.Group])) { EndSalvage(i, bk); continue; }
            _salvage[i] = p + 1;
        }
        for (var j = 0; j < _foundN; j++)
        {
            var p = _foundMines[j]; if (bk.Claim[p] == 0) continue; var by = SlotOf(bk.Claim[p] - 1); if (by < 0 || Errand(by) != ErrandSalvage || _salvage[by] != p + 1) bk.Claim[p] = 0;
        }
        var reach = MathF.Max(0, Mnd.FetchReach); if (reach <= 0) return;
        // v0.3.3 (v033-perf C2): the same Biters sent as before, with far fewer looks. The mines that want one (found, unclaimed, no man near) are listed first; then one pass over
        // the households keeps the free Biters that could reach any of them, in household then body order; then each mine looks only through that short list (the household's own
        // box test kept per mine, nearest strictly first, so the same Biter wins as before). A Biter sent leaves the list.
        var wanted = 0; float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
        for (var j = 0; j < _foundN; j++)
        {
            var p = _foundMines[j]; if (bk.Claim[p] != 0) continue; var spot = MineSpot(bk, p); if (calm > 0 && CountNear(spot.X, spot.Y, calm, Side.Humans) > 0) continue;
            _wantMines[wanted++] = p; x0 = MathF.Min(x0, spot.X); x1 = MathF.Max(x1, spot.X); z0 = MathF.Min(z0, spot.Y); z1 = MathF.Max(z1, spot.Y);
        }
        if (wanted == 0) return;
        if (_freeBiters.Length < _b.Length) { _freeBiters = new int[_b.Length]; _freeHouse = new int[_b.Length]; }
        var free = 0; float bx0 = x0 - reach, bx1 = x1 + reach, bz0 = z0 - reach, bz1 = z1 + reach;
        for (var n = 0; n < _houses.Length; n++)
        {
            var h = _houses[n]; if (h.Used == 0 || h.Able == 0 || SalvageBarred(h)) continue;
            if ((uint)n < (uint)_box.Length) { ref readonly var r = ref _box[n]; if (r.X1 + reach < x0 || r.X0 - reach > x1 || r.Z1 + reach < z0 || r.Z0 - reach > z1) continue; } // far from every wanted mine
            for (var i = h.First; i < h.First + h.Used; i++)
            {
                ref readonly var b = ref _b[i]; if (b.Role != Role.Biter || !b.Able || b.Gone || b.Riding || InRoom(b) || b.Load != 0 || b.Carries >= 0 || b.Threat >= 0 || b.Target >= 0 || Errand(i) != ErrandNone) continue;
                if (b.X <= bx0 || b.X >= bx1 || b.Z <= bz0 || b.Z >= bz1) continue; // farther than the reach from every wanted mine
                _freeBiters[free] = i; _freeHouse[free++] = n;
            }
        }
        if (free == 0) return;
        for (var j = 0; j < wanted; j++)
        {
            var p = _wantMines[j]; var spot = MineSpot(bk, p); var best = -1; var at = -1; var bd = reach * reach;
            for (var k = 0; k < free; k++)
            {
                var i = _freeBiters[k]; if (i < 0) continue; var n = _freeHouse[k]; if ((uint)n < (uint)_box.Length && _box[n].Far(spot.X, spot.Y, reach)) continue;
                ref readonly var b = ref _b[i]; var d = (b.X - spot.X) * (b.X - spot.X) + (b.Z - spot.Y) * (b.Z - spot.Y); if (d < bd) { bd = d; best = i; at = k; }
            }
            if (best < 0) continue; Stir(best); _freeBiters[at] = -1; ref var c = ref _b[best]; _errand[best] = ErrandSalvage; _salvage[best] = p + 1; bk.Claim[p] = c.Id + 1; c.Job = BodyJob.Salvaging; c.Wait = 0; if (c.InTrench) { c.InTrench = false; c.Node = -1; }
            _task[best] = new Task { Duty = Duty.Scout, X = spot.X, Z = spot.Y, Node = -1, Other = -1 }; Think("A Biter is sent to dig out a mine", spot.X, spot.Y);
        }
    }

    /// <summary>v0.3.3 (v033-perf C2): scratch of one MineErrands: the mines wanting a Biter, the free Biters that could reach one and their households.</summary>
    [Save.Made("scratch of one MineErrands")] private readonly int[] _wantMines = new int[512];
    [Save.Made("scratch of one MineErrands")] private int[] _freeBiters = [], _freeHouse = [];

    /// <summary>A household whose Biters are not sent for mines: wild, striking or on the attack, walking a patrol or answering a summons (HiveMind 8, 9: they keep their round).</summary>
    private bool SalvageBarred(Household h)
    {
        var m = _hive; if ((uint)h.I < (uint)m.Wild.Length && m.Wild[h.I] || Striking(h) || h.Plan == Plan.Attack || h.Forced) return true; // v0.3.2 (review): nor mid-charge at the bug player's word
        return (uint)h.I < (uint)m.Doing.Length && m.Doing[h.I] is HiveMind.Patrolling or HiveMind.Answering;
    }

    /// <summary>A Biter inside a building's rooms or climbing its wall: RoomBug steps it and never OnErrand (a sleeping room doesn't step it at all), so it is never sent and an errand ends.</summary>
    private static bool InRoom(in Body b) => b.Within >= 0 || b.Where == WhereIs.Room || b.Act == Act.Climb;

    /// <summary>A Biter's salvage errand ends (its claim let go): it stands and goes back to its household's orders. One thread.</summary>
    private void EndSalvage(int i, DefenceBook bk)
    {
        var p = _salvage[i] - 1; if ((uint)p < (uint)bk.N && bk.Claim[p] == _b[i].Id + 1) bk.Claim[p] = 0; _salvage[i] = 0; _errand[i] = ErrandNone; ref var b = ref _b[i];
        if (b.Job == BodyJob.Salvaging && b.Load == 0) b.Job = BodyJob.None; b.Work = 0; if (b.Act == Act.Work) Do(ref b, Act.Idle); ref var t = ref _task[i]; t.Duty = Duty.Rest; t.Other = -1;
    }

    /// <summary>OnErrand for ErrandSalvage (many threads: writes only this body and its deeds): to the mine, works it loose (its cut) for mines.dig s, then home with it in its jaws;
    /// at the burrow it empties into the Hive (FxKind.Toil, B = -1: HiveGrow.cs Toiled ends the errand).</summary>
    partial void Salvage(int i, ref Body b, BattleData.KindData k, float pace, ref bool took)
    {
        took = true; if (_def is not { } bk || (uint)i >= (uint)_salvage.Length) { Move(i, ref b, 0, 0, false); return; } var fx = _bodyFx[i / Piece];
        if (b.Load != 0)
        {
            var h = _houses[b.Group]; var (hx, hz) = DropAt(h, b.X, b.Z); /* v0.3.4 (v034-hive, B16): the nearer of its burrow and its place's Cistern */ var a = i * 2.39996f; float tx = hx + 2.5f * MathF.Sin(a), tz = hz + 2.5f * MathF.Cos(a);
            if (!WalkTo(i, ref b, tx, tz, 2, k.Walk * pace * MathF.Max(0.1f, Mnd.CarryPace), Act.Carry)) return;
            if (b.Wait <= 0) { fx.Add(FxKind.Toil, i, -1); b.Wait = 1; } if (b.Act != Act.Idle) Do(ref b, Act.Idle); return;
        }
        var p = _salvage[i] - 1; if (!LiveMine(bk, p) || bk.Claim[p] != b.Id + 1) { Move(i, ref b, 0, 0, false); if (b.Act != Act.Idle) Do(ref b, Act.Idle); return; } // MineErrands finds it again or ends it
        var spot = MineSpot(bk, p); if (!WalkTo(i, ref b, spot.X, spot.Y, k.Radius + 0.6f, k.Walk * pace, Act.Walk)) return;
        b.Yaw = b.AimYaw = Turn(b.Yaw, MathF.Atan2(spot.X - b.X, spot.Y - b.Z), k.Turn * Dt);
        if (b.Act != Act.Work) { Do(ref b, Act.Work); b.Work = 0; b.Wait = MathF.Max(0.5f, Mnd.Dig) * b.Dice.Range(0.85f, 1.15f); return; } // chisels at it (a Work with no Work left: never a mound)
        b.Work = 0; if (b.Wait > 0) return; ref var f = ref fx.Add(FxKind.Wall, i); f.W = (ushort)(p + 1); f.V = ByLift; f.X = spot.X; f.Z = spot.Y; f.At = 0.5f; b.Wait = 1;
    }

    /// <summary>A body on its own walks straight towards x, z (round what stands in the way), running from beyond mines.runFrom m; true once within stop m (it stands).</summary>
    private bool WalkTo(int i, ref Body b, float x, float z, float stop, float speed, Act act)
    {
        float dx = x - b.X, dz = z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d <= stop) { Move(i, ref b, 0, 0, false); return true; }
        if (d > MathF.Max(0, Mnd.RunFrom)) { RunTo(i, ref b, x, z, 0, speed, act); return false; }
        float ux = dx / d, uz = dz / d; if (b.Held > 1 && b.Over <= 0) b.Over = 3; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * speed, uz * speed, true); Do(ref b, act); return false;
    }

    /// <summary>InspectBug: a Biter fetching a mine is at work while it digs, carrying once it has it.</summary>
    partial void SalvageDoing(int i, byte errand, ref byte doing) { if (errand == ErrandSalvage) doing = _b[i].Load != 0 ? BugCarries : BugWorks; }

    /// <summary>Blast's numbers for a mine's burst (war.json mines kg, damage, pen).</summary>
    partial void MineBlastOf(int what, ref (float Kg, float Damage, float Pen) r) { if (what == MineBlast) r = (MathF.Max(0.05f, Mnd.Kg), Mnd.Damage, Mnd.Pen); }
    /// <summary>A mine's burst against buildings (war.json mines.vsBuildings).</summary>
    partial void MineVs(int what, ref float vs) { if (what == MineBlast) vs = Mnd.VsBuildings; }

    /// <summary>HiveGrow.cs Toiled: a Biter that has emptied a mine's iron into the Hive is done with its errand. One thread.</summary>
    private void SalvageDelivered(int i)
    {
        if (Errand(i) != ErrandSalvage) return; _errand[i] = ErrandNone; if ((uint)i < (uint)_salvage.Length) _salvage[i] = 0; ref var b = ref _b[i]; if (b.Job == BodyJob.Salvaging) b.Job = BodyJob.None;
        ref var t = ref _task[i]; t.Duty = Duty.Rest; t.Other = -1;
    }
}
