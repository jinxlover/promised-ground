using System.Numerics;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// Build 4, items 1 and 2 (the owner: direct control the same as Call to Arms; the howitzer tank aimed its way). The picture and the hands; the rules are BattleSim.Steer.cs.
/// <para>T cycles three views. A man: first person, over the shoulder, back to commanding. The Ox: the gunner's sight (it looks along its gun), a chase camera,
/// back. The howitzer tank and (Build 5) the Sower: the top-down aim view, a chase camera, back. The Sower's aim view: rings, the landing oval (red when ours are near it), held left
/// ripples, Space puts the legs down or up, right-drag moves the view; the camera trembles a little with each rocket. Esc also leaves. v0.1.1 (item 10): T takes the man (or vehicle) under the cursor if he is ours, else the man in hand, else a random man of the first squad in
/// hand (a vehicle's crew: the vehicle). Every vehicle kind is driven: the cargo truck and the Construction Vehicle drive; the Sower, the Ox and the howitzer tank drive, aim and fire.</para>
/// <para>v0.1.1 (item 10): every key below but Esc is the player's (KeyMap.Direct, the Keys page: c.Map["direct.forward"] and the rest); the defaults are named. 1-9 no longer switch men.
/// A man: mouse look, W A S D, left fire, right aims down the sights, Shift sprint, C crouch, Z prone (each a toggle), R reload, G grenade, Space vault, the wheel or Q the
/// launcher's tube, the middle button held shows where the squad would stand at the crosshair and sends it there on release. A vehicle: W A S D
/// drive, the mouse aims, left fire, right the scope. The howitzer tank's aim view: the cursor on the ground is the aim point, right-drag moves the view while the gun keeps
/// following the cursor, left fires (only once stopped and settled: the rules say Settling / Ready / Turning / Loading).</para>
/// <para>Feel: the look is the picture's own, at full frame rate, and goes to the rules every frame; the body's place is predicted from the keys and eased back to the rules' place
/// (steer.predictEase). The hands are latched before the next tick is stepped ahead (PlayApp calls <see cref="Steer"/> before every other part, then <see cref="Place"/> after the
/// rules have stepped). While driving the cursor is caught (raw motion), speed is 1x (pause still works: P or Pause), commands stand down, and every key but the game's own
/// (pause, F10, F11, F12) is direct control's. A driven man thrown by a blast is followed through the air, then the view jumps to the man the rules gave the hand to.</para>
/// </summary>
public sealed partial class DirectPart : IPlayPart // v0.3.4 (contract): partial, so v034-sky and v034-thatch draw their sights from their own files (DirectPart.V034.cs)
{
    private enum Ride : byte { Man, Truck, GunTank, Tank, /* Build 5 (C4, vehicles-wire): the Plough, driven with its arm stowed: the cab's view, the chase camera */ Plough, /* v0.1.1 (item 10): a cargo truck, the same views */ Cargo,
        /* v0.3.2 (v032-guns, G06): a gun pit by hand (the aim view, then low behind the gun); a machine gun nest (the gunner's sight at a bunker's slit or on a trench's lip) */ Pit, Nest,
        /* v0.3.4 (contract): a sky mount by hand (SteerNow Mode 3): v034-sky's Sky gun, v034-thatch's Thatch (its body named "thatch") */ Sky, Thatch }
    /// <summary>The keys that still reach the game while driving: pause, hide, full screen, the developer's and the problem report.</summary>
    public static readonly string[] Through = ["P", "Pause", "F11", "F12", "F9"]; // and the hide key, whichever the player set (Update): F10 itself passes only while it hides
    /// <summary>What each key does while driving by default (CONTROLS.md, direct control): KeyMap.Direct's keys, then Esc and P. No key does two things; T (or the player's own "direct" key)
    /// cycles, Esc leaves. v0.1.1 (item 10): the player may change every one but Esc and P on the Keys page; <see cref="Steer"/> reads the map, not this list. No 1-9.</summary>
    public static readonly (string Key, string What)[] Own = [.. KeyMap.Direct.Select(d => (d.Classic, d.Says)), ("Escape", "leave"), ("P", "pause")];
    private const float Thrown = 3, Said = 3.5f;
    /// <summary>v0.1.2 (kills W3): the man a bug took while the player drove him (-1 none), and how much longer the view stays on him (s, at most Taken: then the next man, as when he dies).</summary>
    private int _taken = -1; private float _takenFor; private const float Taken = 3.2f;

    private readonly PostGuess[] _ghosts = new PostGuess[64]; private readonly int[] _men = new int[9], _slots = new int[9]; private readonly float[] _health = new float[9]; private readonly DirectHud _hud = new(); private readonly DirectAim.Words _words = new();
    private DirectView _view; private Ride _ride; private int _body = -1, _index = -1, _group = -1, _gunner = -1, _menN, _lit = -1, _ghostN, _thrown = -1, _refresh;
    private float _yaw, _pitch, _walk = 1.7f, _run = 4.6f, _saidFor, _thrownFor, _flung, _hit, _fov = 70, _health1 = 1; private bool _crouch, _prone, _ordering, _middle, _placed; private SteerKeys _edge;
    private Vector2 _eye, _aim, _order, _mouse; private Vector2? _cursor; private Vector3 _at, _forward; private string _said = ""; private SteerNow _now = SteerNow.Nobody;
    /// <summary>Build 5 (the Sower): how much the camera trembles (1 just after a rocket left, easing to 0), the shake last put on the commander's camera (taken off again next frame),
    /// whether ours stand near where the salvo falls or in the back-blast (worked out each tick), and a small hash for the tremble.</summary>
    private float _tremble, _shakeYaw, _shakePitch; private bool _oursNear, _behind; private uint _wobble = 1;
    // Build 5 (fp W1, the AAA feel): the recoil the rules put on his aim as the picture shows it (eased), the view's shake on a shot, the eye's height (eased between stances),
    // his shots so far (each kicks the held rifle), the kill mark, the bugs his rounds struck this tick (a kill mark when one of them died), Shift as it was, the keys sent last.
    private Vector2 _kick, _shake; private float _eyeH = float.NaN, _kill, _eyepiece; private int _shots, _struckN; private readonly int[] _struck = new int[32]; private bool _shiftWas; private SteerKeys _sent; private Dice _dice = new(0x5EED);
    /// <summary>v0.1.1 (item 10): direct control's keys as the player set them (KeyMap.Direct), read once a frame.</summary>
    private string _kForward = "W", _kBack = "S", _kLeft = "A", _kRight = "D", _kSprint = "Shift", _kCrouch = "C", _kProne = "Z", _kReload = "R", _kGrenade = "G", _kVault = "Space", _kTube = "Q";

    public DirectPart(PlayContext c) { }
    public string Name => "Direct control";
    public int Order => 1;

    /// <summary>The player's camera hand; PlayApp sets it.</summary>
    public PlayCamera? Hand { get; set; }
    /// <summary>The cursor should be caught (first person, over the shoulder, a vehicle's views; not the aim view, which points with it).</summary>
    public bool WantsCursor => _view is DirectView.First or DirectView.Shoulder;
    /// <summary>What the rules said last about the driven body.</summary>
    public SteerNow Now => _now;

