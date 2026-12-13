using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

/// <summary>v0.3.2 (v032-orbit, G01): one call from orbit on its way. On: the slot is used. Stage: <see cref="CallStage"/>. Number: its row in war.json calls; Serial: never reused in a war.
/// Marker: the body slot of the man pointing it out (-1 none); By: the body whose name its rounds go by (the last man who pointed; a Sparrows' line: -1 when nobody did). X, Z, ToX, ToZ: the stroke (a run's end already at its
/// fixed length). Mark: seconds pointed so far. StageAt: the battle second the stage began. Asked: the battle second it was called (overhead.markMost counts from it). Lands, Until: battle seconds of the first and last landing. Over: the second the lead craft is
/// over the run's start. Level, Fall: how high on the map a run's craft fly (m) and how long their bombs fall (v0.3.10, RunLevel). ReadyWas: the call's cooldown before this one began (given back when it is called off). Paid*: what it cost, given back when called off.</summary>
internal struct CallSlot
{
    public bool On, Ashed; public byte Stage; public int Serial, Number, Marker, By; public float X, Z, ToX, ToZ, Mark, StageAt, Lands, Until, Over, ReadyWas, Yaw, Asked, Level, Fall;
    public int PaidIron, PaidCopper, PaidCoal, PaidFood, PaidSteel, PaidCartridges, PaidShells, PaidRockets;
    // ---- v0.3.10 (v0310-strike): a line our own Sparrows fly (its row's kind is Strike; BattleSim.War.CraftStrike.cs). Nought in every other call.
    /// <summary>Load: what they drop. Many: how many were sent, each with its own part of the line. Waits: nobody points yet, they are too far off. Known: no man is needed, a Rocket bug's own mark shows where.
    /// Had: bugs stood on it when it was drawn. Begun: something was let go over it. SeeX, SeeZ: the place on it that is pointed at and where the smoke stands. DueAt: the battle second the pointing began; Unseen: the seconds
    /// nobody has seen that place; SmokeAt: when the smoke stood; Of: the seconds from then to the first burst. Why: what those still flying for it are sent home with once it is over.</summary>
    public CraftLoad Load; public byte Many; public bool Waits, Known, Had, Begun; public float SeeX, SeeZ, DueAt, Unseen, SmokeAt, Of; public CraftWhy Why;
    /// <summary>CrewWay: a plain click, so the way it is flown was the crew's choice, and may be again. Bug: the Id of the Rocket bug whose mark was clicked (0: none).</summary>
    public bool CrewWay; public int Bug;
    /// <summary>Gone: the battle second its orange smoke is gone. Falls: the battle second the last thing let go over it bursts (0: nothing was).</summary>
    public float Gone, Falls;
}

// v0.3.2 (v032-orbit, G01; docs/design/DESIGN.md 14, ARTILLERY.md 5, plan-v032-orbit.md). Calls from the ship in orbit: the player picks a call and draws its shape; the nearest of our men who
// sees the spot points it out (Act.Spot), the ship answers with an orange marker canister, the orange smoke stands while the ring fills, then it lands on everyone there, our men too.
// Shelling and bombing leave craters, fires and burnt ground and ash the bugs' dead; the two drops crush what they land on and stand as a crate and a rack. Paid from the colony's stock.
// Stepped on one thread (StepCalls, StepKitCrates from StepWar); the pointing man's own tick is on many (Signalling writes only him and his slot's tick). Nothing is made per tick.
public sealed partial class BattleSim
{
    private const string CallOnlyWar = "Only in a war", CallNotOurs = "Not the ship's", CallNotReady = "Not ready", CallTooMany = "Too many calls", CallNeedsResearch = "Needs Research",
        CallOffMap = "Off the map", CallNoRoom = "No room", CallNobody = "Nobody sees it", CallUnknown = "No such call";

    /// <summary>Calls from the ship and lines our Sparrows fly. 16 and no longer: whoever copies them has room for so many (NetHost, CallMarks, WarMap, RoundsPart).</summary>
    private CallSlot[] _calls = new CallSlot[16];
    /// <summary>Battle second each call is ready again (by its row); sized to war.json calls on first use and grown (kept) if the list grows.</summary>
    private float[] _callReady = [];
    private int _callSerial;
    /// <summary>The words of the last Call refused.</summary>
    private string _callWhy = "";
    [Save.Made("which tick the man pointing each call last pointed; found again next tick")] private int[] _callSeen = new int[16];
    [Save.Made("how many calls are being pointed out; counted again each tick")] private int _callsMarking;
    [Save.Made("from the data")] private int _dropCrateKind1, _kitCrateKind1;

    private int DropCrateKind(string name) { if (_dropCrateKind1 == 0) _dropCrateKind1 = 1 + BuildingKind(name); return _dropCrateKind1 - 1; }
    private int KitCrateKind(string name) { if (_kitCrateKind1 == 0) _kitCrateKind1 = 1 + BuildingKind(name); return _kitCrateKind1 - 1; }
    private BattleData.OverheadData Oh => _d.Overhead;

    /// <summary>The call's row, or null.</summary>
    private BattleData.CallData? CallRow(int n) => (uint)n < (uint)_d.Calls.Length ? _d.Calls[n] : null;
    /// <summary>The first row of a kind (the rounds' numbers come from it), or null.</summary>
    private BattleData.CallData? CallRowOf(CallKind kind) { foreach (var r in _d.Calls) if (r.Kind == kind) return r; return null; }

    private void SizeCalls() { if (_callReady.Length < _d.Calls.Length) Array.Resize(ref _callReady, _d.Calls.Length); if (_callSeen.Length < _calls.Length) _callSeen = new int[_calls.Length]; }

    // ---- What a call costs now

    /// <summary>The whole price of a call now: its row's price, and what a drop packs (the ammunition in it; the weapon drop's kits, those researched, at the kits' own prices).</summary>
    private Cost CallPrice(BattleData.CallData r)
    {
        var p = r.Price; if (_w is null) return p;
        if (r.Kind == CallKind.Supply) p = p with { Cartridges = p.Cartridges + Math.Max(0, r.FillCartridges), Shells = p.Shells + Math.Max(0, r.FillShells), Rockets = p.Rockets + (RocketsOpen() ? Math.Max(0, r.FillRockets) : 0) };
        else if (r.Kind == CallKind.Weapons && r.Kits is { } kits)
            foreach (var name in kits)
            {
                var k = KitNumber(name); if (k < 0 || !Unlocked(_d.Kits[k].Needs)) continue; var c = _d.Kits[k].Cost; var sets = Math.Max(1, r.Sets);
                p = new Cost(p.Iron + c.Iron * sets, p.Copper + c.Copper * sets, p.Coal + c.Coal * sets, p.Food + c.Food * sets, p.Howitzer, p.Mortar, p.IronOre, p.Rockets + c.Rockets * sets, p.Steel + c.Steel * sets, p.Cartridges + c.Cartridges * sets, p.Shells + c.Shells * sets);
            }
        return p;
    }

