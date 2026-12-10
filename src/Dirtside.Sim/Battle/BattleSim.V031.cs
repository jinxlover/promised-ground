using Dirtside.Sim.Save;

namespace Dirtside.Sim.Battle;

// v0.3.1 contract (wave 0), E:/Dirtside-data/v031-prep/contract.md. Owned by the contract: tracks read it and fill the hooks declared here in their own files; they do not edit it.
// Hooks are partial void methods: a track that has not built its part yet leaves them out, and the compiler drops the call, so the game plays exactly as v0.3.
public sealed partial class BattleSim
{
    /// <summary>v031-melee (plan 07 A.3-A.6): the phases of a big bug's charge, kept in <see cref="KillState.Phase"/> (copied to <see cref="Snap.Phase"/> for other bodies' ticks).
    /// None: not charging; Brace: the wind-up; Run: through the men; Wheel: skidding round (Act.Skid); Back: returning to maul; Stumble: stopped hard (Act.Stumble).</summary>
    internal enum ChargePhase : byte { None, Brace, Run, Wheel, Back, Stumble }

    /// <summary>v031-bugmove (plan 03 B.4): a household's will band (<see cref="Household.Band"/>), by tactics.json bugs.will.bands. The label's mood word reads it
    /// (Press shows as "Attacking", plan 06 Q9).</summary>
    internal enum WillBand : byte { Press, Hold, FallBack, GoHome }

    // ---- v031-regroup (plan 02 step 0): the moves list. NoteMoved is called on the one thread whenever a body is copied to another place (MoveInto, SwapCorpse; Detach may too).
    /// <summary>How many moves one step may report; more are dropped (the picture then pops that body, nothing worse).</summary>
    internal const int MovedMost = 512;
    [Made("v0.3.1: only the last step's moves, for the picture")] private readonly Moved[] _moved = new Moved[MovedMost];
    [Made("v0.3.1: only the last step's moves, for the picture")] private int _movedN, _movedTick = -1;

    /// <summary>A body moved from Id <paramref name="was"/> to Id <paramref name="now"/> in this step. One thread only (the Hive's step, the deed pass).</summary>
    internal void NoteMoved(int was, int now)
    {
        if (_movedTick != _tick) { _movedTick = _tick; _movedN = 0; }
        if (_movedN < _moved.Length) _moved[_movedN++] = new Moved(was, now);
    }

    /// <summary>ISimView.CopyMoved: the moves of the last step.</summary>
    public int CopyMoved(Span<Moved> into)
    {
        if (_movedTick != _tick) return 0; var n = Math.Min(_movedN, into.Length); _moved.AsSpan(0, n).CopyTo(into); return n;
    }

    // ---- v031-medbug (plan 06 A.3): the Medbug's link and kind.
    /// <summary>Per body: the patient a Medbug tends (its place in the list), -1 none. Made once in the constructor beside _b, which never grows. Only the Medbug's own tick writes its own
    /// entry; StepChrisms, Kill and 02's MoveInto (all one thread) may clear any. Read through (uint)i &lt; (uint)_tends.Length: an old save may lack it.</summary>
    private int[] _tends = [];
    [Made("a number found again from the bodies' list")] private int _chrismKind = -2;
    /// <summary>The kind number of bug_chrism, or -1 while bodies.json has no such kind (v031-medbug appends it with its model).</summary>
    internal int ChrismKind => _chrismKind != -2 ? _chrismKind : _chrismKind = Array.FindIndex(_d.Kinds, k => k.Name == "bug_chrism");

    // ---- Hooks. Each is filled by the track named, in its own file (contract.md, "Hooks").
    /// <summary>v031-regroup: once a second at the Hive's step (BattleSim.War.Hive.cs, second 19): plan 02's whole StepRegroup.</summary>
    partial void StepRegroup();
    /// <summary>v031-medbug: once a second beside StepMedics (BattleSim.War.cs StepWar): plan 06's StepChrisms (patients picked, refills, links freed).</summary>
    partial void StepChrisms();
    /// <summary>v031-medbug: first in Bug() after the kill-move line, before rooms, errands and coasting: a Medbug's own tick (Tends). took = true: its tick is done.</summary>
    partial void Tends(int i, ref Body b, Household h, FxList fx, ref bool took);
    /// <summary>v031-bugmove: in SnapBodies, for every living body: fill <see cref="Snap.LegLeft"/>, StopLeft, NextVX, NextVZ from the stride clock (0 for bodies off it). Runs in
    /// parallel pieces: write only s (and read b).</summary>
    partial void StrideSnap(int i, ref Body b, ref Snap s);
    /// <summary>v031-melee: in SnapBodies right after StrideSnap, for a body whose charge phase is not None: what it has promised to the hit rule (plan 07 C: the brace is the stop before the
    /// charge, the run one straight dash to the lane's end). Parallel pieces: write only s.</summary>
    partial void ChargeSnap(int i, ref Body b, ref Snap s);

    // ---- The deed pass and Kill (BattleSim.Fight.cs; one thread). One hook per track: a partial method has one body.
    /// <summary>v031-medbug: FxKind.Salve (A = the Medbug, B = its patient).</summary>
    partial void SalveDeed(in Fx f);
    /// <summary>v031-melee: FxKind.Brace (the divers are thrown), FxKind.Seize (a maul begins), FxKind.Ram (a vehicle shoved and maybe rolled).</summary>
    partial void BraceDeed(in Fx f);
    partial void SeizeDeed(in Fx f);
    partial void RamDeed(in Fx f);
    /// <summary>In Kill, right after the body is made dead: v031-bugmove writes the danger maps and Body.DiedAt; v031-medbug frees links and drops a Medbug that died on a back;
    /// v031-melee clears the bug's charge (KillState) and anything that held the man.</summary>
    partial void KilledDanger(int i, ref Body b);
    partial void KilledChrism(int i, ref Body b);
    partial void KilledCharge(int i, ref Body b);
    /// <summary>v031-medbug: first in BlastBody for every living body a blast reaches (before its harm): a clinging Medbug that lives is knocked off.</summary>
    partial void BlastedChrism(int i, ref Body b);
}
