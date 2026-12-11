using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.4 contract (wave 0), E:/Dirtside-data/v034-prep/contract.md: the shared constants, the shared helpers and every hook a track fills from its own file. Owned by the contract:
// a track never edits this file; it implements its partial methods in its own file (one implementation each). With none filled the game plays as v0.3.3: every hook is an empty partial
// method (the compiler drops the call), every helper answers what the code answered before.
public sealed partial class BattleSim
{
    // ---- Constants (append-only)
    /// <summary>Munitions: a sky round (v034-sky; also the Shot happening's What for a sky gun's shot) and a Magazine going up (v034-stores).</summary>
    internal const byte SkyShot = 19, MagazineBlast = 20;
    /// <summary>Errand: a Biter stripping our ruin or wreck (v034-hive, B15).</summary>
    private const byte ErrandStrip = 15;
    /// <summary>InspectBug codes (HoverLabel words): "Stripping" (v034-hive, B15), "Mending" (v034-hive, B14: a Mason at a hurt work), "Feeling" (v034-hive, B26: unused by bodies, kept for the floor's
    /// label so the number is never given twice).</summary>
    public const byte BugStrips = 18, BugMends = 19, BugFeels = 20;
    /// <summary>Research names a rule reads through Raised (fixed here so two tracks never spell them two ways): Plating (v034-garrison) and Extra carry weight (v034-stores).</summary>
    internal const string RaisesHealth = "buildings.health", RaisesCarry = "carry.bulk";

    // ---- Shared helpers (the contract's; behaviour as before until a purpose of v0.3.4 exists)
    /// <summary>A crewed gun post that fires at the bugs or at what flies: a gun pit, a Sky gun, a Gun nest (the bugs' targeting asks this; v034-sky).</summary>
    internal static bool IsGunPost(Purpose p) => p is Purpose.Gun or Purpose.SkyGun or Purpose.GunNest;
    /// <summary>A gun post that fires at the ground (the Hive's danger to ground bugs asks this; a Sky gun can't fire at the ground, v034-thatch).</summary>
    internal static bool IsGroundGun(Purpose p) => p is Purpose.Gun or Purpose.GunNest;
    /// <summary>A building of ours at its whole health: its kind's, times Plating's share for ours that are not lines (v034-garrison fills Plated; every "is it whole" test reads this).</summary>
    private float FullHp(Structure s) { var d = KindOf(s); return s.Side == Side.Humans && !Lined(d) ? d.Health * Plated() : d.Health; }

    /// <summary>Finish's end: the building stands. v034-sky posts a Sky gun's or a Gun nest's crew; v034-walls fills a gate's ditch under its span.</summary>
    private void Finished034(Structure s) { PostFinished(s); GateFinished(s); }
    /// <summary>Wreck's end: the ruin is made. v034-sky frees the post; v034-walls cuts a fallen gate's gap pieces; v034-hive keeps our ruin (a block and a shadow) or a bug work's husk.</summary>
    private void Fell(Structure s, bool stood, bool quiet) { PostFell(s); WallFell(s, stood, quiet); RuinFell(s, stood, quiet); }
    /// <summary>The turning gun mounts of ours (IWar.CopyMounts): v034-sky's Sky guns and Gun nests, then v034-garrison's gun tower rings.</summary>
    public int CopyMounts(Span<MountView> into) { if (_w is null) return 0; var n = 0; SkyMounts(into, ref n); TowerMounts(into, ref n); return n; }

    // ---- Hooks, by track (each implemented once, in the track's own file)
    // v034-stores
    /// <summary>Wreck, before its goods are lost: a Magazine more than magazine.blowsAt full queues its blast (never when quiet).</summary>
    partial void MagazineFalls(Structure s, bool quiet);
    /// <summary>MoreBlast and MoreVs for <see cref="MagazineBlast"/>.</summary>
    partial void MagazineBlastOf(int what, ref (float Kg, float Damage, float Pen) r);
    partial void MagazineVs(int what, ref float vs);
    /// <summary>The ship's computer player: quarries, the Magazine, Goods yards, Deep shafts, Ploughed farms (HumanPlan, after the defences).</summary>
    partial void HumanStores(HumanNameTable n);

    // v034-garrison
    /// <summary>A squad told into a standing building whose row has an eye: its lookout at the eye's height (found true).</summary>
    partial void TowerEye(Squad q, ref Vector3 eye, ref bool found);
    /// <summary>StepMaking: every other building of ours with a line (the Muster hall, the Quarters) steps its line.</summary>
    partial void StepLines();
    /// <summary>StepLine: where the made come out at a building that is not the ship (x, z the ship's spot until filled).</summary>
    partial void MadeAt(Structure s, ref float x, ref float z);
    /// <summary>StepLine: a squad was raised at s (the hall's yard is trampled).</summary>
    partial void SquadMade(Structure s, Squad q);
    /// <summary>A flyer within the Mast's hearing counts as seen by our anti-air (v034-sky and v034-thatch call it when they pick a flyer).</summary>
    partial void MastSpots(float x, float z, ref bool spotted);
    /// <summary>IWar.CopyMounts: the gun towers' rings with a man at them (Kind 3).</summary>
    partial void TowerMounts(Span<MountView> into, ref int n);
    /// <summary>The ship's computer player: Muster halls, gun towers, plated bunkers.</summary>
    partial void HumanGarrison(HumanNameTable n);