    private int KitNumber(string name) { for (var k = 0; k < _d.Kits.Length; k++) if (_d.Kits[k].Name == name) return k; return -1; }

    /// <summary>A weapon drop has at least one of its kits researched.</summary>
    private bool AnyKitKnown(BattleData.CallData r) { if (r.Kits is null) return false; foreach (var name in r.Kits) { var k = KitNumber(name); if (k >= 0 && Unlocked(_d.Kits[k].Needs)) return true; } return false; }

    /// <summary>Why a call can't be made anywhere now ("": it can), with its price. The words are made once (consts, NotEnough).</summary>
    private string CallWhyNot(int n, out Cost price)
    {
        price = default; if (_w is null) return CallOnlyWar; if (BugEyes) return CallNotOurs; if (CallRow(n) is not { CanCall: true } r) return CallUnknown; /* v0.3.5 (contract): a row not offered yet (canCall false) is refused as unknown */ SizeCalls(); price = CallPrice(r);
        if (FliesCall(r.Kind)) { if (!Unlocked(r.Needs)) return CallNeedsResearch; var said = ""; if (r.Kind == CallKind.Strike) said = StrikeWhy(); else if (r.Kind == CallKind.Cover) CoverWhy(ref said); else LiftWhy(ref said); return said; } // v0.3.10 (v0310-strike): our own aircraft: no wait, no place among the ship's calls
        if (_callReady[n] > _tick * Dt) return CallNotReady; var on = 0; foreach (ref readonly var c in _calls.AsSpan()) if (c.On && c.Stage != (byte)CallStage.Off && !OurLine(c)) on++; if (on >= Math.Clamp(Oh.Most, 1, _calls.Length)) return CallTooMany;
        if (r.Kind == CallKind.Weapons && !AnyKitKnown(r)) return CallNeedsResearch; if (!Unlocked(r.Needs)) return CallNeedsResearch; // v0.3.3 (v033-ages): a call behind its age (orbital shelling: age_3)
        for (var g = 1; g < WarState.Goods; g++) if (price[(Good)g] > 0 && Stored(Side.Humans, (Good)g) < price[(Good)g]) return NotEnough[g];
        return "";
    }

    // ---- v0.3.10 (v0310-strike): the calls our own aircraft fly. A Strike has a place in the list below, as its smoke, its ring and its stages are the ship's calls' own; Cover and Lift never have: their tracks answer
    // for them in these hooks, which are asked before the limit, the man who points, the place in the list and the smoke.

    /// <summary>Flown by one of our own aircraft, not by the ship.</summary>
    private static bool FliesCall(CallKind kind) => kind is CallKind.Strike or CallKind.Cover or CallKind.Lift;
    /// <summary>This call is a line of our own Sparrows'.</summary>
    private static bool OurLine(in CallSlot c) => c.Load != CraftLoad.Crew;
    /// <summary>v0310-cover, v0310-lift: GuessCall for a call of that kind, the place on the map and the row known: fill g whole.</summary>
    partial void CoverGuess(in Told o, BattleData.CallData r, ref CallGuess g);
    partial void LiftGuess(in Told o, BattleData.CallData r, ref CallGuess g);
    /// <summary>v0310-cover, v0310-lift: the order itself, as the ship's side sees it. why: the words of a refusal, "" when it was taken. Its squad is in o.Group: call TakeBack(o.Group).</summary>
    partial void CoverGiven(in Told o, BattleData.CallData r, ref string why);
    partial void LiftGiven(in Told o, BattleData.CallData r, ref string why);
    /// <summary>v0310-cover, v0310-lift: why nobody can be sent anywhere now, for the tile and the computer player ("": one can). Asked each frame: cheap, and no words made.</summary>
    partial void CoverWhy(ref string why);
    partial void LiftWhy(ref string why);

    // ---- The stroke and its mark

    /// <summary>The stroke as it will be called: a run's end at its fixed length along the drag (a drag under 10 m: pointing away from the ship); a click's end on its start.</summary>
    private (float X, float Z, float ToX, float ToZ) Stroke(BattleData.CallData r, in Told o)
    {
        if (FliesCall(r.Kind)) return (o.X, o.Z, o.ToX, o.ToZ); /* v0.3.10 (v0310-strike) */ if (r.Kind != CallKind.Bombing) return (o.X, o.Z, o.X, o.Z);
        float dx = o.ToX - o.X, dz = o.ToZ - o.Z, d = MathF.Sqrt(dx * dx + dz * dz);
        if (d < 10) { var ship = _w!.Ship; dx = o.X - ship.X; dz = o.Z - ship.Z; d = MathF.Sqrt(dx * dx + dz * dz); if (d < 0.1f) { dx = 0; dz = 1; d = 1; } }
        var len = MathF.Max(10, r.Length); return (o.X, o.Z, o.X + dx / d * len, o.Z + dz / d * len);
    }

    /// <summary>Where a call lands: a disc of its ring (<see cref="CallRadius"/>), or a run's strip (the craft's spread across, its line along).</summary>
    private LandMark CallMark(BattleData.CallData r, float x, float z, float toX, float toZ)
    {
        if (r.Kind != CallKind.Bombing) { var wide = 2 * CallRadius(r); return new LandMark(new Vector2(x, z), new Vector2(0, 1), wide, wide, 0, MarkShape.Disc); }
        Vector2 a = new(x, z), b = new(toX, toZ); var line = b - a; var len = MathF.Max(1, line.Length()); var craft = Math.Max(1, Oh.FlightCraft);
        return new LandMark((a + b) / 2, line / len, (craft - 1) * Oh.FlightGap + 2 * MathF.Max(0.5f, r.Spread), len, 0, MarkShape.Walk);
    }

    /// <summary>v0.3.10 (v0310-strike): the same two for a call on its way, whoever flies it.</summary>
    private LandMark MarkOf(in CallSlot c, BattleData.CallData r) => OurLine(c) ? StrikeMark(c.Load, c.X, c.Z, c.ToX, c.ToZ) : CallMark(r, c.X, c.Z, c.ToX, c.ToZ);
    private float DangerOf(in CallSlot c, BattleData.CallData r) => OurLine(c) ? StrikeDanger(c.Load) : CallDanger(r);

