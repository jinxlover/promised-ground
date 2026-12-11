using System.Diagnostics;

namespace Dirtside.Sim.Battle;

/// <summary>
/// The simulation's own threads. <see cref="Run"/> hands out numbered pieces of work and returns when all are done. Which thread does which
/// piece is luck, so a piece may write only what belongs to it. Nothing is allocated after the start; idle threads sleep.
/// </summary>
internal sealed class Crew : IDisposable
{
    private readonly Thread[] _threads; private readonly SemaphoreSlim _wake = new(0);
    private Action<int, int> _job = (_, _) => { }; private long _ticket; private int _left, _sleeping; private volatile bool _stop; private volatile Exception? _broke;

    // One number says everything a thread needs to take a piece: which job (upper 32 bits), how many pieces it has (16), which is next (16).
    // So a thread still busy leaving the last job can never take that job's number for a piece of the new one.
    private static long Ticket(long job, int count) => job << 32 | (long)(uint)count << 16;
    private static long Job(long ticket) => (long)((ulong)ticket >> 32);

    public Crew(int workers)
    {
        Workers = Math.Max(1, workers); _threads = new Thread[Workers - 1];
        for (var i = 0; i < _threads.Length; i++) { var w = i + 1; _threads[i] = new Thread(() => Work(w), 512 * 1024) { IsBackground = true, Name = $"battle {w}" }; _threads[i].Start(); }
    }

    public int Workers { get; }
    /// <summary>v0.3.7 (pace, S2): set by the battle while a batch of ticks runs (fast time, 2x and 4x): a worker with nothing to do spins up to <see cref="WarmFor"/> more before it
    /// sleeps, so the one-thread parts of a tick (the war step, Show) don't send them to sleep and every next run need not wake them. How threads wait, not a rule.</summary>
    public volatile bool Warm;
    private static readonly long WarmFor = Stopwatch.Frequency * 3 / 2000; // 1.5 ms
    /// <summary>v0.3.7 (pace, F19): measuring only, written by the calling thread. Runs handed out to the threads; how many of them had to wake sleeping threads, and how many
    /// were woken; Stopwatch ticks in all runs, and in the caller's wait at a run's end for the others (its join).</summary>
    public long Runs, Wakes, Woken, RunTicks, JoinTicks;

    /// <summary>Runs job(piece, worker) for every piece below count. Keep the delegate in a field: making one each time allocates.</summary>
    public void Run(Action<int, int> job, int count)
    {
        if (count <= 0) return; ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 0xFFFF);
        if (Workers == 1 || count == 1) { for (var i = 0; i < count; i++) job(i, 0); return; }
        var began = Stopwatch.GetTimestamp(); var number = Job(Volatile.Read(ref _ticket)) + 1 & 0xFFFFFFFF; _job = job; Volatile.Write(ref _left, count); Interlocked.Exchange(ref _ticket, Ticket(number, count));
        var asleep = Math.Min(Volatile.Read(ref _sleeping), count - 1); if (asleep > 0) { _wake.Release(asleep); Wakes++; Woken += asleep; } Runs++;
        Take(number, 0); var joined = Stopwatch.GetTimestamp(); var spin = new SpinWait(); while (Volatile.Read(ref _left) > 0) spin.SpinOnce(-1); var end = Stopwatch.GetTimestamp(); JoinTicks += end - joined; RunTicks += end - began;
        if (_broke is { } e) { _broke = null; throw new InvalidOperationException("A piece of the battle failed.", e); }
    }

    private void Take(long job, int worker)
    {
        while (true)
        {
            var t = Volatile.Read(ref _ticket); if (Job(t) != job) return; var i = (int)(t & 0xFFFF); if (i >= (int)(t >> 16 & 0xFFFF)) return;
            if (Interlocked.CompareExchange(ref _ticket, t + 1, t) != t) continue;
            // The piece is ours, so Run is still waiting for it and _job is this job's.
            try { _job(i, worker); } catch (Exception e) { _broke = e; }
            Interlocked.Decrement(ref _left);
        }
    }

    private void Work(int worker)
    {
        long seen = 0;
        while (!_stop)
        {
            var g = Job(Volatile.Read(ref _ticket)); if (g != seen) { seen = g; Take(g, worker); continue; }
            var spins = 0; while (spins < 300 && Job(Volatile.Read(ref _ticket)) == seen) { Thread.SpinWait(20); spins++; }
            if (Warm) { var until = Stopwatch.GetTimestamp() + WarmFor; while (Warm && Job(Volatile.Read(ref _ticket)) == seen && Stopwatch.GetTimestamp() < until) Thread.SpinWait(20); } // v0.3.7 (pace, S2)
            if (Job(Volatile.Read(ref _ticket)) != seen) continue;
            Interlocked.Increment(ref _sleeping); if (Job(Volatile.Read(ref _ticket)) == seen && !_stop) _wake.Wait(50); Interlocked.Decrement(ref _sleeping);
        }
    }

    public void Dispose() { _stop = true; _wake.Release(Workers); foreach (var t in _threads) t.Join(500); }
}
