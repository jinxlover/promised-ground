namespace Dirtside.Sim.Battle;

// v0.3.4 (v034-hive, B15; plan section 5): Biters strip our wrecks and ruins and carry the iron home (the mine errand's pattern, BattleSim.War.Mines.cs). Once a second every wreck with iron
// left (vehicle wrecks and our ruins' shadows alike) and no man of ours within strip.calm gets the nearest free Biter within strip.reach (inside its household's own eyes, hive.eyes: no
// cheating), at most strip.most at once and one at a wreck. It walks there, works strip.seconds, lifts strip.trip iron (Toiled, one thread), and carries it to its drop-off. A ruin
// sinks as it is stripped and is gone with its last iron; a vehicle wreck stripped bare is gone, no pile. Men near end it. "A wreck is rubbish to us, stores to them."
public sealed partial class BattleSim
{
    /// <summary>By body: the place in the wreck list + 1 of the wreck a Biter strips (0 none). Sized lazily, as _salvage.</summary>
    private int[] _strip = [];
    /// <summary>By place in the wreck list: a Biter is on it (made again once a second).</summary>
    [Save.Made("made again once a second (v034-hive)")] private bool[] _stripTaken = [];

    /// <summary>Once a second (StepHive034, one thread): errands that can't go on end; each wreck with iron and no man near gets the nearest free Biter.</summary>
    private void StripErrands()
    {
        var w = _w!; if (_errand.Length != _b.Length) return; if (_strip.Length != _b.Length) { var was = _strip; _strip = new int[_b.Length]; Array.Copy(was, _strip, Math.Min(was.Length, _strip.Length)); }
        var list = w.Wrecks; if (_stripTaken.Length != list.Length) _stripTaken = new bool[list.Length]; Array.Clear(_stripTaken); Array.Clear(_plankTaken); var sd = _d.Strip; var calm = MathF.Max(0, sd.Calm); var busy = 0;
        for (var i = FirstBug; i < _b.Length; i++)
        {
            if (_errand[i] != ErrandStrip) continue; ref var b = ref _b[i]; if (!b.Able || b.Gone || InRoom(b)) { EndStrip(i); continue; } busy++; if (b.Load != 0) continue; // carrying it home
            var r = _strip[i] - 1; if (r >= PlankBase) { if (!PlankGoesOn(r - PlankBase, calm) || (uint)b.Group < (uint)_houses.Length && PlankBarred(_houses[b.Group]) /* v0310-minds: in an attack on the strip too */) { EndStrip(i); busy--; } continue; } // v0310-strip: the planks of an airstrip (BattleSim.War.AirstripHurt.cs)
            if ((uint)r >= (uint)list.Length || !list[r].Used || list[r].IronBack <= 0 || calm > 0 && CountNear(list[r].X, list[r].Z, calm, Side.Humans) > 0 || (uint)b.Group < (uint)_houses.Length && SalvageBarred(_houses[b.Group])) { EndStrip(i); busy--; continue; }
            _stripTaken[r] = true;
        }
        var reach = MathF.Max(0, sd.Reach); var most = Math.Max(0, sd.Most); if (reach <= 0 || busy >= most) return;
        for (var r = 0; r < list.Length && busy < most; r++)
        {
            if (!list[r].Used || list[r].IronBack <= 0 || _stripTaken[r]) continue; float x = list[r].X, z = list[r].Z; if (calm > 0 && CountNear(x, z, calm, Side.Humans) > 0) continue;
            var best = FreeBiter(x, z, reach); if (best < 0) continue; SendStripper(best, r, x, z); _stripTaken[r] = true; busy++; Think(list[r].Kind == WreckKind.Ruin ? "A Biter is sent to strip one of their ruins" : list[r].Kind == WreckKind.Carcass ? "A Biter is sent to strip one of the big dead" /* v0.3.5 (v035-bugs, C15) */ : "A Biter is sent to strip one of their wrecks", x, z);
        }
        PlankErrands(reach, calm, most, ref busy); // v0310-strip: and the planks of our airstrips
    }

