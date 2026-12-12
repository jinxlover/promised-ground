using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The AI troop commander's hand (Build 3, item 21). TRACK "aide" OWNS THIS FILE. The brain is Commander.cs; its state is WarState.Aide, saved with the war.
// Handing over: in a war OrderKind.Auto gives a squad to the commander (What 1 Defend, 2 Advance, 0 Defend; X, Z its goal, 0, 0 its own choice). Any other order the player gives a squad takes it back.
// Its orders go through its own Seat at the Hive's delay and hand limit (v0.2.1: in a war played as the bugs, at the ship's computer player's, war.humanAi), then through a gate that refuses everything that costs: it may move (lone squads also into a bunker of ours), hold, fall back, face, hold fire,
// build trench lines and banks that are free, and send Engineers to unfinished outlines of those. Never Make, Unmake, Switch, Rally, Want, Remove, a priced Build, or mending.
// Its orders skip the Door and the battle's order number (a recording replays the player's orders; the commander thinks again). One thread.
public sealed partial class BattleSim
{
    [Save.Made("made again from WarState.Aide after a load, and when the numbers change")] private Commander? _commander;

    /// <summary>The player hands a squad to the commander (OrderKind.Auto in a war). One commander, one mode: the newest mode is the commander's, for all it has.</summary>
    private void HandOver(Squad q, in Told o)
    {
        var a = _w!.Aide; var mode = (byte)(o.What == 2 ? 2 : 1); if (Standing(q) == 0) return;
        if (SteeredSquad >= 0 && (SteeredSquad == q.I || q.Band >= 0 && _squads[SteeredSquad].Band == q.Band)) return; // never a squad driven by hand (critic 3.13); Steer took it back
        if (a.Mode != mode) { a.Mode = mode; for (var k = 0; k < Infantry; k++) if (_squads[k].Aide > 0) _squads[k].Aide = mode; }
        if (mode == 2) { a.GoalSet = o.X != 0 || o.Z != 0; if (a.GoalSet) { var edge = _g.Half - 6; a.GoalX = Math.Clamp(o.X, -edge, edge); a.GoalZ = Math.Clamp(o.Z, -edge, edge); } }
        q.Aide = mode; a.Told[q.I] = 0; a.Role[q.I] = 0; q.QueueN = 0; if (q.Trade is Trade.Engineers or Trade.Plough) { q.Hand = 2; q.Site = -1; }
    }

    /// <summary>An order from outside takes the squad it is for back from the commander, with its whole band. Its orders still waiting are forgotten.</summary>
    private void TakeBack(in Told o)
    {
        if (o.Kind == OrderKind.Auto || o.Kind >= OrderKind.Build && o.Kind is not (OrderKind.Build or OrderKind.Mend or OrderKind.Join or OrderKind.Part or OrderKind.FireMission or OrderKind.Repair or OrderKind.Entrench or OrderKind.Stance or OrderKind.FireHold or OrderKind.FireWalk or OrderKind.Shell)) return; /* v0.3.2 (contract; v032-guns): a Hold, a Walk or the Ox's shells take the vehicle back too */ /* v0.1.2 (entrench W2): Entrench and a stance are the player's too */ /* Build 5: a Sower's fire mission or a repair order is the player's too */ TakeBack(o.Group); if (o.Kind == OrderKind.Join) TakeBack(o.What);
    }

    private void TakeBack(int group)
    {
        if ((uint)group >= (uint)Infantry) return; var q = _squads[group]; if (q.Band < 0) { Free(q); return; } var head = q.Band; for (var k = 0; k < Infantry; k++) if (_squads[k].Band == head) Free(_squads[k]);
    }

    private void Free(Squad q)
    {
        if (q.Aide == 0) return; q.Aide = 0; var a = _w!.Aide; a.Seat.Forget(Commander.KeyMove + q.I); a.Seat.Forget(Commander.KeyFire + q.I); a.Seat.Forget(Commander.KeyWork + q.I); a.Role[q.I] = 0; a.Told[q.I] = 0;
        if (q.Trade is Trade.Engineers or Trade.Plough && q.Hand == 2) q.Hand = 1; // the player's again: free to choose work after a while, as Engineers sent by hand are
    }

