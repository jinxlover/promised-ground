using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.3 contract (wave 0), E:/Dirtside-data/v033-prep/contract.md. Owned by the contract: tracks read it and fill the hooks declared here in their own files; they do not edit it
// (the joiner may, to merge). Hooks are partial void methods: a track that has not built its part yet leaves them out and the compiler drops the call, so the game plays as v0.3.2.
// Several hooks may belong to one track; no hook belongs to two. Where two tracks meet at one place each has its own hook, called in the order written at the call site.
public sealed partial class BattleSim
{
    // ---- Numbers. Never renumber: saves keep them.
    /// <summary>Munition (Flying.What, a Blast's What), after DropCase = 17 (BattleSim.V032.cs): v033-bomber (H08), a Mourner's stone. The picture keeps its own copy of the number (18).</summary>
    internal const byte Stone = 18;
    /// <summary>The Hive's errands (_errand), after ErrandBelow = 11: v033-pit (H06), a Lych going to its dig-in point; under ground (travelling or waiting); spent, walking home.
    /// OnErrand gives them to <see cref="LychErrand"/> (the Lych's own tick, <see cref="LychTick"/>, runs first in Bug()).</summary>
    private const byte ErrandLychGo = 12, ErrandLychBelow = 13, ErrandLychSpent = 14;
    /// <summary>BugInfo.Doing, after BugPatrols = 12: v033-pit 13 digging in (going to its dig-in point), 14 spent; v033-hill 15 filling in; v033-bomber 16 bombing, 17 flying.
    /// (A Lych burrowing reads BugBurrows 5, coming up BugRises 7.) Words: Play/HoverLabel.cs.</summary>
    public const byte BugDigsIn = 13, BugSpent = 14, BugFills = 15, BugBombs = 16, BugFlies = 17;
    /// <summary>Nest kinds (RaiseHouse, RaiseNest, the bug player's queue entry shell + 1000 x kind): mixed, a fire nest (Flame bugs), a Verger household (v033-hill: a Verger first, then
    /// the plain mix), a flight of Mourners (v033-bomber: Mourners only), a Rocket bug household (v0310-rocket-bug: a Rocket bug first, then the plain mix).</summary>
    internal const byte NestMixed = 0, NestFire = 1, NestHill = 2, NestFlight = 3, NestSnuffer = 4;
    /// <summary>The grab class of a Lych's strike (Kills.cs Fits: only pit moves, kills.json victim "pit"), after the maul's MaulClass = 3 (BattleSim.Charge.cs). v033-pit sets
    /// _grabClass to it before Grab.</summary>
    private const byte LychGrab = 4;
    /// <summary>v033-ages: CanBuild's word on a kept landing spot.</summary>
    private const string LandingHere = "Landing here";

    // ---- The new kinds, found by name (bodies.json bug_lych 18, bug_verger 19, bug_mourner 20; the code never counts on the numbers).
    [Save.Made("a number found again from the bodies' list")] private int _lychKind = -2, _vergerKind = -2, _mournerKind = -2;
    /// <summary>The kind number of bug_lych (v033-pit), bug_verger (v033-hill), bug_mourner (v033-bomber); -1 while bodies.json has no such kind.</summary>
    internal int LychKind => _lychKind != -2 ? _lychKind : _lychKind = Array.FindIndex(_d.Kinds, k => k.Name == "bug_lych");
    internal int VergerKind => _vergerKind != -2 ? _vergerKind : _vergerKind = Array.FindIndex(_d.Kinds, k => k.Name == "bug_verger");
    internal int MournerKind => _mournerKind != -2 ? _mournerKind : _mournerKind = Array.FindIndex(_d.Kinds, k => k.Name == "bug_mourner");

