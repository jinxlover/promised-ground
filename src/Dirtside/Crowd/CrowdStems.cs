using Dirtside.Sim;

namespace Dirtside.Crowd;

// v0.3.10 (v0310-rocket-bug): which of an act's clips a body plays.
public sealed partial class CrowdPart
{
    /// <summary>One of n clips by the body's number, as ever; but a Rocket bug fires the stem the rules say, and dies its last death (its bladders boil over, dug in) only when it died with its stems up.</summary>
    private static int Way(CrowdKind kind, in Slot s, Act act, int n)
    {
        if (kind.Stems && n > 1 && act == Act.Fire) return Math.Min((int)s.Stem, n - 1); if (kind.Stems && n > 1 && act == Act.Dead) { if (s.Stem != 0) return n - 1; n--; }
        return (int)(Hash(s.Born, 4) * n) % n;
    }
}
