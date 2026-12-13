using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.2 contract (wave 0), E:/Dirtside-data/v032-prep/contract.md. Owned by the contract: tracks read it and fill the hooks declared here in their own files; they do not edit it
// (the joiner may, to merge). Hooks are partial void methods: a track that has not built its part yet leaves them out and the compiler drops the call, so the game plays as v0.3.1.
// One hook per track: a partial method has one body. Where two tracks meet at one place, each has its own hook, called in the order written here.
public sealed partial class BattleSim
{
    // ---- Munitions (Flying.What, a Blast's What). 0-11 are older (BattleSim.cs, Fires.cs, Rockets.cs). Never renumber: saves keep rounds in the air.
    /// <summary>v032-guns (G21): the Ox's piercing slug. v032-field (G10): a land mine's burst. v032-orbit (G01): a shell from orbit, a bombing craft's bomb, the orange marker canister
    /// (bursts into nothing: the call lands it), and a falling drop (the call lands it).</summary>
    internal const byte OxPierce = 12, MineBlast = 13, OrbitShell = 14, FlightBomb = 15, MarkerCan = 16, DropCase = 17;

    // ---- The Hive's errands (BattleSim.War.HiveMail.cs _errand), after ErrandRegroup = 7. Never renumber: saves keep them.
    /// <summary>v032-field (G10): a Biter fetching one of our found mines (dig it out, carry it home). v032-bugs (G05): a Psybug summoning; a body of the answer running into its burrow
    /// mouth; a body of the answer underground on its way.</summary>
    private const byte ErrandSalvage = 8, ErrandSummon = 9, ErrandDown = 10, ErrandBelow = 11;
    /// <summary>BugInfo.Doing, after BugTreats = 10 (BattleSim.War.HiveMail.cs): v032-bugs (G05, G08).</summary>
    public const byte BugSummons = 11, BugPatrols = 12;

    // ---- Dispatchers the shared code calls (BattleSim.Fight.cs, War/BattleSim.War.BugRules.cs). With no hook filled they answer exactly what the code answered before.

    /// <summary>Blast's numbers for a munition the older switch doesn't name: kg, damage and penetration. Before v0.3.2 (and while no hook answers): (size, 150 x sqrt(size), 2.5).</summary>
    private (float Kg, float Damage, float Pen) MoreBlast(int what, float size)
    {
        var r = (Kg: size, Damage: 150 * MathF.Sqrt(size), Pen: 2.5f); CallBlast(what, size, ref r); MineBlastOf(what, ref r); StoneBlast(what, size, ref r); /* v0.3.3 (contract; v033-bomber) */ SkyBlastOf(what, ref r); MagazineBlastOf(what, ref r); /* v0.3.4 (contract; v034-sky, v034-stores) */ CraftBlast(what, size, ref r); DartBlast(what, size, ref r); /* v0.3.10 (contract) */ return r;
    }

    /// <summary>BlastVs for a munition the older switch doesn't name: 1 until a hook answers.</summary>
    private float MoreVs(int what) { var vs = 1f; CallVs(what, ref vs); MineVs(what, ref vs); StoneVs(what, ref vs); /* v0.3.3 (contract; v033-bomber) */ SkyVs(what, ref vs); MagazineVs(what, ref vs); /* v0.3.4 (contract) */ CraftVs(what, ref vs); DartVs(what, ref vs); /* v0.3.10 (contract) */ return vs; }

    /// <summary>In Land, before the plain Blast: a round that lands its own way. True: taken (no Blast).</summary>
    private bool LandsMore(in Flying f, float at) { var took = false; CallLands(f, at, ref took); if (!took) PierceLands(f, at, ref took); if (!took) StoneLands(f, at, ref took); /* v0.3.3 (contract; v033-bomber) */ if (!took) SkyLands(f, at, ref took); /* v0.3.4 (contract; v034-sky): a sky round bursts in the air */ if (!took) CraftLands(f, at, ref took); if (!took) DartLands(f, at, ref took); /* v0.3.10 (contract) */ return took; }

    /// <summary>A burst that counts as ours in BlastBody: a mine's burst is ours whoever set it off (v032-field), else whoever fired it.</summary>
    private bool OursBurst(int what, int by) => what == MineBlast || what == MagazineBlast /* v0.3.4 (contract; v034-stores): our Magazine going up is ours whoever brought it down */ || FromCraft(what) || what == HotClinker /* v0.3.10 (contract) */ || _b[by].Side == Side.Humans;

    /// <summary>OnErrand's step for a body on one of the v0.3.2 errands (a Biter fetching a mine, the summons). False: not one of them, or its track isn't joined yet.</summary>
    private bool OnErrandMore(int i, ref Body b, BattleData.KindData k, float pace, byte errand)
    {
        var took = false; if (errand == ErrandSalvage) Salvage(i, ref b, k, pace, ref took); else if (errand is ErrandSummon or ErrandDown or ErrandBelow) SummonErrand(i, ref b, k, pace, errand, ref took); else if (errand == ErrandStrip) StripErrand(i, ref b, k, pace, errand, ref took); /* v0.3.4 (contract; v034-hive) */
        return took;
    }

    // ---- v032-orbit's ask through the guest's eyes (online; NetHost AskCache, AskMore.GuessCall). The ship's side only.
    /// <summary>GuessCall as the given side sees it: the ship's guest only; the bugs get nothing.</summary>
    public CallGuess GuessCall(Side side, in Told call)
    {
        if (side != Side.Humans || call.Kind is not (OrderKind.Call or OrderKind.AskSend /* v0310-asks: what Send would do */)) return default; var was = Through(side); try { return ((IWar)this).GuessCall(call); } finally { _viewAs = was; }
    }

