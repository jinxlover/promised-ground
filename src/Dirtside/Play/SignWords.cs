using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>v0.3.9 (v039-signs, issue 41, N7): the plain words and icons for how a squad fares and for what one man thinks. Fixed words: nothing is made while drawing.</summary>
public static class SignWords
{
    /// <summary>The word over a chosen squad and its icon; "" for none.</summary>
    public static (string Word, string Icon) Of(SquadStatus s) => s switch
    {
        SquadStatus.UnderFire => ("Under fire", "status.under_fire"), SquadStatus.Wounded => ("Wounded", "status.wounded"), SquadStatus.Pinned => ("Pinned", "status.pinned"), SquadStatus.Broken => ("Broken", "status.broken"),
        SquadStatus.Routed => ("Routed", "status.routed"), _ => ("", ""),
    };

    /// <summary>One short line: what is on this man's mind. "" when it is nothing worth saying. (The developer's Thoughts readout, DevThink.cs, says all of it.)</summary>
    public static string Thought(in ThoughtNow t)
    {
        // What presses him comes before what he chose, and that before his standing orders.
        switch (t.Because)
        {
            case Why.NeedsHelp: case Why.Bleeding when t.What == Choice.Nothing: return "Waiting for a medic";
            case Why.Afraid: return "Afraid, running for cover"; case Why.Pinned: return "Pinned down, head low"; case Why.Routed: return "Routed, getting away"; case Why.Healing: return "Getting patched up"; case Why.Crowded: return "They're all over us";
        }
        var did = t.What switch
        {
            Choice.Fire or Choice.OpenFire => t.Because switch { Why.Leader => "Shooting the one that leads", Why.OpenSide => "Shooting its open side", Why.InMyArc => "Covering this side", _ => "Shooting the nearest" },
            Choice.Reload => "Reloading", Choice.TakeCover or Choice.CoverBound => "Getting into cover", Choice.GetUp => "Getting up", Choice.Grenade => "Throwing a grenade", Choice.Rocket => "Firing a rocket", Choice.Bayonet => "Out of rounds, using the blade",
            Choice.Run => "Running for cover", Choice.Rally => "Steady again", Choice.Help => "Helping a wounded mate", Choice.Drag => "Dragging a mate clear", Choice.Treat => "Treating a wound", Choice.FetchAmmunition => "Fetching ammunition", Choice.HandOut => "Handing out ammunition",
            Choice.TakeLead => "Taking the lead", Choice.FallBack or Choice.PullBack or Choice.Withdraw => "Falling back", Choice.Bound => "Moving up while the others fire", Choice.Flank => "Going round their side", Choice.CheckFire => "Friends in the way, not shooting", Choice.Scout => "Scouting", Choice.Observe => "Watching",
            Choice.TakePost => "Going to my post", Choice.ClimbOut => "Climbing out", Choice.DropIn => "Dropping in", Choice.Flare => "Sending up a flare", _ => "",
        };
        if (did != "") return did;
        var why = t.Because switch
        {
            Why.HoldingFire => "Holding fire", Why.LowAmmunition => "Low on ammunition", Why.Empty => "Out of ammunition", Why.UnderFire => "Under fire", Why.Shelled => "Shells are falling here", Why.BugsNear or Why.TargetNear => "Bugs are close", Why.LeaderDown => "The sergeant is down",
            Why.MateDown => "A mate is down", Why.Losses or Why.ManyDown => "We lost too many", Why.SpotLost => "Bugs hold the place we were sent to", Why.CalmAgain => "Quiet again, going back", Why.NoSergeant => "No sergeant has room for me", Why.OutOfSight => "Can't see them", Why.FriendsTooNear => "Friends in the way",
            Why.NoWork => "No work to do", _ => "",
        };
        if (why != "") return why; if (t.Target >= 0) return "Has one in sight"; if (float.IsFinite(t.X + t.Z)) return t.HasOrder ? "On the way, as ordered" : "On the way";
        return t.Because switch { Why.Waiting => "Done, waiting for orders", Why.NoOrders => "Waiting for orders", _ => t.HasOrder ? "Holding here, as ordered" : "All quiet" };
    }
}