    // ---- The data, as each track reads it (one accessor each; tracks use these, never their own of the same name).
    private static readonly BattleData.LychData NoLych = new(); private static readonly BattleData.HillData NoHill = new(); private static readonly BattleData.StoneData NoStone = new();
    /// <summary>hive.json hive.lych (v033-pit).</summary>
    private BattleData.LychData Ly => _d.Hive.Lych ?? NoLych;
    /// <summary>tactics.json verger (v033-hill).</summary>
    private BattleData.VergerData Vg => _d.Verger;
    /// <summary>hive.json hive.verger (v033-hill).</summary>
    private BattleData.HillData Hl => _d.Hive.Verger ?? NoHill;
    /// <summary>tactics.json mourner and its stone (v033-bomber).</summary>
    private BattleData.MournerData Mo => _d.Mourner; private BattleData.StoneData Ms => _d.Mourner.Stone ?? NoStone;
    /// <summary>war.json ages and hive.json growths (v033-ages).</summary>
    private BattleData.AgesData Ag => _d.Ages; private BattleData.GrowthsData Gw => _d.Growths;

    // ---- Shared tests the contract's own lines use (and every track may).
    /// <summary>v033-bomber: a living Mourner off the ground: alive, not gone, Air above mourner.aloft. Every damage path asks it. Any thread, reads only.</summary>
    internal bool Flies(int i) => (uint)i < (uint)_b.Length && Flies(_b[i], Mo.Aloft);
    /// <summary>The same for a loop that holds the body.</summary>
    internal static bool Flies(in Body b, float aloft) => b.Role == Role.Mourner && !b.Gone && b.Act != Act.Dead && b.Air > aloft;
    /// <summary>v033-bomber: a household raised as a flight (HiveMind.Flight, set by RaiseHouse; an old save lacks it: false).</summary>
    private bool FlightHouse(Household h) => (uint)h.I < (uint)_hive.Flight.Length && _hive.Flight[h.I];
    /// <summary>A household the Hive keeps out of every other plan: a flight (v033-bomber) or a Verger household (v033-hill, <see cref="HillKept"/>). Asked at the attack, scout, probe, founding,
    /// watcher, colony scout and summons pickers, in GiveNest (never by tunnel) and the regroup (never weighed). The defence may still use a Verger household (Free already refuses a flight).</summary>
    private bool KeptOut(Household h) { var kept = FlightHouse(h); if (!kept) HillKept(h, ref kept); return kept || _snufferN > 0 && SnufferOf(h) >= 0 /* v0.3.10 (v0310-rocket-bug) */; }
    /// <summary>RaiseHouse: the household in slot at is a flight or not (sized lazily to the households).</summary>
    private void MarkFlight(int at, bool flight) { if (_hive.Flight.Length < _houses.Length) { if (!flight) return; Array.Resize(ref _hive.Flight, _houses.Length); } if ((uint)at < (uint)_hive.Flight.Length) _hive.Flight[at] = flight; }
    /// <summary>v033-pit: places a war played as the bugs keeps in each nest for the person's Lychs (bugPlayer.lychsMost once hive.json gives a Lych's price; 0 until then).</summary>
    private int LychPlaces(bool played) => played && LychKind >= 0 && Bp.Lych is not null ? Math.Max(0, Bp.LychsMost) : 0;
    /// <summary>v033-pit: the Lychs with a nest (able, not still walking to join it).</summary>
    private int LychsWith(Household h) { var n = 0; for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Able && _b[i].Role == Role.Lych && Errand(i) != ErrandJoin) n++; return n; }
    /// <summary>v033-ages: the Hive's growth now, 1 + the works that stood (1..4). Lessons with a higher hive.json "growth" wait.</summary>
    private int GrowthNow => 1 + Math.Max(0, _hive.WorksGrown);
    /// <summary>The make a nest kind is paid with: "verger" (v033-hill), "flight" (v033-bomber), else "nest" (war.json makes, Made nest). Null: no such row.</summary>
    private static string NestMakeName(byte kind) => kind switch { NestHill => "verger", NestFlight => "flight", NestSnuffer => "snuffer", _ => "nest" };
    private BattleData.MakeData? NestMakeOf(byte kind) { if (kind < NestHill) return NestMake(); var name = NestMakeName(kind); foreach (var m in _d.Makes) if (m.Made == Made.Nest && m.Name == name) return m; return null; }

    // ================================================================================================================================================================
    // Hooks. Each names its track; contract.md section 4 says where each is called from.

    // ---- v033-pit (H06): the Lych
    /// <summary>Every tick in StepHive, right after StepAnswers (inside !Frozen(Bugs)): the Lychs' own step (sending, triggers, haulers, the spent, the Hive placing and growing them). One thread.</summary>
    partial void StepLychs();
    /// <summary>Bug(), right after the Medbug line: a Lych's own tick. took = true: its tick is done. Many threads: write only this body.</summary>
    partial void LychTick(int i, ref Body b, Household h, FxList fx, ref bool took);
    /// <summary>OnErrand for ErrandLychGo, ErrandLychBelow, ErrandLychSpent (only reached when LychTick didn't take the tick). Many threads: write only this body.</summary>
    partial void LychErrand(int i, ref Body b, BattleData.KindData k, float pace, byte errand, ref bool took);
    /// <summary>Man(), right after Signalling: a man sent to haul a mate out of a pit (Act.Haul). took = true: his tick is done. Many threads: write only this body.</summary>
    partial void Hauls(int i, ref Body b, Squad q, ref bool took);
    /// <summary>Kills(), after the let-go line, for a held pit move still in its window: free = true when two (or one, longer) have hauled him out (Kills then Releases him and the Lych lets go).</summary>
    partial void PitPulled(int n, ref bool free);
    /// <summary>Release, before EndMove: a man let out of a pit move climbs out (knock way 7). Any move: check the move's Victim.</summary>
    partial void PitReleased(int man, BattleData.KillMove mv);
    /// <summary>Kills(), at a move's end before EndMove, for moves with Takes: he is pulled under (gone, never fetched, counted as carried home). Check he is dead.</summary>
    partial void TakenUnder(int bug, int man);
    /// <summary>Blast, after BlastInside: a hidden Lych under its lid within reach takes lych.underShare of the burst.</summary>
    partial void BlastUnder(in BurstAt u, float r);
    /// <summary>InspectBug, after SummonDoing: a Lych's hover code (BugDigsIn, BugBurrows, BugRises, BugSpent).</summary>
    partial void LychDoing(int i, byte errand, ref byte doing);
    /// <summary>BugGive: OrderKind.Lych (grow Lychs: GrowOne with Role.Lych) and OrderKind.Pit (send a Lych to lie in wait). Set _bugWhy on a refusal.</summary>
    partial void LychOrder(in Told o);
    /// <summary>CopyNests: a nest's Lychs and those of them under ground.</summary>
    partial void LychCount(Household h, ref int lychs, ref int below);

    // ---- v033-hill (H01): the Verger
    /// <summary>StepWar every 5 ticks (inside !Frozen(Bugs), after StepHive): each Verger's line, blade steps, turf trail. One thread.</summary>
    partial void StepVergers();
    /// <summary>Bug(), right after the Medbug line: a Verger's own tick (always took = true for a living one not in a kill move). Many threads: write only this body and its deeds.</summary>
    partial void Ploughs(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, FxList fx, ref bool took);
    /// <summary>InspectBug: a Verger at work reads BugFills.</summary>
    partial void HillDoing(int i, ref byte doing);
    /// <summary>Kill, after KilledCharge, for a Verger: its arrays cleared, its household shocked, the hill raid's lead ends.</summary>
    partial void KilledVerger(int i, ref Body b);
    /// <summary>GrowHive (the computer Hive), before the ordinary raise: a Verger household at the Great Comb (place). raised = true: nothing else is raised this second.</summary>
    partial void HillGrow(int place, ref bool raised);
    /// <summary>WorthOf, its default case: a trench or bank line's worth while a Verger household is free.</summary>
    partial void HillWorth(in HiveKnows k, ref float worth);
    /// <summary>NewAttack, right after TunnelRaid and before the nests are sent to gather: a free Verger household goes first (put it first in a.Nests; set HillNest, HillLine, HillAt).</summary>
    partial void HillRaid(HiveAttack a);
    /// <summary>RunAttack, Gathering, once enough have gathered and before Close or Strike: wait = true while the Verger leads (it goes alone at its line first).</summary>
    partial void HillLeads(HiveAttack a, ref bool wait);
    /// <summary>RunAttack's done line: a target that is a trench or bank line is done when nothing of it is dug.</summary>
    partial void HillDone(HiveAttack a, ref bool done);
    /// <summary>Strike and RunAttack's "on to the next": keep = true for the hill household while its Verger has its line (StepVergers drives it).</summary>
    partial void HillKeeps(int nest, ref bool keep);
    /// <summary>KeptOut: kept = true for a household with a living Verger (HillHouse).</summary>
    partial void HillKept(Household h, ref bool kept);
    /// <summary>Linked, when nothing else links it: a household with a living Verger is linked (its circle).</summary>
    partial void HillLinked(Household h, ref bool linked);
    /// <summary>BugMake for a Verger household (the lesson "hill" is known): why = "place" away from the Great Comb, "room" at hive.verger.most.</summary>
    partial void HillMakeWhy(int place, ref string why);
    /// <summary>Round, after the damage through the plate, for a Verger: times verger.joint near the joint behind its head (from behind or above). x, z: where it struck.</summary>
    partial void JointRound(int i, in Body b, Vector3 dir, float x, float z, ref float damage);
    /// <summary>BlastBody, for a Verger, before the armour is applied: its face by angle (front, side, rear; top for falling rounds and mines) and the joint (times).</summary>
    partial void JointBlast(int i, in Body b, in BurstAt u, ref float face, ref float times);

    // ---- v033-bomber (H08): the Mourner
    /// <summary>StepWar every tick (inside !Frozen(Bugs), after StepVergers): what two bodies share (the carried corpse under its pair, a broken pair). One thread.</summary>
    partial void StepFlights();
    /// <summary>StepHive, second 14: raising flights (the computer Hive), raids, pairing for the trade. One thread.</summary>
    partial void FlightHive();
    /// <summary>Bug(), right after the Medbug line: a Mourner's own tick (always took = true). Many threads: write only this body, its _wing entry and its deeds. Never put a living Mourner on _aloft.</summary>
    partial void Wings(int i, ref Body b, Household h, FxList fx, ref bool took);
    /// <summary>SnapBodies, after the Medbug's line, every tick for a Mourner: s.Foot at its height when it flies.</summary>
    partial void FlyerFoot(int i, in Body b, ref Snap s);
    /// <summary>Round, after PartHit, for a Mourner: mourner.wingShare of hits from below go to a wing (parts 12, 13).</summary>
    partial void FlyerPart(ref Body b, Vector3 dir, ref int part);
    /// <summary>Round, before the damage is taken, for a Mourner struck by one who fired (credit): it answers what shoots at it.</summary>
    partial void FlyerStung(int flyer, int by);
    /// <summary>BlastBody, first, for a Mourner: full = the 3D distance (its height counts), so shells far below can't reach it.</summary>
    partial void FlyerReach(int i, in BurstAt u, ref float full);
    /// <summary>BlastBody, after a bug's Kill: killed by a burst fired from further than mourner.farFrom (or from orbit): HiveMind.FarLost++.</summary>
    partial void FarKilled(int i, in BurstAt u);
    /// <summary>Kill, after KilledCharge, for a Mourner: killed aloft it falls (thrown list, death at height), its corpse is let go.</summary>
    partial void KilledFlyer(int i, ref Body b);
    /// <summary>A body fired: the deed pass's Shot (what -1), FireRocket (Rocket), every Launch (its munition; by may be a bug or a dead body: keep only ours and what is fired).</summary>
    partial void Fired(int by, int what);
    /// <summary>The deed pass, FxKind.Drop: a Mourner's stone leaves its cradle (Launch Stone with a RoundFrom of RoundKind.Stone). One thread.</summary>
    partial void DropDeed(in Fx f);
    /// <summary>Blast's numbers for Stone (mourner.stone kg, damage, pen).</summary>
    partial void StoneBlast(int what, float size, ref (float Kg, float Damage, float Pen) r);
    /// <summary>BlastVs for Stone (mourner.stone.vsBuildings).</summary>
    partial void StoneVs(int what, ref float vs);
    /// <summary>Land: a Stone lands its own way (the body struck, then Blast). took = true: no plain Blast.</summary>
    partial void StoneLands(in Flying f, float at, ref bool took);
    /// <summary>A squad's See, for a flyer: seen against the sky within its sight (at night by NightSees; smoke only below mourner.overSmoke). Flyers are never counted at hand.</summary>
    partial void SkySeen(int t, float d, float sight, ref bool seen);
    /// <summary>Stung, the far branch: the mark hive.hear metres along the way the shot came, and that way (radians, atan2(dx, dz) from the household to the shooter).</summary>
    partial void FarStung(Household h, float ax, float az, float way);
    /// <summary>Linked, after HillLinked: a flight on its raid or carry stays linked for mourner.outMost s outside every circle.</summary>
    partial void FlightLinked(Household h, ref bool linked);
    /// <summary>InspectBug: a Mourner reads BugBombs on a raid with a stone, BugFlies in the air, else as any bug.</summary>
    partial void FlyerDoing(int i, ref byte doing);
    /// <summary>BugGive, before the switch, for an order to a flight's group (Move, Attack, Hold, Stop, Back, Patrol take; anything else refused = true; set _bugWhy, "kind" if left empty).</summary>
    partial void FlightOrder(Household h, in Told o, ref bool refused);
    /// <summary>BugMake for a flight (the lesson "sky" is known): why = "place" where the place's dig is not standing, "room" at the flights' most.</summary>
    partial void FlightMakeWhy(int place, ref string why);

    // ---- v033-ages (H02): the colony's ages and the Hive's growths
    /// <summary>StepWar every tick, after the human side's steps (inside !Frozen(Humans)): a falling section lands at AgeLands (crush, scorch, the building). One thread.</summary>
    partial void StepAges();
    /// <summary>Dangers(), after CallDangers: while a section falls, one danger circle over its spot so our men step out.</summary>
    partial void AgeDangers(float now, int most);
    /// <summary>StepHive, second 9, right after GrowHive (every war, person or computer): the Hive's works (outline, room, the computer Hive putting the next one down).</summary>
    partial void StepGrowths();
    /// <summary>StepLine, when an age step (a research with a wing) is paid: its landing spot is chosen and kept (AgeStage 1).</summary>
    partial void AgePaid(int make);
    /// <summary>ForgetResearch (a research taken out of the queue): if its spot was kept, the ghost goes.</summary>
    partial void AgeForgot(int make);
    /// <summary>StepLine, Made.Research, after Known.Add, for an age step: its section falls (AgeStage 2, AgeLands).</summary>
    partial void AgeLearnt(int make);
    /// <summary>CanBuild, after the buildings loop: kept = true when the box (this kind at x, z, yaw) meets a kept landing spot (a humans kind, not a line). The word is LandingHere.</summary>
    partial void AgeSpot(BattleData.BuildingData d, float x, float z, float yaw, ref bool kept);
    /// <summary>BugGive: OrderKind.Grow (the bug player's next work). Set _bugWhy on a refusal (growth, dead, growing, ring, place, pay, kind).</summary>
    partial void GrowOrder(in Told o);
    /// <summary>BugSummary: GrowNext, DeadNeed, GrowPart (Grown, DeadHome, Growing are filled by the contract).</summary>
    partial void GrowthSummary(ref BugNow v);
    /// <summary>The developer's cheats AgeUp and HiveGrows: do it, say what came of it (empty: "Not built yet").</summary>
    partial void AgesCheat(CheatKind kind, ref string said);
}
