using System.Numerics;
using Dirtside.Scene;

namespace Dirtside.Play;

/// <summary>
/// The player's hand on the camera, from a soldier to the whole planet. Movement is in shares of what is seen, so it feels the same at every height; the ground under the
/// cursor stays there while zooming. It thinks in map metres; the picture is drawn round an origin that comes along (<see cref="Origin"/>), so nothing shakes 16 km out.
/// </summary>
/// <param name="ground">Height at a map point.</param>
/// <param name="half">Half the width of the land the player may look at.</param>
public sealed class PlayCamera(OrbitCamera camera, Func<double, double, float> ground, double half)
{
    public const float Least = 12, OldMost = 1100; private const double Grid = 1024; // the ground's patterns repeat every 512 m: whole steps keep them in place
    private float _width = camera.ViewWidthMetres, _tilt, _open, _openTo; private bool _deaf, _zooming; private Vector2? _grabbed, _hold, _go; private Vector2 _holdMouse; private float _goWidth, _goYaw; private Vector3 _set;
    public OrbitCamera Camera => camera;
    /// <summary>The map point under a place on the window, through this camera as it stands now, panels or not.</summary>
    public required Func<Vector2, Vector2?> Under { get; init; }
    /// <summary>W A S D move the view too. The other layout of CONTROLS.md gives those letters to the orders.</summary>
    public bool Letters { get; set; } = true;
    /// <summary>v0.1.1 (A3 note 20): the player's panning speed, 1 = interface.json's camera speeds. Arrows, W A S D and the screen's edge alike (PlayApp sets it from the settings).</summary>
    public float PanSpeed { get; set; } = 1;
    private readonly float _pan = InterfaceData.Now.Camera.PanWidthsPerSecond, _panFast = InterfaceData.Now.Camera.PanFastWidthsPerSecond;
    /// <summary>The map point that is (0, 0) in the picture.</summary>
    public double OriginX { get; private set; }
    public double OriginZ { get; private set; }
    /// <summary>The map point looked at.</summary>
    public double X { get; private set; } = camera.Focus.X;
    public double Z { get; private set; } = camera.Focus.Z;
    /// <summary>So wide that the whole land fits on the window.</summary>
    public float Most { get; } = MathF.Max(OldMost, (float)half * 4.1f);

    /// <summary>Lower when near, steeper from far away, nearly a map at the end.</summary>
    private static float PitchFor(float width) => width < 70 ? 33 + (width - 12) / 58 * 9 : width < OldMost ? 42 + MathF.Log(width / 70) / MathF.Log(OldMost / 70) * 22 : MathF.Min(OrbitCamera.MaxPitch, 64 + MathF.Log(width / OldMost) / MathF.Log(20) * 11);

    /// <summary>Build 5 (item 31): a double click makes the view follow what it chose: the map point it is drawn at now, or null when it is gone. Moving the view yourself (keys, the
    /// edge, Alt and middle drag) or a jump (<see cref="GoTo"/>: the small map, Home, the number keys) ends it; zooming and turning keep it. The commands set it; Esc clears it there.</summary>
    public Func<Vector2?>? Following { get; set; }

    /// <param name="pitch">v0.1.7b (spectate): degrees under the horizon to arrive at (eased in with the place; the player's own tilt is cleared). It holds only at that view: the wheel eases
    /// it back to the usual pitch for each width, the middle button takes it over as the player's own tilt, Reset view clears it. Null keeps the pitch as it is.</param>
    public void GoTo(Vector2 place, float width, float yaw, bool now = false, float? pitch = null)
    {
        Following = null; _hold = null; if (pitch is { } p) { _tilt = 0; _openTo = Math.Clamp(p - PitchFor(Math.Clamp(width, Least, Most)), -40, 40); if (now) _open = _openTo; } if (!now) { (_go, _goWidth, _goYaw) = (place, Math.Clamp(width, Least, Most), yaw); _deaf = true; return; } // a cursor resting on the edge doesn't push the view away again
        _go = null; _width = camera.ViewWidthMetres = Math.Clamp(width, Least, Most); camera.YawDeg = yaw; camera.PitchDeg = PitchFor(_width) + _tilt + _open; (X, Z) = (place.X, place.Y); Keep(); Origin(0); Put(ground(X, Z));
    }