    private static BattleData.SteerData Data(PlayContext c) => c.Battle is IChanging { Data.Steer: { } s } ? s : Own0;
    private static readonly BattleData.SteerData Own0 = new();
    /// <summary>The Ox's numbers (war.json "battleTank"): its scope, its gun's dip and rise, its muzzle.</summary>
    private static BattleData.BattleTankData Ox(PlayContext c) => c.Battle is IChanging { Data.BattleTank: { } t } ? t : Ox0;
    private static readonly BattleData.BattleTankData Ox0 = new();

    /// <summary>The parts' own Update: nothing; PlayApp calls <see cref="Steer"/> itself, first, with the real hands (direct control comes before the hidden interface and every other part).</summary>
    public void Update(PlayContext c, PlayInput input) { }

    /// <summary>Once a frame, between steps, before every other part: T, Esc, the look and the keys, sent to the rules as one <see cref="Sim.Steer"/>.</summary>
    public void Steer(PlayContext c, PlayInput input)
    {
        var dt = Math.Clamp(input.Dt, 0, 0.1f); if (_saidFor > 0) _saidFor -= dt; if (_tremble > 0) _tremble = MathF.Max(0, _tremble - dt * 3); if (_hit > 0) _hit -= dt; if (_kill > 0) _kill -= dt; if (_flung > 0) _flung -= dt; _mouse = input.Mouse;
        if (Hand is { } hand) hand.Grabbing = false; var key = c.Map["direct"]; AnswersAge(c, dt); if (AirHeld(c, input, key, dt)) return; // v0.3.10 (v0310-hand, DirectPart.Ask.cs, DirectPart.Air.cs): an aircraft's gun in hand
        if (_view == DirectView.None)
        {
            if (!c.BugsPlayed /* v0.2.1: no direct control of bugs */ && !input.Ctrl && !input.Alt && !c.BarOpen && !c.MakeLetters /* v0.3.4 (v034-hand, B29): a making building in hand makes on T */ && input.Pressed.Contains(key)) { input.Take(key); if (_airAsk != 0 || _manAsk >= 0 || AirEnter(c, input)) return; /* v0.3.10 (v0310-hand): still asking, or it is an aircraft's: AirHeld goes on with it */ Enter(c, input); } else ManHeld(c, input, dt); // v0.3.10 (v0310-hand): online: whom he pressed T on, until the host has answered
            if (_view == DirectView.None) return;
        }
        _now = c.Battle.Steering();
        if (_now.Body < 0) { Leave(c, _now.Why.Length > 0 ? _now.Why : "Left direct control"); return; }
        if (_now.Body != _body) Adopt(c, _now.Body, true);
        if (_ride == Ride.Nest && _now.Mode != 2) { _ride = Ride.Man; _view = DirectView.First; c.Direct = _view; Roster(c); } // v0.3.2 (v032-guns): the gun lifted off the lip: he is himself again
        if (input.Take(key)) { Cycle(c); if (_view == DirectView.None) return; }
        if (input.Take("Escape")) { Leave(c, ""); return; }
        var st = Data(c); var p = input.Pressed; Keys(c.Map);
        // The look: the mouse turns him (a yaw that grows turns him left, so the mouse to the right takes it down), slower through a narrow lens.
        if (WantsCursor)
        {
            var per = st.Mouse * MathF.PI / 180 * _fov / MathF.Max(1, st.Fov) * (c.Prefs is { } pf ? pf.LookSpeed / 100 : 1); _yaw = Wrap(_yaw - input.MouseMoved.X * per); _pitch = Math.Clamp(_pitch - input.MouseMoved.Y * per * (c.Prefs is { InvertLook: true } ? -1 : 1), -1.3f, 1.3f); // v0.1.2 (rtsui, B13 gap 43): look speed and invert
            if (_ride == Ride.Tank) { var o = Ox(c); _pitch = Math.Clamp(_pitch, -o.PitchDown * MathF.PI / 180, o.PitchUp * MathF.PI / 180); } // the Ox's gun dips and rises only so far (the rules hold it there too)
            if (_ride is Ride.Sky or Ride.Thatch && _now.Least > 0) _pitch = Math.Clamp(_pitch, _now.Least, 85 * MathF.PI / 180); // v0.3.4 (contract): a sky mount never lays below its least (the rules hold it there too)
            if (_ride == Ride.Nest && _now.ArcHalf > 0) { _yaw = Wrap(_now.ArcMid + Math.Clamp(Wrap(_yaw - _now.ArcMid), -_now.ArcHalf, _now.ArcHalf)); var nestPitch = Math.Clamp((st.Nest ?? Nest0).Pitch, 1, 89) * MathF.PI / 180; _pitch = Math.Clamp(_pitch, -nestPitch, nestPitch); } // v0.3.2 (v032-guns): the nest turns only across its arc (the rules hold it there too)
        }
        float Axis(string a, string b) => (input.Held.Contains(a) ? 1 : 0) - (input.Held.Contains(b) ? 1 : 0);
        var move = new Vector2(Axis(_kRight, _kLeft), Axis(_kForward, _kBack));
        SteerKeys keys = SteerKeys.None;
        if (_ride == Ride.Man)
        {
            // Build 5 (fp W1): crouch while sprinting slides (the rules: held.slide) and leaves him crouched; Shift held on doesn't stand him up again, a new press of it does.
            var sprint = input.Held.Contains(_kSprint); var sprintHeld = sprint && move.Y > 0; var shiftNew = sprint && !_shiftWas; _shiftWas = sprint;
            if (sprintHeld && !_crouch && !_prone && p.Contains(_kCrouch)) { _edge |= SteerKeys.Slide; keys |= SteerKeys.Sprint; _crouch = true; _prone = false; }
            else
            {
                if (p.Contains(_kCrouch)) { _crouch = !_crouch; _prone = false; } if (p.Contains(_kProne)) { _prone = !_prone; _crouch = false; }
                if (sprintHeld && (!_crouch && !_prone || shiftNew)) { keys |= SteerKeys.Sprint; _crouch = _prone = false; } // sprinting stands him up
            }
            if (_crouch) keys |= SteerKeys.Crouch; if (_prone) keys |= SteerKeys.Prone;
            if (p.Contains(_kGrenade)) _edge |= SteerKeys.Grenade; if (p.Contains(_kVault)) _edge |= SteerKeys.Vault; if (p.Contains(_kTube) || input.Wheel != 0) _edge |= SteerKeys.NextWeapon;
            SendSquad(c, input.MiddleDown);
        }
        if (_ride == Ride.Pit && p.Contains(_kTube) || _ride == Ride.Tank && (p.Contains(_kTube) || input.Wheel != 0)) _edge |= SteerKeys.NextWeapon; // v0.3.2 (v032-guns): the pit's plain or smoke shells; the Ox's shell kind
        if (_ride == Ride.Nest && p.Contains(_kVault)) _edge |= SteerKeys.Vault; // v0.3.2: Space lifts the gun off the lip
        if (p.Contains(_kReload)) _edge |= SteerKeys.Reload;
        if (_ride == Ride.Truck && p.Contains(_kVault)) _edge |= SteerKeys.Legs; // Build 5: the Sower's legs up or down (sower W3) on the Vault key; held left already fires (the ripple)
        if (_view == DirectView.Aim)
        {
            // The howitzer tank's aim view: the cursor on the ground is the aim point; the right button drags the view (PlayCamera), the gun keeps following the cursor.
            _cursor = input.OverPanel ? null : c.Ground(input.Mouse); _aim = DirectAim.AimAt(_cursor, _aim); _yaw = MathF.Atan2(_aim.X - _eye.X, _aim.Y - _eye.Y);
            Scoped = false; if (input.LeftDown && !input.OverPanel) keys |= SteerKeys.Fire; if (Hand is { } h) h.Grabbing = true;
            input.LeftPressed = input.LeftReleased = input.RightPressed = input.RightReleased = false;
        }
        else
        {
            Scoped = input.RightDown && _ride != Ride.GunTank; /* the howitzer tank has no scope: its chase camera stays */ if (input.LeftDown) keys |= SteerKeys.Fire; if (Scoped) keys |= SteerKeys.Scope;
            if (_ride is Ride.GunTank or Ride.Tank) _aim = Ahead(c, 400); else if (_ride == Ride.Truck) _aim = Ahead(c, MathF.Max(400, _now.Reach + 100)); // the chase camera's aim: the ground at the crosshair
            input.LeftPressed = input.LeftReleased = input.RightPressed = input.RightReleased = false; input.Wheel = 0; input.MiddleDown = false; input.OverPanel = true; // nothing else answers the mouse
        }
        input.Held.Remove(_kForward); input.Held.Remove(_kLeft); input.Held.Remove(_kBack); input.Held.Remove(_kRight); // the driving keys drive the body, never the commander's view
        // Every key but the game's own is direct control's while driving.
        var hide = c.Map["hide"]; for (var i = p.Count - 1; i >= 0; i--) if (Array.IndexOf(Through, p[i]) < 0 && p[i] != hide) p.RemoveAt(i); // the hide key as the player set it (b4-gaps)
        c.Battle.Steer(new Sim.Steer(_body, move, _yaw, _pitch, keys | _edge, _aim.X, _aim.Y, (byte)_view)); _edge = SteerKeys.None; _sent = keys;
        _now = c.Battle.Steering(); if (_now.Body < 0) Leave(c, _now.Why.Length > 0 ? _now.Why : "Left direct control");
    }

