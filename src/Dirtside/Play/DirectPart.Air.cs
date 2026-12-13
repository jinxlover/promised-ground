using System.Globalization;
using System.Numerics;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 3.1, 5.6): a Billygoat's chin gun by hand (T, with the mouse on the aircraft or with it in hand). The crew go on flying; the rules (War/
// BattleSim.War.CraftCoverHand.cs) lay the gun toward the look at its own rate, fire it while left is held, and let go when the aircraft lands or is lost. This names it in Steer.Craft and reads SteerNow.Craft (Mode 4).
// T again: from behind and above; T again, or Esc: back. Right narrows the sight. The cross stands where the rules say a round would land, the dot in the middle is where the gun is turning to.
// Online the host has to answer first: T waits for it (interface.json craft.ask), and the view changes only when the gun is really in hand. Nothing is allocated in a frame: the words are made when a number changes.
public sealed partial class DirectPart
{
    /// <summary>The Number of the aircraft whose gun is in hand, and of the one asked for and not answered yet (0 none); how long it may still take, and what the rules said last before it was asked.</summary>
    private int _air, _airAsk; private float _airTill; private string _airOld = "";
    private Vector3 _airTurnA, _airTurnB; // its yaw, nose and roll a tick ago and now: the picture turns it between the two
    private const int Cannon = 22; // a happening's What: a round of the 30 mm (docs/ONLINE.md 16.1)

    /// <summary>T with nobody driven. True: it was about an aircraft (the one under the mouse; with nobody else there, the one in hand).</summary>
    private bool AirEnter(PlayContext c, PlayInput input)
    {
        if (c.War is null || c.Me != Side.Humans) return false; var hand = CraftHand.Of(c); var number = hand.Over; if (number == 0)
        {
            if (hand.Chosen == 0 || c.Pick(input.Mouse, 18) is >= 0 and var under && Find(c, under, out var b) && b.Side == Side.Humans || !input.OverPanel && c.Ground(input.Mouse) is { } ground && GunOrNestAt(c, ground) >= 0) return false; number = hand.Chosen; // a man or a gun of ours under the mouse goes first
        }
        _airAsk = number; _airTill = MathF.Max(0.5f, InterfaceData.Now.Craft.Ask); _airOld = c.Battle.Steering().Why; AirAsks(c, 0); return true;
    }

    /// <summary>Asks for the gun, each frame until the rules have answered: at once here, after a round trip online.</summary>
    private void AirAsks(PlayContext c, float dt)
    {
        if (c.War is not { } war || !CraftHand.Find(c, war, _airAsk, out var a)) { AirNot(c, "Nobody there"); return; }
        _yaw = Wrap(a.Yaw + a.GunYaw); _pitch = AirPitch(a.GunPitch); c.Battle.Steer(new Sim.Steer(-1, Vector2.Zero, _yaw, _pitch, SteerKeys.None, a.ToX, a.ToZ, 1, _airAsk)); var now = c.Battle.Steering(); _airTill -= dt;
        if (now.Craft == _airAsk)
        {
            _now = now; _air = _airAsk; _airAsk = 0; _view = DirectView.First; c.Direct = _view; c.DirectBody = -1; _tremble = _hit = _kill = 0; Scoped = false; _airTurnA = _airTurnB = new(a.Yaw, a.Nose, a.Roll); c.Deeds.Did("direct"); return;
        }
        var fresh = c.Battle is not Net.RemoteWar || now.Why != _airOld || _airTill < InterfaceData.Now.Craft.Ask / 2; /* online the words may still be those of the last time */ if (now.Why is { Length: > 0 } why && fresh) AirNot(c, why); else if (_airTill <= 0) AirNot(c, "No answer");
    }
    private void AirNot(PlayContext c, string why) { _airAsk = 0; c.Battle.Steer(new Sim.Steer(-1, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 0)); Say(why); }
    private void AirLeave(PlayContext c, string why) { _air = 0; Flight.AirPart.HiddenCraft = 0; Leave(c, why); }
    private static float AirPitch(float pitch) => float.IsFinite(pitch) ? Math.Clamp(pitch, -1.4f, 0.5f) : -0.3f;

