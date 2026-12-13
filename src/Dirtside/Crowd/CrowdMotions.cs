using Dirtside.Sim;

namespace Dirtside.Crowd;

// v0.3.9 (v039-motions; docs/v039/40-owner-notes.md N6; G2-G14). Which of his clips fits how a man really moves: looks only, the rules are not touched.
//  - Facing one way and going another he steps back or sideways (walk_back, walk_left, walk_right; crouched the same), instead of a forward walk sliding.
//  - Turning on the spot his feet step round with the turn (turn_*), instead of the whole man revolving.
//  - Told to crawl faster than a man can crawl, he goes crouched; the crawl is for true crawling.
//  - With a bad leg he limps.
//  - Low or in a trench he throws from where he is, without standing up.
// Each clip is driven by the ground covered (or the angle turned), so planted feet stay planted.
public sealed partial class CrowdPart
{
    /// <summary>Over this (m/s) a crawl is played as a crouched walk, and back to a crawl under the second. The crawl clip covers 0.52 m/s.</summary>
    private const float CrawlMost = 0.95f, CrawlAgain = 0.8f;
    /// <summary>Stepping back and aside is a walk: going faster than this he runs as he did (m/s).</summary>
    private const float StepMost = 2.6f;
    /// <summary>Faster than this with a bad leg he plays the limping run (m/s), between the two clips' own 1.04 and 1.66.</summary>
    private const float LimpRuns = 1.35f;
    /// <summary>How far round one turn clip goes (radians; tools/mixamo/clips.json turn_left "unturn"), and the turn (radians a second) from which he steps round and at which he stops.</summary>
    private const float TurnClip = 51.9f * MathF.PI / 180, TurnFrom = 0.6f, TurnTill = 0.2f;

    /// <summary>His clip by how he moves. dx, dz: this tick's step; turned: this tick's turn. Returns true while he turns on the spot (play is then a turn clip, driven by the angle).</summary>
    private bool Motion(CrowdKind kind, ref Slot s, in BodyView b, Act act, int pose, bool fresh, float dx, float dz, float turned, ref CrowdKind.Play play)
    {
        var m = kind.Moves; var was = s.TurnsNow; s.TurnsNow = false; var l = MathF.Sqrt(dx * dx + dz * dz); s.Foot = fresh ? l / Dt : s.Foot + (l / Dt - s.Foot) * _paceEase;
        if (m is null || b.Carrier >= 0 || b.Asleep || (b.PartsLost & 1) != 0) { s.Ahead = 1; s.Beside = s.Turning = 0; s.Going = 0; return false; }
        if (act == Act.Throw) { if ((b.Pose == BodyPose.Prone && b.Where == 0 ? m.ThrowProne : b.Where is 1 or 2 || b.Where == 0 && b.Pose == BodyPose.Crouch ? m.ThrowKneel : null) is { } down) play = down; return false; }
        // Where he goes against where he looks, eased over a few ticks so that one odd step doesn't change his clip.
        if (fresh || s.Foot < 0.1f) { s.Ahead = 1; s.Beside = 0; s.Going = 0; }
        else if (l > 1e-4f)
        {
            var (sn, cs) = MathF.SinCos(s.Yaw1); float ahead = (dx * sn + dz * cs) / l, right = (dz * sn - dx * cs) / l; // he faces (sin, cos) in x, z; his right is (-cos, sin)
            s.Ahead += (ahead - s.Ahead) * _paceEase; s.Beside += (right - s.Beside) * _paceEase;
            byte best = 0; var most = Fits(in s, 0); for (byte k = 1; k < 4; k++) if (Fits(in s, k) is var f && f > most) { best = k; most = f; } s.Going = best;
        }
        s.LowRun = act == Act.Crawl && !b.Downed && s.Foot > (s.LowRun ? CrawlAgain : CrawlMost); if (s.LowRun && kind.CrouchWalk is { } crouched) play = crouched;
        if (s.TubeUp) return false; // with the tube on his shoulder he keeps its own clips (they have no steps aside, and it would be slung and raised again)
        if (pose < 0 && act is Act.Walk or Act.Run || s.LowRun)
        {
            var low = s.LowRun || act == Act.Walk && b.Pose == BodyPose.Crouch; s.Turning = 0;
            if (s.Going != 0 && s.Foot < StepMost) { if (m.Steps[(low ? 3 : 0) + s.Going - 1] is { } step) play = step; }
            else if ((b.Marks & BodyMarks.Limping) != 0 && !low && (s.Foot > LimpRuns ? m.LimpRun : m.Limp) is { } limps) play = limps;
            return false;
        }
        // Turning on the spot, upright with his rifle in his hands: standing about or aiming.
        s.Turning = fresh ? 0 : s.Turning + (turned / Dt - s.Turning) * _paceEase;
        if (s.Foot > 0.1f || b.Pose != BodyPose.Stand || s.Glasses || b.Within >= 0 || act is not (Act.Idle or Act.Aim) || !(pose < 0 || pose is (int)IdlePose.Idle or (int)IdlePose.Aim)) return false;
        if (MathF.Abs(s.Turning) < (was ? TurnTill : TurnFrom) || m.Turns[(act == Act.Aim ? 2 : 0) + (s.Turning > 0 ? 0 : 1)] is not { } turn) return false;
        play = turn; s.TurnsNow = true; return true;
    }

    /// <summary>How well a way (0 ahead, 1 back, 2 left, 3 right) fits where he goes: the one he is in holds until another is clearly better.</summary>
    private static float Fits(in Slot s, byte way) => (way switch { 0 => s.Ahead, 1 => -s.Ahead, 2 => -s.Beside, _ => s.Beside }) + (way == s.Going ? 0.2f : 0);
}

/// <summary>v0.3.9 (v039-motions): a soldier's clips for moving as he really moves (his own files only, listed in his body file's extras). Steps: back, left, right upright, then crouched.
/// Turns: to his left and right with his rifle low, then aiming.</summary>
public sealed record MotionClips(CrowdKind.Play?[] Steps, CrowdKind.Play?[] Turns, CrowdKind.Play? Limp, CrowdKind.Play? LimpRun, CrowdKind.Play? ThrowKneel, CrowdKind.Play? ThrowProne, int Dive)
{
    public static MotionClips? Of(Func<string, bool, CrowdKind.Play?> own) => own("walk_back", true) is null ? null : new(
        [own("walk_back", true), own("walk_left", true), own("walk_right", true), own("crouch_back", true), own("crouch_left", true), own("crouch_right", true)],
        [own("turn_left", false), own("turn_right", false), own("turn_aim_left", false), own("turn_aim_right", false)],
        own("limp", true), own("limp_run", true), own("throw_kneel", false), own("throw_prone", false), own("dive_prone", false)?.Clip ?? -1);
}
