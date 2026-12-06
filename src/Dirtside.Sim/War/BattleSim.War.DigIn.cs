namespace Dirtside.Sim.Battle;

// Build 5 (C0; item 33). OWNER: the builders track (wave 2).
// A squad that reaches an ordered spot with no cover near digs in by itself: each man scrapes a foxhole (war.json digIn.foxhole metres, two men each) that deepens over digIn.deepen
// seconds; after digIn.joinAfter seconds the foxholes are joined into a trench. Not while moving, not on a forced order, not inside cover, not on flooded ground. Free (labour only).
public sealed partial class BattleSim
{
    /// <summary>Once a second, one thread, from the war's step. Stub: nobody digs in yet.</summary>
    internal void StepDigIn() { }
}
