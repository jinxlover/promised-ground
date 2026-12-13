using System.Numerics;

namespace Dirtside.Sim.Battle;

// One cover score for everybody who asks how good a place is (owner of this file: the cover track). Best, PostsInCover, CoverAt and the idle look for cover all use it,
// so the ghosts, the men and the shield by the pointer never disagree (CONTROLS.md: "one calculation").
public sealed partial class BattleSim
{
    /// <summary>How well a man standing at X, Z and looking along faceYaw (0 = +Z, growing towards +X) is hidden. See <see cref="Score(float, float, Vector2)"/>.</summary>
    internal float Score(float x, float z, float faceYaw) => Score(x, z, new Vector2(MathF.Sin(faceYaw), MathF.Cos(faceYaw)));

    /// <summary>How well a man at X, Z looking along face (a unit vector) is hidden: the lip in front of him (at most 1.1 m) plus 0.6 in a battle's trench, or 1.2 in a war's dug trench line.
    /// In a war the lip is read from the tops of things (<see cref="Footing.Top"/>), so walls and buildings count as cover as well as banks and the lie of the ground.</summary>
    internal float Score(float x, float z, Vector2 face)
    {
        if (_w is not null && _g.InHulk(x, z)) return -1; /* v0.3.9 (v039-temper): behind a wreck, never in it */ var here = _g.Walk(x, z); float ax = x + face.X * 1.4f, az = z + face.Y * 1.4f, bx = x + face.X * 2.6f, bz = z + face.Y * 2.6f;
        var lip = _w is null ? MathF.Max(_g.Walk(ax, az), _g.Walk(bx, bz)) : MathF.Max(MathF.Max(_g.Walk(ax, az), _g.Top(ax, az)), MathF.Max(_g.Walk(bx, bz), _g.Top(bx, bz)));
        var score = MathF.Min(1.1f, lip - here); if (_w is null) { if (_g.NodeOn(x, z) != Footing.Nowhere) score += 0.6f; } else if (IsDug(x, z) && !IsFlooded(x, z)) score += 1.2f; return score; // Build 5 (C3): a flooded trench is no cover
    }

    /// <summary>Cover (0 open .. 1 hidden) as the player sees it: high from commands.highCover or in a trench, low from commands.lowCover.</summary>
    internal CoverLevel LevelOf(float cover, bool trench) => trench || cover >= _d.Commands.HighCover ? CoverLevel.High : cover >= _d.Commands.LowCover ? CoverLevel.Low : CoverLevel.Open;
}
