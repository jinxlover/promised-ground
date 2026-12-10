using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>
/// v0.1.2, kills W3 (B7 2.6): what the crowd draws of a kill move. Looks only: the rules decide who is taken, when he dies, what tears and where he flies (BattleSim.Kills.cs).
/// - A bug in a move (BodyView.Move) plays its own kill clip (assets/anim/&lt;kind&gt;_kill_&lt;move&gt;.wlanim) from the move's start.
/// - A man a bug holds (BodyView.Killer) is drawn at the bug's drawn place and turn, at the move's hold (kills.json ahead, lift, aside; scaled by the bug's size, never his limbs),
///   facing it, and plays killed_&lt;move&gt; (made by tools/killbake on the humans' skeleton, its root relative to that hold). Let go, he plays the thrown fall the rules' flight picks,
///   else he holds the clip's last frame. Without his clip (until the humans track bakes it) he plays his own Wounded and death clips there.
/// - A knocked man plays knocked_&lt;way&gt;; a man torn in two loses his legs with the lower half (the gore throws it); a man killed by fire or a Flame bug's move is charred.
/// Arrays made once at load; nothing allocated per body.
/// </summary>
public sealed partial class CrowdPart
{
    /// <summary>By crowd kind: its clip for each move (kills.json order) and each knock way, -1 none; the bits of its two legs (a man torn in two).</summary>
    private int[][] _killClip = [], _knockClip = []; private int[] _legBits = [];

    /// <summary>The crowd kinds of the two marks a move leaves on a man (tools/blender/kills/build_marks.py), -1 when the file is broken (said at load; the publish check wants it).</summary>
    private readonly int _resin = -1, _paste = -1;

    private static int MarkKind(List<CrowdKind> kinds, string file, Action<string> say)
    {
        try { var k = CrowdKind.Load(new KindInfo(file, Side.Nobody, false, 0.4f, 0.4f, ["plain"], []), say); kinds.Add(k); return kinds.Count - 1; }
        catch (Exception e) when (e is Assets.AssetException or IOException or InvalidOperationException) { say($"BROKEN FILE {file}: {e.Message}"); return -1; }
    }

    /// <summary>What a move leaves on him, from its mark's beat (a fifth of a second in) and for as long as he lies there: resin round his boots on the ground, paste over his chest.</summary>
    private void Marks(in Slot s, CrowdKind kind, in CrowdPass.Body on)
    {
        var moves = KillClips.Moves; if (s.MoveWas > moves.Length || s.MoveT < 0.2f && s.Act != Act.Dead) return; var mark = moves[s.MoveWas - 1].Mark;
        if (mark == "resin" && _resin >= 0) Loose(_resin, new Vector3(0.05f, 0.01f, 0), in on, in s);
        else if (mark == "paste" && _paste >= 0 && _jBack[s.Kind] >= 0) Prop(_paste, kind, _jBack[s.Kind], new Vector3(0.14f, 1.35f, 0), Quaternion.Identity, in on, in s);
    }

    private void KillTables()
    {
        var moves = KillClips.Moves; _killClip = new int[_kinds.Length][]; _knockClip = new int[_kinds.Length][]; _legBits = new int[_kinds.Length];
        for (var k = 0; k < _kinds.Length; k++)
        {
            var human = _kinds[k].Human; var extra = k < _heap || human ? _kinds[k].Source.Extra : null; // v0.1.5: the kinds of soldier loaded after the heap play their kill clips too
            _killClip[k] = [.. moves.Select(m => extra is not null && extra.TryGetValue((human ? "killed_" : "kill_") + m.Name, out var c) ? c : -1)];
            _knockClip[k] = [.. KillClips.Knocked.Select((n, w) => extra is not null && human && extra.TryGetValue(n, out var c) ? c : human && w < 4 && w < _thrownClip[k].Length ? _thrownClip[k][w] : human && w >= 4 && extra is not null && extra.TryGetValue(KillClips.Knocked[w is 4 ? 1 : w is 5 ? 2 : 3], out var near) ? near : -1)]; // v0.3.1: an under or a dive with no clip of its own plays the nearest knock // until the humans track's knocked clips: the baked thrown fall the same way
            var names = _kinds[k].PartNames; for (var p = 0; p < Math.Min(16, names.Length); p++) if (names[p] is "leg_l" or "leg_r") _legBits[k] |= 1 << p;
        }
    }