    /// <summary>The reach round a call's mark our men are in danger in (m).</summary>
    private float CallDanger(BattleData.CallData r) => r.Kind is CallKind.Shelling or CallKind.Bombing or CallKind.Plug /* v0.3.5 (v035-orders, C12) */ ? _d.Burst.Far * MathF.Cbrt(MathF.Max(0.2f, r.Kg)) : 0; // a drop: its ring is the crush

    /// <summary>The ring a call lands in (m): a shelling's radius; a drop's crush, overhead.crushR or the drop's own box if wider (nothing lands outside it).</summary>
    private float CallRadius(BattleData.CallData r)
    {
        if (r.Kind is not (CallKind.Supply or CallKind.Weapons)) return MathF.Max(0.5f, r.Radius);
        var kind = r.Kind == CallKind.Supply ? DropCrateKind(r.Building) : KitCrateKind(r.Building); var d = kind >= 0 ? _d.Buildings[kind] : null;
        return MathF.Max(0.5f, MathF.Max(Oh.CrushR, d is null ? 0 : MathF.Max(d.HalfWide, d.HalfDeep)));
    }

    /// <summary>The seconds from the call to its first landing.</summary>
    private float CallSeconds(BattleData.CallData r) => Oh.Mark + Oh.MarkerFall + r.Delay;

    // ---- The signaller

    /// <summary>A squad of ours sees the place now (Watched's test, for one squad: within 14 m, or its eyes and the night's reach, and not through smoke).</summary>
    private bool SquadSees(Squad q, float x, float z)
    {
        if (q.Able == 0) return false; float dx = q.X - x, dz = q.Z - z, d2 = dx * dx + dz * dz;
        if (d2 > 14 * 14 && (!(OwnEyes(q) is { } own ? own[_g.CellAt(x, z)] : (_g.Seen(x, z) & EyeBit(q)) != 0) || !NightSees(MathF.Sqrt(d2), _d.Kinds[Rifleman].Sight, x, z))) return false;
        return _cloudN == 0 || !Smoked(q.X, q.Z, x, z);
    }

    /// <summary>He may point out a call: able on his feet, steady, not riding, not inside, not carrying a crate, not the man the player drives, a soldier (no crew, driver or hand).</summary>
    private bool MaySignal(int i)
    {
        if ((uint)i >= (uint)FirstBug) return false; ref readonly var b = ref _b[i];
        return b.Side == Side.Humans && b.Able && !b.Broken && !b.Riding && b.Within < 0 && !b.Asleep && i != _steerI && b.Role is not (Role.Hand or Role.Driver or Role.Crew) && !IsCarrier(i) && !IsVehicle(i);
    }

