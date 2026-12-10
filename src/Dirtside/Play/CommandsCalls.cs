using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.2 (v032-orbit, G01): calls from orbit in the player's hands. The calls key (Y in Classic, Caps Lock in W A S D) lights the bar beside the small map; 1 to 4 pick a call while it is
// lit, or a click on its tile (CallMarks.cs) at any time. With a call in hand a left click calls it where the mouse is (a bombing run: press where the run starts, drag the way it goes);
// Shift keeps it in hand; right click or Esc puts it away. One thing in hand at a time: picking a call puts the guns' aim away, and G puts a call away (its own hand replaces this one).
public sealed partial class Commands
{
    private int _call = -1; private Vector2? _callFrom;

    /// <summary>The call aim's edge on the ground (the guns' own Mark): for CallMarks, which draws what a call in hand would do.</summary>
    internal static void CallMark(IUi ui, in LandMark m, Vector4 colour, float width, bool dashed) => Mark(ui, m, colour, width, dashed);

    partial void CallKeys(PlayContext c, PlayInput input)
    {
        var aim = CallAim.Of(c);
        if (c.War is null || c.Me != Side.Humans || c.Battle is not IWar) { if (_hand == Hand.Call) _hand = Hand.Free; aim.Bar = false; aim.InHand = -1; aim.From = null; return; }
        if (aim.Want >= 0) { PickCall(aim.Want); aim.Want = -1; }
        var plain = !input.Ctrl && !input.Alt && !c.BarOpen;
        if (plain && input.Take(c.Map["calls"]))
        {
            if (_hand is Hand.Aim or Hand.Draw or Hand.Sure or Hand.WalkEnd) { _hand = Hand.Free; _fires.Clear(); } // one thing in hand: the guns' aim is put away
            aim.Bar = !aim.Bar; if (!aim.Bar && _hand == Hand.Call) _hand = Hand.Free;
        }
        if (aim.Bar && plain) for (var n = 1; n <= 4; n++) { var key = NumberNames[n]; if (!input.Pressed.Contains(key)) continue; input.Take(key); if (n - 1 < aim.InfoN) PickCall(n - 1); }
        if (_hand != Hand.Call) { _callFrom = null; _call = -1; }
        aim.InHand = _hand == Hand.Call ? _call : -1; aim.From = _callFrom;
    }

    private void PickCall(int n)
    {
        if (_hand is Hand.Aim or Hand.Draw or Hand.Sure or Hand.WalkEnd) _fires.Clear(); _hand = Hand.Call; _call = n; _callFrom = null; _saidUntil = 0;
    }

    partial void CallHand(PlayContext c, PlayInput input)
    {
        var aim = CallAim.Of(c); if (c.War is not { } war || _call < 0) { _hand = Hand.Free; return; }
        if (input.RightPressed) { input.RightPressed = input.RightReleased = false; _hand = Hand.Free; _callFrom = null; aim.InHand = -1; return; }
        if (_callFrom is null && (input.OverPanel || _at is null)) return;
        if (input.LeftPressed && _at is { } press) { _callFrom = press; input.LeftPressed = false; }
        if (_callFrom is { } from && (input.LeftReleased || !input.LeftDown))
        {
            input.LeftReleased = false; var to = aim.Kind(_call) == CallKind.Bombing && _at is { } end ? end : from; _callFrom = null;
            var o = new Order(OrderKind.Call, -1, from.X, from.Y, to.X, to.Y, What: _call); var g = war.GuessCall(o);
            var unanswered = !g.Can && string.IsNullOrEmpty(g.Why); // an online guest whose host hasn't answered this stroke yet: the host weighs the call itself (CallOrder)
            if (g.Can || unanswered) { c.Battle.Give(o); _sent = from; _sentAt = _now; _sentWar = true; } else Say(g.Why);
            if ((g.Can || unanswered) && !input.Shift) _hand = Hand.Free; // refused: still in hand, for another spot
        }
        aim.InHand = _hand == Hand.Call ? _call : -1; aim.From = _callFrom;
    }
}
