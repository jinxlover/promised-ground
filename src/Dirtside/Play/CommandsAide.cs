using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// The AI troop commander in the player's hands (Build 3, item 21). TRACK "aide" OWNS THIS FILE. The rules decide everything (Dirtside.Sim War/Commander.cs); this only gives orders and shows.
// Ctrl+U or the Commander button opens a strip: Advance | Defend, the last choice lit, so Ctrl+U twice keeps it. Advance then asks for one click: the goal (right click or Esc: the default).
// Any order the player gives a squad takes it back; Take all back gives every one back. Guns stay the player's.
public sealed partial class Commands
{
    private static readonly Vector4 Teal = new(0.3f, 0.78f, 0.86f, 0.95f), TealDim = new(0.3f, 0.78f, 0.86f, 0.45f);
    private bool _aideOpen; private int _aideLast = 1; private float _aideAsked = -9; private WarNow _aideNow; private string _aideLine = "", _aideWhy = ""; private int _aideMode, _aideSquads, _aideEngineers = -1;

    /// <summary>Ctrl+U. In a war: the commander's strip, or (open already, squads in hand) the last choice again. In a battle: back to the computer, as before.</summary>
    private void AideKey(PlayContext c)
    {
        if (!_inWar) { if (_chosen.Count == 0) Say("Nobody is selected. Click a soldier or drag a box first"); else { All(c, OrderKind.Auto); Say("The computer commands them again"); } return; }
        if (_aideOpen && _chosen.Count > 0) { AideChoose(c, _aideLast); return; }
        _aideOpen = true; Say(_chosen.Count == 0 ? "The commander. Select squads first to hand them over" : _aideLast == 2 ? "Hand them to the commander: Advance or Defend. Ctrl+U again: Advance" : "Hand them to the commander: Advance or Defend. Ctrl+U again: Defend");
    }

    /// <summary>Advance (2) or Defend (1) chosen for the squads in hand.</summary>
    private void AideChoose(PlayContext c, int mode)
    {
        _aideLast = mode; _aideOpen = false; if (_chosen.Count == 0) { Say("Nobody is selected. Click a soldier or drag a box first"); return; } if (!HasWalkers()) { Say("Guns stay yours: the commander takes squads, Engineers and Sowers"); return; }
        if (mode == 1) AideGive(c, 1, null); else { _hand = Hand.AideGoal; _saidUntil = 0; }
    }

    private void AideAdvance(PlayContext c, Vector2? goal) { _hand = Hand.Free; AideGive(c, 2, goal); }

    /// <summary>Handed over: Auto in a war. X, Z: the goal, or 0, 0 for the commander's own (the Hive if found, else where orbit saw it).</summary>
    private void AideGive(PlayContext c, int mode, Vector2? goal)
    {
        var n = 0; foreach (var k in _chosen)
        {
            if (Find(k) is not (>= 0 and var i) || Guns(_g[i]) || _g[i].Side != Side.Humans) continue; _chase.Remove(k); _lent.Remove(k); _next.RemoveAll(o => o.Group == k); var at = goal ?? Vector2.Zero; c.Battle.Give(new Order(OrderKind.Auto, k, at.X, at.Y, What: mode)); n++;
        }
        if (n == 0) return; c.Deeds.Did(mode == 2 ? "commander advance" : "commander defend");
        Say(mode == 2 ? "The commander has them: Advance. A quarter stay to hold the base line; the rest dig in and creep forward a line at a time. Any order takes a squad back" : "The commander has them: Defend. At the base it digs a base line all round, in depth; elsewhere it holds its lines. Any order takes a squad back");
    }

    /// <summary>Advance asks where to: a click on the ground; right click: the default.</summary>
    private void AideGoal(PlayContext c, PlayInput input)
    {
        if (input.LeftPressed && _at is { } a) { AideAdvance(c, a); Take(input); } else if (input.RightPressed) { AideAdvance(c, null); Take(input); }
    }

