using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.6 contract (wave 0), E:/Dirtside-data/v036-prep/contract.md: the shared helpers and the hooks a track fills from its own file. Owned by the contract: a track never edits this
// file; it implements its partial methods in its own file (one implementation each). With none filled the game plays as v0.3.5 (plus D01 and D02): every hook is an empty partial
// method (the compiler drops the call) and every helper answers what the code answered before. v0.3.6 is fixes only (the owner, 11 December 2026): the Deep Bore, meeting points with
// legs, the households' Shift-queue and the bug player's new raise and select features were taken out (docs/reports/v036-strip.md).
public sealed partial class BattleSim
{
    // ---- Constants (append-only)
    /// <summary>The computer player's seat key for sending its own Engineers to its own outlines (v036-minds, D03; its thought HumanBuilders is a plain method in v036-minds' own file).
    /// 10990 is KeyPlateWall (v0.3.5).</summary>
    private const int KeyBuilders = 11010;

    // ---- Shared helpers (the contract's)
    /// <summary>GroupInfo.Idle for a squad, a band, a vehicle or Engineers: today's idle buttons' test (Play/CommandsRts.cs IsIdle before v0.3.6): someone standing, Holding or Ready, nothing queued.</summary>
    private static bool IdleOf(in GroupInfo g) => g.Able > 0 && g.Kind is GroupKind.Squad or GroupKind.Vehicle or GroupKind.Engineers && g.Doing is "Holding" or "Ready" && g.Queued == 0;

    /// <summary>A household's GroupInfo.Idle, where its goals may be told (v036-bughand fills HouseIdle; false until then).</summary>
    private bool HouseIdleOf(Household h) { var idle = false; HouseIdle(h, ref idle); return idle; }

    // ---- Hooks, by track (each implemented once, in the track's own file)
    // v036-minds (D03-D08)
    /// <summary>HumanMay, OrderKind.Mend: the computer player may send its own Engineers to its own outline (may: let it through; false until filled, as v0.3.5).</summary>
    partial void HumanMayMend(in Told o, ref bool may);

    // v036-bughand (D23, D24)
    /// <summary>The households' GroupInfo fill (Battle/BattleSim.Orders.cs), only where its goals are told: idle true when the person's household has nothing left to do.</summary>
    partial void HouseIdle(Household h, ref bool idle);
}
