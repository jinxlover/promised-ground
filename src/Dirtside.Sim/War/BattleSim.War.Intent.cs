namespace Dirtside.Sim.Battle;

// v0.3.9, v039-orders: orders as intent, Hold fire that answers, back to the line. The contract made this file with the numbers only; the track fills its hooks (Battle/BattleSim.V039.cs) here.
public sealed partial class BattleData
{
    /// <summary>tactics.json "intent". A plain move fights bugs from Behind m behind its front and Lane m either side of its way, and runs on after ClearFor s clear. Hold fire answers an attack:
    /// Calm s of quiet before it goes quiet again; a bug within QuietRange m counts as an attack; so does one on a squad within Beside m. LostBugs bugs within LostReach m of a spot hold it;
    /// a squad waits WaitShort m short of a lost spot.</summary>
    public sealed record IntentData(float Behind = 5, float Lane = 20, float ClearFor = 3, float Calm = 10, float QuietRange = 12, int LostBugs = 3, float LostReach = 40, float WaitShort = 60, float Beside = 30);
    public IntentData Intent = new();
}
