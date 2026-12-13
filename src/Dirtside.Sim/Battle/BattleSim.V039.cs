using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.9 contract (docs/v039/plan-v039-contract.md): the shared flag, the shared reset and every hook a track fills from its own file. Owned by the contract: a track never edits this file;
// it implements its partial methods in its own file (one implementation each). With none filled the game plays as v0.3.8: every hook is an empty partial method (the compiler drops the call).
public sealed partial class BattleSim
{
    // ---- Shared (the contract's)
    /// <summary>The order now being given is a person's own (here or far away), not one the rules give themselves.</summary>
    [Save.Made("set and cleared within one order")] private bool _byHand;

    /// <summary>An order from a person who plays the ship (Give, GiveAs): GiveAny with <see cref="_byHand"/> set.</summary>
    private void GiveByHand(in Told order) { _byHand = true; try { GiveAny(order); } finally { _byHand = false; } }

    /// <summary>A squad slot raised or used again (RaiseSquad, NewSquad): nothing of v0.3.9 is left from who had it before.</summary>
    private static void Fresh039(Squad q)
    {
        q.Split = q.Routed = false; q.MovedOut = 0; q.RoutLeg = 0; q.RoutTo = -1; q.RoutX = q.RoutZ = 0; q.Chief = -1;
        q.HurtAt = -100000; q.LineState = 0; q.HasLast = false; q.LastOrder = default;
        q.Manning = false; q.ManX = q.ManZ = 0; q.ManPost = -1; q.Because = Why.None; /* contract two */
    }

    // ---- Hooks, by track (each implemented once, in the track's own file). Called in a war only.

    // v039-chain (War/BattleSim.War.Chain.cs)
    /// <summary>SelfCareTick, once a second (tick 10), one thread, after Remnants: who steadies whom, joining up, the rout.</summary>
    partial void StepChain();
    /// <summary>GiveSquad, after SquadTold: a person's own order reached the squad.</summary>
    partial void ChainTold(Squad q, in Told o);
    /// <summary>Doing(Squad), after "Firing here": the chain's word for the card (word null: none).</summary>
    partial void ChainWord(Squad q, ref string? word);

    // v039-orders (War/BattleSim.War.Intent.cs)
    /// <summary>ThinkSquad, after Lives and before Assign, every 5 ticks, the squad's own thread: writes only the squad and its men.</summary>
    partial void SquadIntent(Squad q);
    /// <summary>GiveSquad, after ChainTold: a person's own order reached the squad.</summary>
    partial void IntentTold(Squad q, in Told o);
    /// <summary>Doing(Squad), after ChainWord when that had none (word null: none).</summary>
    partial void IntentWord(Squad q, ref string? word);
    /// <summary>FallBackNow (a person's squad; a band once, by its head) and GasOut, after the order: it fell back by itself.</summary>
    partial void FellBackAlone(Squad q);
    /// <summary>SelfCareTick, once a second (tick 15), one thread: squads that fell back by themselves go back to their last order.</summary>
    partial void BackToLine();
    /// <summary>Remnants, after MergeInto: the men of one squad joined another.</summary>
    partial void MenMerged(Squad from, Squad into);

    // v039-posts (War/BattleSim.War.Man.cs)
    /// <summary>SelfCareTick, once a second (tick 12), one thread, before DefendTick: idle squads man defences, and walk back.</summary>
    partial void ManTick();
    /// <summary>GiveHands' first line: a Move or Attack, not queued, from a person's hand or from orders' way back (LineState 3): the squad mans what stands there (took: it did).</summary>
    partial void MountAt(Squad q, in Told o, ref bool took);
    /// <summary>Man, after the crews' line, while the squad works a Gun nest post (Squad.ManPost): he works the gun (took: it acted this tick). His own thread: writes only himself.</summary>
    partial void ManWork(int i, ref Body b, Squad q, FxList fx, ref bool took);
}
