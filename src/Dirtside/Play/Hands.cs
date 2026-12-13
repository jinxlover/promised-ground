using System.Numerics;
using Brutal.GlfwApi;

namespace Dirtside.Play;

/// <summary>Mouse and keys as they come in between frames, from the window or from the smoke test's script. Places here are window pixels.</summary>
public sealed class Hands
{
    private readonly HashSet<string> _held = []; private readonly List<string> _pressed = []; private readonly bool[] _down = new bool[3], _press = new bool[3], _release = new bool[3]; private Vector2 _mouse, _was; private float _wheel; private string _typed = ""; private readonly PlayInput _input = new();
    private GlfwWindow? _window; private bool _caught, _lost; private int _settle;
    public bool Inside { get; set; }
    /// <summary>The cursor is caught (hidden, raw motion): direct control's look.</summary>
    public bool Caught => _caught;
    public bool Focused { get; private set; } = true;

    public static string Name(GlfwKey k) => k switch
    {
        >= GlfwKey.Number0 and <= GlfwKey.Number9 => ((char)('0' + (k - GlfwKey.Number0))).ToString(),
        GlfwKey.LeftShift or GlfwKey.RightShift => "Shift", GlfwKey.LeftControl or GlfwKey.RightControl => "Ctrl", GlfwKey.LeftAlt or GlfwKey.RightAlt => "Alt", GlfwKey.KpEnter => "Enter", _ => k.ToString(),
    };

    public void Listen(GlfwWindow window)
    {
        _window = window;
        window.OnKey += (_, key, _, action, _) => { if (action == GlfwKeyAction.Release) Key(Name(key), false); else if (action == GlfwKeyAction.Press || key == GlfwKey.Backspace) Key(Name(key), true); };
        window.OnChar += (_, c) => Type(char.ConvertFromUtf32((int)c)); window.OnScroll += (_, by) => Wheel((float)by.Y); window.OnCursorEnter += (_, inside) => Inside = inside; window.OnCursorPos += (_, at) => { Inside = true; Move(new Vector2((float)at.X, (float)at.Y)); }; window.OnFocus += (_, e) => Focus(e == GlfwFocusEvent.GainFocus);
        window.OnMouseButton += (_, b, action, _) => Button(b == GlfwMouseButton.Left ? 0 : b == GlfwMouseButton.Right ? 1 : b == GlfwMouseButton.Middle ? 2 : -1, action == GlfwButtonAction.Press);
    }

    public void Key(string key, bool down) { if (down) { _held.Add(key); _pressed.Add(key); } else _held.Remove(key); }
    public void Button(int b, bool down) { if (b == 0 && down && _lost) { _lost = false; return; } /* the click that comes back after another program was in front only gives the cursor back to the game */ if (b < 0 || _down[b] == down) return; _down[b] = down; (down ? _press : _release)[b] = true; }
    public void Move(Vector2 at) => _mouse = at;
    /// <summary>The cursor, in pixels of the window.</summary>
    public Vector2 At => _mouse;
    public void Wheel(float by) => _wheel += by;
    public void Type(string letters) => _typed += letters;
    private bool _left;
    /// <summary>Another program is in front: nothing stays held down.</summary>
    public void Focus(bool focused) { Focused = focused; if (focused) return; _left = true; _held.Clear(); for (var i = 0; i < 3; i++) Button(i, false); if (_caught) { Catch(false); _lost = true; } }

    /// <summary>Build 4, direct control: once a frame, whether the look wants the cursor caught. It is let go when the game loses the focus, and caught again only after a click in
    /// the window; the menu and leaving direct control let it go at once.</summary>
    public void Want(bool want) { if (!want) _lost = false; Catch(want && Focused && !_lost); }

    private void Catch(bool on)
    {
        if (on == _caught) return; _caught = on; _settle = 2; if (_window is not { } w) return;
        try
        {
            w.SetInputMode(GlfwInputMode.Cursor, (int)(on ? GlfwCursorMode.Disabled : GlfwCursorMode.Normal));
            if (Glfw.RawMotionSupported()) w.SetInputMode(GlfwInputMode.RawMouseMotion, on ? Glfw.Constants.GLFW_TRUE : Glfw.Constants.GLFW_FALSE);
        }
        catch (Exception e) when (e is InvalidOperationException or EntryPointNotFoundException) { GameLog.Say(Area.Input, "WRONG: the cursor could not be caught: " + e.Message); }
    }

    /// <summary>What the hands did since the last frame, in points.</summary>
    public PlayInput Take(float dt, float scale, out string typed)
    {
        var i = _input; i.Dt = dt; i.Mouse = _mouse / scale; i.MouseMoved = _settle > 0 ? Vector2.Zero : (_mouse - _was) / scale; if (_settle > 0) _settle--; _was = _mouse; i.Wheel = _wheel; _wheel = 0; typed = _typed; _typed = ""; i.OverPanel = false; i.Shift = _held.Contains("Shift"); i.Ctrl = _held.Contains("Ctrl"); i.Alt = _held.Contains("Alt");
        (i.LeftDown, i.LeftPressed, i.LeftReleased) = (_down[0], _press[0], _release[0]); (i.RightDown, i.RightPressed, i.RightReleased) = (_down[1], _press[1], _release[1]); i.MiddleDown = _down[2]; i.Clicked = _press[0] || _press[1]; i.Lost = _left; _left = false; Array.Clear(_press); Array.Clear(_release);
        i.Pressed.Clear(); i.Pressed.AddRange(_pressed); _pressed.Clear(); i.Held.Clear(); foreach (var k in _held) i.Held.Add(k); return i;
    }
}
