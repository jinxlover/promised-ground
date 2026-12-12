namespace Dirtside.Sim.Battle;

// v0.3.9, v039-posts: manning defences and going after seen bugs. The contract made this file with the numbers only; the track fills its hooks (Battle/BattleSim.V039.cs) here.
public sealed partial class BattleData
{
    /// <summary>tactics.json "manning". Idle squads man an empty defence within Reach m when a bug is within Near m; WallGap: m between squads on one wall; Back: s of calm before they walk back.
    /// SeenLeash: m from their spot they go for bugs they see; SeenPer: not into more than this many bugs a man; SeenCrowd: bugs this close together (m) count as one crowd.</summary>
    public sealed record ManningData(float Near = 120, float Reach = 40, float WallGap = 15, float Back = 30, float SeenLeash = 110, float SeenPer = 1.5f, float SeenCrowd = 30);
    public ManningData Manning = new();
}
