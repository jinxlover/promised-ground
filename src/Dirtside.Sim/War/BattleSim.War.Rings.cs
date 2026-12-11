namespace Dirtside.Sim.Battle;

// v034-hand (B18): reach rings. Made by the v0.3.4 contract answering none; owned by v034-hand from then on (read only: it changes nothing in the rules).
public sealed partial class BattleSim
{
    /// <summary>What a kind's gun reaches, its least range and its arc (degrees either side of its front, 0 all round), from weapons.json by the row's "fires" (BuildingKinds fills BuildingInfo).</summary>
    private (float Fire, float Least, float Arc) RingsOf(BattleData.BuildingData b) => (0, 0, 0);
}