    /// <summary>Build 4, the howitzer tank's aim view: the right button held drags the ground along, as Alt and the middle button do (direct control sets it each frame).</summary>
    public bool Grabbing { get; set; }

    /// <summary>True while direct control holds the camera at a body's eye (<see cref="Hold"/>); the commander's hand is off it until <see cref="LetGo"/>.</summary>
    public bool Held => camera.HasEye;

    /// <summary>Direct control: stands the camera at an eye at map point (<paramref name="x"/>, <paramref name="z"/>), <paramref name="y"/> high, looking along
    /// <paramref name="forward"/> through <paramref name="lens"/> (for example <see cref="Lens.Direct"/> from steer.json's fov and farClamp). Call it every frame while
    /// driving; the view looked at follows the body (what is streamed in stays round it) and the picture's origin comes along. First person, over the shoulder,
    /// the scope and the gun tank's view are all this call with another eye and lens.</summary>
    public void Hold(double x, float y, double z, Vector3 forward, Lens lens)
    {
        _go = null; _hold = null; _grabbed = null; _zooming = false;
        camera.Lens = lens; (X, Z) = (x, z); Origin(1200); Put(ground(X, Z));
        camera.SetEye(new Vector3((float)(x - OriginX), y, (float)(z - OriginZ)), forward);
    }

    /// <summary>Back to the commander's view the next frame: his lens, his height, pitch and turn as they were, looking at where the body was.</summary>
    public void LetGo()
    {
        if (!camera.HasEye && camera.Lens.IsOrbit) return;
        camera.ClearEye(); camera.Lens = Lens.Orbit; Keep(); Put(camera.Focus.Y);
    }

    /// <summary>v0.1.2 (rtsui; B13 gaps 35, 38, 39, 43): the camera's deeds (turn left and right, reset view) read from the player's keys; the edge of the screen pans only while
    /// <see cref="EdgePan"/>; look speed and invert for the middle button's turn and tilt; zoom speed for the wheel. PlayApp sets them from the settings each frame (<see cref="Use"/>).</summary>
    public KeyMap? Keys { get; set; }
    public bool EdgePan { get; set; } = true; public float LookSpeed { get; set; } = 1; public bool InvertLook { get; set; } public float ZoomSpeed { get; set; } = 1;
    /// <summary>The settings and keys of this frame.</summary>
    public void Use(PlaySettings s, KeyMap keys) { Keys = keys; EdgePan = s.EdgePan; LookSpeed = s.LookSpeed / 100; InvertLook = s.InvertLook; ZoomSpeed = s.ZoomSpeed / 100; }
    /// <summary>v0.1.3 (look, playtest #22): north up the window in a war, as the New Game map and the minimap draw it (map -Z up the screen, +X to the right: yaw 0).
    /// The battle behind the menu keeps its line across the window (<see cref="LineYaw"/>).</summary>
    public const float NorthYaw = 0, LineYaw = 90;
    /// <summary>The turn the view starts with (PlayApp sets it: <see cref="NorthYaw"/> in a war) and the usual tilt; place and zoom are kept. Gap 39: the Reset view key and the compass.</summary>
    public float StartYaw { get; set; } = NorthYaw;
    public void ResetView() { _tilt = 0; _openTo = 0; _go = new Vector2((float)X, (float)Z); _goWidth = _width; _goYaw = StartYaw; }
    /// <summary>The view's turn now, degrees (the compass draws it).</summary>
    public float Yaw => camera.YawDeg;
    /// <summary>The view's width now, metres (camera spots keep it).</summary>
    public float Width => _width;

