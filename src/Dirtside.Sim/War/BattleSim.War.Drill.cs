namespace Dirtside.Sim.Battle;

// v0.3.2 (v032-field, G14 and smoke when pinned; plan-v032-field.md 5, 6).
// - The drill on the squad card: Doing(Squad) names what the sergeant is running, after "Pinned down" (and playtest's "Hand to hand") and before the old words. Shown, never picked: no
//   button, no key. Fixed words (nothing is made). A squad the AI commander runs keeps "Falling back" (the commander reads it).
// - Smoke when pinned: more than half the squad pinned for sergeant.pinnedFor s, bugs seen, out of the dug line, not under Hold fire, a man with a tin: he throws it between the squad and
//   the bugs (once in sergeant.smokeEvery s). sergeant.pinnedBack s later a squad free to leave (not on the player's Hold, not forced, not resting from its last fall back,
//   not the driven man's; a squad pinned on a move or an attack breaks away too: plan 6) breaks away (FallBackNow "pinned"); its gunner and leader cover as for every fall back of its own.
//   A squad on Hold smokes and stays. Kit-driven: no button. While more than half are still down the card says "Throwing smoke", then "Breaking away", in place of "Pinned down".
public sealed partial class BattleSim
{
    /// <summary>By squad: when more than half of it went down pinned (tick; -1 not pinned now), and when it threw smoke for that (tick; -1 none waiting to break away).</summary>
    private int[] _sgPinnedSince = [], _sgPinnedSmoke = [];

    /// <summary>The drill the sergeant is running, in a word for the card, or null (the old words then). Read between steps.</summary>
    private string? DrillWord(Squad q, bool shooting)
    {
        if (_w is null || q.Trade is not (Trade.Soldiers or Trade.Engineers or Trade.Medics) || q.Able == 0 || q.Enter >= 0 || q.Truck >= 0 || (uint)q.I >= (uint)_sgSmokeAt.Length) return null; var k = q.I;
        if (q.Aide != 0 && q.Order == Order.FallBack) return null; // v0.3.2 (review): a squad the AI commander runs says "Falling back" all the way (Commander.Base.cs Breaks reads it)
        if (q.Aide == 0 && (q.Order == Order.FallBack && (uint)k < (uint)_fellAt.Length && _fellAt[k] >= q.Since || _tick < q.CoverUntil)) return "Breaking away";
        for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _b[i].Act == Act.Flare) return "Firing a flare";
        if (_tick - _sgSmokeAt[k] < Sg.SmokeShown * ISimView.TicksPerSecond) return "Throwing smoke";
        for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _task[i].Duty == Duty.Help) return "Covering a rescue";
        if ((uint)k < (uint)_sgHoleBy.Length && _sgHoleBy[k] >= 0) return "Clearing a bug hole";
        if (q.Order is Order.Reinforce or Order.Counter && Bounding(q)) return "Bounding";
        if (!There(q)) return null; var fight = q.SeenN > 0 || q.Near + q.Inside > 0;
        if ((uint)k < (uint)_sgEngage.Length && _sgEngage[k] >= 0) return "Engaging";
        if (Suppressing(q) && !HoldsFire(q)) return "Suppressing";
        if (fight && q.Crowd >= MathF.Max(0.5f, Sg.SwarmAt) * q.Able) return "Fighting a swarm";
        if (fight && !q.PlanSettled && q.Order != Order.FallBack) return "Taking cover";
        return null;
    }

    /// <summary>A pinned squad's card (in place of "Pinned down"): the smoke it just threw, then its breaking away; null: "Pinned down". Read between steps.</summary>
    private string? PinnedDrill(Squad q)
    {
        var k = q.I; if (_w is null || q.Trade is not (Trade.Soldiers or Trade.Engineers or Trade.Medics) || q.Enter >= 0 || q.Truck >= 0 || (uint)k >= (uint)_sgSmokeAt.Length) return null;
        if (q.Aide == 0 && (q.Order == Order.FallBack && (uint)k < (uint)_fellAt.Length && _fellAt[k] >= q.Since || _tick < q.CoverUntil)) return "Breaking away";
        return _tick - _sgSmokeAt[k] < Sg.SmokeShown * ISimView.TicksPerSecond ? "Throwing smoke" : null;
    }

    /// <summary>The sergeant's look (many threads, its own squad only): pinned long enough in the open with bugs seen, one man with a tin throws smoke between them and the bugs.</summary>
    private void PinnedSmoke(Squad q)
    {
        var k = q.I; if ((uint)k >= (uint)_sgPinnedSince.Length) return; var pinned = q.Able > 0 && q.Fit * 2 < q.Able;
        if (!pinned) { _sgPinnedSince[k] = -1; return; } if (_sgPinnedSince[k] < 0) _sgPinnedSince[k] = (int)_tick;
        if (_tick - _sgPinnedSince[k] < Sg.PinnedFor * ISimView.TicksPerSecond || q.SeenN == 0 || HoldsFire(q) || _sgSmokeBy[k] >= 0 || _tick - _sgSmokeAt[k] < Sg.SmokeEvery * ISimView.TicksPerSecond) return;
        var dug = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && (_b[i].InTrench || DugIn(_b[i]))) dug++; if (dug * 2 > q.Able) return; // in the dug line they stay down in it
        for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Grenade > 0 || b.Riding || Tins(i, b) <= 0) continue; _sgSmokeBy[k] = i; _sgSmokeAt[k] = (int)_tick; _sgPinnedSmoke[k] = (int)_tick; return; }
    }

    /// <summary>Once a second (SergeantTick, one thread): a squad that threw smoke for being pinned breaks away sergeant.pinnedBack s later, if it is free to leave and still pinned.</summary>
    private void PinnedBreaks()
    {
        if (_d.SelfCare is null || _fellAt.Length != Infantry) return;
        for (var k = 0; k < Infantry && k < _sgPinnedSmoke.Length; k++)
        {
            if (_sgPinnedSmoke[k] < 0 || _tick - _sgPinnedSmoke[k] < Sg.PinnedBack * ISimView.TicksPerSecond) continue; _sgPinnedSmoke[k] = -1; var q = _squads[k];
            if (q.Able == 0 || q.Fit * 2 >= q.Able || q.Band >= 0 && q.Band != q.I || !SergeantRuns(q) || !FreeToBreak(q)) continue; FallBackNow(q, "pinned");
        }
    }

    /// <summary>As FreeToLeave (SelfCare.cs), but a squad pinned on a move or an attack may break away too (plan 6): not on the player's Hold, not forced, not falling back already, not
    /// resting from its last fall back, not the squad or band of the man you drive.</summary>
    private bool FreeToBreak(Squad o)
    {
        var sc = _d.SelfCare!; var h = o.Band >= 0 ? _squads[o.Band] : o;
        if (h.Holds || h.Forced || h.Order == Order.FallBack || _tick - _fellAt[h.I] < sc.Rest * ISimView.TicksPerSecond) return false;
        return !(_steerI >= 0 && (h.I == _steerGroup || h.Band >= 0 && _steerGroup >= 0 && _squads[_steerGroup].Band == h.Band));
    }
}
