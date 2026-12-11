using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.5 contract (wave 0), E:/Dirtside-data/v035-prep/contract.md: the shared constants, the shared helpers and every hook a track fills from its own file. Owned by the contract:
// a track never edits this file; it implements its partial methods in its own file (one implementation each). With none filled the game plays as v0.3.4: every hook is an empty partial
// method (the compiler drops the call), every helper answers what the code answered before.
public sealed partial class BattleSim
{
    // ---- Constants (append-only)
    /// <summary>Munition: the Plug's bore charge from orbit (v035-orders, C12; Launch's What, its Blast's What).</summary>
    internal const byte OrbitPlug = 21;
    /// <summary>Errand: a Basket bug or Biter fetching a cradle home (v035-raid, C17).</summary>
    private const byte ErrandCradle = 16;
    /// <summary>InspectBug code (HoverLabel word): "Healing", a Mason at a crater (v035-bugs, C16).</summary>
    public const byte BugHeals = 21;
    /// <summary>The computer player's seat key for plating a wall (v035-siege, C14). 10980 is KeyRuins (Husks.cs); 10961 and 10962 are v035-shipai's tower keys (KeyWallGate + 1 + end).</summary>
    private const int KeyPlateWall = 10990;

    // ---- Shared helpers and dispatchers (the contract's)
    /// <summary>StepWar, once a second (tick 11 of each second), every war: v035-siege's fires (ours), v035-bugs' big dead, v035-raid's young. The cheat's freeze holds each side's own.</summary>
    private void Step035() { if (!Frozen(Side.Humans)) StepBurning(); if (!Frozen(Side.Bugs)) StepCarcass(); StepRaid(); }
    /// <summary>HumanCalls' arm for CallKind.Plug: the call v035-orders' HumanPlugCall picks (null: none this thought).</summary>
    private Told? PlugCall(int n) { Told? o = null; HumanPlugCall(n, ref o); return o; }

    // ---- Hooks, by track (each implemented once, in the track's own file)
    // v035-siege (C13 buildings that burn, C14 plated wall)
    /// <summary>Step035: buildings of ours alight burn, spread, keep their Blaze; fire touching ours catches it.</summary>
    partial void StepBurning();
    /// <summary>HurtWall, after the damage landed (before a fall): a hit may leave it alight (flame: the hurt came from flame, _flaming).</summary>
    partial void Caught(Structure s, bool flame);
    /// <summary>MendBy's first line: mending work on a burning building beats the fire out first (done: the work went there).</summary>
    partial void BeatOut(Structure s, float team, ref bool done);
    /// <summary>Wreck, before its Burnt line: a building that falls alight falls Burnt (never when quiet).</summary>
    partial void FellBurning(Structure s, bool quiet);
    /// <summary>The ship's computer player: it plates its longest unplated wall (HumanPlan, after HumanSky).</summary>
    partial void HumanPlates(HumanNameTable n);

    // v035-bugs (C15 the big dead, C16 Masons heal)
    /// <summary>Step035: dead bugs of carcass.leastMass or more stand as blocks with a wreck shadow; blocks lower as their iron goes.</summary>
    partial void StepCarcass();
    /// <summary>GroundCrater, in a war only: a crater was made (the ring in WarState).</summary>
    partial void CraterNoted(float x, float z, float r);
    /// <summary>StepHive, second 15, right after MasonsHive (which returns early when nothing grows): free Masons of quiet places go to heal fresh craters.</summary>
    partial void HealCraters();
    /// <summary>The bug's step, after Builds: a Mason on Duty.Heal walks to the crater's rim and works (took: it acted this tick). Any thread: writes only itself.</summary>
    partial void Heals(int i, ref Body b, ref Task t, BattleData.KindData k, float pace, ref bool took);
    /// <summary>ShadowGone's first line: a Carcass shadow left the list: its block goes, its body is gone.</summary>
    partial void CarcassGone(in Wreck was);

    // v035-orders (C10 Fire here, C11 Crew it again, C12 Plug)
    /// <summary>GiveSquad's first line, OrderKind.FireAt only (in a war): the squad fires at X, Z (FireAt never reaches the rest of GiveSquad).</summary>
    partial void FireHereOrder(Squad q, in Told o);
    /// <summary>GiveSquad, right after the FireAt line: any other order reached the squad (orders ends Fire here on the ones that should).</summary>
    partial void SquadTold(Squad q, in Told o);
    /// <summary>Doing(Squad), after "Lost": "Firing here" while it does (word null: not).</summary>
    partial void FireHereWord(Squad q, ref string? word);
    /// <summary>CopyGroups: where the squad fires here now (x, z stay NaN when it doesn't).</summary>
    partial void FireHereAt(Squad q, ref float x, ref float z);
    /// <summary>GiveWar, OrderKind.Recrew: a silent Sky gun or Gun nest gets a new crew from the ship.</summary>
    partial void RecrewOrder(in Told o);
    /// <summary>HumanCalls, CallKind.Plug (through PlugCall): the computer player's Plug on a known bug hole near its buildings (o: the call, or null).</summary>
    partial void HumanPlugCall(int n, ref Told? o);

    // v035-raid (C17 Take one alive)
    /// <summary>Step035: the young calls, the bugs take an unguarded cradle back, the study at the ship.</summary>
    partial void StepRaid();
    /// <summary>GiveWar, OrderKind.TakeAlive: the squad's wish to take a young from that Warren (it is sent to clear it).</summary>
    partial void TakeAliveOrder(in Told o);
    /// <summary>Eggs, before a clutch is broken (at the clutch pace): a man of a squad that wishes it takes the young alive instead (took: no clutch is broken this time).</summary>
    partial void TakeYoung(Structure s, RoomsNow rn, RoomPlan p, RoomFile.Egg e, ref bool took);
    /// <summary>UnloadOne, when no supply depot is under the spot: a cradle set down on the ship (lift: its place in the lift list; x, z: where it goes down, moved beside the ship).</summary>
    partial void ShipUnder(int lift, ref float x, ref float z);
    /// <summary>The ship's computer player's army: a raid errand (HumanArmy's list).</summary>
    partial void HumanRaid();
}
