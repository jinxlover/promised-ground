using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.9 contract two (issue 36, docs/reports/v039-contract2.md): the hooks of the second half, and the one place that hands their answers to the view. Owned by the contract: a track never
// edits this file; it implements its partial methods in its own file (one implementation each). With none filled the game plays as before.
public sealed partial class BattleSim
{
    // ---- To the view
    private SquadStatus StatusOf(Squad q) { var s = SquadStatus.None; if (_w is not null) SquadWord(q, ref s); return s; }

    /// <summary>The Id of the body at a place + 1 (Body.Helper), -1 nobody.</summary>
    private int HelperId(int at) => at > 0 && at <= _b.Length ? _b[at - 1].Id : -1;

    public bool CopyThought(int body, out ThoughtNow thought)
    {
        thought = default; var i = SlotOf(body); if (i < 0 || _b[i].Act == Act.Dead || _b[i].Gone) return false;
        var known = false; ThoughtOf(i, ref thought, ref known); return known;
    }

    public int CopyStretchers(Span<StretcherView> into) { var n = 0; if (_w is not null) StretchersOut(into, ref n); return n; }

    // ---- Hooks, by track

    // v039-think
    /// <summary>CopyThought, between steps: what the living body at place i has in mind (known: the answer is filled). It only reads.</summary>
    partial void ThoughtOf(int i, ref ThoughtNow thought, ref bool known);

    // v039-medics
    /// <summary>GiveWar, OrderKind.Tend: a Medic team is sent to a man.</summary>
    partial void TendOrder(in Told o);
    /// <summary>CopyStretchers, in a war: the stretchers out now, as many as fit (n: how many). It only reads.</summary>
    partial void StretchersOut(Span<StretcherView> into, ref int n);

    // v039-signs
    /// <summary>CopyGroups, in a war: the one word over a squad, or over a band by its head (status None: none). It only reads.</summary>
    partial void SquadWord(Squad q, ref SquadStatus status);
}
