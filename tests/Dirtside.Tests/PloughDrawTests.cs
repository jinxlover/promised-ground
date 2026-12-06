using System.Numerics;
using Dirtside.Crowd;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 5, the plough track (item 35), crash checks only: the Plough (stand-in boxes until its model is approved) loads with its arm on a chain of five pieces, and at the
/// bite the scoop's teeth land in the cut's end wherever the rules put it; stowed, the arm folds away; a broken reading never throws. Broken once: the stick's pivot flipped.</summary>
public class PloughDrawTests
{
    [Fact]
    public void The_scoop_bites_where_the_cut_is()
    {
        var said = new List<string>(); var kind = CrowdKind.Load(new KindInfo("plough", Side.Humans, false, 2.4f, 3.4f, [], []), said.Add);
        Assert.DoesNotContain(said, s => s.Contains("BROKEN")); Assert.Equal(5, kind.Pieces.Length); Assert.Equal(5, kind.Links.Length); Assert.NotNull(kind.Arm); var arm = kind.Arm!;
        Span<float> ang = stackalloc float[CrowdPart.MostPieces]; Span<Vector3> at = stackalloc Vector3[CrowdPart.MostPieces]; Span<Quaternion> turn = stackalloc Quaternion[CrowdPart.MostPieces];
        foreach (var reach in (float[])[3, 5.5f, 7.5f])
        {
            var (tip, _) = arm.At(0.375f, reach, false); // the bite: between the scoop's first and last keys, in the cut
            CrowdPart.Angles(kind, 0, BattleSim.PloughArm(0.375f, reach, false), 0, ang); CrowdPart.Pose(kind.Links, Vector3.Zero, Quaternion.Identity, ang, 1, at, turn);
            var teeth = at[arm.Bucket] + Vector3.Transform(new Vector3(arm.Tip, 0), turn[arm.Bucket]); // the slew ring stands over the origin; +X is towards the cut
            Assert.True(Vector2.Distance(new Vector2(teeth.X, teeth.Y), tip) < 0.05f, $"at {reach} m the teeth are at {teeth}, the key says {tip}");
            Assert.InRange(teeth.Y, -1.75f, -1.0f); Assert.InRange(teeth.X, reach - 1, reach + 1);
        }
        CrowdPart.Angles(kind, 0, BattleSim.PloughArm(0.375f, 6, false), 1, ang); CrowdPart.Pose(kind.Links, Vector3.Zero, Quaternion.Identity, ang, 1, at, turn); // stowed
        var folded = at[arm.Bucket] + Vector3.Transform(new Vector3(arm.Tip, 0), turn[arm.Bucket]); Assert.InRange(folded.Y, 0.0f, 1.5f); Assert.InRange(folded.X, 3, 8);
        foreach (var bad in (float[])[float.NaN, float.PositiveInfinity, -3, 1e9f]) { CrowdPart.Angles(kind, 0, bad, 0, ang); foreach (var a in ang) Assert.True(float.IsFinite(a), $"{bad} gave {a}"); }
    }
}
