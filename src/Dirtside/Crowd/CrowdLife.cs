using Dirtside.Sim;

namespace Dirtside.Crowd;

// v0.3.9 (v039-signs; docs/v039/40-owner-notes.md N7; G6, G15). Squads that look alive: looks only, the rules are not touched.
//  - A man standing about shifts his feet, looks round or checks his rifle now and then, each in his own time.
//  - You see on him what he does: the medic's pouch and square, the ammo bearer's boxes, the wireman's coil (docs/design/GAME_BIBLE.md 8.54).
public sealed partial class CrowdPart
{
    /// <summary>How often a man standing about may make a small move (ticks), and how often he does when his turn comes.</summary>
    private const int LifeEvery = 24 * ISimView.TicksPerSecond; private const float LifeShare = 0.6f;
    /// <summary>How much faster than the drill he comes up from behind his cover (the clip is 1.2 s; tactics.json signs.rise is 0.35).</summary>
    private const float RiseFast = 3;
    /// <summary>The job markers are seen from further than other small things he carries (m).</summary>
    private const float WornFar = 160;
    private int _wornMedic = -1, _wornAmmo = -1, _wornWire = -1;

    /// <summary>What he wears to show his job, or -1. The Engineers' own teams carry their kit instead; a man carried or dragged lies on his back.</summary>
    private int Worn(in Slot s) => s.Act is Act.Dragged or Act.OnStretcher or Act.Dead ? -1 : s.Role switch { RoleMedic => _wornMedic, RoleAssistant => _wornAmmo, RoleEngineer when !s.Team => _wornWire, _ => -1 };

    /// <summary>A small move of his own while he stands about with nothing to do. can: he is on his feet, alive and not in another move.</summary>
    private bool Life(CrowdKind kind, ref Slot s, in BodyView b, bool can, int pose, ref CrowdKind.Play play)
    {
        var turn = (int)((_c.Sim.Tick + (long)(Hash(s.Born, 21) * LifeEvery)) / LifeEvery); var mine = turn != s.LifeTurn; s.LifeTurn = turn;
        if (!can || b.Act != Act.Idle || b.Move != 0 || b.Pose != BodyPose.Stand || b.Where is not (0 or 5) || b.Within >= 0 || b.Carrier >= 0 || b.Asleep || b.PartsLost != 0 || b.Load.Any || b.Job == (byte)BodyJob.Boarding || b.Role is RoleCrew or RoleHand or RoleDriver
            || s.TubeUp || s.Glasses || s.TurnsNow || s.Foot > 0.1f || HeldView.Hands.On && b.Id == HeldView.Hands.Body || pose >= 0 && pose is not ((int)IdlePose.Idle or (int)IdlePose.Aim)) { s.LifeLeft = 0; return false; }
        if (mine && s.LifeLeft <= 0 && Hash(s.Born * 31 + turn, 22) < LifeShare)
        {
            var ways = kind.Acts[(int)(Hash(s.Born * 31 + turn, 23) < 0.35f ? Act.CheckWeapon : Act.Fidget)]; if (ways.Length == 0) return false;
            var one = ways[(int)(Hash(s.Born * 31 + turn, 24) * ways.Length) % ways.Length]; if (one.Clip == kind.Acts[(int)Act.Idle][0].Clip || one.Clip >= kind.Clips.Length) return false; // a kind without these moves: it stands as before
            s.LifeClip = one.Clip; s.LifeLeft = kind.Clips[one.Clip].Length;
        }
        if (s.LifeLeft <= 0 || s.LifeClip >= kind.Clips.Length) return false; s.LifeLeft -= Dt; play = new CrowdKind.Play(s.LifeClip, 0, true); return true;
    }
}