    /// <summary>The commander's gate: only what costs nothing, and only for its own squads.</summary>
    internal bool AideMay(in Told o)
    {
        Squad? Own(int g) => (uint)g < (uint)Infantry && _squads[g] is { Aide: > 0 } q ? q : null;
        switch (o.Kind)
        {
            case OrderKind.Move when o.What == 2: return Own(o.Group) is { Band: < 0 } q && q.I != SteeredSquad && EnterTarget(o.X, o.Z, out var bunker, out _) && bunker >= 0 && CanEnter(o.Group, o.X, o.Z).Can; // Build 4: a lone squad into a finished bunker of ours with room; never a truck, never a band, never the squad driven by hand
            case OrderKind.Move or OrderKind.Attack or OrderKind.Hold or OrderKind.Back or OrderKind.Face or OrderKind.HoldFire or OrderKind.Stop or OrderKind.Post: return Own(o.Group) is not null && o.What != 2; // never into a truck, nor attacking into anything
            case OrderKind.Build:
            {
                if ((uint)o.What >= (uint)_d.Buildings.Length || o.Group != -1 && Own(o.Group) is null) return false; var d = _d.Buildings[o.What];
                return d.Whose == Side.Humans && Dug(d) && Commander.Free(LineCost(d, LineLength(o))); // trench lines and banks, labour only: never a bunker or anything with a price
            }
            case OrderKind.FireMission: return Own(o.Group) is { Trade: Trade.Armed }; // Build 5: its Sowers' fire missions (Commander.Base.cs picks only seen bugs well past the base line, none of ours near)
            case OrderKind.Mend: return Own(o.Group) is { Trade: Trade.Engineers or Trade.Plough } && o.What >= 0 && Find(o.What) is { Side: Side.Humans, Ruin: false, Built: < 1f } s && Dug(KindOf(s)); // an unfinished outline: that is digging, not mending
            default: return false; // Make, Unmake, Switch, Rally, Want, Remove, Fire, Smoke, Cease, Auto, Patrol, Follow, Join, Part
        }
    }

    /// <summary>One of the commander's orders lands: through the gate, then as the player's would, but past the Door and the battle's order number.</summary>
    private void GiveAide(in Told o)
    {
        if (!float.IsFinite(o.X + o.Z + o.ToX + o.ToZ) || !AideMay(o)) return;
        if (o.Kind >= OrderKind.Build) { _aideGives = true; try { GiveWarBand(o); } finally { _aideGives = false; } return; } // Build 5 (builders): what it lays is not the player's own (Structure.Asked)
        _aideTells = true; try { TellAide(o); } finally { _aideTells = false; } // v0.3.9 (v039-think): whose order it is
    }
    private void TellAide(in Told o)
    {
        var q = _squads[o.Group]; if (q.Band >= 0) { if (o.Kind == OrderKind.Post) PostBand(q.Band, o); else GiveToBand(_squads[q.Band], o); } else GiveSquad(q, o);
        if (o.Kind == OrderKind.Back) CoverOnLanding(q); // v0.3.1 (plan 05 M-m): a fall back the squad chose itself: its covering pair holds from now
    }

    /// <summary>The commander decides: the order waits in its seat (the Hive's delay and hand limit).</summary>
    private void AideDecide(int key, in Told o) { var seat = _w!.Aide.Seat; AideSeat(seat); seat.Decide(key, o, _tick); }

    /// <summary>v0.2.1 (humanai): the commander's seat numbers: the Hive's (as always), but in a war played as the bugs the ship's computer player's (war.humanAi), whose side it fights for.</summary>
    private void AideSeat(Seat seat) { if (!PlayedByPerson(Side.Humans)) HumanSeatFromData(seat); else SeatFromData(seat); } // v0.3: the ship's computer player's seat whenever no person plays the ship

    /// <summary>Every tick, one thread, after the building: its due orders land, its Engineers keep to its work, and every few seconds it thinks. With nobody left it forgets everything.</summary>
    private void StepAide()
    {
        var a = _w!.Aide; if (a.Mode == 0) return; var seat = a.Seat; AideSeat(seat); while (seat.Next(_tick, out var p)) GiveAide(p.Order);
        var ours = BugWar; if (ours) ViewAs(Side.Humans); // v0.2.1 (humanai): in a war played as the bugs it thinks through our side's eyes, never the person's (contract B)
        try
        {
            GuardAide(); var think = Math.Max(1, (int)(_d.Commander.Think * ISimView.TicksPerSecond)); if (_tick % think != 0) return;
            var any = false; for (var k = 0; k < Infantry && !any; k++) any = _squads[k].Aide > 0 && Standing(_squads[k]) > 0;
            if (!any) { a.Reset(); for (var k = 0; k < Infantry; k++) _squads[k].Aide = 0; return; }
            Brain().Think();
        }
        finally { if (ours) ViewAs(Side.Nobody); }
    }