    /// <summary>v0.1.2 (entrench W2): a key that must not turn the view this frame (the Entrench key while men are in hand; Commands sets it), or null.</summary>
    public Func<string?>? Quiet { get; set; }

    public void Update(PlayInput input, Vector2 window, bool inside)
    {
        if (camera.HasEye) return; // direct control has the camera (Hold); keys and mouse belong to the driven body
        if (camera.Focus != _set) { X = OriginX + camera.Focus.X; Z = OriginZ + camera.Focus.Z; } // somebody else looked elsewhere: a followed body, a chosen squad
        var dt = Math.Clamp(input.Dt, 0, 0.1f); float Axis(string key, string letter) => input.Held.Contains(key) || Letters && input.Held.Contains(letter) ? 1 : 0;
        var pan = input.Ctrl || input.Alt ? Vector2.Zero : new Vector2(Axis("Right", "D") - Axis("Left", "A"), Axis("Up", "W") - Axis("Down", "S")); var quiet = Quiet?.Invoke(); string turnR = Keys?["camera.right"] ?? "E", turnL = Keys?["camera.left"] ?? "Q"; var turn = input.Ctrl ? 0 : (input.Held.Contains(turnR) && quiet != turnR ? 1 : 0) - (input.Held.Contains(turnL) && quiet != turnL ? 1 : 0); // v0.1.2 (entrench W2, the owner): with men in hand E entrenches and doesn't turn the view; v0.1.2 (rtsui, B13 gap 35): the camera's keys are deeds the player may change
        if (Keys is { } km && !input.Ctrl && !input.Alt && input.Take(km["camera.reset"])) ResetView(); // gap 39
        var drag = input.MiddleDown && input.Alt || Grabbing && input.RightDown;
        if (inside && EdgePan && !input.MiddleDown && !drag) { var m = input.Mouse; var edge = new Vector2(m.X <= 2 ? -1 : m.X >= window.X - 3 ? 1 : 0, m.Y <= 2 ? 1 : m.Y >= window.Y - 3 ? -1 : 0); if (edge == Vector2.Zero) _deaf = false; if (!_deaf) pan += edge; }
        if (pan != Vector2.Zero || turn != 0 || input.Wheel != 0 || input.MiddleDown || drag) _go = null;
        if (pan != Vector2.Zero || drag) Following = null; // the player moves the view: following ends
        if (Following is { } follow) { if (follow() is { } there) { _go = null; X = there.X; Z = there.Y; Keep(); } else Following = null; }
        if (_go is { } to)
        {
            // Far and wide at once: the width goes by its logarithm, the place as fast as the width lets it be seen.
            var k = 1 - MathF.Exp(-dt * 6); X += (to.X - X) * k; Z += (to.Y - Z) * k; _width *= MathF.Exp(MathF.Log(_goWidth / _width) * k); camera.YawDeg += MathF.IEEERemainder(_goYaw - camera.YawDeg, 360) * k;
            if (Math.Abs(to.X - X) + Math.Abs(to.Y - Z) < _width * 0.003f && MathF.Abs(MathF.Log(_goWidth / _width)) < 0.004f) _go = null;
        }
        camera.YawDeg = (camera.YawDeg + turn * 75 * dt + 360) % 360;
        if (pan != Vector2.Zero) { if (pan.Length() > 1) pan = Vector2.Normalize(pan); Shift(pan * camera.ViewWidthMetres * (input.Shift ? _panFast : _pan) * PanSpeed * dt); _hold = null; }
        // The middle button turns and tilts; with Alt the ground comes along.
        if (drag) { _hold = null; _grabbed ??= Under(input.Mouse); if (_grabbed is { } g && Under(input.Mouse) is { } now) Move(g - now); }
        else { _grabbed = null; if (input.MiddleDown && input.MouseMoved != Vector2.Zero) { _hold = null; camera.YawDeg = (camera.YawDeg - input.MouseMoved.X * 0.25f * LookSpeed + 360) % 360; _tilt = Math.Clamp(_tilt + _open + input.MouseMoved.Y * 0.15f * LookSpeed * (InvertLook ? -1 : 1), -34, 34); _open = _openTo = 0; /* v0.1.2 (rtsui, gap 43): look speed and invert; v0.1.7b: the spectate opening's pitch becomes his own tilt */ } }
        if (input.Wheel != 0)
        {
            _openTo = 0; // v0.1.7b (review): zooming leaves the spectate opening's pitch; the view eases back to the usual pitch for its width
            _outward = input.Wheel < 0; if (_outward) _hold = null; // v0.1.8 (ui, item 12): out about the middle of the screen, so a wide look stays over what was in view; in toward the cursor
            // Small steps near the ground, larger ones far out: some thirty notches from a soldier to the planet.
            for (var left = input.Wheel; left != 0;) { var one = Math.Clamp(left, -1, 1); left -= one; _width = Math.Clamp(_width * MathF.Pow(_width < 100 ? 1.18f : _width < 1000 ? 1.25f : 1.34f, -one * ZoomSpeed), Least, Most); } _zooming = true; // v0.1.2 (rtsui, gap 43): the zoom speed
        }
        // The point under the cursor is taken once and kept until the hand moves, so it stands still through the whole glide even where the edge of the land held the view back.
        if (_hold is not null && Vector2.Distance(_holdMouse, input.Mouse) > 1.5f) _hold = null;
        if (MathF.Abs(MathF.Log(_width / camera.ViewWidthMetres)) > 0.002f)
        {
            if (_zooming && !_outward && _go is null && _hold is null && Following is null) { _hold = Under(input.Mouse); _holdMouse = input.Mouse; } // following: the zoom keeps what is followed in the middle
            camera.ViewWidthMetres *= MathF.Exp(MathF.Log(_width / camera.ViewWidthMetres) * (1 - MathF.Exp(-dt * 12))); Tilt(); Keep();
            Follow(dt); if (_zooming && _hold is { } h) for (var pass = 0; pass < 2; pass++) { Put(camera.Focus.Y); if (Under(_holdMouse) is { } n) { var d = h - n; var most = camera.ViewWidthMetres * 0.25f; if (d.Length() > most) d *= most / d.Length(); Move(d); } }
        }
        else { _zooming = false; _hold = null; }
        _open += (_openTo - _open) * (1 - MathF.Exp(-dt * 4)); Tilt(); Keep();
        // The height it looks at follows the ground softly, so trenches and craters don't shake the picture.
        Origin(MathF.Max(1200, camera.ViewWidthMetres * 0.4f)); if (!_zooming) Follow(dt); Put(camera.Focus.Y);
    }
    private bool _outward;
    private void Follow(float dt) => Put(camera.Focus.Y + (ground(X, Z) - camera.Focus.Y) * (1 - MathF.Exp(-dt * 7)));

