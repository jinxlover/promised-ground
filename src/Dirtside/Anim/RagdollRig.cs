using System.Numerics;

namespace Dirtside.Anim;

/// <summary>
/// v0.3.2 (v032-ragdoll, G17): one bug model's live ragdoll rig, worked out once at load from its skeleton and its own mesh (<see cref="BugRagdoll.Fit"/>): the bodies it is cut into,
/// which joints ride which body, each body's collision shapes and density, and each joint's weight moment (what hangs from it, times its reach, times the planet's gravity), which the
/// joints' friction and the death curl's strength are shares of, so a Chrism and a Bier fold alike. Everything is at size 1 in the model's rest (bind) pose; the live world builds each
/// slot at one of <see cref="Bands"/> sizes, scaling lengths by the size and weight moments by its fourth power. Picture only.
/// </summary>
public sealed class RagdollRig
{
    /// <summary>The model it was fitted to (its file's name), for the log.</summary>
    public required string Name { get; init; }
    public required Skeleton Skeleton { get; init; }
    /// <summary>The bodies (<see cref="BugRagdoll.Bodies"/>): Friction is a share of the joint's weight moment, not N m.</summary>
    public required Ragdoll.BodyDef[] Defs { get; init; }
    /// <summary>By body: its bone (a skeleton joint).</summary>
    public required int[] BodyBone { get; init; }
    /// <summary>By skeleton joint: the body whose bone it is, or -1 (it rides <see cref="Owner"/>).</summary>
    public required int[] BodyOf { get; init; }
    /// <summary>By skeleton joint: the body it rides (its nearest ancestor-or-self that is a body).</summary>
    public required int[] Owner { get; init; }
    /// <summary>By body: its twist axis in the rest pose (unit, model space): from its joint toward its tip.</summary>
    public required Vector3[] Twist { get; init; }
    /// <summary>By body: the way its knee or elbow bends (unit, model space; the hinge's axis), zero for the rest.</summary>
    public required Vector3[] Hinge { get; init; }
    /// <summary>By body: its collision shapes (model space, rest pose, size 1).</summary>
    public required Ragdoll.Capsule[][] Shapes { get; init; }
    /// <summary>By skeleton joint: its turn and place in the rest pose (model space, size 1).</summary>
    public required Quaternion[] RestQ { get; init; }
    public required Vector3[] RestP { get; init; }
    /// <summary>By body: the density of its shapes (kg/m3): raised for thin parts so no body is lighter than ragdoll.bugLeastMass of the thorax (a long chain of very light bodies stretches).</summary>
    public required float[] Density { get; init; }
    /// <summary>By body: the weight moment at its joint (N m at size 1): the mass of every body below it times 8.83 m/s2 times the reach to their middle. 0 for the thorax.</summary>
    public required float[] Moment { get; init; }
    /// <summary>By rules part (the kind's PartsLost bit): the body that leaves with it (a leg's femur, an arm's upper arm, the head's neck), or -1 (a plate: no body of its own).</summary>
    public required int[] PartBody { get; init; }
    /// <summary>How far the model reaches from its root across the ground (m at size 1, legs included): the ground patch under it is made to cover that.</summary>
    public required float Reach { get; init; }
    /// <summary>The thorax joint's height over the model's feet in the rest pose (m at size 1): where a thrown bug's middle is pulled to over the rules' height.</summary>
    public required float RootUp { get; init; }
    /// <summary>The sizes its slots are built at (the drawn bugs' spread, ragdoll.bugSizeBands of them).</summary>
    public float[] Bands { get; set; } = [1f];
    /// <summary>v0.3.7 (F34): a big bug's model (its kinds' bodies 1.2 m or more round, ragdoll.bugSlotsBig slots): its ground is finer (ragdoll.bugPatchBig).</summary>
    public bool Big { get; set; }

    /// <summary>The band nearest a drawn size.</summary>
    public int BandOf(float size)
    {
        var best = 0; for (var b = 1; b < Bands.Length; b++) if (MathF.Abs(Bands[b] - size) < MathF.Abs(Bands[best] - size)) best = b; return best;
    }

    /// <summary>Body <paramref name="b"/> of <paramref name="defs"/> and every body hanging from it (in <paramref name="into"/>); how many.</summary>
    public static int Below(Ragdoll.BodyDef[] defs, int b, Span<int> into)
    {
        var n = 0; for (var c = 0; c < defs.Length && n < into.Length; c++) { var x = c; while (x >= 0 && x != b) x = defs[x].Parent; if (x == b) into[n++] = c; } return n;
    }
}
