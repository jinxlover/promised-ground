using System.Diagnostics;
using Dirtside.Sim.Battle;

// The allocation tests count the memory of the whole process, so nothing may run beside them.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

/// <summary>The promise that all the rules lean on: every piece of work is done exactly once by the time Run returns.</summary>
public class CrewTests
{
    [Fact]
    public void EveryPieceIsDoneExactlyOnceHoweverTheCountsChange()
    {
        // Small and large jobs by turns: a thread still busy leaving the last one must not touch the next.
        using var crew = new Crew(Math.Clamp(Environment.ProcessorCount, 4, 12)); var did = new int[512]; var stamp = 0; var count = 0; var late = 0; var wrong = 0; string? first = null; var d = new Dirtside.Sim.Dice(3);
        Action<int, int> job = (i, _) => { if (i >= Volatile.Read(ref count)) Interlocked.Increment(ref late); else Interlocked.Increment(ref did[i]); };
        var clock = Stopwatch.StartNew(); while (clock.Elapsed.TotalSeconds < 6)
        {
            stamp++; Volatile.Write(ref count, (stamp & 1) == 0 ? 2 + d.Below(4) : 30 + d.Below(120)); Array.Clear(did, 0, 512); crew.Run(job, count);
            for (var i = 0; i < count; i++) if (Volatile.Read(ref did[i]) != 1) { wrong++; first ??= $"job {stamp}, piece {i} of {count}: done {did[i]} times"; }
        }
        Assert.True(wrong + late == 0, $"{wrong} wrong pieces and {late} out of range in {stamp} jobs; {first}");
    }
}
