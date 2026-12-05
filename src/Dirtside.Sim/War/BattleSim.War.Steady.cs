namespace Dirtside.Sim.Battle;

// Green soldiers fire early, far and badly; veterans, and squads with an officer in them or near, let the bugs come closer and hit more. One number for both: how seasoned a squad is.
// TRACK "hands" OWNS THIS FILE. STAND-IN so far: everybody is the same and nobody is an officer. Holding fire is real.
public sealed partial class BattleSim
{
    /// <summary>0 green .. 1 veterans: what they have lived through, and who leads them.</summary>
    private float Seasoned(Squad q) => 0;
    /// <summary>An officer is with them, or near enough.</summary>
    private bool Officered(Squad q) => false;
    /// <summary>The ship has sent out an officer: he joins a squad that has none. STAND-IN: he doesn't come.</summary>
    private void Commission(float x, float z) { }
    /// <summary>The distance at which this squad opens fire by itself.</summary>
    private float OpensFrom(Squad q) => q.HoldFire ? 12 : _d.Squads.FireFrom;
    /// <summary>Times the ordinary spread of their rounds.</summary>
    private float Aims(Squad q) => 1;
}