    /// <summary>The free Biter nearest x, z, within reach of it. -1: none.</summary>
    private int FreeBiter(float x, float z, float reach, bool planks = false)
    {
        var best = -1; var bd = reach * reach;
        for (var n = 0; n < _houses.Length; n++)
        {
            var h = _houses[n]; if (h.Used == 0 || h.Able == 0 || (planks ? PlankBarred(h) : SalvageBarred(h)) || (uint)n < (uint)_box.Length && _box[n].Far(x, z, reach)) continue;
            for (var i = h.First; i < h.First + h.Used; i++)
            {
                ref readonly var b = ref _b[i]; if (b.Role != Role.Biter || !b.Able || b.Gone || b.Riding || InRoom(b) || b.Load != 0 || b.Carries >= 0 || b.Threat >= 0 || b.Target >= 0 || Errand(i) != ErrandNone) continue;
                var d = (b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z); if (d < bd) { bd = d; best = i; }
            }
        }
        return best;
    }

    /// <summary>That Biter is sent to strip what stands at x, z. place: in the wreck list, or (from PlankBase on) a piece of an airstrip.</summary>
    private void SendStripper(int i, int place, float x, float z)
    {
        Stir(i); ref var c = ref _b[i]; _errand[i] = ErrandStrip; _strip[i] = place + 1; c.Job = BodyJob.Salvaging; c.Wait = 0; if (c.InTrench) { c.InTrench = false; c.Node = -1; } _task[i] = new Task { Duty = Duty.Scout, X = x, Z = z, Node = -1, Other = -1 };
    }

    /// <summary>A Biter's strip errand ends: it stands and goes back to its household's orders (a load it holds still goes home with it as a basket's would not: it keeps it until it is home).</summary>
    private void EndStrip(int i)
    {
        if ((uint)i < (uint)_strip.Length) _strip[i] = 0; _errand[i] = ErrandNone; ref var b = ref _b[i]; if (b.Job == BodyJob.Salvaging && b.Load == 0) b.Job = BodyJob.None; b.Work = 0; if (b.Act == Act.Work) Do(ref b, Act.Idle);
        ref var t = ref _task[i]; t.Duty = Duty.Rest; t.Other = -1;
    }

    /// <summary>OnErrandMore for ErrandStrip (many threads: writes only this body and its deeds): to the wreck (a ruin's edge), works strip.seconds, asks for a load (FxKind.Toil, B = -2 - its
    /// place), then home to its drop-off with it (FxKind.Toil, B = -1: Toiled empties it and StripDelivered ends the errand).</summary>
    partial void StripErrand(int i, ref Body b, BattleData.KindData k, float pace, byte errand, ref bool took)
    {
        took = true; var w = _w; if (w is null || (uint)i >= (uint)_strip.Length || (uint)b.Group >= (uint)_houses.Length) { Move(i, ref b, 0, 0, false); return; } var fx = _bodyFx[i / Piece];
        if (b.Load != 0)
        {
            var h = _houses[b.Group]; var (hx, hz) = DropAt(h, b.X, b.Z); var a = i * 2.39996f; float tx = hx + 2.5f * MathF.Sin(a), tz = hz + 2.5f * MathF.Cos(a);
            if (!WalkTo(i, ref b, tx, tz, 2, k.Walk * pace * MathF.Max(0.1f, Mnd.CarryPace), Act.Carry)) return;
            if (b.Wait <= 0) { fx.Add(FxKind.Toil, i, -1); b.Wait = 1; } if (b.Act != Act.Idle) Do(ref b, Act.Idle); return;
        }
        var r = _strip[i] - 1; float wx = 0, wz = 0, edge = 1; var plank = r >= PlankBase; if (plank ? !PlankAt(r - PlankBase, out wx, out wz) : (uint)r >= (uint)w.Wrecks.Length || !w.Wrecks[r].Used || w.Wrecks[r].IronBack <= 0) { Move(i, ref b, 0, 0, false); if (b.Act != Act.Idle) Do(ref b, Act.Idle); return; } // StripErrands ends it
        if (!plank) { ref readonly var wr = ref w.Wrecks[r]; wx = wr.X; wz = wr.Z; edge = wr.Kind is WreckKind.Ruin or WreckKind.Carcass ? WreckEdge(r) : 2.5f; } // a ruin: its longer half and a step, as the labourers' gangs (reachable from every face); v0.3.5 (v035-bugs, C15): a big dead bug's block too
        if (!WalkTo(i, ref b, wx, wz, edge + k.Radius, k.Walk * pace, Act.Walk)) return;
        b.Yaw = b.AimYaw = Turn(b.Yaw, MathF.Atan2(wx - b.X, wz - b.Z), k.Turn * Dt);
        if (b.Act != Act.Work) { Do(ref b, Act.Work); b.Work = 0; b.Wait = MathF.Max(0.5f, _d.Strip.Seconds) * b.Dice.Range(0.85f, 1.15f); return; } // cuts it loose (a Work with no Work left: never a mound)
        b.Work = 0; if (b.Wait > 0) return; fx.Add(FxKind.Toil, i, -2 - r); b.Wait = 1;
    }

