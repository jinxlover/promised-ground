using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Crowd;

/// <summary>
/// Build 4, item 1 (the Ox, the battle tank); Build 5, item 35 (the Plough; the plough track owns this file now). A kind with <see cref="CrowdKind.Pieces"/> is drawn with its pieces
/// riding it on a chain (<see cref="CrowdKind.Links"/>): each piece hangs on the hull or an earlier piece at its pivot and turns about up (a turret, a deck) or pitches about its Z (a gun,
/// a boom). The Ox's two are its turret, turned to the body's turret (<see cref="BodyView.AimYaw"/>, the world's bearing), and its gun, pitched by <see cref="BodyView.AimPitch"/>.
/// The Plough's are its deck, slewed to <see cref="BodyView.AimYaw"/>, and its boom, stick, scoop and blade, posed from the scoop's cycle (<see cref="BodyView.AimPitch"/>: the phase
/// and the reach, BattleSim.PloughArm; NaN: stowed, the arm folds away over <see cref="StowSeconds"/>) through <see cref="ArmLook.Angles"/>. The rules decide both; this only draws them.
/// The pieces follow the hull's own size, tilt and roll, so they never slip off it, and they are drawn like carried things (one more body each), so they need no slot, no seat and
/// no body of their own in the rules. Nothing is allocated per body: the angles and places live on the stack.
/// </summary>
public sealed partial class CrowdPart
{
    /// <summary>The most pieces one kind carries (the Plough: deck, boom, stick, scoop, blade and one spare; v0.1.2, plan B12 2.8: room for a hull's chain beside its wheels, which
    /// CrowdRiding.cs draws as pieces of their own).</summary>
    public const int MostPieces = 10;
    /// <summary>Seconds the Plough's arm takes to fold away when it stops digging (or to come out again).</summary>
    public const float StowSeconds = 1.5f;

    /// <summary>By crowd kind: the first of its pieces in the kinds list, or -1.</summary>
    private readonly int[] _pieceOf;

    /// <summary>Puts every piece of every kind made so far at the end of the list (baked once); by kind, where its pieces begin.</summary>
    private static int[] AddPieces(List<CrowdKind> kinds)
    {
        var n = kinds.Count; var of = new int[n]; Array.Fill(of, -1);
        for (var k = 0; k < n; k++) { var m = Math.Min(kinds[k].Pieces.Length, Math.Min(kinds[k].Links.Length, MostPieces)); if (m < 1) continue; of[k] = kinds.Count; kinds.AddRange(kinds[k].Pieces[..m]); }
        Array.Resize(ref of, kinds.Count); for (var k = n; k < of.Length; k++) of[k] = -1; return of;
    }

    /// <summary>After the rules' tick: the turret (or deck) off the hull as the picture turns it (so it keeps the world's bearing while the hull wheels), and the gun's pitch. A digger:
    /// the arm's reading kept as the rules gave it (the last one while it stows), and how far it is stowed (in Feed, which only a belt uses otherwise).</summary>
    private void Aim(ref Slot s, in BodyView b, bool fresh)
    {
        var rel = MathF.IEEERemainder(b.AimYaw - s.Yaw1, MathF.Tau);
        if (_kinds[s.Kind].Arm is not null)
        {
            var working = float.IsFinite(b.AimPitch);
            if (fresh) { s.Rel0 = s.Rel1 = s.WasRel = rel; s.Pitch0 = s.Pitch1 = s.WasPitch = working ? b.AimPitch : Resting; s.Feed = s.Feed0 = s.Feed1 = working ? 0 : 1; return; }
            s.Rel0 = s.Rel1; s.Rel1 = s.Rel0 + MathF.IEEERemainder(rel - s.Rel0, MathF.Tau); s.Pitch0 = s.Pitch1; if (working) s.Pitch1 = b.AimPitch;
            s.Feed0 = s.Feed1; s.Feed = s.Feed1 = Math.Clamp(s.Feed1 + (working ? -Dt : Dt) / StowSeconds, 0, 1);
            if (MathF.Abs(s.Rel0) > 8 * MathF.PI) { var whole = MathF.Round(s.Rel0 / MathF.Tau) * MathF.Tau; s.Rel0 -= whole; s.Rel1 -= whole; s.WasRel -= whole; }
            return;
        }
        var pitch = float.IsFinite(b.AimPitch) ? Math.Clamp(b.AimPitch, -1.2f, 1.5f) : 0; // v0.3.4 (v034-thatch): the Thatch lays up to 85 degrees (the rules hold every gun to its own limits)
        if (fresh) { s.Rel0 = s.Rel1 = s.WasRel = rel; s.Pitch0 = s.Pitch1 = s.WasPitch = pitch; s.Feed0 = s.Feed1 = s.Feed; return; }
        s.Rel0 = s.Rel1; s.Rel1 = s.Rel0 + MathF.IEEERemainder(rel - s.Rel0, MathF.Tau); s.Pitch0 = s.Pitch1; s.Pitch1 = pitch;
        s.Feed0 = s.Feed1; s.Feed1 = s.Feed; if (s.Feed0 > 4096) { s.Feed -= 4096; s.Feed0 -= 4096; s.Feed1 -= 4096; } // the belt: whole rounds look the same
        if (MathF.Abs(s.Rel0) > 8 * MathF.PI) { var whole = MathF.Round(s.Rel0 / MathF.Tau) * MathF.Tau; s.Rel0 -= whole; s.Rel1 -= whole; s.WasRel -= whole; } // kept near zero while it spins
    }

