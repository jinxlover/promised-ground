using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Crowd;

// v0.3.10 (v0310-rocket-bug): which of an act's clips a body plays.
// (v0310-bugs-seen, issue 112): the darts standing on a Rocket bug's four stems. BodyView.Rockets: its low three bits the darts it has (stem 0 up to that many), the rest how far the next one has grown
// (0 none is growing, else 1 to 31). An empty stem stays as it is: the candles standing are the darts ready. The stems turn by its clips; a dart rides the stem's second joint.
public sealed partial class CrowdPart
{
    /// <summary>One of n clips by the body's number, as ever; but a Rocket bug fires the stem the rules say, and dies its last death (its bladders boil over, dug in) only when it died with its stems up.</summary>
    private static int Way(CrowdKind kind, in Slot s, Act act, int n)
    {
        if (kind.Stems && n > 1 && act == Act.Fire) return Math.Min((int)s.Stem, n - 1); if (kind.Stems && n > 1 && act == Act.Dead) { if (s.Stem != 0) return n - 1; n--; }
        return (int)(Hash(s.Born, 4) * n) % n;
    }

    private int _heldDart = -1, _heldBud = -1;
    /// <summary>By stem, the Rocket bug's far left first: the joint a dart stands on (-1: no such model) and the foot of a full one, in the bind pose.</summary>
    private readonly int[] _jStem = [-1, -1, -1, -1]; private readonly Vector3[] _stemAt = new Vector3[4];

    /// <summary>The stems, once the kinds are known (from the constructor): the "dart_1" to "dart_4" points of bug_snuffer.body.json.</summary>
    private void StemJoints()
    {
        if (Array.Find(_kinds, k => k.Stems) is not { } kind) return; for (var n = 0; n < 4; n++)
        {
            var socket = $"dart_{n + 1}"; if (!kind.Source.Sockets.TryGetValue(socket, out var name)) continue; var j = Array.IndexOf(kind.Source.Model.Skeleton?.Names ?? [], name); if (j < 0 || j >= kind.Bind.Length) continue;
            _jStem[n] = j; _stemAt[n] = kind.Source.Points.TryGetValue(socket, out var p) ? Vector3.Transform(p, kind.Bind[j]) : kind.JointAt[j];
        }
    }

    /// <summary>The darts it has, and the one growing: first a bud that swells in the cup, then the dart itself sliding up out of the hollow stem (docs/reports/v0310-art-bug.md, "Growing a dart").</summary>
    private void Darts(in Slot s, CrowdKind kind, in CrowdPass.Body on)
    {
        if (_heldDart < 0) return; var has = Math.Min(4, s.Rods & 7); for (var n = 0; n < has; n++) if (_jStem[n] >= 0) Prop(_heldDart, kind, _jStem[n], _stemAt[n], Quaternion.Identity, in on, in s);
        var grown = (s.Rods >> 3) / 31f; if (grown <= 0 || has >= 4 || _jStem[has] < 0) return; const float bud = 0.4f;
        if (grown < bud) { if (_heldBud >= 0) Prop(_heldBud, kind, _jStem[has], _stemAt[has], Quaternion.Identity, in on, in s, scale: 0.25f + 0.75f * grown / bud); return; }
        var t = (grown - bud) / (1 - bud); Prop(_heldDart, kind, _jStem[has], _stemAt[has] - new Vector3(0.86f * (1 - t), 0, 0), Quaternion.Identity, in on, in s, scale: 0.82f + 0.18f * t); // in the bind pose the stems lie along X
    }
}