    /// <summary>The nearest able man of ours whose squad (rifle squads and Engineers only) sees the spot, but not <paramref name="not"/>; -1: nobody. Reads only.</summary>
    private int Signaller(float x, float z, int not)
    {
        var best = -1; var bd = float.MaxValue;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Trade is not (Trade.Soldiers or Trade.Engineers or Trade.Medics) || q.Able == 0 || q.Carried /* v0.3.10 (v0310-strike): nor in an aircraft */ || !SquadSees(q, x, z)) continue;
            for (var i = q.First; i < q.First + q.Count; i++) { if (i == not || !MaySignal(i)) continue; ref readonly var b = ref _b[i]; float dx = b.X - x, dz = b.Z - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = i; } }
        }
        return best;
    }

    /// <summary>He still can point it out: may signal, and his squad sees the spot.</summary>
    private bool StillSignals(int i, float x, float z) => MaySignal(i) && (uint)_b[i].Group < (uint)Infantry && _squads[_b[i].Group] is { Trade: Trade.Soldiers or Trade.Engineers or Trade.Medics } q && SquadSees(q, x, z);

    partial void Signalling(int i, ref Body b, Squad q, ref bool took)
    {
        if (_callsMarking == 0) return;
        for (var k = 0; k < _calls.Length; k++)
        {
            ref readonly var c = ref _calls[k]; if (!c.On || c.Stage != (byte)CallStage.Marking || c.Marker != i || c.Waits /* v0.3.10 (v0310-strike): he keeps his head down until the Sparrow is near */) continue;
            Move(i, ref b, 0, 0, false); b.Yaw = OurLine(c) ? MathF.Atan2(c.SeeX - b.X, c.SeeZ - b.Z) : MathF.Atan2(c.X - b.X, c.Z - b.Z); b.Target = -1; Do(ref b, Act.Spot); if (k < _callSeen.Length) _callSeen[k] = _tick; took = true; return;
        }
    }

    // ---- Asked and given

    /// <summary>What a Call would do if given now (the aim's line and halos).</summary>
    public CallGuess GuessCall(in Told o)
    {
        if (o.Kind == OrderKind.AskSend) return AskGuess(o); /* v0.3.10 (v0310-hand): what Send would do (BattleSim.War.AskLine.cs) */ if (o.Kind != OrderKind.Call) return new CallGuess(false, CallUnknown, -1, 0, 0, 0); if (!float.IsFinite(o.X + o.Z + o.ToX + o.ToZ)) return new CallGuess(false, CallOffMap, -1, 0, 0, 0);
        var why = CallWhyNot(o.What, out _); if (CallRow(o.What) is not { } r) return new CallGuess(false, why, -1, 0, 0, 0);
        if (FliesCall(r.Kind)) // v0.3.10 (v0310-strike): our own aircraft
        {
            if (r.Kind == CallKind.Strike) return _w is null || BugEyes || !r.CanCall ? new CallGuess(false, why, -1, 0, 0, 0) : StrikeGuess(o, why); var said = new CallGuess(false, why == "" ? CallUnknown : why, -1, 0, 0, 0);
            if (_w is null || BugEyes || !r.CanCall) return said; if (r.Kind == CallKind.Cover) CoverGuess(o, r, ref said); else LiftGuess(o, r, ref said); return said;
        }
        var (x, z, tx, tz) = Stroke(r, o); var mark = CallMark(r, x, z, tx, tz); var danger = CallDanger(r); var seconds = CallSeconds(r);
        var edge = _g.Half - 2; if (why == "" && (MathF.Abs(x) > edge || MathF.Abs(z) > edge || MathF.Abs(tx) > edge || MathF.Abs(tz) > edge)) why = CallOffMap;
        if (why == "" && r.Kind is CallKind.Supply or CallKind.Weapons && !DropFits(r, x, z)) why = CallNoRoom;
        var marker = -1; if (_w is not null && !BugEyes) { var m = Signaller(x, z, -1); if (m >= 0) marker = _b[m].Id; else if (why == "") why = CallNobody; }
        var enemies = _w is null || BugEyes ? 0 : Inside(mark, 0, Side.Bugs); var ours = _w is null || BugEyes ? 0 : Inside(mark, danger, Side.Humans);
        return new CallGuess(why == "", why, marker, seconds, enemies, ours, mark, danger);
    }

    /// <summary>A drop's box fits where it would land (open ground, not too steep, not in water, nothing standing on it).</summary>
    private bool DropFits(BattleData.CallData r, float x, float z)
    {
        var kind = r.Kind == CallKind.Supply ? DropCrateKind(r.Building) : KitCrateKind(r.Building); if (kind < 0) return false; var d = _d.Buildings[kind];
        if (!_g.Fits(Box(d, x, z, SkyYawRad), MathF.Max(0.2f, _d.Builders.Steep), out _)) return false;
        foreach (var s in _w!.Buildings) { if (s.Ruin || Lifted(s)) continue; var k = KindOf(s); if (k.HalfWide <= 0 || Lined(k) || k.Does == Purpose.Pile) continue; var r2 = MathF.Max(k.HalfWide, k.HalfDeep) + MathF.Max(d.HalfWide, d.HalfDeep); if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) < r2 * r2) return false; }
        return true;
    }

    public string CallWhy => _callWhy;

    /// <summary>Always weighed as the ship's side sees it: the order is the ship's (the person, the ship's computer player in a war played as the bugs, or an online guest playing the
    /// ship), whoever this PC's viewer is.</summary>
    partial void CallOrder(in Told o)
    {
        if (_w is null) return; var was = Through(Side.Humans); try { CallGiven(o); } finally { _viewAs = was; }
    }

    private void CallGiven(in Told o)
    {
        if (CallRow(o.What) is { } own && FliesCall(own.Kind)) // v0.3.10 (v0310-strike): our own aircraft
        {
            _callWhy = own.CanCall ? "" : CallUnknown; if (_callWhy != "" || !float.IsFinite(o.X + o.Z + o.ToX + o.ToZ)) return;
            if (own.Kind == CallKind.Strike) StrikeGiven(o); else if (own.Kind == CallKind.Cover) CoverGiven(o, own, ref _callWhy); else LiftGiven(o, own, ref _callWhy); return;
        }
        var g = GuessCall(o); if (!g.Can) { _callWhy = g.Why; return; } var r = CallRow(o.What)!; SizeCalls(); var why = CallWhyNot(o.What, out var price); if (why != "" || !Pay(Side.Humans, price)) { _callWhy = why == "" ? CallNotReady : why; return; }
        var slot = -1; for (var k = 0; k < _calls.Length; k++) if (!_calls[k].On) { slot = k; break; } if (slot < 0) { PayBack(Side.Humans, price); _callWhy = CallTooMany; return; }
        var m = Signaller(o.X, o.Z, -1); if (m < 0) { PayBack(Side.Humans, price); _callWhy = CallNobody; return; }
        var (x, z, tx, tz) = Stroke(r, o); var now = _tick * Dt; _callWhy = "";
        _calls[slot] = new CallSlot
        {
            On = true, Stage = (byte)CallStage.Marking, Serial = ++_callSerial, Number = o.What, Marker = m, By = m, X = x, Z = z, ToX = tx, ToZ = tz, StageAt = now, Asked = now, ReadyWas = _callReady[o.What], Yaw = SkyYawRad,
            PaidIron = price.Iron, PaidCopper = price.Copper, PaidCoal = price.Coal, PaidFood = price.Food, PaidSteel = price.Steel, PaidCartridges = price.Cartridges, PaidShells = price.Shells, PaidRockets = price.Rockets,
        };
        _callReady[o.What] = now + MathF.Max(0, r.Cooldown); _callSeen[slot] = -1; _callsMarking++;
        Log(_b[m].Id, false, Side.Humans, Choice.FireForEffect, Why.Ordered, x, z, o.What);
    }

    private static Cost PaidOf(in CallSlot c) => new(c.PaidIron, c.PaidCopper, c.PaidCoal, c.PaidFood, Rockets: c.PaidRockets, Steel: c.PaidSteel, Cartridges: c.PaidCartridges, Shells: c.PaidShells);

    // ---- The stages (one thread, every tick)

    private float SkyYawRad => Oh.SkyYaw * MathF.PI / 180;

    /// <summary>Where an orbital round falls from to land at x, z: up the ship's bearing, skyHeight above the ground, leaving skyFall s before it lands.</summary>
    private RoundFrom SkyFrom(float x, float z, float lands, RoundKind kind)
    {
        var o = Oh; var h = MathF.Max(50, o.SkyHeight); var (s, c) = MathF.SinCos(SkyYawRad); var off = h * MathF.Max(0, o.SkySlant);
        float fx = x + s * off, fz = z + c * off; var edge = _g.Half - 1; fx = Math.Clamp(fx, -edge, edge); fz = Math.Clamp(fz, -edge, edge);
        return new RoundFrom(fx, _g.Drawn(x, z) + h, fz, lands - MathF.Max(0.5f, o.SkyFall), kind);
    }

    partial void StepCalls()
    {
        if (_w is null) return; SizeCalls(); var now = _tick * Dt; var marking = 0;
        for (var k = 0; k < _calls.Length; k++)
        {
            ref var c = ref _calls[k]; if (!c.On) continue; var r = CallRow(c.Number); if (r is null) { c = default; continue; } if (OurLine(c)) { StrikeStage(k, ref c, now); if (c.On && c.Stage == (byte)CallStage.Marking && !c.Waits) marking++; continue; } // v0.3.10 (v0310-strike)
            switch ((CallStage)c.Stage)
            {
                case CallStage.Marking: Marking(k, ref c, r, now); if (c.Stage == (byte)CallStage.Marking) marking++; break;
                case CallStage.Falling: if (now >= c.StageAt + MathF.Max(0.1f, Oh.MarkerFall)) Smoke(ref c, r, now); break;
                case CallStage.Coming:
                    if ((_tick + k) % ISimView.TicksPerSecond == 0) BugsBeware(c, r);
                    if (now >= c.Lands) { c.Stage = (byte)CallStage.Landing; c.StageAt = now; if (r.Kind is CallKind.Supply or CallKind.Weapons) DropLands(ref c, r); }
                    break;
                case CallStage.Landing:
                    if (!c.Ashed && now >= c.Until) { if (r.Kind is CallKind.Shelling or CallKind.Bombing) AshRing(CallMark(r, c.X, c.Z, c.ToX, c.ToZ)); c.Ashed = true; }
                    if (c.Ashed && now >= CallGone(c, r)) c = default; // a run's craft are drawn from it until they have climbed out
                    break;
                case CallStage.Off: if (now >= c.StageAt + MathF.Max(0, Oh.OffShown)) c = default; break;
            }
        }
        _callsMarking = marking;
    }

    /// <summary>The battle second a call is over: its last landing, or for a bombing run when its craft have climbed out past flightOut.</summary>
    private float CallGone(in CallSlot c, BattleData.CallData r)
    {
        if (r.Kind != CallKind.Bombing) return c.Until; var len = MathF.Sqrt((c.ToX - c.X) * (c.ToX - c.X) + (c.ToZ - c.Z) * (c.ToZ - c.Z)); var o = Oh;
        return MathF.Max(c.Until, c.Over + (len + MathF.Max(0, o.FlightOut) + o.FlightGap * o.FlightCraft) / MathF.Max(10, o.FlightSpeed) + 1);
    }

    /// <summary>The man points; the seconds count only while he really does. He is lost, or his squad stops seeing the spot: the next nearest who sees it starts again; nobody: called off,
    /// the price and the cooldown given back.</summary>
    private void Marking(int k, ref CallSlot c, BattleData.CallData r, float now)
    {
        if (now - c.Asked > MathF.Max(1, Oh.MarkMost)) { CallOff(ref c, now); return; } // never pointed out in all that time (men pinned in turn): called off and paid back, its place freed
        if (c.Marker < 0 || !StillSignals(c.Marker, c.X, c.Z))
        {
            var next = Signaller(c.X, c.Z, c.Marker); if (next < 0) { CallOff(ref c, now); return; } c.Marker = next; c.By = next; c.Mark = 0; c.StageAt = now; _callSeen[k] = -1; return;
        }
        if (_callSeen[k] >= _tick - 1) c.Mark += Dt;
        else if (now - c.StageAt > MathF.Max(1, Oh.MarkHeld)) // held down too long (fighting at close quarters, ducking): the next man who sees it takes over, or it is called off
        {
            var next = Signaller(c.X, c.Z, c.Marker); if (next < 0) { CallOff(ref c, now); return; } c.Marker = next; c.By = next; c.Mark = 0; c.StageAt = now; _callSeen[k] = -1; return;
        }
        if (c.Mark < MathF.Max(0, Oh.Mark)) return;
        // pointed out: the ship answers with the marker canister
        c.Stage = (byte)CallStage.Falling; c.StageAt = now; var fall = MathF.Max(0.1f, Oh.MarkerFall); Launch(MarkerCan, c.X, c.Z, fall, c.By, 0, SkyFrom(c.X, c.Z, now + fall, RoundKind.Marker)); c.Marker = -1;
    }

    private void CallOff(ref CallSlot c, float now)
    {
        PayBack(Side.Humans, PaidOf(c)); if ((uint)c.Number < (uint)_callReady.Length) _callReady[c.Number] = c.ReadyWas; c.Stage = (byte)CallStage.Off; c.StageAt = now; c.Marker = -1;
    }

    /// <summary>The canister lands: the orange smoke stands, and every round the call drops is booked, each from its own place in the sky at its own second.</summary>
    private void Smoke(ref CallSlot c, BattleData.CallData r, float now)
    {
        var o = Oh; c.Stage = (byte)CallStage.Coming; c.StageAt = now; c.Lands = now + MathF.Max(0.5f, r.Delay); c.Until = c.Lands; var by = (uint)c.By < (uint)FirstBug ? c.By : 0;
        switch (r.Kind)
        {
            case CallKind.Shelling:
            {
                var n = Math.Clamp(r.Rounds, 1, 64); var over = MathF.Max(0, r.Over); var rad = MathF.Max(0.5f, r.Radius); var edge = _g.Half - 2;
                for (var j = 0; j < n; j++)
                {
                    var t = c.Lands + (n == 1 ? 0 : over * j / (n - 1)); var a = _dice.Unit() * MathF.Tau; var d = rad * MathF.Sqrt(_dice.Unit()); float x = Math.Clamp(c.X + MathF.Sin(a) * d, -edge, edge), z = Math.Clamp(c.Z + MathF.Cos(a) * d, -edge, edge);
                    Launch(OrbitShell, x, z, t - now, by, MathF.Max(0.2f, r.Kg), SkyFrom(x, z, t, RoundKind.OrbitShell)); c.Until = MathF.Max(c.Until, t);
                }
                break;
            }
            case CallKind.Bombing:
            {
                // v0.3.10 (v0310-art-ship): first where each bomb lands, then the one level and the one fall of the whole run (RunLevel), so that each leaves the craft's bay and only ever downward, whatever the ground does.
                float dx = c.ToX - c.X, dz = c.ToZ - c.Z, len = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); float ax = dx / len, az = dz / len, rx = az, rz = -ax; var speed = MathF.Max(10, o.FlightSpeed);
                var craft = Math.Max(1, o.FlightCraft); var all = Math.Clamp(r.Rounds, 1, 64); var edge = _g.Half - 2; var spread = MathF.Max(0, r.Spread); Span<Vector2> land = stackalloc Vector2[64]; var n = 0; var top = float.MinValue;
                for (var cr = 0; cr < craft; cr++)
                {
                    var across = (cr - (craft - 1) * 0.5f) * o.FlightGap; var each = all / craft + (cr < all % craft ? 1 : 0);
                    for (var j = 0; j < each; j++)
                    {
                        var along = len * (j + 0.5f) / each; float sx = (_dice.Unit() * 2 - 1) * spread, sz = (_dice.Unit() * 2 - 1) * spread;
                        float x = Math.Clamp(c.X + ax * along + rx * across + sx, -edge, edge), z = Math.Clamp(c.Z + az * along + rz * across + sz, -edge, edge); land[n++] = new Vector2(x, z); top = MathF.Max(top, _g.Drawn(x, z) + 0.1f);
                    }
                }
                (c.Level, c.Fall) = RunLevel(c, top, len, speed, craft, o); n = 0;
                for (var cr = 0; cr < craft; cr++)
                {
                    var m = cr - (craft - 1) * 0.5f; var across = m * o.FlightGap; var behind = MathF.Abs(m) * o.FlightGap * 0.8f; var each = all / craft + (cr < all % craft ? 1 : 0);
                    for (var j = 0; j < each; j++)
                    {
                        var along = len * (j + 0.5f) / each; var t = c.Lands + (along + behind) / speed; var to = land[n++]; var go = along - speed * c.Fall; // where its craft is as it lets it go: off the map too, if the run starts at its edge
                        Launch(FlightBomb, to.X, to.Y, t - now, by, MathF.Max(0.2f, r.Kg), new RoundFrom(c.X + ax * go + rx * across, c.Level, c.Z + az * go + rz * across, t - c.Fall, RoundKind.FlightBomb)); c.Until = MathF.Max(c.Until, t);
                    }
                }
                c.Over = c.Lands; break;
            }
            case CallKind.Plug: Launch(OrbitPlug, c.X, c.Z, c.Lands - now, by, MathF.Max(0.2f, r.Kg), SkyFrom(c.X, c.Z, c.Lands, RoundKind.Plug)); break; // v0.3.5 (v035-orders, C12): one bore charge (BattleSim.War.Plug.cs)
            default: Launch(DropCase, c.X, c.Z, c.Lands - now, by, 0, SkyFrom(c.X, c.Z, c.Lands, r.Kind == CallKind.Supply ? RoundKind.DropCrate : RoundKind.KitCrate)); break;
        }
        var seconds = c.Until - now + MathF.Max(0, o.SmokeAfter); _h.Add(new Happening(HappeningKind.Marker, 0.5f, -1, -1, (ushort)Math.Clamp(seconds, 1, 600), c.X, c.Z, 0, default, MathF.Max(1, o.SmokeWide)));
    }

    /// <summary>v0.3.10 (v0310-art-ship): how high on the map a bombing run's craft fly, all at one level from before the first bomb leaves until after the last, and how long their bombs fall.
    /// flightHeight over the run's start, or 20 m over the highest ground they cross at that level if that is more. The fall is a plain drop to <paramref name="top"/>, the highest place a bomb
    /// lands (m): a bomb for lower ground has to leave a little faster downward, none ever leaves upward (through its craft), and they leave evenly, one step of the line apart.</summary>
    private (float Level, float Fall) RunLevel(in CallSlot c, float top, float len, float speed, int craft, BattleData.OverheadData o)
    {
        const float Clear = 20, Step = 2, Spare = 1; float ax = (c.ToX - c.X) / len, az = (c.ToZ - c.Z) / len, half = _g.Half; var level = MathF.Max(_g.Drawn(c.X, c.Z) + MathF.Max(5, o.FlightHeight), top + Clear); var done = float.MaxValue; // from where on the ground is looked at already
        for (var look = 0; ; look++)
        {
            // The higher they fly the longer the bombs fall and the earlier they must be level: look at the ground further back until that asks for no more height.
            var fall = MathF.Sqrt(2 * (level - top) / global::Dirtside.Sim.Planet.Gravity); var first = -speed * fall - BombRun.Ease; if (!(first < done - 0.01f) || look == 32) return (level, fall); var high = float.MinValue;
            for (var cr = 0; cr < craft; cr++)
            {
                var side = (cr - (craft - 1) * 0.5f) * o.FlightGap; var last = done == float.MaxValue ? len + BombRun.Ease : done;
                for (var s = first; ; s = MathF.Min(s + Step, last)) { high = MathF.Max(high, _g.Drawn(Math.Clamp(c.X + ax * s + az * side, -half, half), Math.Clamp(c.Z + az * s - ax * side, -half, half))); if (s >= last) break; }
            }
            done = first; level = MathF.Max(level, high + Clear + Spare);
        }
    }

    /// <summary>Once a second while the smoke stands: the ring is danger on the Hive's near map, so its bugs that see it go round or out.</summary>
    private void BugsBeware(in CallSlot c, BattleData.CallData r)
    {
        if (!DangerReady || Oh.BugDanger <= 0) return; var mark = MarkOf(c, r); var reach = MathF.Max(mark.Wide, mark.Deep) * 0.5f + NearCell; var half = _g.Half;
        for (var z = mark.Mid.Y - reach; z <= mark.Mid.Y + reach; z += NearCell)
            for (var x = mark.Mid.X - reach; x <= mark.Mid.X + reach; x += NearCell)
                if (MathF.Abs(x) < half && MathF.Abs(z) < half && mark.Holds(new Vector2(x, z), NearCell * 0.5f)) NearAdd(x, z, Oh.BugDanger);
    }

    partial void CallDangers(float now, int most)
    {
        var clear = MathF.Max(0, Oh.Clear);
        for (var k = 0; k < _calls.Length && _dangerN < most; k++)
        {
            ref readonly var c = ref _calls[k]; if (!c.On || c.Stage is not ((byte)CallStage.Coming or (byte)CallStage.Landing) || CallRow(c.Number) is not { } r) continue; var until = c.Until + 0.5f; if (now > until) continue; var danger = DangerOf(c, r) + clear; var ours = OurLine(c); if (ours && danger <= clear) continue; /* v0.3.10 (v0310-strike): smoke hurts nobody */
            if (!ours && r.Kind != CallKind.Bombing) { var rr = CallRadius(r) + danger; Danger(c.X, c.Z, rr, rr, MathF.Min(c.Lands, now), until, DangerMark); continue; }
            var mark = MarkOf(c, r); var Pieces = ours ? Math.Clamp((int)(mark.Deep / 25), 1, 12) : 4; var piece = mark.Deep / Pieces; var rp = piece * 0.5f + mark.Wide * 0.5f + danger;
            for (var p = 0; p < Pieces && _dangerN < most; p++) { var at = mark.Mid + mark.Along * ((p + 0.5f) * piece - mark.Deep * 0.5f); Danger(at.X, at.Y, rp, rp, MathF.Min(c.Lands, now), until, DangerMark); }
        }
    }

    // ---- The rounds landing

    partial void CallBlast(int what, float size, ref (float Kg, float Damage, float Pen) r)
    {
        if (what is not (OrbitShell or FlightBomb or OrbitPlug) || CallRowOf(what == OrbitShell ? CallKind.Shelling : what == OrbitPlug ? CallKind.Plug /* v0.3.5 (v035-orders) */ : CallKind.Bombing) is not { } row) return;
        r = (size > 0 ? size : MathF.Max(0.2f, row.Kg), row.Damage, row.Pen);
    }

    partial void CallVs(int what, ref float vs)
    {
        if (what is OrbitShell or FlightBomb or OrbitPlug && CallRowOf(what == OrbitShell ? CallKind.Shelling : what == OrbitPlug ? CallKind.Plug /* v0.3.5 (v035-orders) */ : CallKind.Bombing) is { } row) vs = MathF.Max(0, row.VsBuildings);
    }

    partial void CallLands(in Flying f, float at, ref bool took)
    {
        if (f.What is MarkerCan or DropCase) { took = true; return; } // the call lands these itself
        if (f.What == OrbitPlug) { took = true; PlugLands(f, at); return; } // v0.3.5 (v035-orders, C12): the bore charge (BattleSim.War.Plug.cs)
        if (f.What is not (OrbitShell or FlightBomb)) return; took = true; CallBurst(f, at);
    }

    /// <summary>A shell or bomb from orbit bursts as every shell does, leaves a fire burning (it burns bugs and men alike) and the ground burnt round its crater.</summary>
    private void CallBurst(in Flying f, float at)
    {
        Blast(f.X, f.Z, 0.1f, f.What, f.By, -1, at, f.At); if (CallRowOf(f.What == OrbitShell ? CallKind.Shelling : CallKind.Bombing) is not { } row) return;
        LeaveFire(f.X, f.Z, f.By, at, row.FireR, row.FireSeconds, row.FireHot);
        var gr = _d.Ground; var kg = f.At > 0 ? f.At : row.Kg; var hole = MathF.Min(gr.HoleMost, gr.HolePerRoot * MathF.Cbrt(MathF.Max(0.1f, kg)) + gr.HoleAdd);
        if (_field.Land is { } earth && Oh.Scorch > 0) GroundScorch(earth, f.X, f.Z, MathF.Max(1, hole * Oh.Scorch), Side.Nobody);
    }

    /// <summary>After the last burst: every bug dead lying in the mark is burnt to ash. Nothing goes home.</summary>
    private void AshRing(in LandMark mark)
    {
        Lying(); var half = _g.Half; var m = HashSide - 1; var reach = MathF.Max(mark.Wide, mark.Deep) * 0.5f + 1;
        int x0 = HashAxis(mark.Mid.X - reach, half), x2 = Math.Min(HashAxis(mark.Mid.X + reach, half), x0 + m), z0 = HashAxis(mark.Mid.Y - reach, half), z1 = Math.Min(HashAxis(mark.Mid.Y + reach, half), z0 + m);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x2; cx++)
                for (var j = _lieHead[(cz & m) * HashSide + (cx & m)]; j >= 0;)
                {
                    var next = _lieNext[j]; ref var b = ref _b[j]; if (b.Side == Side.Bugs && !b.Gone && b.Act == Act.Dead && b.Carrier < 0 && mark.Holds(new Vector2(b.X, b.Z), 0)) Ash(j);
                    j = next;
                }
    }

    // ---- The drops

    /// <summary>Crushes whatever is under a drop (no chute: ours too), then sets the drop down: an ammunition crate filled with what was paid for, or the weapon rack with its kits.</summary>
    private void DropLands(ref CallSlot c, BattleData.CallData r)
    {
        var supply = r.Kind == CallKind.Supply; var kind = supply ? DropCrateKind(r.Building) : KitCrateKind(r.Building); var by = (uint)c.By < (uint)FirstBug ? c.By : 0; var d = kind >= 0 ? _d.Buildings[kind] : null;
        Crush(c.X, c.Z, CallRadius(r), by, 0.5f);
        _h.Add(new Happening(HappeningKind.Dropped, 0.5f, -1, -1, 0, c.X, c.Z, 0, default, d is null ? 2 : 2 * MathF.Max(d.HalfWide, d.HalfDeep)));
        if (kind < 0 || Place(kind, c.X, c.Z, c.Yaw, 1) is not { } s) { DropsLost++; return; } // a war's building list full: the drop is lost (it can't happen below WarState.Most)
        s.Known = true; s.Version++;
        if (supply)
        {
            s.Takes = 7; s.Has[(int)Good.Cartridges] += Math.Min(CrateRoom(Good.Cartridges), Math.Max(0, c.PaidCartridges)); s.Has[(int)Good.Shells] += Math.Min(CrateRoom(Good.Shells), Math.Max(0, c.PaidShells));
            s.Has[(int)Good.Rockets] += Math.Min(CrateRoom(Good.Rockets), Math.Max(0, c.PaidRockets)); return;
        }
        s.KitCount = new int[_d.Kits.Length]; s.KitAll = 0; s.FitSquad = -1; s.FitPart = 0;
        if (r.Kits is { } kits) foreach (var name in kits) { var k = KitNumber(name); if (k < 0 || !Unlocked(_d.Kits[k].Needs)) continue; var sets = Math.Max(1, r.Sets); s.KitCount[k] += sets; s.KitAll += sets; } // KitAll: the sets packed, kept; KitCount: what is left
    }

    /// <summary>Drops lost because the war's building list was full (for checks).</summary>
    public int DropsLost { get; private set; }

    /// <summary>A crush: everything within r of the middle takes overhead.crushDamage (men, bugs, a vehicle's plate and parts, buildings); nobody is thrown. Counted as our own fire.</summary>
    private void Crush(float x, float z, float r, int by, float at)
    {
        var o = Oh; var ground = _g.Walk(x, z); var node = _g.NodeOn(x, z); var u = new BurstAt(x, z, ground + 0.5f, r, r + 0.3f, o.CrushDamage, o.CrushPen, 1, at, node, by, DropCase, -1, false); var half = _g.Half; var reach = r + 4;
        int x0 = HashAxis(x - reach, half), x1 = HashAxis(x + reach, half); _blasting = false;
        for (var cz = HashAxis(z - reach, half); cz <= HashAxis(z + reach, half); cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++) BlastBody(_hashAt[e].I, u); }
        BlastSleepers(u, reach); BlastInside(u, reach); BlastWalls(x, z, o.CrushDamage, o.CrushPen, r, by, at); Fought(x, z);
        GroundCrater(x, z, 0.8f, Side.Nobody); _h.Add(new Happening(HappeningKind.Ground, at, -1, -1, (ushort)GroundShape.Crater, x, z, 0, default, 0.8f));
    }

    // ---- The weapon drop fitting squads (one thread, every 5 ticks)

    partial void StepKitCrates()
    {
        if (_w is not { } w || _tick % 5 != 3) return; var step = 5 * Dt;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || s.KitCount.Length == 0 || KitLeft(s) <= 0) continue; var d = KindOf(s); if (d.Does != Purpose.KitCrate) continue; var row = KitCrateRow(); var fit = row?.FitSeconds ?? 8;
            var reach = MathF.Max(d.HalfWide, d.HalfDeep) + MathF.Max(0, row?.Reach ?? 0); // the weapon drop's own reach (war.json calls), from the rack's side
            if ((uint)s.FitSquad >= (uint)Infantry || !KitSquadNear(s, _squads[s.FitSquad], reach) || FirstKitFor(s, _squads[s.FitSquad]) < 0)
            {
                if ((uint)s.FitSquad < (uint)Infantry && !KitSquadNear(s, _squads[s.FitSquad], reach * 3) || (uint)s.FitSquad < (uint)Infantry && FirstKitFor(s, _squads[s.FitSquad]) < 0) { s.FitSquad = -1; s.FitPart = 0; } // gone far, or can't take any more: another may come
                if ((uint)s.FitSquad < (uint)Infantry) continue; // away a while: the fitting waits, as at the hall
                var best = -1; var bd = float.MaxValue;
                for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (!KitSquadNear(s, q, reach) || FirstKitFor(s, q) < 0) continue; var dd = (q.X - s.X) * (q.X - s.X) + (q.Z - s.Z) * (q.Z - s.Z); if (dd < bd) { bd = dd; best = k; } }
                if (best < 0) continue; s.FitSquad = best; s.FitPart = 0;
            }
            var sq = _squads[s.FitSquad]; s.FitPart += step / MathF.Max(0.5f, fit); if (s.FitPart < 1) continue;
            var kit = FirstKitFor(s, sq); if (kit >= 0) { Fit(sq, kit); s.KitCount[kit]--; s.Version++; } s.FitSquad = -1; s.FitPart = 0;
        }
    }

    private BattleData.CallData? KitCrateRow() => CallRowOf(CallKind.Weapons);

    /// <summary>One of our soldier squads, standing, not in a vehicle or a building, its middle within reach of the rack.</summary>
    private bool KitSquadNear(Structure s, Squad q, float reach)
    {
        if (q.Trade != Trade.Soldiers || q.Able == 0 || q.Spare && q.Used == 0 || q.Carried /* v0.3.10 (v0310-strike) */ || q.Enter >= 0 ) return false;
        float dx = q.X - s.X, dz = q.Z - s.Z; return dx * dx + dz * dz <= reach * reach;
    }

    /// <summary>The first kit left in the rack, in its list order, the squad may take (the hall's tests, with no words), or -1.</summary>
    private int FirstKitFor(Structure s, Squad q) { for (var k = 0; k < s.KitCount.Length && k < _d.Kits.Length; k++) if (s.KitCount[k] > 0 && KitMay(q, k)) return k; return -1; }

    partial void KitFull(Structure s, BattleData.BuildingData d, bool seen, ref int room, ref int full)
    {
        if (d.Does != Purpose.KitCrate) return; room = Math.Max(1, s.KitAll); full = seen ? room : Math.Min(room, KitLeft(s));
    }

    /// <summary>The sets still in the rack (KitAll is what it held when it landed: only the kits researched then).</summary>
    private static int KitLeft(Structure s) { var n = 0; foreach (var k in s.KitCount) n += Math.Max(0, k); return n; }

    // ---- For the picture and the window

    public int CopyCallInfos(Span<CallInfo> into)
    {
        if (_w is null || BugEyes) return 0; SizeCalls(); var now = _tick * Dt; var n = 0;
        for (var k = 0; k < _d.Calls.Length && n < into.Length; k++)
        {
            var r = _d.Calls[k]; if (!r.CanCall) continue; /* v0.3.5 (contract): not on the calls bar until its track offers it */ if (r.Kind == CallKind.Strike && !_sparrowHad) continue; /* v0.3.10 (v0310-strike): from the first Sparrow on, and for good */ var why = CallWhyNot(k, out var price);
            if (r.Kind == CallKind.Strike) { into[n++] = new CallInfo(k, r.Name, r.Shown, r.Means, r.Kind, price, 0, 0, why, _d.Craft.SmokeLeast, _strikeReady, _strikeHangs); continue; } // never a wait for the whole row: the ship's own run has its own, on the Bombing row beside this one
            into[n++] = new CallInfo(k, r.Name, r.Shown, r.Means, r.Kind, price, r.Cooldown, MathF.Max(0, _callReady[k] - now), why, r.Delay);
        }
        return n;
    }

    public int CopyCalls(Span<CallNow> into)
    {
        if (_w is null) return 0; var now = _tick * Dt; var n = 0; var bugs = BugEyes; var o = Oh;
        for (var k = 0; k < _calls.Length && n < into.Length; k++)
        {
            ref readonly var c = ref _calls[k]; if (!c.On || CallRow(c.Number) is not { } r) continue; var stage = (CallStage)c.Stage; if (bugs && stage is not (CallStage.Coming or CallStage.Landing)) continue;
            if (OurLine(c)) { into[n++] = StrikeNow(c, r, stage, bugs, now); continue; } // v0.3.10 (v0310-strike)
            float lands, until; switch (stage)
            {
                case CallStage.Marking: lands = MathF.Max(0, o.Mark - c.Mark) + o.MarkerFall + r.Delay; until = lands; break;
                case CallStage.Falling: lands = MathF.Max(0, c.StageAt + o.MarkerFall - now) + r.Delay; until = lands; break;
                case CallStage.Off: lands = until = 0; break;
                default: lands = MathF.Max(0, c.Lands - now); until = MathF.Max(0, c.Until - now); break;
            }
            var marker = !bugs && stage == CallStage.Marking && (uint)c.Marker < (uint)_b.Length ? _b[c.Marker].Id : -1;
            into[n++] = new CallNow(c.Serial, c.Number, r.Kind, stage, c.X, c.Z, c.ToX, c.ToZ, lands, MathF.Max(0.1f, r.Delay), until, marker, r.Kind == CallKind.Bombing && stage >= CallStage.Coming ? c.Over : 0,
                o.FlightSpeed, c.Level, CallMark(r, c.X, c.Z, c.ToX, c.ToZ), !bugs && r.Kind == CallKind.Bombing ? CraftLoad.Ship : CraftLoad.Crew /* v0.3.10 (v0310-strike): load 8 */, Fall: c.Fall);
        }
        return n;
    }

    public int CopyCrateKits(int building, Span<KitLeftNow> into)
    {
        if (_w is null || BugEyes || Find(building) is not { Side: Side.Humans } s || KindOf(s).Does != Purpose.KitCrate) return 0; var n = 0;
        for (var k = 0; k < s.KitCount.Length && n < into.Length; k++) if (s.KitCount[k] > 0) into[n++] = new KitLeftNow(k, s.KitCount[k]);
        return n;
    }
}