    /// <summary>v0.1.1 (item 10): direct control's keys from the player's map (the Keys page), and the HUD's key hints with them. No garbage: the map hands back its own strings.</summary>
    private void Keys(KeyMap map)
    {
        _kForward = map["direct.forward"]; _kBack = map["direct.back"]; _kLeft = map["direct.left"]; _kRight = map["direct.right"]; _kSprint = map["direct.sprint"]; _kCrouch = map["direct.crouch"];
        _kProne = map["direct.prone"]; _kReload = map["direct.reload"]; _kGrenade = map["direct.grenade"]; _kVault = map["direct.vault"]; _kTube = map["direct.tube"]; _hud.Keys(map);
    }

    /// <summary>After the rules have stepped this frame: the camera at the body (predicted, eased), the lens, his own body hidden in first person. Blend: how far the picture is between the last two ticks.</summary>
    public void Place(PlayContext c, float blend, float dt)
    {
        var hand = Hand; Crowd.CrowdPart.HiddenBody = -1; Crowd.HeldView.Hands.On = false; _eyepiece = 0; Flight.AirPart.HiddenCraft = 0; if (hand is null) return; if (AirPlace(c, hand, blend, dt)) return; // v0.3.10 (v0310-hand)
        if (_view == DirectView.None || _body < 0) { if (_placed) { hand.LetGo(); _placed = false; } return; }
        var st = Data(c); dt = Math.Clamp(dt, 0, 0.1f);
        if (_taken >= 0 && TakenView(c, hand, blend, dt)) return; // v0.1.2 (kills W3)
        if (_thrown >= 0)
        {
            // He was thrown: the view follows him through the air, from behind, then jumps to the man who has the hand now.
            _thrownFor -= dt; if (Find(c, _thrown, out var tb) && _thrownFor > 0 && (tb.Lift > 0.15f || tb.Velocity.LengthSquared() > 1 || _thrownFor > Thrown - 0.6f))
            {
                var tp = Drawn(tb, blend); var head = new Vector3(tp.X, c.Battle.Ground(tp.X, tp.Y) + tb.Lift + 1, tp.Y); var f = Ahead3(_yaw, -0.25f);
                Hold(c, hand, head - f * 5 + Vector3.UnitY * 1.5f, f, Lens.Direct(st.Fov, st.FarClamp)); return;
            }
            _thrown = -1; _eye = default;
        }
        if (!Find(c, _body, out var b)) return;
        var at = Drawn(b, blend);
        if (_ride == Ride.Man)
        {
            // Predicted: walked on from the keys at once, eased back to where the rules have him.
            var speed = _now.Word == "Prone" ? _walk * st.ProneSpeed : _now.Word == "Crouching" ? _walk * st.CrouchSpeed : b.Velocity.LengthSquared() > _walk * _walk * 1.4f ? _run : _walk; var v = b.Velocity;
            if (v.LengthSquared() > 0.04f) { v = Vector2.Normalize(v) * speed; } if (_eye == default || Vector2.DistanceSquared(_eye, at) > 9) _eye = at; else { _eye += v * dt; _eye += (at - _eye) * (1 - MathF.Exp(-st.PredictEase * dt)); }
        }
        else _eye = _ride == Ride.Pit && _now.Mode == 1 ? new Vector2(_now.EyeX, _now.EyeZ) : at; // v0.3.2 (v032-guns): a pit's views are the gun's, not its layer's
        var eyeY = c.Battle.Ground(_eye.X, _eye.Y) + b.Lift; /* v0.1.4 (note 8): no fire step; in a trench the eye is the man's own, standing on the drawn floor */ var scope = (_now.Body >= 0) && Scoped; var fwd = Ahead3(_yaw, _pitch);
        if (_ride is Ride.Man or Ride.Nest)
        {
            // Build 5 (fp W1): the look as the picture shows it: the hands' aim, plus the recoil the rules put on it (eased), plus a shake on each shot that settles (picture only).
            var h = st.Held ?? Held0; var k = 1 - MathF.Exp(-dt * 30); _kick += (new Vector2(_now.KickPitch, _now.KickYaw) - _kick) * k; _shake *= MathF.Exp(-dt / MathF.Max(0.01f, h.Settle));
            if (!float.IsFinite(_kick.X + _kick.Y)) _kick = default; if (!float.IsFinite(_shake.X + _shake.Y)) _shake = default;
            fwd = Ahead3(_yaw + _kick.Y + _shake.Y, Math.Clamp(_pitch + _kick.X + _shake.X, -1.45f, 1.45f));
        }
        switch (_ride, _view)
        {
            case (Ride.Man, DirectView.First):
            {
                // Build 5 (fp W1): not hidden: his body is drawn below the eye (head hidden) and his arms and rifle in the held view (Crowd/HeldView.cs). The eye eases between stances.
                // v0.1.6 (fp, round 13): the marksman's tube sight magnifies (steer.scopeFov, there since Build 4 and never used). The rest of the kinds aim down iron sights (steer.adsFov).
                // Review of round 14: an open pipe seen from 15 cm is a 60-pixel pinhole; a scope is seen through its lenses, which show the world closer across the whole
                // eyepiece and hide the tube's inside. So once the world has narrowed past the iron sights' lens his eye is at the eyepiece: the HUD draws its round edge and the
                // held tube is not drawn (it is behind the eyepiece). Not while he reloads: the eye comes off the scope.
                var eyepiece = scope && b.Role == RoleMarksman && _now.Reload <= 0;
                Ease(eyepiece ? st.ScopeFov : scope && _now.Reload <= 0 ? st.AdsFov : st.Fov, dt); /* v0.1.7 review: the view widens back while he reloads, as the weapon leaves the sights */ var e = EyeHeight(st, dt);
                _eyepiece = eyepiece ? Math.Clamp((st.AdsFov - _fov) / MathF.Max(0.1f, st.AdsFov - st.ScopeFov), 0, 1) : 0;
                Crowd.HeldView.Hands = new Crowd.HeldHands { On = true, Body = _body, EyeX = _eye.X, EyeY = eyeY + e, EyeZ = _eye.Y, Yaw = MathF.Atan2(fwd.X, fwd.Z), Pitch = MathF.Asin(Math.Clamp(fwd.Y, -1, 1)),
                    Ads = scope && _now.Reload <= 0, Sprint = (_sent & SteerKeys.Sprint) != 0, Speed = b.Velocity.Length(), Slide = _now.Slide, Reload = _now.Reload, Shots = _shots, Eyepiece = _eyepiece >= 0.9f };
                Hold(c, hand, new Vector3(_eye.X, eyeY + e, _eye.Y), fwd, LensOf(st)); break;
            }
            case (Ride.Man, _):
            {
                Ease(scope ? st.AdsFov : st.Fov, dt); var e = EyeHeight(st, dt); var head = new Vector3(_eye.X, eyeY + e, _eye.Y);
                var right = new Vector3(-MathF.Cos(_yaw), 0, MathF.Sin(_yaw)); var want = head + right * st.ShoulderRight - fwd * st.ShoulderBack + Vector3.UnitY * st.ShoulderUp;
                Hold(c, hand, PullIn(c, head, want), fwd, Lens.Direct(_fov, st.FarClamp)); break;
            }
            case (Ride.Nest, _): NestView(c, hand, st, dt, fwd, scope); break; // v0.3.2 (v032-guns, G06)
            case (Ride.Sky, _): SkyView(c, hand, st, dt, fwd, scope); break; // v0.3.4 (contract; v034-sky): the layer's sight up the barrels, then low behind the mount
            case (Ride.Thatch, DirectView.First): ThatchView(c, hand, st, dt, fwd, scope); break; // v0.3.4 (contract; v034-thatch): the spotter's slot; its chase view is the default
            case (Ride.Pit, DirectView.Shoulder): PitView(c, hand, st); break;
            case (_, DirectView.Aim):
                // The howitzer tank and the Sower: the commander's own top-down picture; the marks are drawn on the ground. The Sower's launches shake it a little.
                if (_placed && hand.Held) hand.LetGo(); _placed = false; _fov = OrbitCamera.VerticalFovDeg; Shake(hand.Camera, dt); return;
            case (Ride.Tank, DirectView.First):
                // The Ox's gunner's sight: at the turret, looking where the gun points now (it follows the mouse at its own traverse); right is the scope. The tank itself isn't drawn here.
                Ease(scope ? Ox(c).ScopeFov : st.Fov, dt); Crowd.CrowdPart.HiddenBody = _body; Hold(c, hand, OxSight(c, b, _eye), Ahead3(b.AimYaw, b.AimPitch), Lens.Direct(_fov, st.FarClamp)); break;
            case (_, DirectView.First):
            {
                // The gunner's sight: at the gun, looking where the hands aim; the scope narrows it.
                var gun = new Vector3(_eye.X, eyeY + 2.2f, _eye.Y); if (_gunner >= 0 && Find(c, _gunner, out var g)) { var gp = Drawn(g, blend); gun = new Vector3(gp.X, c.Battle.Ground(gp.X, gp.Y) + g.Lift + 1.5f, gp.Y); Crowd.CrowdPart.HiddenBody = _gunner; }
                Ease(scope ? _ride == Ride.Tank ? (c.Battle is IChanging { Data.BattleTank: { } t } ? t.ScopeFov : 12) : st.Truck?.ScopeFov ?? 20 : st.Fov, dt); Hold(c, hand, gun, fwd, Lens.Direct(_fov, st.FarClamp)); break;
            }
            default:
            {
                // The chase camera: behind and above the hull, turned by the mouse; right goes to the gunner's sight for as long as it is held.
                var flat = Ahead3(_yaw, 0); var eye = new Vector3(_eye.X, eyeY, _eye.Y) - flat * st.ChaseBack + Vector3.UnitY * st.ChaseUp; Ease(scope && _ride != Ride.GunTank ? st.Truck?.ScopeFov ?? 20 : st.Fov, dt);
                if (scope && _ride == Ride.Tank) { Ease(Ox(c).ScopeFov, dt); Crowd.CrowdPart.HiddenBody = _body; Hold(c, hand, OxSight(c, b, _eye), Ahead3(b.AimYaw, b.AimPitch), Lens.Direct(_fov, st.FarClamp)); break; } // the Ox: its gunner's scope
                if (scope && _ride != Ride.GunTank) { eye = new Vector3(_eye.X, eyeY + 2.6f, _eye.Y); Hold(c, hand, eye, fwd, Lens.Direct(_fov, st.FarClamp)); break; }
                Hold(c, hand, PullIn(c, new Vector3(_eye.X, eyeY + 2.5f, _eye.Y), eye), Ahead3(_yaw, _pitch - 0.22f), Lens.Direct(_fov, st.FarClamp)); break;
            }
        }
    }

