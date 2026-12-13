using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-hangar, issue 77, second half; docs/v0310/20-aircraft-plan.md 4.8 and 6.8): the ship's computer player and hangars: where one goes. How many, the strip and the aircraft: BattleSim.War.HumanAir.cs (85). Nothing is made.
public sealed partial class BattleSim
{
    /// <summary>HumanHangars (BattleSim.War.HumanAir.cs): the piece nearest the home end of a strip of ours, on either side, where the rules would put one now, if it can be paid. True: decided.</summary>
    private bool HumanHangar(int key, int kind, BattleData.BuildingData d)
    {
        if (!HumanSpares(d.Cost) /* v0310-minds */) return false; for (var n = 0; n < StripPieces; n++) for (var k = 0; k < _strips.Length; k++)
        {
            ref readonly var t = ref _strips[k]; if (t.Number == 0 || (t.Laid >> n & 1) == 0) continue;
            for (var side = 1; side >= -1; side -= 2) { if (HangarOn(t.Number, n, side) >= 0) continue; HangarSpot(k, n, side, out var x, out var z, out _); var o = new Told(OrderKind.Build, -1, x, z, What: kind); if (!CanBuild(o).Can) continue; HumanDecide(key, o); return true; }
        }
        return false;
    }
}
