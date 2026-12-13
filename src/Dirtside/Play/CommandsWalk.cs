using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.2 (track v032-guns, G04; plan E:/Dirtside-data/v032-prep/plan-v032-guns.md 1.3). The aim's three shapes while G is in hand: Z field (the block, as before), C walk (drag the front,
// then click where it ends: the steps between), V hold line (drag where the shells fall; the guns wait laid until bugs cross the trip line). Also the Sower's and the howitzer tank's
// Hold: V while their fire click is armed (or the Hold line button). The marks on the ground for each shape are drawn here for CommandsDraw.cs. Words are made once.
public sealed partial class Commands
{
    private enum AimShape : byte { Field, Walk, Hold }
    /// <summary>The shape of the aim in hand; a Walk's steps as the second click sets them; the Sowers' / howitzer tanks' fire click armed as a Hold.</summary>
    private AimShape _aimShape; private int _walkSteps = 1; private bool _holdArmed, _walkPast;
    /// <summary>G21: the vehicles' fire click was armed with Shift+G: the Oxen in hand fire smoke rounds (the Sowers and howitzer tanks carry none, and fire as with G).</summary>
    private bool _missionSmoke;
    private const string WalkOnGround = "Walk: on the ground", HoldSaid = "Holding a line", WalkSaid = "Walking fire", SmokeFieldOnly = "Smoke: field only", FieldSaid = "Field", WalkShapeSaid = "Walk",
        HoldShapeSaid = "Hold line", MissionSaid = "Fire" /* v0.3.3 (v033-panel): one word for G everywhere */, NoGunsSaid = "No guns left", WalkEndHelp = "Click where the walk ends.  Right click: cancel", HoldWord = "Holding",
        WalkDrawHelp = "Let go, then click where the walk ends.  Right click: cancel";
    private static readonly string[] ShapeIcons = ["order.fire", "order.walk", "order.holdline"];

    /// <summary>Contract hook (CommandsV032.cs), in Press before the formation keys (Ctrl, Alt and the build bar are already out): while aiming, the shape keys; while the Sowers' or the
    /// howitzer tank's fire click is armed, aim.hold turns it into a Hold and back.</summary>
    partial void AimShapeKeys(PlayContext c, PlayInput input)
    {
        var m = c.Map;
        if (_hand is Hand.Aim or Hand.Draw or Hand.Sure or Hand.WalkEnd)
        {
            if (input.Take(m["aim.field"])) SetShape(AimShape.Field); else if (input.Take(m["aim.walk"])) SetShape(AimShape.Walk); else if (input.Take(m["aim.hold"])) SetShape(AimShape.Hold);
            return;
        }
        if (_hand is Hand.Move or Hand.Armed && _armedKind == OrderKind.FireMission && input.Take(m["aim.hold"])) { _holdArmed = !_holdArmed; Say(_holdArmed ? HoldShapeSaid : MissionSaid); return; }
        // v0.3.3 (v033-panel, H05): nothing aimed, and nobody in hand who takes a formation: C and V do what the corner letters on the Walk and Hold line buttons say. Guns in hand
        // (alone, or with gun vehicles, as G picks): C opens their aim as a Walk, V as a Hold line. Only Sowers and howitzer tanks: V arms their fire click as a Hold (an Ox holds no
        // line, so with one among them V stays Ring). Anyone who takes a formation in hand (squads, Engineers, the Construction Vehicle, loose men, labourers, transports): formations.
        if (_hand != Hand.Free || !NoFormers()) return;
        if (GunsChosen())
        {
            var walk = input.Pressed.Contains(m["aim.walk"]); var hold = !walk && input.Pressed.Contains(m["aim.hold"]); if (!walk && !hold) return; input.Take(walk ? m["aim.walk"] : m["aim.hold"]);
            if (!AnyGuns()) { Say(NoGunsSaid); return; } OpenAim(c, walk ? AimShape.Walk : AimShape.Hold, walk ? "order walk" : "order holdline"); Say(walk ? WalkShapeSaid : HoldShapeSaid); return;
        }
        if (OnlyLineHolders(c) && input.Take(m["aim.hold"])) { FireMission(c); _holdArmed = true; c.Deeds.Did("order holdline"); Say(HoldShapeSaid); }
    }

