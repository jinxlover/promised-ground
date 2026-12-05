using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// When a thing under the mouse gets its label (Build 3, item 5): only after the mouse has rested on it for <see cref="Delay"/> seconds. It hides
/// <see cref="Linger"/> seconds after the mouse leaves it. Moving straight onto another thing while a label shows, or within <see cref="Reshow"/> seconds
/// of one hiding, shows the new one at once, so a sweep along a row of buildings reads them all. Things are numbers, -1 none. Pure: no clock of its own.
/// </summary>
public sealed class HoverRest
{
    public float Delay = 0.4f, Linger = 0.15f, Reshow = 0.5f;
    private int _over = -1, _shown = -1; private float _rest, _away, _hidden = 1e9f;

    public HoverRest() { }
    public HoverRest(HoverData d) { Delay = d.Delay; Linger = d.Linger; Reshow = d.Reshow; }

    /// <summary>The thing whose label shows now, or -1.</summary>
    public int Shown => _shown;

    /// <summary>One frame: what is under the mouse now (-1 nothing) and the seconds since the last frame. Returns <see cref="Shown"/>.</summary>
    public int Step(int under, float dt)
    {
        if (!float.IsFinite(dt) || dt < 0) dt = 0;
        if (under < 0)
        {
            _over = -1; _rest = 0; if (_shown < 0) { _hidden += dt; return -1; }
            _away += dt; if (_away >= Linger) { _shown = -1; _hidden = 0; } return _shown;
        }
        if (under != _over) { _over = under; _rest = 0; }
        _rest += dt; _away = 0;
        if (_shown == under) return _shown;
        if (_shown >= 0 || _hidden < Reshow || _rest >= Delay) _shown = under; // another label shows or just hid: this one at once
        else _hidden += dt;
        return _shown;
    }

    /// <summary>Forget everything: nothing shows.</summary>
    public void Clear() { _over = _shown = -1; _rest = _away = 0; _hidden = 1e9f; }
}

/// <summary>Whether a ground point stands on a building, by its footprint turned with it. The same test the hands use to choose our building with a click.</summary>
public static class Footprint
{
    /// <summary>True when the point at (x, z on the ground) lies on the building b of the kind k, with a margin in metres all round.</summary>
    public static bool Holds(in BuildingNow b, in BuildingInfo k, Vector2 at, float margin = 1.2f)
    {
        float dx = at.X - b.X, dz = at.Y - b.Z; var (sin, cos) = MathF.SinCos(b.Yaw);
        return MathF.Abs(dx * cos - dz * sin) < MathF.Max(1.5f, k.HalfWide) + margin && MathF.Abs(dx * sin + dz * cos) < MathF.Max(1.5f, k.HalfDeep) + margin;
    }
}
