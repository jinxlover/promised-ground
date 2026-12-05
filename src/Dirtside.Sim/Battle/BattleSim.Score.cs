using System.Numerics;

namespace Dirtside.Sim.Battle;

// One cover score for everybody who asks how good a place is (owner of this file: the cover track). Made by the contracts step from today's PostsInCover formula;
// its callers still work it out themselves until the cover track switches them here.
public sealed partial class BattleSim
{
    /// <summary>How well a man standing at X, Z and looking along faceYaw (0 = +Z, growing towards +X) is hidden: the lip of ground in front of him (at most 1.1 m),
    /// plus 0.6 in a battle's trench, or 1.2 in a war's dug trench line. As <see cref="PostsInCover"/> scores a place, without its distance and crowding terms.</summary>
    internal float Score(float x, float z, float faceYaw)
    {
        var face = new Vector2(MathF.Sin(faceYaw), MathF.Cos(faceYaw)); var here = _g.Walk(x, z); var lip = MathF.Max(_g.Walk(x + face.X * 1.4f, z + face.Y * 1.4f), _g.Walk(x + face.X * 2.6f, z + face.Y * 2.6f)) - here;
        var score = MathF.Min(1.1f, lip); if (_g.NodeOn(x, z) != Footing.Nowhere) score += 0.6f; else if (_w is not null && _g.DugIn(x, z)) score += 1.2f; return score;
    }

    /// <summary>Cover (0 open .. 1 hidden) as the player sees it: high from commands.highCover or in a trench, low from commands.lowCover.</summary>
    internal CoverLevel LevelOf(float cover, bool trench) => trench || cover >= _d.Commands.HighCover ? CoverLevel.High : cover >= _d.Commands.LowCover ? CoverLevel.Low : CoverLevel.Open;
}