    /// <summary>The arm's reading of a Plough that has not dug yet: the start of a scoop 6 m out (it is stowed anyway).</summary>
    private static readonly float Resting = BattleSim.PloughArm(0, 6, false);

    /// <summary>A Plough's arm reading (BattleSim.PloughArm) taken apart: the phase, the reach to the cut (m) and whether the bite is on the surface.</summary>
    public static (float Phase, float Reach, bool Surface) ArmReading(float v)
    {
        if (!float.IsFinite(v) || v < 0) return (0, 6, false); var n = (int)MathF.Floor(v); return (v - n, (n & 63) / 4f, n >= 64);
    }

    /// <summary>Two arm readings mixed by <paramref name="t"/>: the phase goes on across the end of a scoop (from 0.95 to 0.05 it passes 1, not 0.5); the reach is eased.</summary>
    public static float ArmBlend(float from, float to, float t)
    {
        var (p0, r0, s0) = ArmReading(from); var (p1, r1, s1) = ArmReading(to); if (p1 < p0 - 0.5f) p1 += 1; else if (p1 > p0 + 0.5f) p1 -= 1;
        var p = p0 + (p1 - p0) * t; p -= MathF.Floor(p); return BattleSim.PloughArm(p, s0 == s1 ? r0 + (r1 - r0) * t : r1, s1);
    }

    /// <summary>How the arm of a body of this sim kind moves (the Plough), or null: for the effects, which drop crumbs from its scoop.</summary>
    public ArmLook? ArmOf(int simKind) => (uint)simKind < (uint)_kindOf.Length && _kindOf[simKind] >= 0 ? _kinds[_kindOf[simKind]].Arm : null;

    /// <summary>A round left the gun of body <paramref name="id"/>: if it rides a kind with a belt (the Ox's rail gunner), that belt feeds one round.</summary>
    private void Fed(int id)
    {
        var i = Find(id); if (i < 0) return; var c = _slots[i].Carrier; if (c < 0 || c >= _used) return; ref var on = ref _slots[c]; if (on.Kind == ushort.MaxValue || _pieceOf[on.Kind] < 0 || _kinds[on.Kind].Belt.W <= 0) return;
        on.Feed += 1;
    }

    /// <summary>The pieces and the belt of a hull about to be placed (<paramref name="on"/>), now and as last drawn. The belt's feed (0..1 of a round) goes to crowd.vert in the
    /// top half of the glow bits, which only the dead use (they are never fed).</summary>
    private void Pieces(ref Slot s, ref CrowdPass.Body on)
    {
        if (_kinds[s.Kind].Belt.W > 0 && (on.Glow & 0xff00u) == 0) { var f = s.Feed0 + (s.Feed1 - s.Feed0) * _blend; on.Glow = on.Glow & 0xffu | (uint)((f - MathF.Floor(f)) * 65535) << 16; }
        var hull = _kinds[s.Kind]; var first = _pieceOf[s.Kind]; var links = hull.Links; var n = Math.Min(Math.Min(links.Length, hull.Pieces.Length), MostPieces); if (first < 0 || n < 1) return;
        var b = _blend; var rel = s.Rel0 + (s.Rel1 - s.Rel0) * b; var size = on.Place.W; var arm = hull.Arm;
        var pitch = arm is null ? s.Pitch0 + (s.Pitch1 - s.Pitch0) * b : ArmBlend(s.Pitch0, s.Pitch1, b); var stow = arm is null ? 0 : s.Feed0 + (s.Feed1 - s.Feed0) * b;
        if (!s.Drawn || _still) { s.WasRel = rel; s.WasPitch = pitch; }
        Span<float> ang = stackalloc float[MostPieces], old = stackalloc float[MostPieces]; Angles(hull, rel, pitch, stow, ang); Angles(hull, s.WasRel, s.WasPitch, stow, old);
        Span<Vector3> at = stackalloc Vector3[MostPieces], oldAt = stackalloc Vector3[MostPieces]; Span<Quaternion> turn = stackalloc Quaternion[MostPieces], oldTurn = stackalloc Quaternion[MostPieces];
        // v0.1.2 (vehiclelook): a gun is laid from the ground's plane under the hull, not the bouncing hull, so it stays at the rules' aim (a digger's arm rides its hull).
        var steady = arm is null ? Steady(in s, on.Turn) : on.Turn; var oldSteady = s.Drawn && !_still && s.SteadyWas.LengthSquared() > 0.5f ? s.SteadyWas : steady; if (Quaternion.Dot(oldSteady, steady) < 0) oldSteady = -oldSteady;
        Pose(links.AsSpan(0, n), new Vector3(on.Place.X, on.Place.Y, on.Place.Z), on.Turn, steady, ang, size, at, turn); Pose(links.AsSpan(0, n), new Vector3(on.OldPlace.X, on.OldPlace.Y, on.OldPlace.Z), on.OldTurn, oldSteady, old, size, oldAt, oldTurn);
        s.SteadyWas = steady;
        for (var k = 0; k < n; k++) Piece(first + k, at[k], turn[k], oldAt[k], oldTurn[k], size, in on, s.Own); // the pieces have no belt: plain glow
        s.WasRel = rel; s.WasPitch = pitch;
    }

