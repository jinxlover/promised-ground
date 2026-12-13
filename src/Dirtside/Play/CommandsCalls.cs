using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.2 (v032-orbit, G01): calls from orbit in the player's hands. The calls key (Y in Classic, Caps Lock in W A S D) lights the bar beside the small map; 1 to 4 pick a call while it is
// lit, or a click on its tile (CallMarks.cs) at any time. With a call in hand a left click calls it where the mouse is (a bombing run: press where the run starts, drag the way it goes);
// Shift keeps it in hand; right click or Esc puts it away. One thing in hand at a time: picking a call puts the guns' aim away, and G puts a call away (its own hand replaces this one).
// v0.3.3 (v033-panel, P2): the calls key lights the bar for ONE pick. Before, nothing but the calls key put it out, so after the first Y it stayed lit for the rest of the war and the number
// keys 1 to 4 were calls, never groups (the lead's run: the second Y put it out, and the 1 that followed went to the group key). Now it goes out when a call is picked (a number or a tile),
// the calls key again, Esc (taken), any mouse press (not taken: the click does its own job too; a tile click also picks its call), G, or interface.json calls.litSeconds with no pick (0: never by time; the
// clock is CallMarks'). v0.3.10 (v0310-hand): a call in hand is known by its row's number, not its place on the bar; what is drawn, the load and the squads are in CallAim.Air.cs, our own aircraft's part in CommandsCalls.Air.cs. While lit, 1 to N pick (N the calls shown, at most 9); the other numbers stay group keys. Caps Lock (W A S D) goes the same way (GLFW names it "CapsLock").
public sealed partial class Commands
{
    private Vector2? _callFrom; private CallAim? _callAim;

    /// <summary>The call aim's edge on the ground (the guns' own Mark): for CallMarks, which draws what a call in hand would do.</summary>
    internal static void CallMark(IUi ui, in LandMark m, Vector4 colour, float width, bool dashed) => Mark(ui, m, colour, width, dashed);

    partial void CallKeys(PlayContext c, PlayInput input)
    {
        var aim = CallAim.Of(c);
        if (c.War is null || c.Me != Side.Humans || c.Battle is not IWar) { CallAway(aim); aim.Bar = false; aim.LitFor = 0; return; }
        _callAim = aim; if (aim.Want >= 0) { PickCall(aim, aim.Want); aim.Want = -1; }
        var plain = !input.Ctrl && !input.Alt; // v0.3.3 (v033-panel, P2): an open build list no longer swallows the calls key (its letters, taken first by the bar, never include it; the numbers were always the group keys')
        if (plain && input.Take(c.Map["calls"]))
        {
            if (_hand is Hand.Aim or Hand.Draw or Hand.Sure or Hand.WalkEnd) { _hand = Hand.Free; _fires.Clear(); } // one thing in hand: the guns' aim is put away
            aim.Bar = !aim.Bar; aim.LitFor = aim.Bar ? MathF.Max(0, InterfaceData.Now.Calls.LitSeconds) : 0; if (aim.Bar) c.Deeds.Did("calls lit");
        }
        if (aim.Bar && plain) { var most = Math.Min(9, Math.Min(aim.InfoN, aim.Infos.Length)); for (var n = 1; n <= most; n++) { var key = NumberNames[n]; if (!input.Pressed.Contains(key)) continue; input.Take(key); PickCall(aim, n - 1); break; } } // only the numbers of the calls shown; the rest stay group keys
        if (plain) RadioKeys(c, aim, input); // v0.3.10 (v0310-hand, RadioLine.cs): 9 and 0 while a sergeant asks
        CallNumbers(aim, input); // v0.3.10 (v0310-hand): the loads, land or ropes
        if (_hand != Hand.Call || aim.InHand < 0) CallAway(aim); // put away, or its tile has gone
        MapCall(c, aim); // a click on a map whose answer was still on its way (online)
    }

