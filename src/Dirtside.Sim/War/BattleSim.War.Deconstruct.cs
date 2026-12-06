namespace Dirtside.Sim.Battle;

// Build 5 (C0; item 11). OWNER: the place-rules track (wave 3).
// Smart Deconstruct, as Factorio's planner: the player drags a box, and where the drag started decides what goes (on a belt: only belts; on empty ground: everything of ours in the box).
// What is marked is Doomed; workers take it down (war.json deconstruct.perThing seconds each, deconstruct.share of its price back) and clear wrecks in the box. It replaces each
// building's "Take it down" button.
public sealed partial class BattleSim
{
    /// <summary>Marks what lies in the box X, Z to ToX, ToZ for Deconstruct; startKind: what the drag began on (0: empty ground, everything; else that kind only). One thread. Stub: nothing.</summary>
    internal void MarkDeconstruct(float x, float z, float toX, float toZ, byte startKind) { }
}
