using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// ONLY UNTIL STRIKE (78) IS MERGED. DELETE THIS FILE in that merge: everything in it stands in strike's own files, under the same names (with both, the build fails and says so). It lets this branch build by itself; nothing
// here is ever reached, as no Call comes to cover before strike's Overhead.cs gives it one.
public sealed partial class BattleSim
{
    // Overhead.cs: the hooks asked for a Call of kind Cover.
    partial void CoverGuess(in Told o, BattleData.CallData r, ref CallGuess g);
    partial void CoverGiven(in Told o, BattleData.CallData r, ref string why);
    partial void CoverWhy(ref string why);

    // CraftLoads.cs: a round of an aircraft's 30 mm from its muzzle to x, z, and a rocket from a tube to a place; what they do where they land is there too.
    private const float CannonSpeed = 700;
    private float CraftRound(int k, Vector3 muzzle, float x, float z, int by) { var t = MathF.Max(0.05f, Vector3.Distance(muzzle, new(x, _g.Drawn(x, z), z)) / CannonSpeed); Launch(CraftShell, x, z, t, by, 0, new RoundFrom(muzzle.X, muzzle.Y, muzzle.Z, _tick * Dt, RoundKind.CraftCannon)); return _tick * Dt + t; }
    private void CraftRocketAway(int k, Vector3 from, Vector3 at, int by) => Launch(CraftRocket, at.X, at.Z, MathF.Max(0.1f, SalvoMotor.TimeTo(Vector3.Distance(from, at))), by);
}