    /// <summary>The brain, made again when missing (after a load) or when the numbers changed.</summary>
    internal Commander Brain() { if (_commander is null || !ReferenceEquals(_commander.Data, _d.Commander)) _commander = new Commander(this, _w!.Aide, _d.Commander, AideDecide, _d.RocketTruck, g => SowerOf(g) >= 0, _g.Half, _d.Builders.LineStep, _d.Builders.Longest); return _commander; }

    /// <summary>Engineers and Ploughs under the commander work only at unfinished outlines of lines (free labour). Whatever else they chose by themselves (mending costs iron) is dropped, and they wait.</summary>
    private void GuardAide()
    {
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Aide == 0 || q.Trade is not (Trade.Engineers or Trade.Plough) || q.Hand != 0 || Site(q) is not { } s) continue;
            if (s.Side == Side.Humans && !s.Ruin && s.Built < 1 && Dug(KindOf(s)) && NearAide(s)) continue; q.Site = -1; q.Hand = 2;
        }
    }

    /// <summary>One of the commander's own lines, or an outline within helpReach of one (the player paid for it already; digging it costs nothing more).</summary>
    private bool NearAide(Structure s)
    {
        var a = _w!.Aide; var r = _d.Commander.HelpReach; for (var i = 0; i < a.LineN; i++) { if (a.Building[i] == s.Number) return true; float x = (a.AX[i] + a.BX[i]) / 2 - s.X, z = (a.AZ[i] + a.BZ[i]) / 2 - s.Z; if (x * x + z * z < r * r) return true; }
        for (var j = 0; j < a.WorkN; j++) { if (a.WBuilding[j] == s.Number) return true; if (a.WState[j] == (byte)AideLine.Left) continue; float x = (a.WAX[j] + a.WBX[j]) / 2 - s.X, z = (a.WAZ[j] + a.WBZ[j]) / 2 - s.Z; if (x * x + z * z < r * r) return true; } // Build 5: the base works are its own
        return false;
    }

    /// <summary>The lines the AI commander holds or makes for: its Advance lines (L0, L1...), then its base works (Build 5, numbered from 64, each with its part).</summary>
    public int CopyAideLines(Span<AideLineNow> into)
    {
        if (_w is null) return 0; var a = _w.Aide; var n = Math.Min(a.LineN, into.Length); for (var i = 0; i < n; i++) into[i] = new AideLineNow(i, a.AX[i], a.AZ[i], a.BX[i], a.BZ[i], a.State[i]); return Commander.CopyBase(a, into, n); // Build 5: then the base works (numbered 64 on)
    }

    // ---- For tests

    internal AideState? AideNow => _w?.Aide;
    /// <summary>Able men of the commander's squads standing in a dug trench within 4 m of line i.</summary>
    internal int AideMenOnLine(int i)
    {
        if (_w is not { } w || (uint)i >= (uint)w.Aide.LineN) return 0; var a = w.Aide; var p0 = new Vector2(a.AX[i], a.AZ[i]); var ab = new Vector2(a.BX[i], a.BZ[i]) - p0; var l2 = MathF.Max(1, ab.LengthSquared()); var n = 0;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Aide == 0 || q.Trade is not (Trade.Soldiers or Trade.Armed)) continue;
            for (var m = q.First; m < q.First + q.Count; m++) { ref var b = ref _b[m]; if (!b.Able) continue; var p = new Vector2(b.X, b.Z); var t = Math.Clamp(Vector2.Dot(p - p0, ab) / l2, 0, 1); if (Vector2.DistanceSquared(p, p0 + ab * t) < 16 && _g.DugIn(b.X, b.Z)) n++; }
        }
        return n;
    }
    /// <summary>Able men of the commander's soldier squads.</summary>
    internal int AideMen() { var n = 0; for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Aide > 0 && q.Trade is Trade.Soldiers or Trade.Armed) n += Standing(q); } return n; }
}