    // ================================================================================================================================================================
    // Hooks. Each names its track; contract.md section 4 says where each is called from.

    // ---- v032-workers (G02, G03, G20, G24)
    /// <summary>GiveWar: OrderKind.Labour (labourers sent by hand: decode the mask, tie each).</summary>
    partial void LabourOrder(in Told o);
    /// <summary>GiveWar: OrderKind.Crew (the labourers a site wants).</summary>
    partial void CrewOrder(in Told o);
    /// <summary>Once a second in Supplies, just before Workers(): hand-set labourers (untie the dead, send the stood ones back to their spot). One thread.</summary>
    partial void StepTies();
    /// <summary>War.View Now(): our crewed building's view gains CrewMost, CrewHand and CrewFull = the crew the player set.</summary>
    partial void CrewNow(Structure s, BattleData.BuildingData d, ref BuildingNow v);

    // ---- v032-field (G10, G15, G16, G19, G14, smoke when pinned)
    /// <summary>GiveWar: OrderKind.FallFlag on one of our buildings (ours: Find(o.Group) of our side, else not called).</summary>
    partial void FallFlagOrder(Structure ours, in Told o);
    /// <summary>Once a second in Supplies (after PlanCarries): each supply depot's ammunition stock and its running-short state. One thread.</summary>
    partial void StepShort();
    /// <summary>Deliver: a carried load went into a store (the good and how many), before the carrier is freed. One thread.</summary>
    partial void Delivered(Structure to, Good good, int many);
    /// <summary>War.View Now(): our building's view gains FallBack, Stock and Supply.</summary>
    partial void FieldNow(Structure s, BattleData.BuildingData d, ref BuildingNow v);
    /// <summary>The deed pass (FxKind.Flare): a flare leaves man A's tube. One thread.</summary>
    partial void FlareDeed(in Fx f);
    /// <summary>Blast's numbers for MineBlast (kg, damage, pen) from war.json mines.</summary>
    partial void MineBlastOf(int what, ref (float Kg, float Damage, float Pen) r);
    /// <summary>BlastVs for MineBlast (war.json mines.vsBuildings).</summary>
    partial void MineVs(int what, ref float vs);
    /// <summary>OnErrand for ErrandSalvage (many threads: write only this body). took = true: that was its tick.</summary>
    partial void Salvage(int i, ref Body b, BattleData.KindData k, float pace, ref bool took);
    /// <summary>InspectBug: a Biter on ErrandSalvage reads BugWorks while it digs, BugCarries while loaded.</summary>
    partial void SalvageDoing(int i, byte errand, ref byte doing);
    /// <summary>The ship's computer player, at its think (inside ViewAs(Side.Humans)): its fall-back flag (through HumanDecide).</summary>
    partial void HumanFlag();

    // ---- v032-guns (G04, G06, G21)
    /// <summary>GiveWar: FireHold, FireWalk (a battery, a Sower's squad, a howitzer tank's squad) and Shell (an Ox's squad). Route by o.Group; ignore anything else (bug groups too).</summary>
    partial void GunsOrder(in Told o);
    /// <summary>Land: the Ox's piercing slug (OxPierce) lands its own way. took = true: no plain Blast.</summary>
    partial void PierceLands(in Flying f, float at, ref bool took);

    // ---- v032-orbit (G01)
    /// <summary>GiveWar: OrderKind.Call (guess, pay, start the cooldown, fill a slot).</summary>
    partial void CallOrder(in Told o);
    /// <summary>Every tick in StepWar beside StepMaking (while the ship's side isn't frozen): the calls' stages. One thread.</summary>
    partial void StepCalls();
    /// <summary>Every tick in StepWar right after StepCalls (it runs its own every 5 ticks): weapon drops fitting squads beside them. One thread.</summary>
    partial void StepKitCrates();
    /// <summary>Dangers(), after FireMarks: one danger circle per call from its smoke tick to its last burst, so our men who see the smoke step out of the ring.</summary>
    partial void CallDangers(float now, int most);
    /// <summary>Man(), right after Base(): the man pointing out a call stands and points (Act.Spot). took = true: that was his tick. Many threads: write only this body.</summary>
    partial void Signalling(int i, ref Body b, Squad q, ref bool took);
    /// <summary>Blast's numbers for OrbitShell and FlightBomb from their call's row.</summary>
    partial void CallBlast(int what, float size, ref (float Kg, float Damage, float Pen) r);
    /// <summary>BlastVs for OrbitShell and FlightBomb (their row's vsBuildings).</summary>
    partial void CallVs(int what, ref float vs);
    /// <summary>Land: OrbitShell and FlightBomb burst with fire and burnt ground (CallBurst); MarkerCan and DropCase land as nothing (the call lands them). took = true: no plain Blast.</summary>
    partial void CallLands(in Flying f, float at, ref bool took);
    /// <summary>ShowWar: a weapon drop's fill (room = sets packed, full = sets left), so its model empties.</summary>
    partial void KitFull(Structure s, BattleData.BuildingData d, bool seen, ref int room, ref int full);
    /// <summary>The ship's computer player, at its think (inside ViewAs(Side.Humans)): at most one call (through HumanDecide).</summary>
    partial void HumanCalls();

    // ---- v032-bugs (G05, G08)
    /// <summary>OnErrand for ErrandSummon, ErrandDown, ErrandBelow (many threads: write only this body). took = true: that was its tick.</summary>
    partial void SummonErrand(int i, ref Body b, BattleData.KindData k, float pace, byte errand, ref bool took);
    /// <summary>InspectBug: a summoning Psybug reads BugSummons, a patrol's bug at rest BugPatrols, a body running into its burrow BugBurrows.</summary>
    partial void SummonDoing(int i, byte errand, Household? h, ref byte doing);
}
