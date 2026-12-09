using System.Numerics;
using Dirtside.Sim.Battle;

namespace Dirtside.Render;

/// <summary>
/// v0.1.7 (item 6): the one wind over the field, for everything it moves: smoke, haze, lingering smoke, fire, dust, gas, chimneys' smoke, grass, water ripples, clouds and the
/// far smoke columns. Its way turns full circle in look.wind.turn seconds of war (the owner: 4 hours, about 30 degrees in a 20-minute battle), smoothly; where it starts
/// differs from map to map (the map's seed). <see cref="Turn"/> is set once a frame from the war's clock (Play/Picture.cs); <see cref="Step"/> once a frame by the renderer
/// adds up how far the air has gone (the drifting noise of haze, grass gusts, ripples and clouds reads that, so a turning wind never makes them jump).
/// The picture only: the rules know no wind. Nothing allocated.
/// </summary>
public static class WindNow
{
    private static Vector2 _way = Start(0); private static Vector2 _travelled; private static double _steppedAt = double.NaN;

    private static BattleData.WindLook Look => BattleData.GameLook.Wind ?? new BattleData.WindLook();

    /// <summary>The way it blows (unit, x and z of the picture).</summary>
    public static Vector2 Way => _way;
    /// <summary>How far a 1 m/s wind has carried the air so far (m, x and z), along the way it blew at each moment.</summary>
    public static Vector2 Travelled => _travelled;
    /// <summary>The wind near the ground (m/s, look.wind.speed).</summary>
    public static Vector3 Low => Blowing(Look.Speed);
    /// <summary>The wind up where chimneys' smoke rises (m/s, look.wind.high).</summary>
    public static Vector3 High => Blowing(Look.High);
    /// <summary>The wind at <paramref name="speed"/> m/s, along <see cref="Way"/>.</summary>
    public static Vector3 Blowing(float speed) => new(_way.X * speed, 0, _way.Y * speed);

    /// <summary>Its way <paramref name="warSeconds"/> into the war, on the map of <paramref name="seed"/>.</summary>
    public static void Turn(double warSeconds, ulong seed)
    {
        var look = Look; var turn = look.Turn > 1 && float.IsFinite(look.Turn) ? look.Turn : 14400; if (!double.IsFinite(warSeconds)) warSeconds = 0;
        var differs = float.IsFinite(look.Differs) ? Math.Clamp(look.Differs, 0, 360) : 360; var share = (seed * 0x9E3779B97F4A7C15UL >> 40) / (double)(1UL << 24); // 0..1 from the map
        var degrees = (float.IsFinite(look.From) ? look.From : 26.6f) + differs * (share - 0.5) + warSeconds / turn * 360;
        _way = Start(degrees);
    }

    /// <summary>The renderer's clock (s) this frame: adds the air's travel since the last frame (none after a jump back or a long gap).</summary>
    public static void Step(double time)
    {
        if (!double.IsFinite(time)) return; var dt = double.IsNaN(_steppedAt) ? 0 : time - _steppedAt; _steppedAt = time;
        if (dt is > 0 and < 1) _travelled += _way * (float)dt;
        if (MathF.Abs(_travelled.X) > 1e5f || MathF.Abs(_travelled.Y) > 1e5f) _travelled = Vector2.Zero; // past a day of air: start again (once, rather than lose the noise's detail)
    }

    /// <summary><paramref name="wind"/> turned to the mean way the air has gone since <paramref name="since"/> (<see cref="Travelled"/> then), so smoke carried since
    /// then keeps the path it was blown along instead of swinging round its source as the way turns. Today's way when too little air has gone to tell.</summary>
    public static Vector3 Along(Vector3 wind, Vector2 since)
    {
        var gone = _travelled - since; var length = gone.Length();
        if (!(length is > 0.05f and < 1e4f)) return wind; // just born, or the count started again
        var speed = new Vector2(wind.X, wind.Z).Length(); gone /= length;
        return new Vector3(gone.X * speed, wind.Y, gone.Y * speed);
    }

    private static Vector2 Start(double degrees) { var (s, c) = Math.SinCos(degrees * Math.PI / 180); return new Vector2((float)c, (float)s); }
}