    /// <summary>Toiled (one thread): the Biter at its wreck lifts strip.trip iron (or what is left). A ruin sinks; a wreck or ruin stripped bare is gone, no pile.</summary>
    private void StripLift(int i, ref Body b, int r)
    {
        var w = _w!; if (Errand(i) != ErrandStrip || b.Load != 0) return; if (r >= PlankBase) { PlankLift(i, ref b, r - PlankBase); return; } /* v0310-strip: planks off an airstrip */ if ((uint)r >= (uint)w.Wrecks.Length || !w.Wrecks[r].Used || w.Wrecks[r].IronBack <= 0) return; ref var wr = ref w.Wrecks[r];
        var n = Math.Min(Math.Max(1, _d.Strip.Trip), wr.IronBack); wr.IronBack -= n; b.Load = (byte)Good.Iron; b.Many = (ushort)n; b.Wait = 0; Do(ref b, Act.Carry);
        if (wr.Kind == WreckKind.Ruin && RuinOfShadow(r) is { } ruin && (uint)ruin.Slot < (uint)_sunk.Length) { _sunk[ruin.Slot] = Sunk(wr); ruin.Version++; }
        if (wr.IronBack <= 0) { var was = wr; wr = default; w.WreckCount--; ShadowGone(was); w.CoverVersion++; }
    }

    /// <summary>Toiled: a Biter that has emptied our iron into the Hive is done with its errand. One thread.</summary>
    private void StripDelivered(int i)
    {
        if (Errand(i) != ErrandStrip) return; if (_w is not null) _rec.LoadsStripped++; /* v0.3.6 (v036-bughand, D24): a load home */ _errand[i] = ErrandNone; if ((uint)i < (uint)_strip.Length) _strip[i] = 0; ref var b = ref _b[i]; if (b.Job == BodyJob.Salvaging) b.Job = BodyJob.None;
        ref var t = ref _task[i]; t.Duty = Duty.Rest; t.Other = -1;
    }

    /// <summary>InspectBug: a Biter stripping (carrying once loaded), a Mason mending a finished work.</summary>
    private void HiveDoing034(int i, byte errand, ref byte doing)
    {
        ref readonly var b = ref _b[i]; if (errand == ErrandStrip) { doing = b.Load != 0 ? BugCarries : BugStrips; return; }
        if (b.Role == Role.Mason && _task[i].Duty == Duty.Heal) { doing = BugHeals; return; } // v0.3.5 (v035-bugs, C16): a Mason healing a crater
        if (b.Role == Role.Mason && _task[i].Duty == Duty.Build && _w is { } w && (uint)_task[i].Other < (uint)w.Buildings.Count && w.Buildings[_task[i].Other] is { Built: >= 1, Ruin: false }) doing = BugMends;
    }
}
