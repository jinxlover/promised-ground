using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Crowd;

/// <summary>
/// v0.3.1, v031-melee (E:/Dirtside-data/v031-prep/07-bug-melee.md A.8, picture): a vehicle a charge rolled over. The rules give its roll (BodyView.Tip, + to its right; WreckView.Lies for a
/// wreck: 1 side, 2 roof, 0x80 rolled to its left); the hull is turned about its far edge (the wider of its wheels and its box, so it never sinks), and past a right angle about its roof's
/// edge, the same edges the rules' lying box uses (BattleSim.War.Tip.cs LyingBox), so where it is drawn and where it blocks agree. Its wheels, rack and arm ride the turned hull.
/// Picture only; nothing is allocated.
/// </summary>
public sealed partial class CrowdPart
{
    /// <summary>The drive numbers of a sim body kind (drive.json, by the kind's name), or null for a kind that isn't a vehicle.</summary>
    private BattleData.DriveKind? DriveOf(int simKind)
    {
        if (_c.Sim is not IChanging { Data: { } d } || (uint)simKind >= (uint)d.Kinds.Length) return null; var dd = d.Drive;
        return d.Kinds[simKind].Name switch { "truck" => dd.Truck, "plough" => dd.Plough, "howitzer_tank" => dd.Howitzer_tank, "battle_tank" => dd.Battle_tank, "thatch" => dd.Thatch /* v0.3.4 (v034-thatch) */, _ => null };
    }

    /// <summary>The drive numbers of a wreck's kind.</summary>
    private BattleData.DriveKind? WreckDrive(WreckKind kind)
    {
        if (_c.Sim is not IChanging { Data: { } d }) return null; var dd = d.Drive;
        return kind switch { WreckKind.Truck or WreckKind.Sower => dd.Truck, WreckKind.Plough => dd.Plough, WreckKind.HowitzerTank => dd.Howitzer_tank, WreckKind.Ox => dd.Battle_tank, WreckKind.Thatch => dd.Thatch /* v0.3.4 (v034-thatch) */, _ => null };
    }

    /// <summary>A hull rolled by <paramref name="tip"/> radians (+ to its right) about its far edge, in its own frame (+X ahead, +Y up, +Z its right): a point p is drawn at roll x p + offset.
    /// Up to a right angle it turns about the far wheels' edge; beyond, on about its roof's edge (onSide: its height).</summary>
    public static (Vector3 Offset, Quaternion Roll) TipPose(float tip, BattleData.DriveKind k)
    {
        if (!float.IsFinite(tip) || tip == 0) return (Vector3.Zero, Quaternion.Identity);
        var s = MathF.Sign(tip); var a = MathF.Min(MathF.Abs(tip), MathF.PI); var pivot = MathF.Max(k.Track, k.Wide) * 0.5f; var high = k.OnSide > 0 ? k.OnSide : k.Wide;
        var p1 = new Vector3(0, 0, s * pivot); var r1 = Quaternion.CreateFromAxisAngle(Vector3.UnitX, s * MathF.Min(a, MathF.PI / 2));
        var off1 = p1 - Vector3.Transform(p1, r1); if (a <= MathF.PI / 2) return (off1, r1);
        var edge = new Vector3(0, high, s * k.Wide * 0.5f); var e1 = p1 + Vector3.Transform(edge - p1, r1); var r2 = Quaternion.CreateFromAxisAngle(Vector3.UnitX, s * (a - MathF.PI / 2));
        var roll = Quaternion.Normalize(r2 * r1); var off = e1 + Vector3.Transform(off1 - e1, r2); return (off, roll); // p -> r2 (r1 p + off1 - e1) + e1
    }
}
