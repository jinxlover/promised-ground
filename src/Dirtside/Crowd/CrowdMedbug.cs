using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>
/// v0.3.1 (v031-medbug, E:/Dirtside-data/v031-prep/06-medic-bug-and-press.md A.4, A.5): how the picture shows the Medbug (the bugs' Chrism) at its work. The rules decide everything;
/// this only draws it.
/// - On a back (BodyView.Carrier = its patient, Act Board, Ride or Fire) it sits at the patient's back point (bodies.json "backs", the point the rules keep it at), on the middle
///   plate's joint so it rides every move of the back, lying along it with its head forward (no turn of its own: the spout reaches the wounds).
/// - Climbing on (Board) it is drawn from where it started, kept in the patient's frame, to the back point over the rules' climb time: a real climb, never a slide over the ground.
/// - Its crop glows with what is in its sac (BodyView.Charge) and bright while it spits (CrowdPart's glow byte, crowd.frag's crop light).
/// - Salve on a patient: the time of the last gob (HappeningKind.Salve) goes to crowd.frag in the Age bits 18-25 as its age in half seconds (+1; 0 none), so the coat shines,
///   goes out over look.salveFade and dries off. Only bugs carry it (a kind with tracks keeps those bits for its tracks).
/// - A part growing back: its bit and how far it has grown go to crowd_common.glsl in the glow word's bits 16-27 (living bodies only), which scales it in from its root.
/// Nothing is allocated per body or per frame.
/// </summary>
public sealed partial class CrowdPart
{
    /// <summary>A part growing back (crowd_common.glsl crowdGrow): bits 16-19 the part + 1, 20-27 how far grown. Living bodies only; the dead use those bits for how they sink.</summary>
    private static uint GrowBits(in Slot s) => s.Act == Act.Dead || s.GrowPart is 0 or > 16 ? 0 : (uint)(s.GrowPart & 15) << 16 | (uint)(Math.Clamp(s.Grown, 0, 1) * 255) << 20;

    /// <summary>The salve's age on a body in half seconds, + 1 (0: none, or older than two minutes), in the Age word's bits 18-25 (crowd.frag reads it as burnLook bits 10-17).</summary>
    private uint SalveBits(in Slot s)
    {
        if (double.IsNegativeInfinity(s.SalveAt) || s.Act == Act.Dead) return 0; var age = MathF.Max(0, (float)(_tickTime - s.SalveAt)); if (age >= 127) return 0;
        return (1 + (uint)Math.Min(254, age * 2)) << 18;
    }

    /// <summary>A Medbug on its patient's back: at the back point on the middle plate's joint, along the back; while it climbs on, from where it started to there.</summary>
    private (Vector3, Quaternion) Clinging(ref Slot s, ref Slot on, CrowdKind kind, Quaternion own)
    {
        var bit = Array.IndexOf(kind.PartNames, "plate_3"); var joint = bit >= 0 && bit < kind.PartJoint.Length && kind.PartJoint[bit] >= 0 ? kind.PartJoint[bit] : Math.Max(0, kind.LoadJoint);
        var point = BackPoint(on.Kind);
        var seat = on.WasAt + Vector3.Transform(kind.At(on.WasPose.X, joint, point) * on.Size, on.WasTurn); var along = Quaternion.Normalize(on.WasTurn * kind.TurnOf(on.WasPose.X, joint));
        if (s.Act != Act.Board) { s.Mounted = false; return (seat, along); }
        if (!s.Mounted) { s.Mounted = true; var (here, _) = Where(ref s); s.MountFrom = Vector3.Transform(here - on.WasAt, Quaternion.Inverse(on.WasTurn)) / MathF.Max(0.1f, on.Size); }
        var t = Math.Clamp(s.ActTime / ClimbTime(), 0, 1); var e = t * t * (3 - 2 * t); // over the rules' climb time, so it is on the back point as the rules seat it
        var from = on.WasAt + Vector3.Transform(s.MountFrom * on.Size, on.WasTurn); var up = MathF.Sin(MathF.PI * e) * 0.12f; // over the rim, not through it
        return (Vector3.Lerp(from, seat, e) + Vector3.UnitY * up, Quaternion.Slerp(own, along, e));
    }

    /// <summary>Seconds a climb on takes: the rules' tactics.chrism.climbTime as they go by now (settings can change it), else this game's data (a guest online).</summary>
    private float ClimbTime() => MathF.Max(0.05f, (_c.Sim as Dirtside.Sim.Battle.IChanging)?.Data.Chrism.ClimbTime ?? OwnClimb.Value);
    private static readonly Lazy<float> OwnClimb = new(() => Dirtside.Sim.Battle.BattleData.Load().Chrism.ClimbTime);

    /// <summary>Where a Medbug clings on a crowd kind, in its body frame: its back point (bodies.json "backs"), else its first seat.</summary>
    private Vector3 BackPoint(ushort k) { var info = KindOfSlot(k); return info >= 0 && info < _backAt.Length && _backAt[info].Y > 0 ? _backAt[info] : SeatAt(k, 0, out _); }

    /// <summary>Per crowd kind: the rider seat nearest its back point, where a clinging Medbug sits (-1: not a bug; -2: not worked out yet). Made once per kind, on the tick's thread.</summary>
    private int[] _backSeat = [];
    private int BackSeat(ushort k)
    {
        if (_backSeat.Length != _kinds.Length) { var made = new int[_kinds.Length]; Array.Fill(made, -2); _backSeat = made; } if (k >= _backSeat.Length) return -1; var seat = _backSeat[k]; if (seat != -2) return seat;
        var info = KindOfSlot(k); if (info < 0 || _infos[info].Side != Side.Bugs || _infos[info].IsPlace) return _backSeat[k] = -1;
        var point = BackPoint(k); var best = 0; var bd = float.MaxValue; for (var n = 0; n < 64; n++) { var d = Vector3.DistanceSquared(SeatAt(k, n, out _), point); if (d < bd) { bd = d; best = n; } }
        return _backSeat[k] = best;
    }
    /// <summary>The seats kept from riders on a bug's back (Seat): the Medbug's and the one beside it (seats stand in pairs across the back), so nobody is drawn on top of it. 0 with no Medbugs in the war.</summary>
    private ulong BackSeats(ushort k) => _medbug < 0 ? 0 : BackSeat(k) is >= 0 and var n ? 1ul << n | 1ul << (n ^ 1) : 0;

    /// <summary>The rules' kind a crowd kind is drawn for (the first one; -1 none).</summary>
    private int KindOfSlot(ushort crowdKind) { for (var i = 0; i < _kindOf.Length; i++) if (_kindOf[i] == crowdKind) return i; return -1; }
}