    /// <summary>Steer, first, once a frame: the gun in hand takes the mouse and every key but the game's own. False: no aircraft is in hand, or asked for, and the rest of Steer goes on.</summary>
    private bool AirHeld(PlayContext c, PlayInput input, string key, float dt)
    {
        if (_air == 0) { if (_airAsk == 0) return false; if (input.Take("Escape")) { AirNot(c, "Cancelled"); return false; } AirAsks(c, dt); return _air != 0; }
        _now = c.Battle.Steering(); if (_now.Craft != _air) { AirLeave(c, _now.Why is { Length: > 0 } why ? why : "Left direct control"); return true; }
        if (input.Take(key)) { if (_view == DirectView.Shoulder) { AirLeave(c, ""); return true; } _view = DirectView.Shoulder; c.Direct = _view; Hand?.Camera.MarkCut(); } if (input.Take("Escape")) { AirLeave(c, ""); return true; }
        var st = Data(c); Keys(c.Map); var per = st.Mouse * MathF.PI / 180 * _fov / MathF.Max(1, st.Fov) * (c.Prefs is { } pf ? pf.LookSpeed / 100 : 1); _yaw = Wrap(_yaw - input.MouseMoved.X * per); _pitch = AirPitch(_pitch - input.MouseMoved.Y * per * (c.Prefs is { InvertLook: true } ? -1 : 1));
        Scoped = input.RightDown; var keys = (input.LeftDown ? SteerKeys.Fire : SteerKeys.None) | (Scoped ? SteerKeys.Scope : SteerKeys.None);
        input.LeftPressed = input.LeftReleased = input.RightPressed = input.RightReleased = false; input.Wheel = 0; input.MiddleDown = false; input.OverPanel = true; input.Held.Remove(_kForward); input.Held.Remove(_kLeft); input.Held.Remove(_kBack); input.Held.Remove(_kRight);
        var p = input.Pressed; var hide = c.Map["hide"]; for (var i = p.Count - 1; i >= 0; i--) if (Array.IndexOf(Through, p[i]) < 0 && p[i] != hide) p.RemoveAt(i);
        c.Battle.Steer(new Sim.Steer(-1, Vector2.Zero, _yaw, _pitch, keys, _now.LandX, _now.LandZ, (byte)_view, _air)); _now = c.Battle.Steering(); if (_now.Craft != _air) AirLeave(c, _now.Why is { Length: > 0 } ended ? ended : "Left direct control"); return true;
    }

    /// <summary>Place: the camera over the gun's ball, looking where he looks, the aircraft itself not drawn (its shadow is); or behind and above it, turning with the look. On the aircraft as it is drawn now, between two ticks.</summary>
    private bool AirPlace(PlayContext c, PlayCamera hand, float blend, float dt)
    {
        if (_air == 0) return false; if (c.War is not { } war || !CraftHand.Find(c, war, _air, out var a)) return true; /* lost this tick: the view stands still until the rules say so */ var st = Data(c); var look = InterfaceData.Now.Craft; var mid = CraftHand.Drawn(a, blend); var forward = Ahead3(_yaw, _pitch); dt = Math.Clamp(dt, 0, 0.1f);
        Ease(Scoped ? st.Truck?.ScopeFov ?? 20 : st.Fov, dt); var lens = Lens.Direct(_fov, st.FarClamp); if (_view == DirectView.Shoulder && !Scoped) { Hold(c, hand, PullIn(c, mid, mid - forward * Math.Clamp(look.Back, 4, 80) + new Vector3(-MathF.Sin(_yaw) * MathF.Sin(_pitch), MathF.Cos(_pitch), -MathF.Cos(_yaw) * MathF.Sin(_pitch)) * look.Up /* the view's own up: it never stands before the cross, also looking straight down */), forward, lens); return true; }
        // the gun's eye, carried by the aircraft's own lean: ahead and up as the rules have them (BattleSim.CraftAxes)
        var t = Math.Clamp(blend, 0, 1); float Between(float from, float to) => from + Wrap(to - from) * t; var (sy, cy) = MathF.SinCos(Between(_airTurnA.X, _airTurnB.X)); var (sn, cn) = MathF.SinCos(Between(_airTurnA.Y, _airTurnB.Y)); var (sr, cr) = MathF.SinCos(Between(_airTurnA.Z, _airTurnB.Z));
        var ahead = new Vector3(sy * cn, sn, cy * cn); var up = new Vector3(-sy * sn, cn, -cy * sn) * cr - new Vector3(cy, 0, -sy) * sr; Flight.AirPart.HiddenCraft = _air; Hold(c, hand, mid + ahead * BattleSim.ChinEye.X + up * BattleSim.ChinEye.Y, forward, lens); return true;
    }

    /// <summary>OnTick: how it turned in this tick; a mark when a round of this gun struck a bug, another when the bug died of it. Its rounds name nobody: those that burst where it points are its.</summary>
    private bool AirTick(PlayContext c)
    {
        if (_air == 0) return false; _airTurnA = _airTurnB; if (c.War is { } war && CraftHand.Find(c, war, _air, out var a)) _airTurnB = new(a.Yaw, a.Nose, a.Roll); var held = Data(c).Held ?? Held0; _struckN = 0; var his = false; var land = new Vector2(_now.LandX, _now.LandZ);
        foreach (ref readonly var h in c.Battle.Happenings)
        {
            if (h.Kind == HappeningKind.Blast) his = h.What == Cannon && Vector2.DistanceSquared(new((float)h.X, (float)h.Z), land) < 15 * 15; else if (his && h.Kind == HappeningKind.Hit && h.Other < 0 && h.What != 255) { _hit = MathF.Max(_hit, held.HitMark); if (_struckN < _struck.Length) _struck[_struckN++] = h.Body; }
        }
        if (_struckN > 0) foreach (ref readonly var h in c.Battle.Happenings) if (h.Kind == HappeningKind.Death && Array.IndexOf(_struck, h.Body, 0, _struckN) >= 0) { _kill = held.KillMark; DirectHud.Kills++; break; } return true;
    }

