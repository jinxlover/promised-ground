namespace Dirtside.Sim.Battle;

// v0.1.2 (C0 hook; filled by the entrench track, W2). Stances (the owner, board answers 6 Dec: "men don't walk crouched or prone to a point unless the squad was set crouched or prone
// and then given a one-click move. Otherwise they stand up and run there. Speed changes with stance"). A squad's stance order (OrderKind.Stance: stand, crouch, lie down) sets
// Squad.Stance and puts its men in that pose where they stand. On a one-click move (not forced) a squad set crouched walks crouched, one set prone crawls, at tactics.json
// poses.pace of a run; anything else moves upright at a run: a squad left standing, a forced (double) move, falling back, a man told alone, a man looking after himself.
// Once there each keeps the squad's stance (Pose.cs PickPose); a squad left standing picks its kept poses as before.
public sealed partial class BattleSim
{
    /// <summary>How a man walks to his place (Men.cs, his own thinking; writes only him): 0 as before (not walking to an ordered place), 1 crouched, 2 crawling (the squad's stance on a
    /// one-click move), 3 upright at a run.</summary>
    private byte MoveStyle(int i, ref Body b, Squad q, bool forced, bool cared)
    {
        if (b.Side != Side.Humans || b.Group >= Infantry || q.Order is not (Order.Reinforce or Order.Counter or Order.FallBack) || IsAlone(i) && cared) return 0;
        if (StanceWalks(i, q, forced, cared)) { b.Pose = q.Stance == 2 ? BodyPose.Prone : BodyPose.Crouch; return q.Stance == 2 ? (byte)2 : (byte)1; }
        b.Pose = BodyPose.Stand; return 3; // they stand up and run there
    }

    /// <summary>This man goes in his squad's stance: it was set crouched or prone and the order is a one-click move (not forced, not falling back), he isn't told alone, isn't
    /// looking after himself. Reads only.</summary>
    private bool StanceWalks(int i, Squad q, bool forced, bool cared) => q.Stance is 1 or 2 && !forced && !cared && q.Order is Order.Reinforce or Order.Counter && !IsAlone(i);

    /// <summary>The share of his pace a man keeps in the stance his squad was set to (tactics.json poses.pace: a share of a run). 1: upright. Called from <see cref="Move"/> each tick
    /// for each moving body, from the movers' threads: reads only.</summary>
    private float StancePace(int i)
    {
        if ((uint)i >= (uint)_b.Length) return 1; ref readonly var b = ref _b[i]; if (b.Side != Side.Humans || b.Group >= Infantry || b.Act is not (Act.Walk or Act.Crawl) || !OutOfCover(b)) return 1;
        var q = _squads[b.Group]; var forced = q.Forced && q.Order is Order.Reinforce or Order.Counter or Order.FallBack; if (!StanceWalks(i, q, forced, false)) return 1;
        var pace = _d.Poses?.Pace; return pace is null ? 1 : Math.Clamp(q.Stance == 2 ? pace.Prone : pace.Crouch, 0.05f, 1);
    }

    /// <summary>The squad's stance order (one thread, between steps): 0 stand, 1 crouch, 2 lie down. Its men in the open take that pose now; it is kept until changed.</summary>
    private void SetStance(Squad q, int what)
    {
        q.Stance = (byte)Math.Clamp(what, 0, 2); var pose = q.Stance switch { 1 => BodyPose.Crouch, 2 => BodyPose.Prone, _ => BodyPose.Stand };
        for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || IsAlone(i)) continue; b.Pose = pose; b.PoseAt = q.Since; }
    }
}