    /// <summary>Each link's angle: a digger's from its arm (the deck slewed by <paramref name="rel"/>); anything else, the first link turned by rel and the second pitched.</summary>
    public static void Angles(CrowdKind hull, float rel, float pitch, float stow, Span<float> ang)
    {
        ang.Clear(); if (hull.Arm is { } arm) { var (phase, reach, surface) = ArmReading(pitch); arm.Angles(phase, reach, surface, stow, ang); ang[arm.Slew] = rel; return; }
        ang[0] = rel; if (ang.Length > 1) ang[1] = pitch;
    }

    /// <summary>Where each piece of a chain is for a hull at <paramref name="at"/> turned <paramref name="turn"/>, with each link at its angle (about up, or about its own Z: models face
    /// +X, so a positive pitch lifts its +X end). A piece hangs at its pivot in its parent's frame, scaled with the hull. Allocates nothing.</summary>
    public static void Pose(ReadOnlySpan<CrowdKind.Link> links, Vector3 at, Quaternion turn, ReadOnlySpan<float> ang, float size, Span<Vector3> places, Span<Quaternion> turns) => Pose(links, at, turn, turn, ang, size, places, turns);

    /// <summary>The same, with the first links (those on the hull) turned from <paramref name="steady"/> while they stand where the hull puts them (v0.1.2, vehiclelook: a gun laid
    /// from the ground's plane rides the sprung hull without bouncing).</summary>
    public static void Pose(ReadOnlySpan<CrowdKind.Link> links, Vector3 at, Quaternion turn, Quaternion steady, ReadOnlySpan<float> ang, float size, Span<Vector3> places, Span<Quaternion> turns)
    {
        for (var k = 0; k < links.Length; k++)
        {
            var l = links[k]; var (from, by, laid) = l.Parent < 0 ? (at, turn, steady) : (places[l.Parent], turns[l.Parent], turns[l.Parent]);
            places[k] = from + Vector3.Transform(l.At * size, by); turns[k] = Quaternion.Normalize(laid * Quaternion.CreateFromAxisAngle(l.Yaw ? Vector3.UnitY : Vector3.UnitZ, ang[k]));
        }
    }

    /// <summary>Where the turret and gun are for a hull at <paramref name="at"/> turned <paramref name="turn"/>: the turret turned <paramref name="rel"/> about the hull's up, the gun
    /// pitched about its own Z (models face +X, so a positive pitch lifts the muzzle). The first two links of the one chain (<see cref="Pose"/>).</summary>
    public static (Vector3 TurretAt, Quaternion TurretTurn, Vector3 GunAt, Quaternion GunTurn) Lay(CrowdKind hull, Vector3 at, Quaternion turn, float rel, float pitch, float size) => Lay(hull, at, turn, turn, rel, pitch, size);

    /// <summary>The same with the turret laid from <paramref name="steady"/> (v0.1.2: the ground's plane under a riding hull).</summary>
    public static (Vector3 TurretAt, Quaternion TurretTurn, Vector3 GunAt, Quaternion GunTurn) Lay(CrowdKind hull, Vector3 at, Quaternion turn, Quaternion steady, float rel, float pitch, float size)
    {
        Span<float> ang = [rel, pitch]; Span<Vector3> places = stackalloc Vector3[2]; Span<Quaternion> turns = stackalloc Quaternion[2];
        ReadOnlySpan<CrowdKind.Link> two = [new(-1, hull.TurretAt, true), new(0, hull.GunAt, false)]; Pose(two, at, turn, steady, ang, size, places, turns); return (places[0], turns[0], places[1], turns[1]);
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
