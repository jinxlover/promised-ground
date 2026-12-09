using System.Numerics;

namespace Dirtside.Sim;

/// <summary>
/// v0.1.6 (shells): an artillery round's flight, the rules' own (rules and picture share this one copy of the maths, as RocketPath for rockets). The rules give every round
/// its muzzle, the moment it left, its burst and the moment it bursts (<see cref="RoundView"/>); between them it falls freely under <see cref="Planet.Gravity"/>: the one arc
/// that leaves the muzzle then and arrives there and then. No drag (the guns' sums have none either). Places are in metres in any frame whose Y is up.
/// </summary>
public static class RoundPath
{
    /// <summary>Where the round is <paramref name="t"/> seconds after it left <paramref name="from"/>, flying <paramref name="flight"/> seconds to <paramref name="to"/>.</summary>
    public static Vector3 At(Vector3 from, Vector3 to, float flight, float t)
    {
        if (flight <= 1e-4f) return to; t = Math.Clamp(t, 0, flight);
        return Vector3.Lerp(from, to, t / flight) + new Vector3(0, 0.5f * Planet.Gravity * t * (flight - t), 0);
    }

    /// <summary>Its velocity then (m/s): the way its nose points.</summary>
    public static Vector3 Way(Vector3 from, Vector3 to, float flight, float t)
    {
        if (flight <= 1e-4f) return new Vector3(0, -1, 0); t = Math.Clamp(t, 0, flight);
        return (to - from) / flight + new Vector3(0, Planet.Gravity * (0.5f * flight - t), 0);
    }

    /// <summary>How high it climbs above the straight line between muzzle and burst, at the middle of its flight (m).</summary>
    public static float Rise(float flight) => Planet.Gravity * flight * flight / 8;
}