    // v034-walls
    /// <summary>Finish: a gate fills the ditch under its span (a causeway).</summary>
    partial void GateFinished(Structure s);
    /// <summary>Wreck: a gate fallen (its gap pieces turn Cut, so mending closes the wall); a wall line's cribs come down.</summary>
    partial void WallFell(Structure s, bool stood, bool quiet);
    /// <summary>The computer Hive's Mend (not for a person): a threatened place grows its ridges.</summary>
    partial void HiveRidges(HivePlace p, int k);
    /// <summary>BugRemove, before the Wreck: a Ridge is laid back as turf.</summary>
    partial void BugTakenBack(Structure s);
    /// <summary>The ship's computer player: one wall across the threat way and its gate.</summary>
    partial void HumanWalls(HumanNameTable n);

    // v034-hive
    /// <summary>StepHive, once a second (second 13), for both hands: housing room, the computer Hive's housing warrens, Cisterns and Listening floors, Biters stripping, husks and ruins going.</summary>
    partial void StepHive034();
    /// <summary>Wreck's end: our staying ruin (low block, wreck shadow), a bug work's husk, a Cistern's spill.</summary>
    partial void RuinFell(Structure s, bool stood, bool quiet);
    /// <summary>Place: a ruin's slot is about to be given again: its block and its shadow go first.</summary>
    partial void RuinGoes(Structure s);
    /// <summary>RuinAge: a husk's age by husk.lasts, our staying ruin's by what is left of its shadow (age as v0.3.3 until filled).</summary>
    partial void HuskAge(Structure s, ref float age);
    /// <summary>OnErrandMore: a Biter on <see cref="ErrandStrip"/>.</summary>
    partial void StripErrand(int i, ref Body b, BattleData.KindData k, float pace, byte errand, ref bool took);
    /// <summary>CopyTremors, after the Lychs': the Listening floors' felt rings (the bug player's eyes only).</summary>
    partial void FeltTremors(Span<TremorView> into, ref int n);
    /// <summary>The ship's computer player: labourers sent to clear our ruins inside its influence.</summary>
    partial void HumanRuins(HumanNameTable n);

    // v034-sky
    /// <summary>StepWar, every tick inside the humans' part, one thread: the Sky guns lay and fire, the Gun nests' belts.</summary>
    partial void StepPosts();
    /// <summary>Finish: a crew is posted at a Sky gun or a Gun nest (the post-crew list).</summary>
    partial void PostFinished(Structure s);
    /// <summary>Wreck: the post is free again (its crew walk home).</summary>
    partial void PostFell(Structure s);
    /// <summary>CanBuild: every post taken ("Most posts: n of m").</summary>
    partial void PostsFull(BattleData.BuildingData d, ref string why);
    /// <summary>Served, for a post crew's man (IsPostCrew): his work at the post.</summary>
    partial void PostWork(int i, ref Body b, Squad q, FxList fx);
    /// <summary>CrewTick's end: the post crews break and rally by the same rule as the gun crews.</summary>
    partial void PostCrewTick();
    /// <summary>CrewRescue for a post crew.</summary>
    partial void PostRescue(Squad q);
    /// <summary>StepSupply, a Sky gun's or a Gun nest's stack loads its gun (the Gun case's mirror).</summary>
    partial void PostStack(Structure s);
    /// <summary>PlanRuns' end: a post's crewman fetches shells or cartridge boxes.</summary>
    partial void PostRuns();
    /// <summary>Fired: a Sky gun crewman puts his hood in the ports ring instead of himself (marked: done).</summary>
    partial void HoodFired(int by, ref bool marked);
    /// <summary>BlastBody: a Sky gun crewman at his post, the building standing: the hood takes most of a blast.</summary>
    partial void HoodShield(int i, ref float shield);
    /// <summary>LandsMore: a sky round bursts in the air (SkyBurst).</summary>
    partial void SkyLands(in Flying f, float at, ref bool took);
    /// <summary>MoreBlast and MoreVs for <see cref="SkyShot"/>.</summary>
    partial void SkyBlastOf(int what, ref (float Kg, float Damage, float Pen) r);
    partial void SkyVs(int what, ref float vs);
    /// <summary>IWar.CopyMounts: Sky guns (Kind 1) and Gun nests (Kind 2).</summary>
    partial void SkyMounts(Span<MountView> into, ref int n);
    /// <summary>The ship's computer player: Gun nests (placed by HumanDefences from its list), skipped while every post is taken.</summary>
    partial void HumanPosts(HumanNameTable n);

    // v034-thatch
    /// <summary>SkyBurst (v034-sky calls it for every flyer a sky round reaches): what the Hive learns from it.</summary>
    partial void SkyHurt(int flyer, int by, bool killed);
    /// <summary>WorthOf a known Sky gun (2 until filled).</summary>
    partial void SkyWorth(in HiveKnows k, ref float worth);
    /// <summary>The ship's computer player: Sky guns once a flyer was seen.</summary>
    partial void HumanSky(HumanNameTable n);
    /// <summary>HumanResearch's top: "sky guns" first once a flyer was seen (asked: decided this thought).</summary>
    partial void HumanSkyResearch(ref bool asked);
    /// <summary>HumanRecipes: a recipe held back (the Thatch before a flyer was seen).</summary>
    partial void RecipeHeld(int recipe, ref bool held);
    /// <summary>HumanArmy: the Thatches follow the attack or stand by the stones (never handed to the AI commander).</summary>
    partial void HumanThatches();

    // v034-hand
    /// <summary>BugGive, OrderKind.Rally: the Great Comb's or a Burrow's meeting point.</summary>
    partial void BugRally(in Told o);
    /// <summary>RaiseQueued: a household was raised at place k: it walks to the place's meeting point.</summary>
    partial void NestRaisedAt(int k, int house);
}
