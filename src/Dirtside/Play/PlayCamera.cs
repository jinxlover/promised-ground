using System.Numerics;
using Dirtside.Scene;

namespace Dirtside.Play;

/// <summary>The player's hand on the camera. Movement is in shares of what is seen, so it feels the same at every height; the ground under the cursor stays there while zooming.</summary>
public sealed class PlayCamera(OrbitCamera camera, Func<float, float, float> ground, float half)
{
    public const float Least = 12, Most = 1100; private float _width = camera.ViewWidthMetres, _tilt; private bool _deaf; private Vector2? _grabbed, _go; private float _goWidth, _goYaw;
    public OrbitCamera Camera => camera;
    /// <summary>The map point under a place on the window, through this camera as it stands now, panels or not.</summary>
    public required Func<Vector2, Vector2?> Under { get; init; }

    /// <summary>Lower when near, steeper from far away.</summary>
    private static float PitchFor(float width) => width < 70 ? 33 + (width - 12) / 58 * 9 : 42 + Math.Clamp(MathF.Log(width / 70) / MathF.Log(Most / 70), 0, 1) * 22;

    public void GoTo(Vector2 place, float width, float yaw, bool now = false)
    {
        if (!now) { (_go, _goWidth, _goYaw) = (place, width, yaw); _deaf = true; return; } // a cursor resting on the edge doesn't push the view away again
        _go = null; _width = camera.ViewWidthMetres = width; camera.YawDeg = yaw; camera.PitchDeg = PitchFor(width) + _tilt; camera.Focus = new Vector3(place.X, ground(place.X, place.Y), place.Y);
    }

    public void Update(PlayInput input, Vector2 window, bool inside)
    {
        var dt = Math.Clamp(input.Dt, 0, 0.1f); float Axis(string a, string b, string c, string d) => (input.Held.Contains(a) || input.Held.Contains(b) ? 1 : 0) - (input.Held.Contains(c) || input.Held.Contains(d) ? 1 : 0);
        var pan = input.Ctrl || input.Alt ? Vector2.Zero : new Vector2(Axis("D", "Right", "A", "Left"), Axis("W", "Up", "S", "Down")); if (inside && _grabbed is null) { var m = input.Mouse; var edge = new Vector2(m.X <= 2 ? -1 : m.X >= window.X - 3 ? 1 : 0, m.Y <= 2 ? 1 : m.Y >= window.Y - 3 ? -1 : 0); if (edge == Vector2.Zero) _deaf = false; if (!_deaf) pan += edge; } var turn = input.Ctrl ? 0 : Axis("E", "E", "Q", "Q");
        if (pan != Vector2.Zero || turn != 0 || input.Wheel != 0 || input.MiddleDown) _go = null;
        if (_go is { } to) { var k = 1 - MathF.Exp(-dt * 6); var f = new Vector2(camera.Focus.X, camera.Focus.Z); f = Vector2.Lerp(f, to, k); camera.Focus = camera.Focus with { X = f.X, Z = f.Y }; _width += (_goWidth - _width) * k; camera.YawDeg += MathF.IEEERemainder(_goYaw - camera.YawDeg, 360) * k; if (Vector2.Distance(f, to) < 0.5f && MathF.Abs(_goWidth - _width) < 0.5f) _go = null; }
        camera.YawDeg = (camera.YawDeg + turn * 75 * dt + 360) % 360;
        if (pan != Vector2.Zero) { if (pan.Length() > 1) pan = Vector2.Normalize(pan); Shift(pan * camera.ViewWidthMetres * (input.Shift ? 1.3f : 0.65f) * dt); }
        // Middle button: the ground comes along; with Alt, turn and tilt.
        if (input.MiddleDown && input.Alt) { _grabbed = null; camera.YawDeg = (camera.YawDeg - input.MouseMoved.X * 0.25f + 360) % 360; _tilt = Math.Clamp(_tilt + input.MouseMoved.Y * 0.15f, -25, 25); }
        else if (input.MiddleDown) { _grabbed ??= Under(input.Mouse); if (_grabbed is { } g && Under(input.Mouse) is { } now) Move(g - now); } else _grabbed = null;
        if (input.Wheel != 0) _width = Math.Clamp(_width * MathF.Pow(1.18f, -input.Wheel), Least, Most);
        if (MathF.Abs(MathF.Log(_width / camera.ViewWidthMetres)) > 0.002f)
        {
            var hold = _go is null && input.MiddleDown == false ? Under(input.Mouse) : null; camera.ViewWidthMetres *= MathF.Exp(MathF.Log(_width / camera.ViewWidthMetres) * (1 - MathF.Exp(-dt * 12))); camera.PitchDeg = PitchFor(camera.ViewWidthMetres) + _tilt;
            if (hold is { } h && Under(input.Mouse) is { } n) { var d = h - n; var most = camera.ViewWidthMetres * 0.25f; if (d.Length() > most) d *= most / d.Length(); Move(d); }
        }
        camera.PitchDeg = PitchFor(camera.ViewWidthMetres) + _tilt;
        // The height it looks at follows the ground softly, so trenches and craters don't shake the picture.
        var y = ground(camera.Focus.X, camera.Focus.Z); camera.Focus = camera.Focus with { Y = camera.Focus.Y + (y - camera.Focus.Y) * (1 - MathF.Exp(-dt * 7)) };
    }

