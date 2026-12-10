using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Crowd;

// v0.3.2 (v032-field). What the field track draws on bodies: a Biter fetching one of our land mines carries the mine itself in its jaws (held_mine.glb on its head joint at its "jaw"
// point), not a heap, so the player reads "they took our mine" (G10); a man firing a flare holds the signal tube in his right hand while he does (held_flare.glb, Act.Flare, G16).
// Both are props in the crowd's own load list (Prop): nothing is made per body.
public sealed partial class CrowdPart
{
    private readonly int _heldMine = -1, _heldFlare = -1;
    /// <summary>By kind: the right hand (men), the jaw's joint and its point in the bind pose (bugs with a "jaw" socket), or -1.</summary>
    private int[] _jHandR = [], _jJaw = []; private Vector3[] _jawAt = [];
    private static readonly Quaternion MineAcross = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2); // the disc stood on its rim between the jaws

    /// <summary>The joints the field's props hang on, once the kinds are known (from the constructor).</summary>
    private void FieldJoints()
    {
        _jHandR = JointOf(_kinds, "RightHand"); _jJaw = new int[_kinds.Length]; _jawAt = new Vector3[_kinds.Length];
        for (var k = 0; k < _kinds.Length; k++)
        {
            var kind = _kinds[k]; _jJaw[k] = -1; if (kind.Human || !kind.Source.Sockets.TryGetValue("jaw", out var name)) continue; var j = Array.IndexOf(kind.Source.Model.Skeleton?.Names ?? [], name); if (j < 0 || j >= kind.Bind.Length) continue;
            _jJaw[k] = j; _jawAt[k] = kind.Source.Points.TryGetValue("jaw", out var p) ? Vector3.Transform(p, kind.Bind[j]) : kind.JointAt[j];
        }
    }

    /// <summary>A Biter carrying one of our mines home: the mine in its jaws instead of a heap. True: drawn (no heap).</summary>
    private bool MineInJaws(in Slot s, CrowdKind kind, in CrowdPass.Body on)
    {
        if (s.Job != (byte)BodyJob.Salvaging || _heldMine < 0 || (uint)s.Kind >= (uint)_jJaw.Length || _jJaw[s.Kind] < 0) return false;
        Prop(_heldMine, kind, _jJaw[s.Kind], _jawAt[s.Kind], MineAcross, in on, s); return true;
    }

    /// <summary>A man firing a flare: the signal tube in his right hand, along his fingers (held_flare.glb along +Y), until it has gone.</summary>
    private void FlareInHand(in Slot s, CrowdKind kind, in CrowdPass.Body on)
    {
        if (s.Act != Act.Flare || _heldFlare < 0 || (uint)s.Kind >= (uint)_jHandR.Length || _jHandR[s.Kind] < 0) return; var j = _jHandR[s.Kind]; var bind = kind.Bind[j];
        Prop(_heldFlare, kind, j, Vector3.Transform(new Vector3(0, 0.08f, 0), bind), Quaternion.CreateFromRotationMatrix(bind), in on, s);
    }
}
