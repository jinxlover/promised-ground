using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 3.1, 5.4, 5.5): the hand's part of the calls that fly our own aircraft: who is under the mouse and in hand, the numbers of the row beside the tiles, and a click
// on the small or the big map. One click is one call: nothing here gives one by itself. CommandsCalls.cs has the rest.
public sealed partial class Commands
{
    private Vector2 _callPress; private bool _callDrag; private int _callSquad = -1; private readonly Order[] _callOrders = new Order[16];
    private Vector2? _mapCall; private float _mapTill; private bool _mapMore; private const float MapWait = 2; // a click on a map waits this long for the host's answer, then it is let go

    /// <summary>1 to 8 with Strike in hand, 1 and 2 with Lift: after the bar's own numbers (while it is lit) and before the groups'. Ctrl, Alt or Shift with a number is always groups.</summary>
    private void CallNumbers(CallAim aim, PlayInput input)
    {
        if (_hand != Hand.Call || input.Ctrl || input.Alt || input.Shift) return; for (var n = 1; n <= aim.Choices; n++) if (input.Pressed.Contains(NumberNames[n])) { input.Take(NumberNames[n]); aim.Pick(n); return; }
    }

    /// <summary>The squads in hand that can fly (riflemen, Engineers, Medics; loose men count as their squad), and where they stand.</summary>
    private void CallSquads(PlayContext c, CallAim aim)
    {
        aim.Carries = CallAim.Lifting(c); aim.SquadN = 0; for (var i = 0; i < _n && aim.SquadN < aim.Squads.Length; i++) { ref readonly var g = ref _g[i]; if (g.Side != Side.Humans || g.Able == 0 || g.Kind is not (GroupKind.Squad or GroupKind.Engineers or GroupKind.Medics) || !_chosen.Contains(g.Number)) continue; aim.SquadMen[aim.SquadN] = g.Able; aim.SquadsAt[aim.SquadN] = new Vector2(g.X, g.Z); aim.Squads[aim.SquadN++] = g.Number; }
        aim.Others = aim.SquadN == 0 && (_chosen.Count > 0 || _truckN > 0 || _workers);
    }

    /// <summary>Cover: the squad of ours under the mouse, a man or its sign; -1 none.</summary>
    private int CallSquad(PlayContext c, Vector2 mouse)
    {
        _marked.Clear(); var g = c.Marks is { } marks && marks.Under(mouse, _marked, out _) && _marked.Count == 1 ? _marked[0] : Under(c, mouse, out _);
        return g >= 0 && Find(g) is >= 0 and var i && _g[i] is { Side: Side.Humans, Able: > 0, Kind: GroupKind.Squad or GroupKind.Engineers or GroupKind.Medics or GroupKind.Vehicle or GroupKind.Plough } ? g : -1;
    }

    /// <summary>A click on a map with a call in hand (SendFromMap). A right click puts the call away.</summary>
    private bool CallFromMap(PlayContext c, Vector2 to, PlayInput input)
    {
        var aim = CallAim.Of(c); if (input.RightPressed) { CallAway(aim); return false; } if (!aim.Flies) return false; _mapCall = to; _mapTill = _now + MapWait; _mapMore = input.Shift; return MapCall(c, aim);
    }

    /// <summary>What was clicked on the map, given once the rules have answered for that very place: never with any of ours inside a strike (one can't see them there). True: given, or still asking.</summary>
    private bool MapCall(PlayContext c, CallAim aim)
    {
        if (_mapCall is not { } to) return false; if (_hand != Hand.Call || !aim.Flies || c.War is not { } war) { _mapCall = null; return false; }
        CallSquads(c, aim); var strike = aim.Holds(CallKind.Strike); var n = aim.Orders(to, to, -1, _callOrders); var why = n == 0 ? CallAim.OnlySquads : ""; var given = 0; var good = 0UL;
        for (var k = 0; k < n; k++)
        {
            var g = war.GuessCall(_callOrders[k]); if (CallAim.Unanswered(g)) { if (_now < _mapTill) return true; _mapCall = null; Say("No answer"); return false; }
            if (strike && g.Ours > 0) { _mapCall = null; Say(CallAim.OursThere); return false; } if (g.Can) good |= 1UL << k; else if (why == "") why = g.Why;
        }
        for (var k = 0; k < n; k++) if ((good >> k & 1) != 0) { c.Battle.Give(_callOrders[k]); given++; } _mapCall = null; if (why != "") Say(why); if (given == 0) return false; AirBook.Of(c).Stale(); if (!_mapMore) CallAway(aim); return true;
    }

    private void CallAway(CallAim aim) { if (_hand == Hand.Call) _hand = Hand.Free; _callFrom = null; _callDrag = false; _callSquad = -1; _mapCall = null; aim.PutAway(); }

    /// <summary>The hint line with a call in hand.</summary>
    private string CallHelp(CallAim? aim)
    {
        if (aim is null) return ""; if (aim.Holds(CallKind.Strike) || aim.Holds(CallKind.Bombing)) return aim.Holds(CallKind.Strike) ? "Drag a line, or click.  Right click: cancel" : "Drag a line.  Right click: cancel"; if (aim.Holds(CallKind.Cover)) return "Click a place or a squad.  Right click: cancel";
        return aim.Holds(CallKind.Lift) ? aim.SquadN == 0 && !aim.Others ? "Click where supplies go.  Right click: cancel" : "Click where they go.  Right click: cancel" : "Click a place.  Right click: cancel";
    }
}