    private void Shift(Vector2 screen) { var r = camera.Right; var b = camera.Backward; var up = Vector2.Normalize(new Vector2(-b.X, -b.Z)); Move(new Vector2(r.X, r.Z) * screen.X + up * screen.Y); }
    private void Move(Vector2 by) => camera.Focus = camera.Focus with { X = Math.Clamp(camera.Focus.X + by.X, -half, half), Z = Math.Clamp(camera.Focus.Z + by.Y, -half, half) };
}

/// <summary>From the window to the battle and back. The picture fills the window; what doesn't fit its shape is cut off evenly.</summary>
public sealed class PlayView(OrbitCamera camera, Func<double, double, float> ground)
{
    private Matrix4x4 _there = Matrix4x4.Identity, _back = Matrix4x4.Identity; private Vector3 _eye; private Vector2 _window = Vector2.One, _share = Vector2.One;

    /// <param name="window">The window's size in points.</param>
    public void Set(Vector2 window, float aspect)
    {
        _window = window; var a = window.X / MathF.Max(window.Y, 1); _share = a > aspect ? new Vector2(1, aspect / a) : new Vector2(a / aspect, 1); _there = camera.ViewProj(aspect); Matrix4x4.Invert(_there, out _back); _eye = camera.Position(aspect);
    }

    public bool Project(Vector3 p, out Vector2 at)
    {
        var v = Vector4.Transform(p, _there); at = default; if (v.W < 0.3f) return false; at = (new Vector2(v.X, v.Y) / v.W / _share + Vector2.One) / 2 * _window; return true;
    }
    public bool Project(Vector2 map, float lift, out Vector2 at) => Project(new Vector3(map.X, ground(map.X, map.Y) + lift, map.Y), out at);

    /// <summary>Walks along the line of sight until it is under the ground, then halves the last step.</summary>
    public Vector2? Under(Vector2 at)
    {
        var n = (at / _window * 2 - Vector2.One) * _share; var q = Vector4.Transform(new Vector4(n.X, n.Y, 0.5f, 1), _back); if (q.W == 0) return null; var dir = new Vector3(q.X, q.Y, q.Z) / q.W - _eye; if (dir.LengthSquared() < 1e-9f) return null; dir = Vector3.Normalize(dir); if (dir.Y > -0.01f) return null;
        float from = MathF.Max(0, (_eye.Y - camera.Focus.Y - 40) / -dir.Y), step = MathF.Max(0.25f, 70 / -dir.Y / 90), a = from, b = from; float Over(float t) { var p = _eye + dir * t; return p.Y - ground(p.X, p.Z); }
        for (var i = 0; i < 400; i++) { b = a + step; if (Over(b) <= 0) { for (var k = 0; k < 12; k++) { var m = (a + b) / 2; if (Over(m) > 0) a = m; else b = m; } var p = _eye + dir * b; return new Vector2(p.X, p.Z); } a = b; } return null;
    }
}
