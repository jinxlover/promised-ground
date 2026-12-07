using Dirtside.Crowd;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>v0.1.1b (note 9, foxholes review), crash checks only: a man in a trench is drawn on its step (CrowdPart.StepUp, shared with the direct-control eye), his feet the step
/// below the rim; on open ground, with no step, or beside a hill he is not raised; nothing that is not a number.</summary>
public class V011bStepTests
{
    // A trench 1.7 m deep and 0.86 m wide each side of x = 0, along z; flat ground at 0 round it.
    private static float Trench(double x, double z) => Math.Abs(x) < 0.86 ? -1.7f : 0;

    [Fact]
    public void A_man_in_a_trench_stands_the_step_below_its_rim()
    {
        var sim = new StandIn(1, 0, 0, Trench);
        Assert.Equal(0.45f, CrowdPart.StepUp(sim, 0, 5, -1.7f, 1.25f), 3);
        Assert.Equal(0, CrowdPart.StepUp(sim, 0, 5, -1.7f, 0));
        Assert.Equal(0, CrowdPart.StepUp(sim, 0, 5, -1.7f, 2));
        Assert.Equal(0, CrowdPart.StepUp(new StandIn(1, 0, 0, (_, _) => 0), 0, 0, 0, 1.25f));
        var steep = CrowdPart.StepUp(new StandIn(1, 0, 0, (x, _) => (float)x * 40), 0, 0, 0, 1.25f); Assert.True(float.IsFinite(steep) && steep is >= 0 and <= 2.5f);
    }
}
