using System.Globalization;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>v0.1.2 (night W1, B4 question 4; the owner: yes). The sun and moon dial on the top bar: a small round dial, no words. The sun and the moon go round it with the hour
/// (noon at the top, midnight at the bottom), the one under the horizon faint; the face is lit by day and dark at night. The hour is in its hover tip. Drawn from
/// <see cref="IWar.DayAt"/> and <see cref="IWar.Night"/>, the same clock the rules keep. It sits in the top bar just before the clock (HudStrip leaves it <see cref="Slot"/>).
/// PlayApp calls it once a frame after the top bar. Nothing allocated per frame (the tip's words only when the minute changes).</summary>
public static class DayDial
{
    private static readonly Vector4 DayFace = new(0.34f, 0.27f, 0.21f, 0.92f), NightFace = new(0.05f, 0.05f, 0.09f, 0.92f), Rim = new(0.78f, 0.735f, 0.64f, 0.85f), Ground = new(0.11f, 0.09f, 0.08f, 0.95f),
        SunInk = new(1.0f, 0.62f, 0.22f, 1), MoonInk = new(0.82f, 0.85f, 0.92f, 1);
    private static int _minute = -1; private static string _tip = "";

    /// <summary>Where the top bar left room for the dial this frame (x, y, width, height; zero: no room, so it hangs under the bar's right end). HudStrip sets it.</summary>
    public static Vector4 Slot { get; set; }

    /// <summary>The dial's box on the window this frame (zero when not drawn), for the checks.</summary>
    public static Vector4 Box { get; private set; }

    /// <summary>Draws the dial for this war (null or not at war: nothing drawn).</summary>
    public static void Draw(IUi ui, IWar? war)
    {
        Box = Vector4.Zero; if (war is not { AtWar: true }) return;
        var (hour, _) = war.DayAt(war.Tick); var night = Math.Clamp(war.Night, 0, 1); if (!float.IsFinite(hour) || !float.IsFinite(night)) return;
        var bar = UiStyle.TopBar; var inBar = Slot.Z > 0; var d = inBar ? Slot.Z : MathF.Round(bar * 1.15f); var at = inBar ? new Vector2(Slot.X, Slot.Y) : new Vector2(ui.Size.X - UiStyle.Pad - d, bar + 4);
        var r = d / 2; var mid = at + new Vector2(r);
        Box = new Vector4(at, d, d); var face = Vector4.Lerp(DayFace, NightFace, night);
        ui.Box(at - Vector2.One, new Vector2(d + 2), Rim, r + 1);
        ui.Box(at, new Vector2(d), face, r);
        // The sun and the moon, opposite each other, turning with the hour; the one under the horizon faint.
        var low = r * 0.18f; var turn = (hour - 12) / 24 * MathF.Tau; var (s, c) = MathF.SinCos(turn); var ring = r * 0.62f; var g = MathF.Max(2, r * 0.3f);
        var sun = mid + new Vector2(s, -c) * ring; var moon = mid - new Vector2(s, -c) * ring; var sunUp = sun.Y < mid.Y + low; var moonUp = moon.Y < mid.Y + low;
        ui.Box(sun - new Vector2(g), new Vector2(2 * g), SunInk with { W = sunUp ? 1 : 0.25f }, g);
        ui.Box(moon - new Vector2(g * 0.9f), new Vector2(1.8f * g), MoonInk with { W = moonUp ? 1 : 0.25f }, g * 0.9f);
        ui.Box(moon - new Vector2(g * 0.9f) + new Vector2(g * 0.55f, -g * 0.2f), new Vector2(1.8f * g), face with { W = moonUp ? 0.95f : 0.3f }, g * 0.9f); // its dark side: a crescent
        // The ground: the lower part of the face, under a horizon line, over whichever has set.
        ui.Box(new Vector2(at.X + r * 0.2f, mid.Y + low), new Vector2(d - r * 0.4f, r * 0.6f), Ground with { W = 0.7f }, r * 0.45f); ui.Line2(new Vector2(at.X + 3, mid.Y + low), new Vector2(at.X + d - 3, mid.Y + low), Rim with { W = 0.6f }, 1);
        var minute = (int)(hour * 60); if (minute != _minute) { _minute = minute; _tip = string.Create(CultureInfo.InvariantCulture, $"{minute / 60 % 24:00}:{minute % 60:00}"); }
        ui.Hint(at, new Vector2(d), _tip);
    }
}