    private void PickCall(CallAim aim, int n)
    {
        if (_hand is Hand.Aim or Hand.Draw or Hand.Sure or Hand.WalkEnd) _fires.Clear(); _hand = Hand.Call; aim.Take(n); _callFrom = null; _mapCall = null; _saidUntil = 0; aim.Bar = false; aim.LitFor = 0; // v0.3.3 (v033-panel, P2): one pick, then the bar goes out
    }

    /// <summary>v0.3.3 (v033-panel, P2): in Press, right after the taps and before G and Esc: while the bar is lit, Esc puts it out (and is taken: it opens no menu and lets nothing go),
    /// any mouse press puts it out (input.Clicked: seen even when the build tool, a panel or the small map took the click first; a click on a call tile picks that call as well,
    /// CallKeys after this), and G puts it out (the guns' aim opens).</summary>
    private void CallBarOut(PlayContext c, PlayInput input)
    {
        var aim = CallAim.Of(c); if (!aim.Bar) return;
        if (input.Take("Escape")) { aim.Bar = false; aim.LitFor = 0; return; }
        if (input.Clicked || !input.Ctrl && !input.Alt && !c.BarOpen && input.Pressed.Contains(c.Map["artillery"])) { aim.Bar = false; aim.LitFor = 0; }
    }

    partial void CallHand(PlayContext c, PlayInput input)
    {
        var aim = CallAim.Of(c); if (c.War is not { } war || aim.InHand < 0) { CallAway(aim); return; }
        if (input.RightPressed) { input.RightPressed = input.RightReleased = false; CallAway(aim); return; }
        if (_callFrom is not null && (c.MapOpen || c.ResearchOpen || input.LeftGone)) { _callFrom = null; _callDrag = false; } // v0.3.10 (v0310-hand): the big map or the research tree opened over a line being drawn, or the button was taken away (F10, another tool, another program): the line goes, nothing is called, the call stays in hand
        var kind = aim.Kind(aim.InHand); if (kind == CallKind.Lift) CallSquads(c, aim); if (_callFrom is null) _callSquad = kind == CallKind.Cover && !input.OverPanel ? CallSquad(c, input.Mouse) : -1;
        if (_callFrom is null && (input.OverPanel || _at is null)) { aim.Point(null, default, -1, false); return; }
        if (input.LeftPressed && _at is { } press) { _callFrom = press; _callPress = input.Mouse; _callDrag = false; input.LeftPressed = false; }
        if (_callFrom is not null && Vector2.Distance(_callPress, input.Mouse) >= ClickPixels) _callDrag = true; // a hand that trembles from far off doesn't draw a line
        var start = _callFrom ?? _at!.Value; var end = _callFrom is null || kind != CallKind.Bombing && !_callDrag ? start : _at ?? aim.To; aim.Point(start, end, _callDrag ? -1 : _callSquad, _callDrag); // drawn over a panel: to where it was last on the land
        if (_callFrom is { } from && input.LeftReleased) // only a button he let go calls anything
        {
            input.LeftReleased = false; _callFrom = null; var n = aim.Orders(from, end, aim.Squad, _callOrders); var why = n == 0 ? CallAim.OnlySquads : ""; var given = 0; // Lift: one for each squad in hand
            for (var k = 0; k < n; k++) { var g = war.GuessCall(_callOrders[k]); if (g.Can || CallAim.Unanswered(g) /* an online guest whose host hasn't answered this stroke yet: the host weighs the call itself (CallOrder) */) { c.Battle.Give(_callOrders[k]); given++; } else if (why == "") why = g.Why; }
            if (given > 0) { _sent = from; _sentAt = _now; _sentWar = true; AirBook.Of(c).Stale(); } if (why != "") Say(why); _callDrag = false; aim.Point(null, default, -1, false);
            if (given > 0 && !input.Shift) CallAway(aim); // refused: still in hand, for another spot
        }
    }
}
