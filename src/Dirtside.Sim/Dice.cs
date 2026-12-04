namespace Dirtside.Sim;

/// <summary>The only source of chance in the rules: splitmix/xorshift, the same on every machine. Each system keeps its own.</summary>
public struct Dice(ulong seed)
{
    private ulong _s = Mix(seed) | 1;
    public static ulong Mix(ulong z)
    {
        z += 0x9E3779B97F4A7C15UL; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; return z ^ (z >> 31);
    }
    public ulong Next() { _s ^= _s << 13; _s ^= _s >> 7; _s ^= _s << 17; return _s * 0x2545F4914F6CDD1DUL; }
    /// <summary>0 up to but not including 1.</summary>
    public float Unit() => (Next() >> 40) * (1f / 16777216f);
    public float Range(float a, float b) => a + (b - a) * Unit();
    public int Below(int n) => (int)(Next() >> 33) % n;
    public bool Chance(float p) => Unit() < p;
}
