namespace Dirtside.Sim.Battle;

// Build 5 (C0, critic C2 and the owner's Q3). OWNER: the builders track (wave 2), which makes it real.
// Every crew comes from idle workers: a rifle squad takes tactics squads.size (11), Engineers war.json crews.engineers (4), a Plough crews.plough (2), the Sower crews.sower (3).
// They are taken when the price is paid and given back when the order is taken back. Until builders fills these in, nobody is taken: every make goes on as in Build 4.
public sealed partial class BattleSim
{
    /// <summary>The idle workers a make needs as its crew (0: none).</summary>
    internal int CrewOf(Made made) => made switch
    {
        Made.Squad => _d.Squads.Size, Made.Engineers => _d.Crews.Engineers, Made.Plough => _d.Crews.Plough, Made.Sower => _d.Crews.Sower, _ => 0,
    };

    /// <summary>Takes n idle workers to become a crew. False, with why in a few words ("Needs 11 idle workers"), when there are too few; then nobody is taken. Stub: always true.</summary>
    internal bool TakeIdleWorkers(int n, out string why) { why = ""; return true; }

    /// <summary>Gives n workers back (a make taken back after it was paid). Stub: nothing to give back.</summary>
    internal void GiveBackWorkers(int n) { }
}