    /// <summary>v0.3.3 (v033-panel): nobody in hand who takes a formation (CommandsOrders.cs Form re-forms squads and Engineers): no squad, Engineers or Construction Vehicle chosen,
    /// no loose men, labourers or transports. Read over the groups, no garbage.</summary>
    private bool NoFormers()
    {
        if (_menN > 0 || _truckN > 0 || _workers || _chosen.Count == 0) return false;
        for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number) && _g[i].Kind is GroupKind.Squad or GroupKind.Engineers or GroupKind.Medics or GroupKind.Plough) return false; return true;
    }
    /// <summary>v0.3.3 (v033-panel): a gun group (howitzers or mortars) is in hand.</summary>
    private bool GunsChosen() { for (var i = 0; i < _n; i++) if (Guns(_g[i]) && _chosen.Contains(_g[i].Number)) return true; return false; }
    /// <summary>v0.3.3 (v033-panel): every group in hand is a Sower or a howitzer tank (the vehicles with a Hold line), and there is one.</summary>
    private bool OnlyLineHolders(PlayContext c)
    {
        var any = false; for (var i = 0; i < _n; i++) { if (!_chosen.Contains(_g[i].Number)) continue; if (_g[i].Kind != GroupKind.Vehicle || VehicleOf(c, _g[i].Number) is not (1 or 2)) return false; any = true; } return any;
    }

    /// <summary>The aim's shape changes; smoke is a Field only. A Walk's end in hand goes back to drawing its front.</summary>
    private void SetShape(AimShape s)
    {
        if (_smoke && s != AimShape.Field) { Say(SmokeFieldOnly); return; } if (s == _aimShape) return; _aimShape = s; _walkSteps = 1;
        if (_hand is Hand.WalkEnd or Hand.Sure) { _hand = Hand.Aim; _from = null; _fires.Clear(); } Say(s switch { AimShape.Walk => WalkShapeSaid, AimShape.Hold => HoldShapeSaid, _ => FieldSaid });
    }

    /// <summary>The panel's Walk and Hold line buttons for the guns: the aim opens in that shape.</summary>
    private void OpenAim(PlayContext c, AimShape s, string deed) { _smoke = false; _hand = Hand.Aim; _from = null; _saidUntil = 0; _aimShape = s; _walkSteps = 1; c.Deeds.Did(deed); }

    /// <summary>Artillery: the line is drawn (or clicked). A Walk's front: next, where it ends; any other shape fires as before.</summary>
    private void DrawnFire(PlayContext c, Vector2? to)
    {
        if (_smoke || _aimShape != AimShape.Walk) { Fire(c, to); return; }
        _walkSteps = 1; if (to is { } t) Aim(c, t); var can = false; var why = "No guns"; foreach (var o in _fires) { var g = c.Battle.Guess(o); if (g.Can) can = true; else why = g.Why; }
        if (!can) { Say(why); _hand = Hand.Aim; _from = null; return; } _hand = Hand.WalkEnd; _walkPast = false;
    }

    /// <summary>Contract hook (CommandsV032.cs), Hand.WalkEnd each frame: the mouse away from the guns sets how many steps the walk makes (walk.step apart, at most what the barrels
    /// and the reach allow: held there, grey); a left click gives it; right click puts it away.</summary>
    partial void WalkEndHand(PlayContext c, PlayInput input)
    {
        if (input.RightPressed) { _hand = Hand.Free; _fires.Clear(); Take(input); return; } if (_fires.Count == 0) { _hand = Hand.Aim; return; }
        var most = c.Battle is IChanging { Data: { } d } ? Math.Max(1, d.Walk.Most) : 12; var probe = c.Battle.Guess(_fires[0] with { What = most }); var steps = 1; _walkPast = false;
        if (probe.Steps > 1 && _at is { } m)
        {
            var mid = probe.Mark.Mid; var dir = new Vector2(probe.EndX, probe.EndZ) - mid; var len = dir.Length();
            if (len > 0.1f) { dir /= len; var each = len / (probe.Steps - 1); var want = (int)MathF.Round(Vector2.Dot(m - mid, dir) / each) + 1; steps = Math.Clamp(want, 1, probe.Steps); _walkPast = want > probe.Steps; }
        }
        if (steps != _walkSteps) { _walkSteps = steps; for (var k = 0; k < _fires.Count; k++) _fires[k] = _fires[k] with { What = steps }; }
        if (input.LeftPressed) { Take(input); Fire(c, null); }
    }

    /// <summary>Shoot: the walkers in hand when a Walk is given follow it, walk.follow metres behind the falling line.</summary>
    private void FollowWalk(PlayContext c, int guns)
    {
        var n = 0; for (var i = 0; i < _n; i++) { if (!_chosen.Contains(_g[i].Number) || !Mine(_g[i]) || Guns(_g[i]) || _g[i].Kind is not (GroupKind.Squad or GroupKind.Engineers or GroupKind.Medics or GroupKind.Vehicle)) continue; Give(c, new Order(OrderKind.Follow, _g[i].Number, What: guns)); n++; }
        Say(WalkSaid); if (n > 0) c.Deeds.Did("order walk follow");
    }

    /// <summary>SendFireMission with the Hold armed: each Sower and howitzer tank in hand lays a Hold line on the spot or the line (the Ox holds none).</summary>
    private void HoldMission(PlayContext c, Vector2 a, Vector2 b)
    {
        var n = 0; for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number) && _g[i].Kind == GroupKind.Vehicle && VehicleOf(c, _g[i].Number) is 1 or 2) { Give(c, new Order(OrderKind.FireHold, _g[i].Number, a.X, a.Y, b.X, b.Y)); n++; }
        _holdArmed = false; if (n == 0) { Say(GunPitsAndRacks); return; } _sent = (a + b) / 2; _sentAt = _now; _sentWar = true; Say(HoldSaid);
    }
    private const string GunPitsAndRacks = "Guns, Sowers and howitzer tanks only", ShellCrew = "Crew's choice", ShellPierce = "Piercing", ShellBlast = "Blast", ShellSmoke = "Smoke", ShellChanging = "Changing shells";

    /// <summary>The kind the Oxen in hand load (VehicleNow.ShellWant of the vehicle each rides, found as VehicleOf finds it; machine cards shown or not): 0 the crew's choice, 1 piercing,
    /// 2 blast, 3 smoke; -1 none in hand, or they differ.</summary>
    private int OxWant(PlayContext c)
    {
        if (_now - _vehNowAt > 0.5f && c.War is { } w) { _vehNowAt = _now; _vehNowN = w.CopyVehicles(_vehNow); }
        VehicleOf(c, 0); var want = -1; // the pairs made fresh first (twice a second), so none change under the loop; each crewman of an Ox gives the same answer
        for (var k = 0; k < _ridePairs; k++)
        {
            var g = _rideGroup[k]; if (!_chosen.Contains(g) || VehicleOf(c, g) != 3 || VehicleNowOf(_rideBody[k]) is not { } v) continue;
            if (want < 0) want = v.ShellWant; else if (want != v.ShellWant) return -1;
        }
        return want;
    }

    /// <summary>A shell switch on the Ox's panel: that kind from now on; the lit one again: back to the crew's choice.</summary>
    private void ShellClick(PlayContext c, int kind)
    {
        var what = OxWant(c) == kind ? 0 : kind; var n = 0; for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number) && _g[i].Kind == GroupKind.Vehicle && VehicleOf(c, _g[i].Number) == 3) { Give(c, new Order(OrderKind.Shell, _g[i].Number, What: what)); n++; }
        if (n == 0) return; _vehNowAt = -9; Say(ShellWord(what)); c.Deeds.Did("order shell");
    }

    /// <summary>The kind's word: the crew's choice, piercing, blast, smoke.</summary>
    private static string ShellWord(int kind) => kind switch { 1 => ShellPierce, 2 => ShellBlast, 3 => ShellSmoke, _ => ShellCrew };
    /// <summary>The Ox's card: the kind its crew load, or "Changing shells" while the round in the breech is changed (VehicleNow.Loaded 0).</summary>
    private static string OxCardWord(in VehicleNow v) => v.Loaded == 0 ? ShellChanging : ShellWord(v.ShellWant);

    /// <summary>A panel button of the guns lit: the aim's shape in hand (Walk, Hold line), the Sowers' armed Hold, the Ox's shell kind.</summary>
    private bool GunsLit(PlayContext c, string name)
    {
        var aiming = _hand is Hand.Aim or Hand.Draw or Hand.Sure or Hand.WalkEnd && !_smoke;
        switch (name)
        {
            case "order.walk": return _kind == PanelKind.Guns && aiming && _aimShape == AimShape.Walk;
            case "order.holdline": return _kind == PanelKind.Guns ? aiming && _aimShape == AimShape.Hold : _hand is Hand.Move or Hand.Armed && _armedKind == OrderKind.FireMission && _holdArmed;
            case "order.shell_pierce": return _kind == PanelKind.Tank && OxWant(c) == 1;
            case "order.shell_blast": return _kind == PanelKind.Tank && OxWant(c) == 2;
            case "order.shell_smoke": return _kind == PanelKind.Tank && OxWant(c) == 3;
            default: return false;
        }
    }

    // ---- The marks (CommandsDraw.cs Fires, Aiming, MissionMarks)

    private static bool HasTrip(in FireNow f) => f.TripX != 0 || f.TripZ != 0 || f.TripToX != 0 || f.TripToZ != 0;

    /// <summary>A Hold's trip line on the ground: dashed, with a short peg every 10 m pointing the way the bugs come from.</summary>
    private static void Trip(IUi ui, in FireNow f, Vector4 colour, float width)
    {
        Vector2 a = new(f.TripX, f.TripZ), b = new(f.TripToX, f.TripToZ); var ab = b - a; var len = ab.Length(); if (len < 0.5f || !float.IsFinite(len)) return; var along = ab / len; var out_ = new Vector2(along.Y, -along.X);
        var dashes = Math.Clamp((int)(len / 2), 1, 200); for (var k = 0; k < dashes; k += 2) ui.Line(a + along * (len * k / dashes), a + along * (len * (k + 1) / dashes), colour, width);
        for (var d = 0f; d <= len + 0.01f; d += 10) { var p = a + along * d; ui.Line(p, p + out_ * 1.6f, colour, width); }
    }

    /// <summary>A Walk's later steps, faint, and an arrow from this step to where the last lands.</summary>
    private static void WalkAhead(IUi ui, in LandMark first, int stepsLeft, Vector2 end, Vector4 colour)
    {
        if (stepsLeft <= 0 || !(first.Wide + first.Deep > 0)) return; var dir = end - first.Mid; var len = dir.Length(); if (len < 0.5f) return; dir /= len; var each = len / stepsLeft;
        for (var k = 1; k <= stepsLeft && k <= 24; k++) Mark(ui, first with { Mid = first.Mid + dir * (each * k) }, colour with { W = colour.W * 0.35f }, 1.5f, true);
        var tip = end; var from = first.Mid + dir * MathF.Min(len, first.Deep * 0.5f + 1); ui.Line(from, tip, colour, 2); var side = new Vector2(-dir.Y, dir.X); var head = MathF.Max(2, MathF.Min(6, len * 0.1f));
        ui.Line(tip, tip - dir * head + side * head * 0.5f, colour, 2); ui.Line(tip, tip - dir * head - side * head * 0.5f, colour, 2);
    }

    private int _stepsWas = -1, _stepSecs = -1; private string _stepsWords = "";
    /// <summary>"9 steps, 3 min": made again only when it changes.</summary>
    private string StepsWords(PlayContext c, int steps)
    {
        var secs = (int)MathF.Round(steps * (c.Battle is IChanging { Data: { } d } ? d.Walk.Seconds : 21)); if (steps == _stepsWas && secs == _stepSecs) return _stepsWords; _stepsWas = steps; _stepSecs = secs;
        var time = secs >= 90 ? $"{(int)MathF.Round(secs / 60f)} min" : $"{secs} s"; return _stepsWords = steps == 1 ? $"1 step, {time}" : $"{steps} steps, {time}";
    }

    /// <summary>By the cursor while aiming: the three shapes' small pictures, the one in hand lit.</summary>
    private void ShapePictures(IUi ui)
    {
        if (ui is not Ui u || _smoke) return; var at = _mouse + new Vector2(18, 22);
        for (var k = 0; k < ShapeIcons.Length; k++) { var lit = (int)_aimShape == k; u.Icon(ShapeIcons[k], at + new Vector2(k * 24, 0), 20, lit ? Vector4.One : new Vector4(1, 1, 1, 0.35f)); }
    }

    private string _shapeHelpWalk = "", _shapeHelpHold = ""; private string? _helpField, _helpWalk, _helpHold;
    /// <summary>The help line for a Walk's or a Hold's aim, with the shape keys the player set; made again only when they change.</summary>
    private string ShapeHelp()
    {
        string f = _map["aim.field"], w = _map["aim.walk"], h = _map["aim.hold"];
        if (!ReferenceEquals(f, _helpField) || !ReferenceEquals(w, _helpWalk) || !ReferenceEquals(h, _helpHold))
        {
            (_helpField, _helpWalk, _helpHold) = (f, w, h); string F = KeyMap.Shown(f), W = KeyMap.Shown(w), H = KeyMap.Shown(h);
            _shapeHelpWalk = $"Walk: drag its front.  {F} field  {H} hold line  Esc or right click: cancel"; _shapeHelpHold = $"Hold line: drag where the shells fall.  {F} field  {W} walk  Esc or right click: cancel";
        }
        return _aimShape == AimShape.Walk ? _shapeHelpWalk : _shapeHelpHold;
    }
}
