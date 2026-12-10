using System.Numerics;

namespace Dirtside.Audio;

/// <summary>
/// v0.3.1 (plan 04, the owner: bug sounds "too recurrent"): each sound's cooldown (<see cref="SoundDef.Cooldown"/>), the least seconds before it plays
/// again near the same place. A fixed ring of the last plays of sounds that have a cooldown (which sound, when, where): a new one is refused while an
/// earlier one of the same sound is still within its cooldown and within <c>reach</c> metres. When the ring is full the oldest play is forgotten.
/// A clock that went back (a new battle) forgets the old plays. Nothing is allocated after it is made.
/// </summary>
public sealed class Rests(int size = 256)
{
    private readonly SoundDef?[] _def = new SoundDef?[size];
    private readonly double[] _at = new double[size];
    private readonly Vector3[] _where = new Vector3[size];
    private int _next;

    /// <summary>True: <paramref name="d"/> played less than its cooldown ago within <paramref name="reach"/> metres of <paramref name="at"/>.</summary>
    public bool Resting(SoundDef d, double now, Vector3 at, float reach)
    {
        if (d.Cooldown <= 0) return false;
        var r2 = reach * reach;
        for (var i = 0; i < _def.Length; i++)
            if (ReferenceEquals(_def[i], d) && now >= _at[i] && now - _at[i] < d.Cooldown && Vector3.DistanceSquared(_where[i], at) <= r2)
                return true;
        return false;
    }

    /// <summary><paramref name="d"/> plays now at <paramref name="at"/> (only sounds with a cooldown are kept).</summary>
    public void Played(SoundDef d, double now, Vector3 at)
    {
        if (d.Cooldown <= 0) return;
        _def[_next] = d; _at[_next] = now; _where[_next] = at; _next = (_next + 1) % _def.Length;
    }

    public void Clear() { Array.Clear(_def); _next = 0; }
}