    private void Tilt() => camera.PitchDeg = PitchFor(camera.ViewWidthMetres) + _tilt + _open;
    private void Put(float y) => camera.Focus = _set = new Vector3((float)(X - OriginX), y, (float)(Z - OriginZ));
    private void Shift(Vector2 screen) { var r = camera.Right; var b = camera.Backward; var up = Vector2.Normalize(new Vector2(-b.X, -b.Z)); Move(new Vector2(r.X, r.Z) * screen.X + up * screen.Y); }
    private void Move(Vector2 by) { X += by.X; Z += by.Y; Keep(); Put(camera.Focus.Y); }
    /// <summary>Near the edge of the land when close, only the middle when the whole of it is seen.</summary>
    private void Keep() { var most = half * Math.Clamp(1.15 - camera.ViewWidthMetres / Most, 0.02, 1); X = Math.Clamp(X, -most, most); Z = Math.Clamp(Z, -most, most); }

    /// <summary>Takes the picture's origin along once the view is further than this from it.</summary>
    private void Origin(double far)
    {
        if (Math.Max(Math.Abs(X - OriginX), Math.Abs(Z - OriginZ)) <= far) return; OriginX = Math.Round(X / Grid) * Grid; OriginZ = Math.Round(Z / Grid) * Grid; Put(camera.Focus.Y);
    }
}

