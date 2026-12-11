using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.6 contract (wave 0), E:/Dirtside-data/v036-prep/contract.md: the shared constants, the shared helpers and every hook a track fills from its own file. Owned by the contract:
// a track never edits this file; it implements its partial methods in its own file (one implementation each). With none filled the game plays as v0.3.5 (plus D01 and D02): every hook is an
// empty partial method (the compiler drops the call), every helper answers what the code answered before, and the new rows are not offered (canBuild, canMake, canLearn false).
public sealed partial class BattleSim
{
    // ---- Constants (append-only)
    /// <summary>Munition: our Deep Bore's charge going off under its target (v036-bore, D13; Blast's What and the Blast happening's What). The picture keeps its own copy (v036-borelook).</summary>
    internal const byte BoreBlast = 22;
    /// <summary>InspectBug code (HoverLabel word): "Digging deep", a bug of a Deep mouth's crew (v036-bore, D10).</summary>
    public const byte BugDigsDeep = 22;
    /// <summary>The computer player's seat key for its Bore rig and its bores (v036-bore, D15). 10990 is KeyPlateWall (v0.3.5).</summary>
    private const int KeyBore = 11000;
    /// <summary>The computer player's seat key for sending its own Engineers to its own outlines (v036-minds, D03; its thought HumanBuilders is a plain method in v036-minds' own file).</summary>
    private const int KeyBuilders = 11010;

    /// <summary>war.json bore (V036Data.cs).</summary>
    private BattleData.BoreData Bo => _d.Bore;

    // ---- Shared helpers and dispatchers (the contract's)
    /// <summary>StepWar, once a second (tick 13 of each second), every war, not while both sides are frozen: v036-bore's bores; in a war played as the bugs, v036-legs' queued household orders
    /// (each household the person holds with an order waiting, once a second, one thread; the hook tests whether it reached its goal).</summary>
    private void Step036()
    {
        if (Frozen(Side.Humans) && Frozen(Side.Bugs)) return; StepBores();
        if (!PersonBugs || Frozen(Side.Bugs)) return; var m = _hive;
        for (var k = 0; k < _houses.Length; k++) { var h = _houses[k]; if (h.Used == 0 || (uint)h.I >= (uint)m.QueueN.Length || m.QueueN[h.I] == 0 || !HeldByPlayer(h.I)) continue; HouseArrived(h); }
    }

    /// <summary>BeginHive's end: the households' order lines (v036-legs), sized once for this war: hive.json bugPlayer.houseOrders a household (the stride is fixed from here on:
    /// QueueX.Length / _houses.Length).</summary>
    private void SizeHouseQueues()
    {
        var m = _hive; var n = _houses.Length; var each = Math.Clamp(_d.BugPlayer.HouseOrders, 1, 64); m.QueueX = new float[n * each]; m.QueueZ = new float[n * each]; m.QueueKind = new byte[n * each]; m.QueueN = new byte[n];
    }

    /// <summary>IWar.BoreInfo: war.json bore for the panels and aims (the online guest gets it in its Head).</summary>
    public BoreInfo BoreInfo => _w is null ? default : new(Bo.Reach, Bo.Radius, Bo.Glow, Bo.Clear, Bo.Seconds, Bo.Ours?.Cost ?? default, Bo.Theirs?.Cost ?? default);

    /// <summary>MoreBlast's arm for <see cref="BoreBlast"/>: war.json bore kg, damage, pen (the contract's: data only).</summary>
    private void BoreBlastOf(int what, ref (float Kg, float Damage, float Pen) r) { if (what == BoreBlast) r = (MathF.Max(0.1f, Bo.Kg), Bo.Damage, Bo.Pen); }
    /// <summary>MoreVs' arm for <see cref="BoreBlast"/>: war.json bore.vsBuildings.</summary>
    private void BoreVs(int what, ref float vs) { if (what == BoreBlast) vs = Bo.VsBuildings; }

    /// <summary>GroupInfo.Idle for a squad, a band, a vehicle or Engineers: today's idle buttons' test (Play/CommandsRts.cs IsIdle before v0.3.6): someone standing, Holding or Ready, nothing queued.</summary>
    private static bool IdleOf(in GroupInfo g) => g.Able > 0 && g.Kind is GroupKind.Squad or GroupKind.Vehicle or GroupKind.Engineers && g.Doing is "Holding" or "Ready" && g.Queued == 0;