    // ---- The sight and the block at the bottom left

    private int _airRounds = -1, _airRockets = -1, _airFar = -1; private string _airRoundsWords = "", _airRocketsWords = "", _airFarWords = "", _airHint = ""; private string? _airKey;

    private bool AirHud(PlayContext c, IUi ui)
    {
        if (_air == 0) return false; var size = ui.Size; var mid = size / 2; var bone = Ui.Bone; var dim = bone with { W = 0.5f }; var red = new Vector4(0.95f, 0.18f, 0.12f, 1); var ours = _now.Word == "Ours are there"; var good = _now.Word == "Ready"; var ink = good ? bone : ours || _now.Word == "No rounds" ? red : dim;
        // the cross: where the rules say a round would land; out of its reach: where the gun points
        var land = new Vector2(_now.LandX, _now.LandZ); var off = _now.Word == "Out of its reach"; var line = mid; var there = !off && land != default && ui is Ui { Project: { } project } && project(land, 0.2f, out line); var per = DirectHud.PerRadian(size.Y, _fov); if (!there) line = mid + new Vector2(-Wrap(_now.TurretYaw - _yaw), _pitch - _now.TurretPitch) * per;
        line = Vector2.Clamp(line, new Vector2(12), size - new Vector2(12)); c.Labels.Sight(line); if (there) ui.DashedRing(land, 1.5f, ink with { W = 0.8f }, 2, 12); const float gap = 6; var stroke = Math.Clamp(InterfaceData.Now.Craft.Cross, 3, 40);
        ui.Line2(line + new Vector2(gap, 0), line + new Vector2(gap + stroke, 0), ink, 2); ui.Line2(line - new Vector2(gap, 0), line - new Vector2(gap + stroke, 0), ink, 2); ui.Line2(line + new Vector2(0, gap), line + new Vector2(0, gap + stroke), ink, 2); ui.Line2(line - new Vector2(0, gap), line - new Vector2(0, gap + stroke), ink, 2);
        if (_hit > 0 || _kill > 0) { var mark = (_kill > 0 ? red : bone) with { W = Math.Clamp(MathF.Max(_hit, _kill) * 6, 0, 1) }; for (var k = 0; k < 4; k++) { var d = new Vector2(k is 0 or 3 ? 1 : -1, k < 2 ? 1 : -1); ui.Line2(line + d * 7, line + d * 14, mark, 2); } }
        if (Vector2.DistanceSquared(mid, line) > 16) ui.Box(mid - new Vector2(2), new Vector2(4), _now.OnBearing ? bone : dim, 2); if (Scoped) c.Labels.Sight(mid);
        // the block: rounds, rockets, the word, how far off, the aircraft's health
        var at = new Vector2(24, size.Y - 122); var block = new Vector2(250, 102); ui.Box(at, block, new Vector4(0.05f, 0.05f, 0.05f, 0.55f), 4); c.Labels.Keep(at, block); var said = CultureInfo.InvariantCulture; if (_now.Rounds != _airRounds) { _airRounds = _now.Rounds; _airRoundsWords = _airRounds.ToString(said) + " rounds"; } if (_now.Rockets != _airRockets) { _airRockets = _now.Rockets; _airRocketsWords = _airRockets.ToString(said) + " rockets"; }
        CraftView a = default; var known = c.War is { } war && CraftHand.Find(c, war, _air, out a); var far = !known || off ? -1 : (int)MathF.Round(Vector3.Distance(new(a.ToX, a.ToY, a.ToZ), new(land.X, c.Battle.Ground(land.X, land.Y), land.Y)) / 10) * 10; if (far != _airFar) { _airFar = far; _airFarWords = far < 0 ? "" : far.ToString(said) + " m"; }
        ui.TextAt(at + new Vector2(12, 8), _airRoundsWords, _now.Rounds == 0 ? red : bone, 20); ui.TextAt(at + new Vector2(140, 12), _now.Word, good ? bone : red, 14); ui.TextAt(at + new Vector2(12, 40), _airRocketsWords, dim with { W = 0.9f }, 15); ui.TextAt(at + new Vector2(140, 41), _airFarWords, bone, 14);
        var part = known ? Math.Clamp(a.Health, 0, 1) : 0; var bar = at + new Vector2(12, 76); ui.Box(bar, new Vector2(226, 6), new Vector4(0.12f, 0.11f, 0.10f, 1), 0); ui.Box(bar, new Vector2(226 * part, 6), Palette.Share(part), 0);
        var key = c.Map["direct"]; if (!ReferenceEquals(key, _airKey)) { _airKey = key; _airHint = $"hold left: fire  right: sight  {KeyMap.Shown(key)} view  Esc leave"; } var hint = new Vector2(24, at.Y - 26); c.Labels.KeepWords(ui, hint, _airHint, 13); ui.TextAt(hint, _airHint, dim, 13); DirectHud.Said(ui, _said, _saidFor, c.Labels); return true;
    }
}
