using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>
/// Build 4, item 1 (the Ox, the battle tank; the ox track owns this file). A kind with <see cref="CrowdKind.Pieces"/> (the Ox's hull) is drawn with its turret riding it at
/// <see cref="CrowdKind.TurretAt"/>, turned to the body's turret (<see cref="BodyView.AimYaw"/>, the world's bearing), and its gun on the turret at <see cref="CrowdKind.GunAt"/>, pitched by
/// <see cref="BodyView.AimPitch"/> about its trunnion (up is up). The rules decide both (BattleSim.War.Tank.cs); this only draws them. The pieces follow the hull's own size, tilt and roll,
/// so they never slip off it, and they are drawn like carried things (one more body each), so they need no slot, no seat and no body of their own in the rules.
/// </summary>
public sealed partial class CrowdPart
{
    /// <summary>By crowd kind: the first of its pieces in the kinds list (turret, then gun), or -1.</summary>
    private readonly int[] _pieceOf;

    /// <summary>Puts every piece of every kind made so far at the end of the list (baked once); by kind, where its pieces begin.</summary>
    private static int[] AddPieces(List<CrowdKind> kinds)
    {
        var n = kinds.Count; var of = new int[n]; Array.Fill(of, -1);
        for (var k = 0; k < n; k++) { if (kinds[k].Pieces.Length < 2) continue; of[k] = kinds.Count; kinds.AddRange(kinds[k].Pieces[..2]); }
        Array.Resize(ref of, kinds.Count); for (var k = n; k < of.Length; k++) of[k] = -1; return of;
    }

    /// <summary>After the rules' tick: the turret off the hull as the picture turns it (so it keeps the world's bearing while the hull wheels), and the gun's pitch.</summary>
    private static void Aim(ref Slot s, in BodyView b, bool fresh)
    {
        var rel = MathF.IEEERemainder(b.AimYaw - s.Yaw1, MathF.Tau); var pitch = float.IsFinite(b.AimPitch) ? Math.Clamp(b.AimPitch, -1.2f, 1.2f) : 0;
        if (fresh) { s.Rel0 = s.Rel1 = s.WasRel = rel; s.Pitch0 = s.Pitch1 = s.WasPitch = pitch; s.Feed0 = s.Feed1 = s.Feed; return; }
        s.Rel0 = s.Rel1; s.Rel1 = s.Rel0 + MathF.IEEERemainder(rel - s.Rel0, MathF.Tau); s.Pitch0 = s.Pitch1; s.Pitch1 = pitch;
        s.Feed0 = s.Feed1; s.Feed1 = s.Feed; if (s.Feed0 > 4096) { s.Feed -= 4096; s.Feed0 -= 4096; s.Feed1 -= 4096; } // the belt: whole rounds look the same
        if (MathF.Abs(s.Rel0) > 8 * MathF.PI) { var whole = MathF.Round(s.Rel0 / MathF.Tau) * MathF.Tau; s.Rel0 -= whole; s.Rel1 -= whole; s.WasRel -= whole; } // kept near zero while it spins
    }

    /// <summary>A round left the gun of body <paramref name="id"/>: if it rides a kind with a belt (the Ox's rail gunner), that belt feeds one round.</summary>
    private void Fed(int id)
    {
        var i = Find(id); if (i < 0) return; var c = _slots[i].Carrier; if (c < 0 || c >= _used) return; ref var on = ref _slots[c]; if (on.Kind == ushort.MaxValue || _pieceOf[on.Kind] < 0 || _kinds[on.Kind].Belt.W <= 0) return;
        on.Feed += 1;
    }

    /// <summary>The turret, the gun and the belt of a hull about to be placed (<paramref name="on"/>), now and as last drawn. The belt's feed (0..1 of a round) goes to crowd.vert in the
    /// top half of the glow bits, which only the dead use (they are never fed).</summary>
    private void Pieces(ref Slot s, ref CrowdPass.Body on)
    {
        if (_kinds[s.Kind].Belt.W > 0 && (on.Glow & 0xff00u) == 0) { var f = s.Feed0 + (s.Feed1 - s.Feed0) * _blend; on.Glow = on.Glow & 0xffu | (uint)((f - MathF.Floor(f)) * 65535) << 16; }
        var hull = _kinds[s.Kind]; var first = _pieceOf[s.Kind]; if (first < 0 || hull.Pieces.Length < 2) return; var b = _blend; var rel = s.Rel0 + (s.Rel1 - s.Rel0) * b; var pitch = s.Pitch0 + (s.Pitch1 - s.Pitch0) * b; var size = on.Place.W;
        if (!s.Drawn || _still) { s.WasRel = rel; s.WasPitch = pitch; }
        var (turretAt, turretTurn, gunAt, gunTurn) = Lay(hull, new Vector3(on.Place.X, on.Place.Y, on.Place.Z), on.Turn, rel, pitch, size);
        var (oldTurretAt, oldTurretTurn, oldGunAt, oldGunTurn) = Lay(hull, new Vector3(on.OldPlace.X, on.OldPlace.Y, on.OldPlace.Z), on.OldTurn, s.WasRel, s.WasPitch, size);
        Piece(first, turretAt, turretTurn, oldTurretAt, oldTurretTurn, size, in on, s.Own); Piece(first + 1, gunAt, gunTurn, oldGunAt, oldGunTurn, size, in on, s.Own); // the pieces have no belt: plain glow
        s.WasRel = rel; s.WasPitch = pitch;
    }

    /// <summary>Where the turret and gun are for a hull at <paramref name="at"/> turned <paramref name="turn"/>: the turret turned <paramref name="rel"/> about the hull's up, the gun
    /// pitched about its own Z (models face +X, so a positive pitch lifts the muzzle).</summary>
    public static (Vector3 TurretAt, Quaternion TurretTurn, Vector3 GunAt, Quaternion GunTurn) Lay(CrowdKind hull, Vector3 at, Quaternion turn, float rel, float pitch, float size)
    {
        var turretTurn = Quaternion.Normalize(turn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, rel)); var turretAt = at + Vector3.Transform(hull.TurretAt * size, turn);
        var gunTurn = Quaternion.Normalize(turretTurn * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, pitch)); var gunAt = turretAt + Vector3.Transform(hull.GunAt * size, turretTurn);
        return (turretAt, turretTurn, gunAt, gunTurn);
    }

    private void Piece(int kind, Vector3 at, Quaternion turn, Vector3 oldAt, Quaternion oldTurn, float size, in CrowdPass.Body on, float own)
    {
        var l = Interlocked.Increment(ref _loadCount) - 1; if (l >= _loads.Length) return;
        if (Quaternion.Dot(oldTurn, turn) < 0) oldTurn = -oldTurn;
        _loads[l] = new CrowdPass.Body
        {
            Place = new Vector4(at, size), Turn = turn, OldPlace = new Vector4(oldAt, own), OldTurn = oldTurn, Pose = new Vector4(0, 0, 0, on.Pose.W), OldPose = new Vector4(0, 0, 0, on.OldPose.W),
            Look = (uint)_kinds[kind].FirstLook | (on.Look & 0xffff0000u), Glow = (on.Glow & 0xff00u) == 0 ? on.Glow & 0xffu : on.Glow, Age = on.Age, // alive: no belt bits on the pieces; dead: they sink with the hull
        };
        _loadKind[l] = kind;
    }
}