    /// <summary>A man torn in two (the rules' part 6, the waist): his legs are drawn gone with the lower half. At gore Off nothing is lost on the dead (the caller's Lost is 0 then).</summary>
    private ushort Halves(int k, ushort lost) => (lost & 1 << Dirtside.Sim.Battle.BattleSim.ManHalves) != 0 ? (ushort)(lost | _legBits[k]) : lost;

    /// <summary>The clip of a kill move or a knock, when the body is in one and its kind has the clip: <paramref name="play"/> becomes it and the slot's move time runs. A man let go
    /// who flies plays the thrown fall instead (Flies picked it). True: the move's clip plays (its time is MoveT, held at its end).</summary>
    private bool KillPlay(ref Slot s, in BodyView b, int k, bool dead, ref CrowdKind.Play play)
    {
        var mv = b.Move; if (mv != s.MoveWas) { s.MoveWas = mv; s.MoveT = 0; } else if (mv != 0) s.MoveT += Dt;
        if (mv == 0 || (uint)k >= (uint)_killClip.Length) return false; var moves = KillClips.Moves; var clip = -1;
        if (mv <= moves.Length)
        {
            if (dead && moves[mv - 1].Mark == "char") s.Charred = true; // burnt: the charred look (crowd.vert, as a bolt's dead)
            if (dead && b.Killer < 0 && s.ThrownClip != 255) return false; // let go and flying: the thrown fall
            clip = _killClip[k][mv - 1];
        }
        else if (mv - KillClips.KnockBase is var way and >= 0 && way < _knockClip[k].Length && !dead) clip = _knockClip[k][way]; // v0.3.1: ways 4-6 too (under, dives)
        if (clip < 0) return false; play = new CrowdKind.Play((byte)clip, 0, true); return true;
    }

    /// <summary>Where a man a bug holds is drawn: the bug's drawn place and turn plus the move's hold, facing the bug. The bug's size scales only the hold.</summary>
    private (Vector3, Quaternion) HeldBy(ref Slot s, Vector3 at, Quaternion turn)
    {
        ref var on = ref _slots[s.Holder]; var moves = KillClips.Moves; if (on.Kind == ushort.MaxValue || on.Seen == 0 || s.MoveWas == 0 || s.MoveWas > moves.Length) return (at, turn);
        var m = moves[s.MoveWas - 1]; return HoldPlace(on.WasAt, on.WasTurn, on.Size, m.Ahead, m.Lift, m.Aside);
    }

    /// <summary>The C# twin of crowd_common.glsl crowdLost: whether a point of part <paramref name="part"/> is hidden on a body with lost bits <paramref name="lost"/>. 0..15: a part, hidden
    /// when lost; 16..31: the stump cap of part (n - 16), shown only when that part is lost; anything else (255: no part) is always shown.</summary>
    public static bool LostPoint(uint part, uint lost) =>
        (lost & CrowdPass.PieceBit) != 0 ? part < 16 ? (lost >> (int)part & 1) == 0 : part is < 32 or >= 48 || (lost >> (int)(part - 32) & 1) == 0 /* v0.3.1 (v031-ragdoll): a torn piece shows only its own parts and their turned caps */
        : part < 16 ? (lost >> (int)part & 1) != 0 : part < 32 ? (lost >> (int)(part - 16) & 1) == 0 : part < 48 /* a turned cap: only on a torn piece */;

    /// <summary>The hold as a static sum, for checks: a bug at <paramref name="at"/> turned <paramref name="turn"/> of size <paramref name="size"/> holds him <paramref name="ahead"/> in
    /// front (its +X), <paramref name="lift"/> up and <paramref name="aside"/> to its right (its +Z), turned to face it.</summary>
    public static (Vector3, Quaternion) HoldPlace(Vector3 at, Quaternion turn, float size, float ahead, float lift, float aside)
    {
        if (!float.IsFinite(at.X + at.Y + at.Z) || !float.IsFinite(size)) return (at, turn);
        return (at + Vector3.Transform(new Vector3(ahead, lift, aside) * size, turn), Quaternion.Normalize(turn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI)));
    }
}
