using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>A Rocket bug our side knows of (v0310-rocket-bug). Id: the bug's (0: nothing here). At: the tick + 1 it was last seen or heard there. Rough: only heard, by a Mast.</summary>
internal struct RocketMark { public int Id, At; public bool Rough; public float X, Z; }

// v0.3.10 (v0310-rocket-bug, issue 80, its second part): what our side knows of the Rocket bugs, for both maps and for our aircraft (BattleSim.War.CraftDodge.cs). Plan 20, sections 6.4 and 6.5.
// - Seen by our people: exactly where it is, looked at once a second.
// - Seen firing by the crew it fires at: exactly; its white trail stands where it stands.
// - Else a Mast that hears so far marks the launch roughly (snuffer.markBlur).
// A mark goes after snuffer.marked seconds, or when our people look there and it is gone, or when they see it die. Nothing here tells the player more than his side knows.
// One thread (StepWar). Nothing is made while the war runs.
public sealed partial class BattleSim
{
    private readonly RocketMark[] _rocketMarks = new RocketMark[16];

    private bool OursWatch(float x, float z) => _w!.Sight.Watched(x, z);
    private bool MarkFresh(in RocketMark m) => m.Id != 0 && (_tick + 1 - m.At) * Dt < Sn.Marked;

    /// <summary>Once a second.</summary>
    private void StepRocketMarks()
    {
        for (var n = 0; n < _snufferN; n++) { ref readonly var b = ref _b[_snuffers[n]]; if (SnufferLives(_snuffers[n]) && b.Where == 0 && !Rises(b) && OursWatch(b.X, b.Z)) MarkRocketBug(b.Id, b.X, b.Z, false); }
        for (var k = 0; k < _rocketMarks.Length; k++)
        {
            ref var m = ref _rocketMarks[k]; if (m.Id == 0) continue; if (!MarkFresh(m) || !m.Rough && m.At != (int)_tick + 1 && OursWatch(m.X, m.Z)) m = default; // too old, or they look at the place and it isn't there
        }
    }

    private void MarkRocketBug(int id, float x, float z, bool rough)
    {
        var at = -1; for (var k = 0; k < _rocketMarks.Length; k++) if (_rocketMarks[k].Id == id) { at = k; break; }
        if (at >= 0 && rough && !_rocketMarks[at].Rough && Dist(_rocketMarks[at].X, _rocketMarks[at].Z, x, z) <= Sn.MarkBlur * 2) { _rocketMarks[at].At = (int)_tick + 1; return; } // known better than it is heard
        if (at < 0) { at = 0; for (var k = 0; k < _rocketMarks.Length; k++) { if (_rocketMarks[k].Id == 0) { at = k; break; } if (_rocketMarks[k].At < _rocketMarks[at].At) at = k; } }
        _rocketMarks[at] = new RocketMark { Id = id, At = (int)_tick + 1, Rough = rough, X = x, Z = z };
    }

    /// <summary>It has let a dart go at this aircraft (its place in the list; -1 at a fire): who of ours knows now where it stands?</summary>
    private void RocketSeen(in Body b, int craft)
    {
        var y = _g.Drawn(b.X, b.Z) + Sn.Top; if (OursWatch(b.X, b.Z) || craft >= 0 && !HillBetween(b.X, y, b.Z, _craft[craft].X, _craft[craft].Y, _craft[craft].Z)) { MarkRocketBug(b.Id, b.X, b.Z, false); return; }
        var heard = false; MastSpots(b.X, b.Z, ref heard); if (!heard) return; var way = _dice.Range(0, MathF.Tau); var off = _dice.Range(0, MathF.Max(0, Sn.MarkBlur)); var edge = _g.Half - 5;
        MarkRocketBug(b.Id, Math.Clamp(b.X + MathF.Sin(way) * off, -edge, edge), Math.Clamp(b.Z + MathF.Cos(way) * off, -edge, edge), true);
    }

    /// <summary>It died: ours see it, so its mark goes. Unseen, the mark stays until it is too old.</summary>
    private void RocketDied(in Body b) { if (!OursWatch(b.X, b.Z)) return; for (var k = 0; k < _rocketMarks.Length; k++) if (_rocketMarks[k].Id == b.Id) _rocketMarks[k] = default; }

    /// <summary>The nearest known Rocket bug whose ring x, z lies in, or nearer to it than more metres (its place in the list; -1 none). For whoever picks a circle, a line or a route.</summary>
    private int RingAt(float x, float z, float more = 0) { var best = -1; var bd = Sn.Reach + more; for (var k = 0; k < _rocketMarks.Length; k++) if (MarkFresh(_rocketMarks[k]) && Dist(x, z, _rocketMarks[k].X, _rocketMarks[k].Z) is var d && d < bd) { bd = d; best = k; } return best; }

    public int CopyRocketMarks(Span<RocketMarkNow> into)
    {
        if (_w is null || BugEyes) return 0; var n = 0;
        for (var k = 0; k < _rocketMarks.Length && n < into.Length; k++) { ref readonly var m = ref _rocketMarks[k]; if (MarkFresh(m)) into[n++] = new RocketMarkNow(m.X, m.Z, Sn.Reach, (m.At - 1) * Dt, Sn.Marked, m.Rough); }
        return n;
    }
}
