namespace Dirtside.Sim.Factory;

/// <summary>
/// Where every single thing came from and where it went. For each kind: brought + dug + made = used + eaten + burned + built in + lost + what is
/// still somewhere. <see cref="Check"/> proves it by counting. Liquids are counted in hundredths.
/// </summary>
public sealed class Ledger(int items)
{
    public readonly long[] Brought = new long[items], Dug = new long[items], Made = new long[items], Used = new long[items], Eaten = new long[items],
        Burned = new long[items], BuiltIn = new long[items], Lost = new long[items], Held = new long[items];
    public long Should(int i) => Brought[i] + Dug[i] + Made[i] - Used[i] - Eaten[i] - Burned[i] - BuiltIn[i] - Lost[i];
    /// <summary>Fill <see cref="Held"/> first. Returns the first item that doesn't add up, or -1.</summary>
    public int Check() { for (var i = 0; i < Held.Length; i++) if (Held[i] != Should(i)) return i; return -1; }
}