    private static readonly BattleData.HeldData Held0 = new();

    /// <summary>Build 5 (fp W1): the eye's height for his stance (a slide is crouched), eased so crouching, lying and sliding move the eye down smoothly.</summary>
    private float EyeHeight(BattleData.SteerData st, float dt)
    {
        var want = _now.Word == "Prone" ? st.ProneEye : _now.Word is "Crouching" or "Sliding" ? st.CrouchEye : st.Eye;
        if (!float.IsFinite(_eyeH)) _eyeH = want; _eyeH += (want - _eyeH) * (1 - MathF.Exp(-dt * 12)); return _eyeH;
    }

    /// <summary>Build 5 (fp W1): a man's lens: the world's near plane from steer.json held.worldNear (the held view has its own, held.near).</summary>
    private Lens LensOf(BattleData.SteerData st) => Lens.Direct(_fov, st.FarClamp) with { Near = Math.Clamp((st.Held ?? Held0).WorldNear, 0.01f, 1f) };

    /// <summary>The Ox's gunner's eye: above the muzzle's height on the turret, a little ahead of the turret ring along the gun (the ring is 0.3 m behind the hull's middle).</summary>
    private static Vector3 OxSight(PlayContext c, in BodyView b, Vector2 at)
    {
        var o = Ox(c); var ring = at - new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)) * 0.3f + new Vector2(MathF.Sin(b.AimYaw), MathF.Cos(b.AimYaw)) * 1.6f;
        return new Vector3(ring.X, c.Battle.Ground(at.X, at.Y) + b.Lift + o.MuzzleUp + 0.45f, ring.Y);
    }

    /// <summary>Right held: aiming down the sights (a man) or the scope (a vehicle).</summary>
    public bool Scoped { get; private set; }
    /// <summary>Battle/State.cs Role.Marksman: aiming down his tube sight is a scope (steer.scopeFov).</summary>
    private const byte RoleMarksman = 19;

    public void Draw(PlayContext c, IUi ui)
    {
        _hud.Labels = c.Labels; /* v0.3.10 (comments-bubble) */ if (_view == DirectView.None) { DirectHud.Said(ui, _said, _saidFor, c.Labels); return; } if (AirHud(c, ui)) return; // v0.3.10 (v0310-hand)
        if (_view == DirectView.Aim) c.Labels.Hush(_mouse + new Vector2(14, 6), new Vector2(320, 80)); // v0.3.10 (comments-talk): DirectAim's words beside the mouse: no comment on them
        switch (_ride)
        {
            case Ride.Man:
                for (var k = 0; k < _ghostN; k++) ui.Figure(new Vector2(_ghosts[k].X, _ghosts[k].Z), _ghosts[k].Yaw, 1.75f, new Vector4(0.9f, 0.9f, 0.9f, 0.45f));
                if (_ordering) ui.Ring(_order, 1.5f, new Vector4(1, 1, 1, 0.8f), 2);
                Span<float> men = stackalloc float[9]; men.Fill(float.NaN); for (var k = 0; k < _menN; k++) men[k] = _health[k];
                _hud.Man(ui, _now, _fov, _view == DirectView.First, Scoped, _health1, men[.._menN], _lit, _hit, _kill, _eyepiece, (Data(c).Held ?? Held0).Eyepiece); break;
            case Ride.GunTank when _view == DirectView.Aim: DirectAim.Draw(ui, _now, _eye, _cursor, _mouse, _words); _hud.GunTank(ui, _now); break;
            case Ride.Pit: if (_view == DirectView.Aim) DirectAim.Draw(ui, _now, new Vector2(_now.EyeX, _now.EyeZ), _cursor, _mouse, _words); _hud.Pit(ui, _now, _view != DirectView.Aim, _hit); break; // v0.3.2 (v032-guns, G06)
            case Ride.Nest: _hud.Nest(ui, _now, _fov, Scoped, _health1, _hit, _kill, _slit); break;
            case Ride.Sky: _hud.Sky(ui, _now, _fov, _view != DirectView.First, _hit, _kill, _yaw, _pitch); break; // v0.3.4 (v034-sky): the Sky gun by hand
            case Ride.Truck: // Build 5: the Sower
            {
                var (most, hurt, cone) = c.Battle is IChanging { Data: { } d } ? (d.RocketTruck.Rockets, d.Salvo.Rocket?.BackHurt ?? 12, d.Salvo.Rocket?.BackCone ?? 50) : (16, 12f, 50f);
                if (_view == DirectView.Aim) DirectAim.DrawSower(ui, _now, _eye, _cursor, _mouse, _words, _oursNear, _behind, hurt, cone);
                _hud.Sower(ui, _now, most, _view != DirectView.Aim, _hit); break;
            }
            case Ride.Tank:
            {
                // The gun's line (the crosshair: where the round goes) and the look (a ring: where the turret is turning to), as seen from the camera: the gunner's sight looks along the gun, the chase camera along the look.
                var sight = _view == DirectView.First || Scoped; float camYaw = sight ? _now.TurretYaw : _yaw, camPitch = sight ? _now.TurretPitch : _pitch - 0.22f;
                _hud.Ox(ui, _now, _fov, Scoped, _hit, camYaw, new Vector2(Wrap(_now.TurretYaw - camYaw), _now.TurretPitch - camPitch), new Vector2(Wrap(_yaw - camYaw), _pitch - camPitch)); break;
            }
            case Ride.GunTank: _hud.Vehicle(ui, _now, _fov, Scoped, _hit, _yaw, true); break; // its chase camera
            case Ride.Thatch: ThatchHud(c, ui); break; // v0.3.4 (v034-thatch): its sight and panel (Play/DirectPart.Thatch.cs)
            default: _hud.Drive(ui, _now, _yaw); break; // v0.1.1 (item 10): the cargo truck and the Construction Vehicle: they drive, nothing to fire
        }
        DirectHud.Said(ui, _said, _saidFor, c.Labels);
    }

    /// <summary>Build 5 (gaps; item 5, hit feedback): whether happening <paramref name="h"/> is a hit of his (<paramref name="by"/>: who fires, <paramref name="body"/>: the man or vehicle driven).
    /// A round's hit names him; a blast's hits name nobody (Other -1) but follow the Blast that names its shooter, so the bugs his rocket (or the Sower's) struck count too (<paramref name="his"/>
    /// carries that along the list). Hits on men (What 255) never count.</summary>
    public static bool Struck(in Happening h, int by, int body, ref bool his)
    {
        if (h.Kind == HappeningKind.Blast) his = h.Body >= 0 && (h.Body == by || h.Body == body);
        return h.Kind == HappeningKind.Hit && h.Body != by && (h.Other == by && by >= 0 || his && h.Other < 0 && h.What != 255);
    }

    /// <summary>After each step: a hit mark when his rounds struck a bug; his squad's men (every half second).</summary>
    public void OnTick(PlayContext c)
    {
        if (AirTick(c)) return; /* v0.3.10 (v0310-hand) */ if (_view == DirectView.None) return; var by = _ride == Ride.Truck && _gunner >= 0 ? _gunner : _body; var held = Data(c).Held ?? Held0; _struckN = 0; var his = false;
        foreach (ref readonly var h in c.Battle.Happenings)
        {
            if (Struck(in h, by, _body, ref his)) { _hit = MathF.Max(_hit, held.HitMark); if (_struckN < _struck.Length) _struck[_struckN++] = h.Body; }
            else if (h.Kind == HappeningKind.Thrown && h.Body == _body) _flung = 1;
            else if (h.Kind == HappeningKind.Shot && h.What == 11 && h.Body == _body) _tremble = MathF.Min(1, _tremble + 0.45f); // Build 5: a rocket left the Sower's rack
            else if (h.Kind == HappeningKind.Shot && h.Body == by && _ride == Ride.Man && h.What != 6)
            {
                // Build 5 (fp W1): each of his rounds kicks the held rifle and shakes the view a little (picture only; the rules move the aim themselves). Never the flamer's gouts
                // (What 6): the rules give the flame no kick, so the picture doesn't either.
                _shots++; var a = _dice.Range(0, MathF.Tau); _shake += new Vector2(MathF.Abs(MathF.Cos(a)) * 0.6f + 0.4f, MathF.Sin(a) * 0.5f) * held.ViewShake * MathF.PI / 180;
            }
        }
        // A kill mark (and its sound, Play/PlaySound.cs) when a body his rounds struck this tick died in it.
        if (_struckN > 0) foreach (ref readonly var h in c.Battle.Happenings) if (h.Kind == HappeningKind.Death && Array.IndexOf(_struck, h.Body, 0, _struckN) >= 0) { _kill = held.KillMark; DirectHud.Kills++; break; }
        if (_ride == Ride.Truck) Near(c);
        if (++_refresh >= 10) { _refresh = 0; Roster(c); }
    }

    public void Dispose() { Flight.AirPart.HiddenCraft = 0; /* v0.3.10 (v0310-hand) */ Crowd.CrowdPart.HiddenBody = -1; Crowd.HeldView.Hands.On = false; }

    /// <summary>Build 5 (the Sower), once a tick: whether any of ours (on foot) stand inside the landing oval or within rocketTruck.dangerClose of it, and whether any stand in the
    /// back-blast behind the truck (weapons.json salvo backCone, backHurt). For the marks only: the rules decide who is hurt.</summary>
    private void Near(PlayContext c)
    {
        _oursNear = _behind = false; if (_now.Body < 0 || !Find(c, _body, out var me)) return;
        var (danger, hurt, cone) = c.Battle is IChanging { Data: { } d } ? (d.RocketTruck.DangerClose, d.Salvo.Rocket?.BackHurt ?? 12, d.Salvo.Rocket?.BackCone ?? 50) : (60f, 12f, 50f);
        var land = new Vector2(_now.LandX, _now.LandZ); var truck = new Vector2((float)me.X, (float)me.Z); var way = land - truck; if (way.LengthSquared() < 1) return; way = Vector2.Normalize(way);
        var back = -new Vector2(MathF.Sin(_now.HullYaw), MathF.Cos(_now.HullYaw)); var cos = MathF.Cos(cone * 0.5f * MathF.PI / 180);
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != Side.Humans || b.Act == Act.Dead || b.Carrier >= 0 || b.Within >= 0 || b.Id == _body) continue; var p = new Vector2((float)b.X, (float)b.Z);
            if (!_oursNear && DirectAim.InOval(p, land, way, MathF.Max(2, _now.SpreadLong), MathF.Max(1.5f, _now.SpreadWide), danger)) _oursNear = true;
            var off = p - truck; var dist = off.Length(); if (!_behind && dist <= hurt && dist > 0.5f && Vector2.Dot(off / dist, back) >= cos) _behind = true;
            if (_oursNear && _behind) return;
        }
    }

    // ---- taking and letting go

    private void Enter(PlayContext c, PlayInput input)
    {
        // v0.1.1 (item 10): the man (or vehicle) under the mouse; else the man in hand; else a random man of the first squad in hand (a vehicle's crew: the vehicle they ride).
        var id = -1; var picked = c.Pick(input.Mouse, 18); if (picked >= 0 && Find(c, picked, out var pb) && pb.Side == Side.Humans) id = picked;
        if (id < 0 && !input.OverPanel && c.Ground(input.Mouse) is { } ground) id = GunOrNestAt(c, ground); // v0.3.2 (v032-guns, G06): the mouse on a gun pit or a bunker of ours: its crew or its men (the rules pick who)
        if (id < 0 && c.ChosenMan >= 0 && Find(c, c.ChosenMan, out var man) && man.Side == Side.Humans) id = c.ChosenMan; // Build 5 (gaps; item 24): loose men in hand: T takes one of them
        if (id < 0) foreach (var g in c.Chosen) { id = Member(c, g); if (id >= 0) break; }
        if (id < 0) { Say("Select a man, squad or vehicle"); return; }
        if (c.Battle is Net.RemoteWar) { ManAsk(c, id); return; } // v0.3.10 (v0310-hand, DirectPart.Ask.cs): the host answers later
        c.Battle.Steer(new Sim.Steer(id, Vector2.Zero, Find(c, id, out var b) ? b.Yaw : 0, 0, SteerKeys.None, (float)b.X, (float)b.Z, 1)); var now = c.Battle.Steering();
        if (now.Body < 0) { Say(now.Why.Length > 0 ? now.Why : "He can't be driven"); return; } TakenInHand(c, now);
    }

    /// <summary>The rules gave him this body: the view goes to it.</summary>
    private void TakenInHand(PlayContext c, in SteerNow now)
    {
        _now = now; Adopt(c, now.Body, false); _view = _ride is Ride.GunTank or Ride.Truck or Ride.Pit ? DirectView.Aim : DirectView.First; _tremble = 0; c.Direct = _view; c.DirectBody = _body; c.Deeds.Did("direct");
        if (_view == DirectView.Aim) { _aim = _eye + new Vector2(MathF.Sin(_yaw), MathF.Cos(_yaw)) * MathF.Max(now.Least * 1.5f, 200); c.Go(_eye, Math.Clamp(now.Reach * 2.4f, 300, 2200)); }
    }

    /// <summary>T again: first (or the aim view) to over the shoulder (the chase camera), then back to commanding.</summary>
    private void Cycle(PlayContext c)
    {
        Unshake(); if (_view == DirectView.Shoulder || _ride == Ride.Nest && _slit) { Leave(c, ""); return; } // v0.3.2 (v032-guns): the bunker's gunner has only his slit
        _view = DirectView.Shoulder; c.Direct = _view; if (Hand is { } h) h.Camera.MarkCut();
    }

    /// <summary>Back to commanding: the rules let go, the camera goes back to the commander's view looking at where the body was.</summary>
    private void Leave(PlayContext c, string why)
    {
        Unshake(); _tremble = 0; if (_body >= 0 || _view != DirectView.None) c.Battle.Steer(new Sim.Steer(-1, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 0)); _air = _airAsk = 0; _manAsk = -1; Flight.AirPart.HiddenCraft = 0; LetGoOnline(c, false); // v0.3.10 (v0310-hand)
        _view = DirectView.None; _body = _index = _group = _gunner = _thrown = _taken = -1; _menN = _ghostN = 0; _ordering = _crouch = _prone = false; Scoped = false; _eyepiece = 0; _at = default; _fov = Data(c).Fov; _edge = SteerKeys.None; _now = SteerNow.Nobody;
        c.Direct = DirectView.None; c.DirectBody = -1; Crowd.CrowdPart.HiddenBody = -1; Crowd.HeldView.Hands.On = false; _kick = _shake = default; _eyeH = float.NaN; _kill = 0; if (why.Length > 0) Say(why);
    }

    /// <summary>v0.1.2 (kills W3, B7 2.6): the driven man was taken by a bug. Over his shoulder, from behind and a little above, looking at the bug, while it holds him and a moment after;
    /// then the view goes on to the man who has the hand now, as when he dies. False: done.</summary>
    private bool TakenView(PlayContext c, PlayCamera hand, float blend, float dt)
    {
        _takenFor -= dt; if (!Find(c, _taken, out var tb) || _takenFor <= 0 || tb.Killer < 0 && _takenFor < Taken - 2.2f) { _taken = -1; _eye = default; return false; }
        var st = Data(c); var tp = Drawn(tb, blend); var yaw = tb.Yaw; var f = Ahead3(yaw, -0.2f); var right = new Vector3(-MathF.Cos(yaw), 0, MathF.Sin(yaw));
        var head = new Vector3(tp.X, c.Battle.Ground(tp.X, tp.Y) + tb.Lift + 1.6f, tp.Y); Hold(c, hand, head - f * 2.8f + right * 0.7f + Vector3.UnitY * 0.8f, f, Lens.Direct(st.Fov, st.FarClamp)); return true;
    }

    /// <summary>The hand is on this body now (taken, jumped to, or moved on by the rules). A man thrown into the air is followed first.</summary>
    private void Adopt(PlayContext c, int id, bool movedOn)
    {
        if (movedOn && _body >= 0 && Find(c, _body, out var old)) { if (old.Killer >= 0) { _taken = _body; _takenFor = Taken; } else if (_flung > 0 || old.Lift > 0.3f) { _thrown = _body; _thrownFor = Thrown; } } _flung = 0; // v0.1.2 (kills W3): a bug took him: the view stays on him over the shoulder for the move
        _body = id; _index = -1; _eye = default; _gunner = -1; _ghostN = 0; _ordering = false; c.DirectBody = id; _kick = _shake = default; _shots = 0;
        if (!Find(c, id, out var b)) return; var name = c.Battle.Kinds[b.Kind].Name;
        var was = _ride; _ride = _now.Mode == 3 ? name == "thatch" ? Ride.Thatch : Ride.Sky /* v0.3.4 (contract): a sky mount */ : _now.Mode == 1 ? Ride.Pit : _now.Mode == 2 ? Ride.Nest : /* v0.3.2 (v032-guns, G06): the rules say a pit or a nest first */ name == "howitzer_tank" ? Ride.GunTank : name == "truck" ? b.Look == 1 ? Ride.Truck : Ride.Cargo /* the Sower is a truck with Look 1 */ : name == "plough" ? Ride.Plough : name.StartsWith("soldier", StringComparison.Ordinal) ? Ride.Man : Ride.Tank;
        if (!movedOn || _ride is not (Ride.Man or Ride.Pit or Ride.Sky)) { _yaw = _ride is Ride.Truck or Ride.Tank ? b.AimYaw : _ride is Ride.Pit or Ride.Sky /* v0.3.4 (v034-sky): where the mount is laid */ ? _now.TurretYaw : _ride == Ride.Nest ? _now.ArcMid : b.Yaw; _pitch = _ride == Ride.Tank ? b.AimPitch : _ride == Ride.Sky ? _now.TurretPitch : 0; } // the Ox: the look starts where its gun points
        _crouch = _prone = false; _eye = _ride == Ride.Pit ? new Vector2(_now.EyeX, _now.EyeZ) : Drawn(b, 1); _group = c.Battle.GroupOf(id); _slit = _ride == Ride.Nest && (b.Within >= 0 || b.Role == RoleCrew); /* v0.3.4 (v034-sky): a Gun nest's gunner has only his gun, as the bunker's his slit */
        if (movedOn && _ride is Ride.Pit or Ride.Sky && was == _ride) Say("The next of the crew"); /* v0.3.4 (v034-sky): the Sky gun's layer too */ // v0.3.2: the layer fell: the next man takes the sight
        if (c.Battle is IChanging { Data.Kinds: { } kinds }) foreach (var k in kinds) if (k.Name == name) { _walk = MathF.Max(0.3f, k.Walk); _run = MathF.Max(_walk, k.Run); }
        if (movedOn && _ride == Ride.Man && _thrown < 0 && _taken < 0) Say("Now the next man"); Roster(c);
    }

    /// <summary>v0.1.1 (item 10): a random able man of a group of ours, or -1. Men riding come first: a vehicle's crew (or a squad on a truck) means the vehicle is taken.
    /// Random is fine (the owner: the war needn't repeat).</summary>
    private int Member(PlayContext c, int group)
    {
        var best = -1; var n = 0; var riding = false; foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != Side.Humans || (b.Act == Act.Dead || b.Downed) || b.Asleep || c.Battle.GroupOf(b.Id) != group) continue;
            var rides = b.Carrier >= 0; if (rides && !riding) { riding = true; n = 0; } else if (!rides && riding) continue;
            if (_dice.Below(++n) == 0) best = b.Id; // each of the n seen so far is kept with chance 1/n
        }
        return best;
    }

    // ---- the squad

    /// <summary>The middle button held: the posts the squad would take at the crosshair (ghosts); released: the squad is sent there.</summary>
    private void SendSquad(PlayContext c, bool middle)
    {
        if (middle && _group >= 0)
        {
            _ordering = true; _order = Ahead(c, 300);
            _ghostN = c.Battle.CopyPosts(new Sim.Order(OrderKind.Move, _group, _order.X, _order.Y), _ghosts);
        }
        else if (!middle && _middle && _ordering)
        {
            _ordering = false; _ghostN = 0; if (_group >= 0) { c.Battle.Give(new Sim.Order(OrderKind.Move, _group, _order.X, _order.Y)); c.Deeds.Did("direct squad"); Say("The squad goes there"); }
        }
        _middle = middle;
    }

    /// <summary>The squad's men in slot order (at most 9) and his own health; the gunner of a gun truck.</summary>
    private void Roster(PlayContext c)
    {
        _menN = 0; _lit = -1; _gunner = -1; if (_body < 0 || !Find(c, _body, out var me)) return; _health1 = me.Health;
        if (_ride == Ride.Truck) { foreach (ref readonly var b in c.Battle.Bodies) if (b.Carrier == _body && b.Role == 3 && b.Act != Act.Dead) { _gunner = b.Id; break; } return; }
        if (_ride != Ride.Man || _group < 0) return;
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != Side.Humans || b.Act is Act.Dead || b.Health <= 0 || Math.Abs(b.X - me.X) > 300 || Math.Abs(b.Z - me.Z) > 300 || c.Battle.GroupOf(b.Id) != _group) continue;
            // Kept in slot order, at most nine.
            var k = _menN; while (k > 0 && _slots[k - 1] > b.Slot) k--; if (k >= 9) continue; if (_menN < 9) _menN++;
            for (var m = _menN - 1; m > k; m--) { _men[m] = _men[m - 1]; _health[m] = _health[m - 1]; _slots[m] = _slots[m - 1]; } _men[k] = b.Id; _health[k] = b.Health; _slots[k] = b.Slot;
        }
        for (var k = 0; k < _menN; k++) if (_men[k] == _body) _lit = k;
    }

    // ---- the picture

    /// <summary>The body with this Id in the view; the place it had last time is tried first (bodies may move in the list between ticks).</summary>
    private bool Find(PlayContext c, int id, out BodyView found)
    {
        var all = c.Battle.Bodies; found = default; if (id < 0) return false;
        if (id == _body && (uint)_index < (uint)all.Length && all[_index].Id == id) { found = all[_index]; return true; }
        for (var i = 0; i < all.Length; i++) if (all[i].Id == id) { if (id == _body) _index = i; found = all[i]; return true; }
        return false;
    }

    /// <summary>Where the picture draws a body now, between the last two ticks (as the crowd does).</summary>
    private static Vector2 Drawn(in BodyView b, float blend) => new((float)b.X - b.Velocity.X * (1 - blend) / ISimView.TicksPerSecond, (float)b.Z - b.Velocity.Y * (1 - blend) / ISimView.TicksPerSecond);

    /// <summary>A direction from yaw and pitch (yaw 0 looks along +Z, growing towards +X; pitch up is +).</summary>
    public static Vector3 Ahead3(float yaw, float pitch) => new(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
    private static float Wrap(float a) => MathF.IEEERemainder(a, MathF.Tau);

    /// <summary>The ground point along the look from the eye (no further than <paramref name="most"/> metres); straight ahead at that distance if the look misses the ground.</summary>
    private Vector2 Ahead(PlayContext c, float most)
    {
        var from = _at == default ? new Vector3(_eye.X, c.Battle.Ground(_eye.X, _eye.Y) + 1.65f, _eye.Y) : _at; var dir = _at == default ? Ahead3(_yaw, _pitch) : _forward; float a = 0, step = 2;
        for (var t = step; t <= most; t += step)
        {
            var p = from + dir * t; if (p.Y > c.Battle.Ground(p.X, p.Z)) { a = t; continue; }
            var b = t; for (var k = 0; k < 10; k++) { var m = (a + b) / 2; var q = from + dir * m; if (q.Y > c.Battle.Ground(q.X, q.Z)) a = m; else b = m; } var hit = from + dir * b; return new Vector2(hit.X, hit.Z);
        }
        var end = from + new Vector3(dir.X, 0, dir.Z) * most; return new Vector2(end.X, end.Z);
    }

    /// <summary>The over-the-shoulder or chase eye, pulled in towards the head where the ground is in the way.</summary>
    private static Vector3 PullIn(PlayContext c, Vector3 head, Vector3 want)
    {
        for (var k = 1; k <= 8; k++) { var p = Vector3.Lerp(head, want, k / 8f); if (p.Y < c.Battle.Ground(p.X, p.Z) + 0.3f) return Vector3.Lerp(head, want, (k - 1) / 8f); }
        return want;
    }

    private void Hold(PlayContext c, PlayCamera hand, Vector3 eye, Vector3 forward, Lens lens)
    {
        _at = eye; _forward = forward; if (_tremble > 0.01f) eye += new Vector3(Wobble(), Wobble() * 0.6f, Wobble()) * 0.09f * _tremble; // Build 5: the Sower's launches shake the view
        hand.Hold(eye.X, eye.Y, eye.Z, forward, lens); _placed = true;
    }

    /// <summary>Build 5 (the Sower): a small shake on the commander's camera in the aim view, taken off again the next frame; it eases out as the tremble does.</summary>
    private void Shake(OrbitCamera camera, float dt)
    {
        Unshake(); if (_tremble <= 0.01f) return;
        _shakeYaw = Wobble() * 0.35f * _tremble; _shakePitch = Wobble() * 0.25f * _tremble; camera.YawDeg += _shakeYaw; camera.PitchDeg += _shakePitch;
    }
    private void Unshake() { if (Hand is { } h && (_shakeYaw != 0 || _shakePitch != 0)) { h.Camera.YawDeg -= _shakeYaw; h.Camera.PitchDeg -= _shakePitch; } _shakeYaw = _shakePitch = 0; }
    private float Wobble() { _wobble ^= _wobble << 13; _wobble ^= _wobble >> 17; _wobble ^= _wobble << 5; return (_wobble & 0xffff) / 32768f - 1; }

    /// <summary>The lens widens and narrows smoothly (aiming down the sights, the scope), so a small step is no cut for the picture's smoothing.</summary>
    private void Ease(float want, float dt) { if (!float.IsFinite(_fov) || _fov <= 0) _fov = want; _fov += (want - _fov) * (1 - MathF.Exp(-dt * 18)); if (MathF.Abs(want - _fov) < 0.05f) _fov = want; }

    private void Say(string words) { _said = words; _saidFor = Said; }

    // ---- v0.3.2 (v032-guns, G06): a gun pit and a machine gun nest by hand (the rules: War/BattleSim.War.HandGuns.cs)

    /// <summary>The nest in hand is a bunker's slit (T leaves at once), not a trench's lip.</summary>
    private bool _slit;
    private static readonly BattleData.NestData Nest0 = new();

    /// <summary>The gunner's sight at a nest: the eye in the slit (or over the lip) the rules give, looking along the gun; his arms and machine gun as in first person; the right button
    /// narrows it (steer.nest.scopeFov). Over the shoulder (a lip only): behind and above his head.</summary>
    private void NestView(PlayContext c, PlayCamera hand, BattleData.SteerData st, float dt, Vector3 fwd, bool scope)
    {
        var n = st.Nest ?? Nest0; var eye = new Vector3(_now.EyeX, _now.EyeY, _now.EyeZ); if (!float.IsFinite(eye.X + eye.Y + eye.Z) || eye == default) eye = new Vector3(_eye.X, c.Battle.Ground(_eye.X, _eye.Y) + st.Eye, _eye.Y);
        if (_view == DirectView.Shoulder && !_slit)
        {
            Ease(scope ? n.ScopeFov : n.Fov, dt); var right = new Vector3(-MathF.Cos(_yaw), 0, MathF.Sin(_yaw)); var want = eye + right * st.ShoulderRight - fwd * st.ShoulderBack + Vector3.UnitY * st.ShoulderUp;
            Hold(c, hand, PullIn(c, eye, want), fwd, Lens.Direct(_fov, st.FarClamp)); return;
        }
        Ease(scope && _now.Reload <= 0 ? n.ScopeFov : n.Fov, dt);
        if (Find(c, _body, out var gunner) && gunner.Role == RoleCrew) { Crowd.CrowdPart.HiddenBody = _body; Hold(c, hand, eye, fwd, LensOf(st)); return; } // v0.3.4 (v034-sky): a Gun nest: over its own gun (drawn on its post), his body out of the way
        Crowd.HeldView.Hands = new Crowd.HeldHands { On = true, Body = _body, EyeX = eye.X, EyeY = eye.Y, EyeZ = eye.Z, Yaw = MathF.Atan2(fwd.X, fwd.Z), Pitch = MathF.Asin(Math.Clamp(fwd.Y, -1, 1)),
            Ads = scope && _now.Reload <= 0, Sprint = false, Speed = 0, Slide = 0, Reload = _now.Reload, Shots = _shots, Eyepiece = false };
        Hold(c, hand, eye, fwd, LensOf(st));
    }

    /// <summary>A gun pit's second view: low behind the gun, looking along its barrel.</summary>
    private void PitView(PlayContext c, PlayCamera hand, BattleData.SteerData st)
    {
        var gun = new Vector3(_now.EyeX, _now.EyeY, _now.EyeZ); if (!float.IsFinite(gun.X + gun.Y + gun.Z)) return; var f = Ahead3(_now.TurretYaw, 0.12f); var flat = Ahead3(_now.TurretYaw, 0);
        Hold(c, hand, PullIn(c, gun + Vector3.UnitY * 1.4f, gun - flat * 6 + Vector3.UnitY * 2.2f), f, Lens.Direct(st.Fov, st.FarClamp));
    }

    /// <summary>T with the mouse on ground: a gun pit's crewman of ours within 6 m of the point (the nearest), else one of our men inside a bunker (not a room, a hospital or any other
    /// building) within 7 m; -1 none. The rules pick the right man (the layer, the machine gunner at the slit).</summary>
    private static int GunOrNestAt(PlayContext c, Vector2 at)
    {
        int crew = -1, inside = -1; float cd = 36, id = 49;
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != Side.Humans || b.Act is Act.Dead || b.Carrier >= 0) continue; var d = Vector2.DistanceSquared(new Vector2((float)b.X, (float)b.Z), at);
            if (b.Role == RoleCrew && b.Within < 0 && d < cd) { cd = d; crew = b.Id; } else if (b.Within >= 0 && b.Where == 3 && d < id && Bunker(c, b.Within)) { id = d; inside = b.Id; }
        }
        return crew >= 0 ? crew : inside;
    }
    /// <summary>Battle/State.cs Role.Crew: a gun's crewman.</summary>
    private const byte RoleCrew = 6;
    /// <summary>Whether the building with this number is a bunker (its machine gun ports are what T takes).</summary>
    private static bool Bunker(PlayContext c, int number) => c.War is { } w && w.Building(number, out var s) && s.Kind >= 0 && s.Kind < w.BuildingKinds.Count && w.BuildingKinds[s.Kind].Does == Purpose.Bunker;
}
