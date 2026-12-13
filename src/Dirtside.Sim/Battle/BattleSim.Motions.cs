namespace Dirtside.Sim.Battle;

// v0.3.9 (v039-motions; docs/v039/40-owner-notes.md N6). What the rules say about how a man moves, so that the picture can show it. Three things live here:
//  - a running man who steps down into a dug trench, or runs over a bank, does it as a move of its own (Act.DropIn, Act.Vault) for people.dropIn and people.vault seconds;
//  - how fast a man with a bad leg goes: medics.limp of his pace, and never faster than medics.limpRun of a run;
//  - a bullet or spit that hits a man who lives makes him flinch for people.flinch seconds.
// Everything else (turning, stepping back and aside, the low walks, low throws) is the picture's own (Crowd/CrowdMotions.cs): it has his facing, speed, pose and marks.
public sealed partial class BattleSim
{
    /// <summary>How far ahead a bank is looked for, how far on the ground must be level again, and by how much (m). A bank is 1 m high (war.json).</summary>
    private const float BankAhead = 1.2f, BankPast = 3.5f, BankRise = 0.55f, BankLevel = 0.35f;

    /// <summary>After a man's step (Move, on the body threads; writes only him): starts and ends the move over or into something. rise: the ground's rise BankAhead metres on.
    /// Cheap: nothing for anybody who isn't a man running upright in the open of a war; for him two looks at the trench marks and, at a rise, one at the ground.</summary>
    private void Hops(ref Body b, float x0, float z0, float ux, float uz, float rise)
    {
        if (b.HopFor > 0) { b.HopFor -= Dt; if (b.HopFor <= 0) b.Hop = Act.Idle; return; }
        if (_w is null || b.Side != Side.Humans || b.Act != Act.Run || b.Leg != 0 || b.Down || b.Riding || b.Within >= 0 || b.Carries >= 0 || b.Load != 0) return;
        if (_g.DugIn(b.X, b.Z)) { if (!_g.DugIn(x0, z0)) Hop(ref b, Act.DropIn, _d.People.DropIn); return; }
        if (rise > BankRise && MathF.Abs(_g.Walk(b.X + ux * BankPast, b.Z + uz * BankPast) - _g.Walk(b.X, b.Z)) < BankLevel && !_g.DugIn(b.X + ux * BankPast, b.Z + uz * BankPast)) Hop(ref b, Act.Vault, _d.People.Vault);
    }

    private static void Hop(ref Body b, Act what, float seconds) { if (seconds <= 0) return; b.Hop = what; b.HopFor = seconds; Do(ref b, what); }

    /// <summary>How fast a man with a bad leg goes when he wants to go at <paramref name="go"/> m/s.</summary>
    private float Limps(in Body b, float go) => MathF.Min(go * _d.Medics.Limp, _d.Kinds[b.Kind].Run * _d.Medics.LimpRun);

    /// <summary>A man hit who lives: he flinches from a bullet or spit, for a moment, not more than once a second (HurtPerson's fresh). Never out of a throw (the grenade is on its way), and not
    /// for flame, blasts or bites, which have moves of their own. One thread.</summary>
    private void Flinches(ref Body b, LossCause harm)
    {
        if (b.Down || _burnKill || harm is not (LossCause.BugSpit or LossCause.OwnFire) || b.Act == Act.Throw || b.HopFor > 0) return; Stagger(ref b, default, _d.People.Flinch);
    }
}
