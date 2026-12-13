using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// ONLY UNTIL STRIKE (78) IS MERGED: its Overhead.cs declares these three hooks for cover and calls them. They stand here so that this branch builds by itself. DELETE THIS FILE in that merge (with both, the build says CS0756).
public sealed partial class BattleSim
{
    partial void CoverGuess(in Told o, BattleData.CallData r, ref CallGuess g);
    partial void CoverGiven(in Told o, BattleData.CallData r, ref string why);
    partial void CoverWhy(ref string why);
}
