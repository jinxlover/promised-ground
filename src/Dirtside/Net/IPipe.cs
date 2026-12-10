using System.Buffers;
using System.Collections.Concurrent;

namespace Dirtside.Net;

// v0.3 contract (online play; docs/ONLINE.md "Pipes"). Wave 0, frozen: the lobby client (mp-lobby), the match link (mp-netwar) and the one crash check all talk through IPipe.
// WsPipe (Net/WsPipe.cs, mp-netwar) is the real one, a ClientWebSocket; LoopPipe below joins two ends inside one program.

/// <summary>How a pipe stands. Down: the connection dropped and it is trying again by itself (a WsPipe made to reconnect); Closed: for good, <see cref="IPipe.Why"/> says why.</summary>
public enum PipeState : byte { Connecting, Open, Down, Closed }

/// <summary>One whole message taken from a pipe: its bytes are <c>Bytes[..Length]</c>, lent from a pool. Give it back with <see cref="IPipe.Return"/> once read; never keep it.</summary>
public readonly record struct PipeMessage(byte[] Bytes, int Length, bool Text)
{
    public ReadOnlySpan<byte> Span => Bytes.AsSpan(0, Length);
}

/// <summary>
/// One connection carrying whole messages both ways: binary frames (docs/ONLINE.md "Match frames") or JSON text (the lobby). Every member may be called from any thread.
/// Sending never blocks and never waits for the network; the bytes are copied at once. Received messages wait in order until taken.
/// </summary>
public interface IPipe : IDisposable
{
    PipeState State { get; }
    /// <summary>Grows each time a connection opens (1 after the first). A user that must say hello again after a reconnect compares it with the last it saw.</summary>
    int Opened { get; }
    /// <summary>Why it is Down or Closed: a word from docs/ONLINE.md "Close words" ("" while all is well).</summary>
    string Why { get; }
    /// <summary>Messages waiting to be sent.</summary>
    int Waiting { get; }
    /// <summary>Queues one whole message. False: not sent (closed, or <paramref name="most"/> messages already wait: the caller skips ahead instead, plan 2.4 "Backpressure").</summary>
    bool Send(ReadOnlySpan<byte> message, bool text = false, int most = int.MaxValue);
    /// <summary>The oldest message received and not yet taken. False: none waits.</summary>
    bool TryTake(out PipeMessage message);
    /// <summary>Gives a taken message's bytes back to the pool.</summary>
    void Return(in PipeMessage message);
    /// <summary>Closes for good (no reconnect), saying why to the other end where it can.</summary>
    void Close(string why);
    /// <summary>Bytes sent and received so far (for the problem report and the bandwidth line).</summary>
    long SentBytes { get; }
    long TakenBytes { get; }
}

/// <summary>Two pipe ends joined inside one program: what one sends the other takes, in order. For the one crash check (a host and a guest in one process) and for nothing else.
/// <see cref="Drop"/> cuts the link as a lost connection would (State Down on both) and <see cref="Mend"/> joins it again (Opened grows).</summary>
public sealed class LoopPipe : IPipe
{
    private readonly ConcurrentQueue<PipeMessage> _in = new(); private LoopPipe _other = null!; private volatile PipeState _state = PipeState.Open; private string _why = ""; private int _opened = 1; private long _sent, _taken;
    private LoopPipe() { }

    /// <summary>Two joined ends, both open.</summary>
    public static (LoopPipe A, LoopPipe B) Pair() { var a = new LoopPipe(); var b = new LoopPipe(); a._other = b; b._other = a; return (a, b); }

    public PipeState State => _state; public int Opened => Volatile.Read(ref _opened); public string Why => _why; public int Waiting => 0;
    public long SentBytes => Interlocked.Read(ref _sent); public long TakenBytes => Interlocked.Read(ref _taken);

    public bool Send(ReadOnlySpan<byte> message, bool text = false, int most = int.MaxValue)
    {
        if (_state != PipeState.Open || _other._state != PipeState.Open) return false; var bytes = ArrayPool<byte>.Shared.Rent(Math.Max(1, message.Length)); message.CopyTo(bytes);
        _other._in.Enqueue(new PipeMessage(bytes, message.Length, text)); Interlocked.Add(ref _sent, message.Length); return true;
    }

    public bool TryTake(out PipeMessage message)
    {
        if (!_in.TryDequeue(out message)) return false; Interlocked.Add(ref _taken, message.Length); return true;
    }

    public void Return(in PipeMessage message) { if (message.Bytes is { Length: > 0 } b) ArrayPool<byte>.Shared.Return(b); }

    /// <summary>The link is lost for a while: both ends Down, what was on its way is gone.</summary>
    public void Drop() { Lose(this); Lose(_other); static void Lose(LoopPipe p) { if (p._state == PipeState.Closed) return; p._state = PipeState.Down; p._why = "lost"; while (p._in.TryDequeue(out var m)) p.Return(m); } }
    /// <summary>The link is back: both ends Open again, Opened grows on both.</summary>
    public void Mend() { Back(this); Back(_other); static void Back(LoopPipe p) { if (p._state != PipeState.Down) return; p._state = PipeState.Open; p._why = ""; Interlocked.Increment(ref p._opened); } }

    public void Close(string why) { Shut(this, why); Shut(_other, why); static void Shut(LoopPipe p, string w) { if (p._state == PipeState.Closed) return; p._state = PipeState.Closed; p._why = w; } }
    public void Dispose() { Close(_why == "" ? "closed" : _why); while (_in.TryDequeue(out var m)) Return(m); }
}
