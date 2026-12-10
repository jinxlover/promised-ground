using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Crowd;

// v0.3.3 (v033-bomber, H08): what the crowd draws for the Mourner (our men's Bomber bug). Picture only: the rules say where everything is.
// - The stone in its cradle: a Mourner with a load (the rules' stone: Load any, BattleSim.War.Mourner.cs) carries held_stone.glb at its "cradle" point (bug_mourner.body.json,
//   on its body joint, between the curled legs), not a heap. One prop in the crowd's own load list (Prop): nothing is made per body.
// - The body two of them carry home hangs between them where the rules put it (its own place and height, Lift: BattleSim.War.Mourner.cs Hang), never seated on the carrier's back
//   as a walking carrier's load is.
public sealed partial class CrowdPart
{
    private int _heldStone = -1, _flyer = -1;
    /// <summary>By kind: the cradle's joint and its point in the bind pose (kinds with a "cradle" socket), or -1.</summary>
    private int[] _jCradle = []; private Vector3[] _cradleAt = [];

    /// <summary>The cradle joints, once the kinds are known (from the constructor).</summary>
    private void MournerJoints()
    {
        _jCradle = new int[_kinds.Length]; _cradleAt = new Vector3[_kinds.Length]; var info = Array.FindIndex(_infos, k => k.Name == "bug_mourner"); _flyer = info >= 0 ? _kindOf[info] : -1;
        for (var k = 0; k < _kinds.Length; k++)
        {
            var kind = _kinds[k]; _jCradle[k] = -1; if (kind.Human || !kind.Source.Sockets.TryGetValue("cradle", out var name)) continue; var j = Array.IndexOf(kind.Source.Model.Skeleton?.Names ?? [], name); if (j < 0 || j >= kind.Bind.Length) continue;
            _jCradle[k] = j; _cradleAt[k] = kind.Source.Points.TryGetValue("cradle", out var p) ? Vector3.Transform(p, kind.Bind[j]) : kind.JointAt[j];
        }
    }

    /// <summary>A Mourner with its stone: the stone in its cradle instead of a heap. True: drawn (no heap).</summary>
    private bool StoneInCradle(in Slot s, CrowdKind kind, in CrowdPass.Body on)
    {
        if (_heldStone < 0 || (uint)s.Kind >= (uint)_jCradle.Length || _jCradle[s.Kind] < 0) return false;
        Prop(_heldStone, kind, _jCradle[s.Kind], _cradleAt[s.Kind], Quaternion.Identity, in on, s); return true;
    }

    /// <summary>A dead body carried by a Mourner (the slot of its carrier): it hangs where the rules put it, not on a seat.</summary>
    /// <summary>A body's Seat while two Mourners carry it (it has no carrier slot then): its lying pieces were handed to the gore once (Seat, CrowdPart.cs).</summary>
    private const byte FlownSeat = 254;
    private bool FlyerCarried(in BodyView b, int carrier) => _flyer >= 0 && b.Act == Act.Dead && (uint)carrier < (uint)_slots.Length && _slots[carrier].Kind == _flyer;
}
