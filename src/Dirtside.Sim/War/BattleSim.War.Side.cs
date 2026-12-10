namespace Dirtside.Sim.Battle;

// v0.2.1 contract (E:/Dirtside-data/v021-prep/00-design.md), byte-identical in every v0.2.1 track: who plays which side, and whose eyes the view is told from.
// v021-side fills PlayerSideIs (from WarSetup.Player) and ShipSeenByBugs; until it does, every war is played as the humans and nothing here changes a war.
// Threads: the step runs on a pool thread (PlayApp.cs StepAhead, Task.Run); the window reads the view only after waiting for it (PlayApp.cs Work, Wait()). So _viewAs, set and
// reset inside one step, is never seen by the window.
public sealed partial class BattleSim : ISideWar, IBugWar
{
    /// <summary>The side the person plays: WarSetup.Player in a war, Humans otherwise.</summary>
    public Side PlayerSide { get { var s = Side.Humans; PlayerSideIs(ref s); return s; } }
    partial void PlayerSideIs(ref Side side);
    /// <summary>A war the person plays as the bugs.</summary>
    internal bool BugWar => _w is not null && PlayerSide == Side.Bugs;
    /// <summary>The Hive's choices are the person's: a bug war, or the developer's "Command the bugs too" (which keeps its old meaning in a war played as the humans).</summary>
    public bool HivePlayed => BugWar || On(CheatKind.CommandBugs);
    [Save.Made("set only while a computer player thinks, inside one step, and reset at once")] private Side _viewAs;
    /// <summary>Whose eyes the view is told from: the player's, or a computer player's own while it thinks (ViewAs).</summary>
    public Side Viewer => _viewAs != Side.Nobody ? _viewAs : PlayerSide;
    /// <summary>A computer player of that side reads the view through its own side's eyes; Side.Nobody ends it. Always in try/finally, inside the step.</summary>
    internal void ViewAs(Side side) => _viewAs = side;
    /// <summary>The developer's "show all" (ShowAll), but never while a computer player reads the view: it must not see through the person's fog.</summary>
    private bool ShowAllNow => ShowAll && _viewAs == Side.Nobody && _online is null; // v0.3: never in an online war
    /// <summary>Something of the Hive's was lost or stung in a war played as the bugs: fast time stops (Quiet.cs Lost() is the humans' own and does nothing in a bug war).</summary>
    private void BugsLost() { if (BugsSeated && _w is { } w) w.LostAt = _tick; } // v0.3: whenever a person plays the bugs
    /// <summary>Whether the bugs have seen the ship (v021-side: Structure.BugKnown of the ship); false until filled.</summary>
    partial void ShipSeenByBugs(ref bool seen);
}
