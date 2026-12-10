namespace Dirtside.Sim.Battle;

// Build 5 (item 2 and the owner's Q11). OWNER: the men track (wave 2).
// Out of cover a man keeps ONE pose (Body.Pose: stand, crouch, prone). He picks it when he reaches his place after an order (the squad's Since: a new order, or the squad arriving)
// from tactics.json poses (calm or pressed mix; the machine gunner, the launcher and the sergeant keep their own), and keeps it until the next order. Self-care may only take it
// lower (selfCare.crouch, selfCare.prone: how hard he is pressed); he never pops back up by himself. In cover (a trench, a bank, a bunker) the cover decides, as before.
// Poses change how well a man aims and how hard he is to hit: tactics.json poses.aim (spread times) and poses.hide (the share of ranged hits that still land: shots, spit, fragments).
// The hit rolls in Men.cs (Shot) and Fight.cs (Round, the spray, a blast's splinters) ask PoseAim and PoseHide. Called from many threads: they only read.
// v0.1.2 (entrench W2): a squad given a stance (crouch, lie down) keeps it on arrival instead of picking from the mix; how men walk there: BattleSim.Hooks.Entrench.cs.
public sealed partial class BattleSim
{
    /// <summary>Out of cover, where his kept pose counts: in the open (Where 0), not in a trench, a building, a truck or lying down.</summary>
    private static bool OutOfCover(in Body b) => b.Side == Side.Humans && b.Where == 0 && !b.InTrench && b.Within < 0 && !b.Riding && !b.Down;

    /// <summary>Standing still enough for his pose to count (not walking, running, crawling, carrying or throwing).</summary>
    private static bool Still(in Body b) => b.Act is Act.Idle or Act.Aim or Act.Fire or Act.Reload or Act.TakeCover or Act.Work;

    /// <summary>Times the shooter's spread for his pose (tactics.json poses.aim). 1 in cover or on the move.</summary>
    internal float PoseAim(int shooter)
    {
        if ((uint)shooter >= (uint)_b.Length) return 1; ref readonly var b = ref _b[shooter]; if (!OutOfCover(b) || !Still(b)) return 1;
        return Of(_d.Poses?.Aim, b.Pose, 1);
    }

    /// <summary>The share of ranged hits that still land on this man for his pose (tactics.json poses.hide). 1 in cover (the cover does its own work) or on the move.</summary>
    internal float PoseHide(int target)
    {
        if ((uint)target >= (uint)_b.Length) return 1; ref readonly var b = ref _b[target]; if (!OutOfCover(b) || !Still(b)) return 1;
        return Math.Clamp(Of(_d.Poses?.Hide, b.Pose, 1), 0, 1);
    }

    private static float Of(BattleData.PoseMix? m, BodyPose pose, float none) => m is null ? none : pose switch { BodyPose.Crouch => m.Crouch, BodyPose.Prone => m.Prone, _ => m.Stand };

    /// <summary>His own pose for a kept job (poses.gunner, launcher, sergeant), or null: picked from the mix.</summary>
    private BodyPose? OwnPose(in Body b)
    {
        var p = _d.Poses; if (p is null) return null; var word = b.Role switch { Role.Gunner => p.Gunner, Role.Launcher => p.Launcher, Role.Leader => p.Sergeant, _ => null };
        return word?.ToLowerInvariant() switch { "stand" => BodyPose.Stand, "crouch" => BodyPose.Crouch, "prone" => BodyPose.Prone, _ => null };
    }

    /// <summary>Picks his pose on reaching his place after an order (once for each order: PoseAt keeps the order's tick). Writes only him.</summary>
    private void PickPose(ref Body b, Squad q)
    {
        b.PoseAt = q.Since; if (q.Stance is 1 or 2) { b.Pose = q.Stance == 2 ? BodyPose.Prone : BodyPose.Crouch; return; } /* v0.1.2 (entrench W2): a squad set crouched or prone keeps that */ if (OwnPose(b) is { } own) { b.Pose = own; return; }
        var p = _d.Poses; var sc = _d.SelfCare; var pressed = b.Press > (sc?.Crouch ?? 0.2f) || q.Near + q.Crowd > 0; var mix = pressed ? p?.Pressed : p?.Calm; if (mix is null) { b.Pose = BodyPose.Stand; return; }
        float s = MathF.Max(0, mix.Stand), c = MathF.Max(0, mix.Crouch), r = MathF.Max(0, mix.Prone), all = s + c + r; if (all <= 0) { b.Pose = BodyPose.Stand; return; }
        var u = b.Dice.Unit() * all; b.Pose = u < s ? BodyPose.Stand : u < s + c ? BodyPose.Crouch : BodyPose.Prone;
    }

    /// <summary>Self-care's only say over the pose: lower as fire gets heavier (stand, crouch, prone), never back up. Not while a forced order runs. Writes only him.</summary>
    private void LowerPose(ref Body b, Squad q)
    {
        var sc = _d.SelfCare; if (sc is null) return;
        if (b.Press > sc.Prone && b.Pose != BodyPose.Prone) b.Pose = BodyPose.Prone; else if (b.Press > sc.Crouch && b.Pose == BodyPose.Stand) b.Pose = BodyPose.Crouch;
        // v0.3.1 (plan 05 L2): a wave in range takes him at least as low as selfCare.crowdPose (never back up); the sergeant keeps his own pose.
        if (_w is not null && q.Near + q.Crowd > 0 && b.Role != Role.Leader) { var low = string.Equals(sc.CrowdPose, "prone", StringComparison.OrdinalIgnoreCase) ? BodyPose.Prone : string.Equals(sc.CrowdPose, "crouch", StringComparison.OrdinalIgnoreCase) ? BodyPose.Crouch : BodyPose.Stand; /* no garbage each tick */ if (low == BodyPose.Prone && b.Pose != BodyPose.Prone) b.Pose = BodyPose.Prone; else if (low == BodyPose.Crouch && b.Pose == BodyPose.Stand) b.Pose = BodyPose.Crouch; }
    }

    /// <summary>v0.3.1 (plan 05 H8 step 3): the halted half of a bounding squad takes a pose from the pressed mix, never standing; once each change-over (PoseAt keeps the turn's tick).</summary>
    private void HaltPose(ref Body b, Squad q)
    {
        b.PoseAt = q.TeamsAt; if (OwnPose(b) is { } own && own != BodyPose.Stand) { b.Pose = own; return; } var mix = _d.Poses?.Pressed; float c = MathF.Max(0, mix?.Crouch ?? 1), r = MathF.Max(0, mix?.Prone ?? 0);
        b.Pose = c + r <= 0 || b.Dice.Unit() * (c + r) < c ? BodyPose.Crouch : BodyPose.Prone;
    }

    /// <summary>A man out of cover with nothing to shoot: his act for his kept pose. Aim while there is danger, else Idle; the picture shows either in his pose (no ducking up and down).</summary>
    private void KeptPose(ref Body b, Squad q) { b.Up = b.Pose == BodyPose.Stand; Do(ref b, q.Near + q.Crowd + q.Heard > 0 ? Act.Aim : Act.Idle); }
}