    /// <summary>Every squad the commander has is the player's again (a hold-fire order that changes nothing takes each back).</summary>
    private void TakeAllBack(PlayContext c)
    {
        var n = 0; for (var i = 0; i < _n; i++) if (_g[i].Side == Side.Humans && _g[i].Aide > 0 && _g[i].Able > 0) { c.Battle.Give(new Order(OrderKind.HoldFire, _g[i].Number, What: _g[i].HoldsFire ? 1 : 0)); n++; }
        _aideOpen = false; Say(n == 0 ? "The commander has nobody" : "They are all yours again"); c.Deeds.Did("commander take back");
    }

    /// <summary>The goal ring while Advance waits for its click, the strip with its buttons, and one line that says what the commander does and what it waits for.</summary>
    private void DrawAide(PlayContext c, IUi ui)
    {
        if (!_atWar || c.War is not { } war || c.MapOpen) return;
        if (_hand == Hand.AideGoal && _at is { } m) { var r = MathF.Max(3, c.Camera.ViewWidthMetres / 60); ui.Ring(m, r, Teal, 2.5f); ui.Word(m, 3, "Advance towards here", Teal, 15); }
        int squads = 0, engineers = 0; for (var i = 0; i < _n; i++) if (_g[i].Side == Side.Humans && _g[i].Aide > 0 && _g[i].Able > 0) { if (_g[i].Kind == GroupKind.Engineers) engineers++; else squads += Math.Max(1, _g[i].Squads); }
        if (_now - _aideAsked > 0.25f) { _aideAsked = _now; _aideNow = war.War; }
        if (_aideNow.AideMode != 0 && squads + engineers > 0)
        {
            if (_aideMode != _aideNow.AideMode || _aideSquads != squads || _aideEngineers != engineers || !ReferenceEquals(_aideWhy, _aideNow.AideWhy))
            { _aideMode = _aideNow.AideMode; _aideSquads = squads; _aideEngineers = engineers; _aideWhy = _aideNow.AideWhy; _aideLine = $"Commander, {(_aideMode == 2 ? "Advance" : "Defend")}: {squads} {(squads == 1 ? "squad" : "squads")}, {engineers} Engineers. {_aideWhy}"; }
            var at = new Vector2(_ui.X / 2, _stripAt.Y - 52); var wide = _aideLine.Length * 7.4f + 24; ui.Box(at - new Vector2(wide / 2, 3), new Vector2(wide, 24), Dark, 4); c.Labels.Keep(at - new Vector2(wide / 2, 3), new Vector2(wide, 24)); ui.TextAt(at + new Vector2(0, 2), _aideLine, Teal, 15, true);
        }
        if (!_aideOpen) return;
        var place = new Vector2(8 + 4 * 112 + 22 + 8, ui.Size.Y - 468); var none = _chosen.Count == 0 ? "Select squads first" : !HasWalkers() ? "Guns stay yours" : null;
        if (ui.Panel("commander", "Commander", place, new Vector2(3 * 112 + 22, 0), false))
        {
            ui.Call("commander.advance"); if (ui.Button(_aideLast == 2 ? "[Advance]" : "Advance", 108, none)) AideChoose(c, 2); ui.SameLine();
            ui.Call("commander.defend"); if (ui.Button(_aideLast == 1 ? "[Defend]" : "Defend", 108, none)) AideChoose(c, 1); ui.SameLine();
            ui.Call("commander.close"); if (ui.Button("Close", 108)) _aideOpen = false;
            ui.Call("commander.back"); if (ui.Button("Take all back", 200, squads + engineers == 0 ? "The commander has nobody" : null)) TakeAllBack(c);
            ui.Text("Advance: dig in, then a new line further on, again and again. Defend: hold and strengthen. It never builds anything with a price and never makes troops.", TealDim with { W = 0.9f }, 13);
        }
        ui.EndPanel();
    }
}
