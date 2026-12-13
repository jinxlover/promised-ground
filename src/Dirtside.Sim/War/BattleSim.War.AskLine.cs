using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-hand, issue 90, for v0310-asks, issue 84; docs/v0310/20-aircraft-plan.md 5.2, docs/ONLINE.md 16.2): what Send would do with the request that stands now. The window asks it before the click, with the very order
// Send gives (GuessCall with an AskSend), so the seconds, the line, the bugs and ours in danger are the rules' own. AskCall is the one place that turns a request into a call: asks gives the same one when it is sent, so the
// question and the flight can't differ. It only reads; with no request it answers nothing.
public sealed partial class BattleSim
{
    /// <summary>The call that is flown when request o.Group is sent: his line, with the load he asked for (o.Dir: another one; 0: his). Bombs and smoke: Sparrows along it. A Billygoat: over its middle, as wide as it is long. The
    /// wounded, ammunition: a Lifter Mach 1 there and back. False: that request isn't standing.</summary>
    private bool AskCall(in Told o, out Told call)
    {
        call = default; if (_w is null || _ask.Number == 0 || _ask.Number != o.Group || _ask.State != AskState.Asking) return false; ref readonly var a = ref _ask;
        var kind = a.What switch { AskWhat.Bombs or AskWhat.Smoke => CallKind.Strike, AskWhat.Billygoat => CallKind.Cover, _ => CallKind.Lift }; var row = -1; for (var n = 0; n < _d.Calls.Length && row < 0; n++) if (_d.Calls[n].Kind == kind) row = n; if (row < 0) return false;
        var load = o.Dir != 0 ? o.Dir : a.What == AskWhat.Smoke ? (byte)CraftLoad.Smoke : (byte)a.Load;
        call = kind == CallKind.Strike ? new Told(OrderKind.Call, -1, a.X, a.Z, a.ToX, a.ToZ, What: row, Dir: load) : kind == CallKind.Cover ? new Told(OrderKind.Call, -1, (a.X + a.ToX) / 2, (a.Z + a.ToZ) / 2, a.ToX, a.ToZ, What: row) : new Told(OrderKind.Call, -1, a.X, a.Z, a.X, a.Z, What: row); return true;
    }

    /// <summary>GuessCall of an AskSend: what that call would do. Nothing (no Why either): the request is over.</summary>
    private CallGuess AskGuess(in Told o) => !BugEyes && AskCall(o, out var call) ? GuessCall(call) : default;
}
