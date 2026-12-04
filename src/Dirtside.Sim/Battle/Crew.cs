namespace Dirtside.Sim.Battle;

/// <summary>
/// The simulation's own threads. <see cref="Run"/> hands out numbered pieces of work and returns when all are done. Which thread does which
/// piece is luck, so a piece may write only what belongs to it. Nothing is allocated after the start; idle threads sleep.
/// </summary>
internal sealed class Crew : IDisposable
{
    private readonly Thread[] _threads; private readonly SemaphoreSlim _wake = new(0);
    private Action<int, int> _job = (_, _) => { }; private volatile int _count; private long _ticket; private int _left, _sleeping; private volatile bool _stop; private volatile Exception? _broke;

    public Crew(int workers)
    {
        Workers = Math.Max(1, workers); _threads = new Thread[Workers - 1];
        for (var i = 0; i < _threads.Length; i++) { var w = i + 1; _threads[i] = new Thread(() => Work(w), 512 * 1024) { IsBackground = true, Name = $"battle {w}" }; _threads[i].Start(); }
    }

    public int Workers { get; }

    /// <summary>Runs job(piece, worker) for every piece below count. Keep the delegate in a field: making one each time allocates.</summary>
    public void Run(Action<int, int> job, int count)
    {
        if (count <= 0) return;
        if (Workers == 1 || count == 1) { for (var i = 0; i < count; i++) job(i, 0); return; }
        _job = job; _count = count; Volatile.Write(ref _left, count); Interlocked.Exchange(ref _ticket, ((Volatile.Read(ref _ticket) >> 32) + 1) << 32);
        var asleep = Math.Min(Volatile.Read(ref _sleeping), count - 1); if (asleep > 0) _wake.Release(asleep);
        Take(Volatile.Read(ref _ticket) >> 32, 0); var spin = new SpinWait(); while (Volatile.Read(ref _left) > 0) spin.SpinOnce(-1);
        if (_broke is { } e) { _broke = null; throw new InvalidOperationException("A piece of the battle failed.", e); }
    }

    private void Take(long generation, int worker)
    {
        while (true)
        {
            var t = Volatile.Read(ref _ticket); if (t >> 32 != generation) return; var i = (int)(t & 0xFFFFFFFF); if (i >= _count) return;
            if (Interlocked.CompareExchange(ref _ticket, t + 1, t) != t) continue;
            try { _job(i, worker); } catch (Exception e) { _broke = e; }
            Interlocked.Decrement(ref _left);
        }
    }

    private void Work(int worker)
    {
        long seen = 0;
        while (!_stop)
        {
            var g = Volatile.Read(ref _ticket) >> 32; if (g != seen) { seen = g; Take(g, worker); continue; }
            var spins = 0; while (spins < 300 && Volatile.Read(ref _ticket) >> 32 == seen) { Thread.SpinWait(20); spins++; }
            if (Volatile.Read(ref _ticket) >> 32 != seen) continue;
            Interlocked.Increment(ref _sleeping); if (Volatile.Read(ref _ticket) >> 32 == seen && !_stop) _wake.Wait(50); Interlocked.Decrement(ref _sleeping);
        }
    }

    public void Dispose() { _stop = true; _wake.Release(Workers); foreach (var t in _threads) t.Join(500); }
}