/// <summary>From the window to the battle and back, in map metres. The picture fills the window; what doesn't fit its shape is cut off evenly.</summary>
public sealed class PlayView(OrbitCamera camera, Func<double, double, float> ground)
{
    private Matrix4x4 _there = Matrix4x4.Identity; private Vector3 _eye, _ahead, _right, _up; private Vector2 _window = Vector2.One, _share = Vector2.One; private double _ox, _oz;

    /// <param name="window">The window's size in points.</param>
    public void Set(Vector2 window, float aspect, double originX, double originZ)
    {
        _window = window; (_ox, _oz) = (originX, originZ); var a = window.X / MathF.Max(window.Y, 1); _share = a > aspect ? new Vector2(1, aspect / a) : new Vector2(a / aspect, 1); _there = camera.ViewProj(aspect); _eye = camera.Position(aspect);
        // From the lens itself: the way back through the matrix would lose a kilometre from a hundred kilometres up.
        var tall = MathF.Tan(camera.FovDeg * MathF.PI / 360); _ahead = -camera.Backward; _right = camera.Right * (tall * aspect); _up = Vector3.Cross(camera.Right, _ahead) * tall;
    }

    /// <summary>A point of the picture (metres from its origin).</summary>
    public bool Project(Vector3 p, out Vector2 at)
    {
        var v = Vector4.Transform(p, _there); at = default; if (v.W < 0.3f) return false; at = (new Vector2(v.X, v.Y) / v.W / _share + Vector2.One) / 2 * _window; return true;
    }
    public bool Project(Vector2 map, float lift, out Vector2 at) => Project(new Vector3((float)(map.X - _ox), ground(map.X, map.Y) + lift, (float)(map.Y - _oz)), out at);

    private Vector3 Ray(Vector2 at) { var n = (at / _window * 2 - Vector2.One) * _share; return Vector3.Normalize(_ahead + _right * n.X - _up * n.Y); }

    /// <summary>Walks along the line of sight until it is under the ground, then halves the last step.</summary>
    public Vector2? Under(Vector2 at)
    {
        var dir = Ray(at); if (dir.Y > -0.01f) return null; var tall = Math.Clamp(40 + camera.ViewWidthMetres * 0.12f, 40, 420); // how high hills may stand over what is looked at
        float from = MathF.Max(0, (_eye.Y - camera.Focus.Y - tall) / -dir.Y), step = MathF.Max(0.25f, (tall + 30) / -dir.Y / 90), a = from, b = from; float Over(float t) { var p = _eye + dir * t; return p.Y - ground(p.X + _ox, p.Z + _oz); }
        for (var i = 0; i < 400; i++) { b = a + step; if (Over(b) <= 0) { for (var k = 0; k < 12; k++) { var m = (a + b) / 2; if (Over(m) > 0) a = m; else b = m; } var p = _eye + dir * b; return new Vector2((float)(p.X + _ox), (float)(p.Z + _oz)); } a = b; } return null;
    }

    /// <summary>The corners of what is seen, clockwise from the top left, on a flat land as high as what is looked at; never further than so many metres.</summary>
    public void Corners(Span<Vector2> four, float most)
    {
        for (var k = 0; k < 4; k++)
        {
            var dir = Ray(_window * new Vector2(k is 1 or 2 ? 1 : 0, k > 1 ? 1 : 0)); var flat = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z); var t = dir.Y < -1e-4f ? (_eye.Y - camera.Focus.Y) / -dir.Y : 1e9f; if (t * flat > most) t = most / flat; four[k] = new Vector2((float)(_eye.X + dir.X * t + _ox), (float)(_eye.Z + dir.Z * t + _oz));
        }
    }
}