    /// <summary>A household's GroupInfo.Idle, where its goals may be told (v036-bughand fills HouseIdle; false until then).</summary>
    private bool HouseIdleOf(Household h) { var idle = false; HouseIdle(h, ref idle); return idle; }

    // ---- Hooks, by track (each implemented once, in the track's own file)
    // v036-minds (D03-D08)
    /// <summary>HumanMay, OrderKind.Mend: the computer player may send its own Engineers to its own outline (may: let it through; false until filled, as v0.3.5).</summary>
    partial void HumanMayMend(in Told o, ref bool may);

    // v036-bore (D09-D16)
    /// <summary>Step036 (once a second): each side's bore steps: its head moves, it is cut or it lands; a cut or landed one shows, then waits.</summary>
    partial void StepBores();
    /// <summary>The ship's computer player (HumanPlan's last line, after HumanPlates): its rig, its bores, and its answer to a bug bore.</summary>
    partial void HumanBore(HumanNameTable n);
    /// <summary>StepHive, second 9, after StepGrowths, only when no person plays the Hive: the Hive's bores and its answer to ours.</summary>
    partial void HiveBore();
    /// <summary>Wreck, right after "if (s.Ruin) return;", for the ship and the Hive only: held true keeps it standing (bore sets Hp 1) while its side's HoldUntil runs.</summary>
    partial void HqHolds(Structure s, ref bool held);
    /// <summary>The danger sweep (Battle/BattleSim.SelfCare.cs), after AgeDangers: in a bore's last bore.clear seconds our men and labourers keep out of its ring.</summary>
    partial void BoreDangers(float now, int most);
    /// <summary>HurtWall, between "var hurt = ..." and "s.Hp -= hurt": while a bore lands, a headquarters keeps at least max(1, bore.hqLeast x its full health).</summary>
    partial void BoreClamp(Structure s, ref float hurt);
    /// <summary>The underground pass the Plug and a landing bore share: holes in r blown in, tunnels under it fall in, Lychs die under, a bore whose line passes cut with why (by: the body
    /// that did it). Declared here; v036-bore moves PlugLands' pass into it and calls it from both.</summary>
    partial void CollapseUnder(float x, float z, float r, int by, string why);
    /// <summary>GiveWar, OrderKind.Bore: our rig bores at X, Z (or the order is refused, with a word).</summary>
    partial void BoreOrder(in Told o);
    /// <summary>BugGive, OrderKind.Bore: a nest goes under at X, Z toward ToX, ToZ (or _bugWhy says why not).</summary>
    partial void BugBore(in Told o);
    /// <summary>HumanMay, OrderKind.Bore: the computer player may bore with its own standing rig (may; false until filled).</summary>
    partial void HumanMayBore(in Told o, ref bool may);
    /// <summary>The ship computer's two attack aims (HumanArmy), right after HumanTarget gave t: the known Deep mouth of a running bug bore takes its place.</summary>
    partial void HumanBoreAim(ref Vector2 t);

    // v036-legs (D20-D22)
    /// <summary>Every BugGive arm that resolves a household (Move, Attack, Hold, Stop, Back, Auto, Patrol), called unconditionally, before the order acts: a Then order for a busy household
    /// is queued (queued true: nothing else happens now); any order without Then clears its queue (queued false: it runs as before).</summary>
    partial void HouseQueued(Household h, in Told o, ref bool queued);
    /// <summary>Step036, once a second, for each household the person holds with an order queued: when it reached its goal, the next queued order is given (through GiveNest).</summary>
    partial void HouseArrived(Household h);
    /// <summary>Rally's first line (ours) and BugRally after its test (the bugs'): with Then the meeting point gains a leg (done: nothing else); without, the legs are cleared (done false).</summary>
    partial void RallyLeg(Structure s, in Told o, ref bool done);
    /// <summary>Muster, after the lost-target line: a building with legs sends its new squad along them, the final point last (done: nothing else).</summary>
    partial void MusterLegs(Structure s, Squad q, ref bool done);

    // v036-bughand (D23-D28)
    /// <summary>The households' GroupInfo fill (Battle/BattleSim.Orders.cs), only where its goals are told: idle true when the person's household has nothing left to do.</summary>
    partial void HouseIdle(Household h, ref bool idle);
    /// <summary>BugGive, OrderKind.Make with Force: the place's raise repeats, or stops repeating.</summary>
    partial void BugRepeat(in Told o);
    /// <summary>RaiseHouse, once a free slot is taken (every household raised, in a battle and in a war, the war's first ones at its start included): the Records' HousesRaised.</summary>
    partial void HouseRaised(int nest);
}
