namespace Dirtside.Play;

/// <summary>
/// The interface hidden, for pictures (item 3, the owner: F10). F10 hides all of it; F10 or Esc brings it back, and so does the war ending. While hidden the parts get a blank
/// hand, so no click, key or wheel reaches the game through them; the camera, pause and speed keep the real one. A faint note says how to bring it back, for a few seconds.
/// </summary>
public sealed class Bare
{
    private readonly PlayInput _blank = new(); private float _note; private bool _wasOver;

    /// <summary>The interface is hidden.</summary>
    public bool On { get; private set; }
    /// <summary>0..1: how strongly the "F10: interface back" note shows now.</summary>
    public float Note => _note <= 0 ? 0 : MathF.Min(1, _note / MathF.Max(0.01f, Fade));
    /// <summary>Seconds the note stays (data/interface.json, bare.noteSeconds).</summary>
    public float Seconds { get; init; } = InterfaceData.Now.Bare.NoteSeconds;
    private float Fade => MathF.Min(0.5f, Seconds / 2);

    /// <summary>Once a frame, before the parts. Returns the hand the parts get: the real one, or while hidden a blank one with the mouse where it is and nothing pressed.</summary>
    /// <param name="menu">The menu is open: F10 does nothing then.</param>
    /// <param name="over">The war or battle has ended.</param>
    /// <param name="key">The "hide" deed's key (<see cref="KeyMap"/>; F10 unless the player changed it).</param>
    public PlayInput Step(PlayInput input, bool menu, bool over, string key = "F10")
    {
        if (!menu && input.Take(key)) { On = !On; _note = On ? Seconds : 0; }
        else if (On && !menu && input.Take("Escape")) { On = false; _note = 0; } // with the menu open (a failed quick load opens it), Esc is the menu's
        if (over && !_wasOver) { On = false; _note = 0; } _wasOver = over; // the ending is worth seeing with its panel
        if (_note > 0) _note -= input.Dt; if (!On) return input;
        var b = _blank; b.Mouse = input.Mouse; b.MouseMoved = default; b.Dt = input.Dt; b.Wheel = 0; b.Shift = b.Ctrl = b.Alt = false;
        b.LeftDown = b.LeftPressed = b.LeftReleased = b.RightDown = b.RightPressed = b.RightReleased = b.MiddleDown = b.Clicked = false; b.Pressed.Clear(); b.Held.Clear(); b.OverPanel = true; return b;
    }
}
