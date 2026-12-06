namespace Dirtside.Sim.Battle;

// Build 5 (C0, critic C6; item 19). OWNER: the place-rules track (wave 3).
// The base's influence: a circle round each finished building of ours (its war.json "influence" metres, grown by influence.perBuilding for each building, and by influence.edgeBonus
// for one finished near the edge). Building outside it is refused with the owner's sentence. Trenches, banks, spoil, poles, pipes, the fence, bunkers, gun pits and foxholes may go
// anywhere and give none. CanBuild asks in this order: the research lock first, the poles, then influence, then grid and ground; lines skip it. Until place-rules fills it in, every
// place is inside, so nothing is refused.
public sealed partial class BattleSim
{
    /// <summary>The owner's words when a building is refused for influence (item 19).</summary>
    internal const string OutsideWords = "This area is outside your influence, build more buildings nearby to expand influence";

    /// <summary>Whether this kind of building needs influence where it stands (works go anywhere: trench, bank, spoil, pole, pipe, fence, bunker, gun pits).</summary>
    internal static bool NeedsInfluence(BattleData.BuildingData d) => d.Whose == Side.Humans && d.Does is not (Purpose.Trench or Purpose.Bank or Purpose.PowerPole or Purpose.Pipe or Purpose.Fence or Purpose.Bunker or Purpose.Gun);

    /// <summary>Stub: everywhere is inside.</summary>
    public bool InInfluence(float x, float z) => true;
    /// <summary>Metres from x, z to the edge, above 0 inside. Stub: very far inside.</summary>
    public float EdgeDepth(float x, float z) => 1e6f;
    /// <summary>Metres from the ship to the edge along a bearing. Stub: far.</summary>
    public float InfluenceEdge(float bearing) => 1e5f;
    /// <summary>Grows whenever the influence changes. Stub: never changes.</summary>
    public int InfluenceVersion => 0;
}
