using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-lift, issue 82): DELETE THIS FILE when lift and strike come together. Strike's BattleSim.War.Overhead.cs declares these three and calls them; until it is here they are declared here, so that this branch builds alone.
// Two declarations of one hook are an error (CS0756), so this can't be forgotten.
public sealed partial class BattleSim
{
    partial void LiftGuess(in Told o, BattleData.CallData r, ref CallGuess g);
    partial void LiftGiven(in Told o, BattleData.CallData r, ref string why);
    partial void LiftWhy(ref string why);
}
