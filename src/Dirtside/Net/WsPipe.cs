using System.Buffers;
using System.Collections.Concurrent;
using System.Net.WebSockets;

namespace Dirtside.Net;

/// <summary>
/// v0.3: the real pipe: one System.Net.WebSockets.ClientWebSocket to the server (docs/ONLINE.md "Pipes"). It connects on its own task as soon as it is made; keeps a ReceiveAsync
/// waiting at all times (protocol pings need it); sends from a queue on its own task; sends a message larger than one piece (online.json match.pieceBytes) as WebSocket
/// fragments of that size; and, when made with <c>again</c>, reconnects by itself after a drop at those waits (seconds; the last repeats) with the same address and headers
/// (State Down meanwhile, Opened grows on success). A close word from the server (docs/ONLINE.md section 4) that means "for good" stops the reconnecting.
/// Messages waiting to be sent when the link drops are thrown away: after a reconnect the user says hello again.
/// </summary>
public sealed class WsPipe : IPipe
{
    private readonly float[]? _again; private readonly TimeSpan _keepAlive, _keepAliveTimeout, _connectWait; private readonly int _piece, _mostIn;
    private readonly ConcurrentQueue<PipeMessage> _in = new(); private readonly ConcurrentQueue<PipeMessage> _out = new(); private readonly SemaphoreSlim _wake = new(0);
    private readonly CancellationTokenSource _stop = new(); private volatile PipeState _state = PipeState.Connecting; private volatile string _why = ""; private int _opened, _waiting; private long _sent, _taken;
    private ClientWebSocket? _ws; private readonly object _gate = new(); private volatile bool _flushing;

    /// <param name="address">wss://... (OnlineData.Socket).</param>
    /// <param name="headers">Sent with the opening request: X-PG-Build, X-PG-Proto, and X-PG-Token for a match (docs/ONLINE.md "Routes").</param>
    /// <param name="again">Waits between tries after a drop (online.json lobby.reconnectSeconds or match.reconnectSeconds); null: a drop closes it for good.</param>
    /// <param name="keepAliveSeconds">ClientWebSocketOptions.KeepAliveInterval.</param>
    /// <param name="keepAliveTimeoutSeconds">ClientWebSocketOptions.KeepAliveTimeout: no pong this long and the link is lost.</param>
    public WsPipe(Uri address, IReadOnlyList<(string Name, string Value)> headers, float[]? again, float keepAliveSeconds, float keepAliveTimeoutSeconds)
    {
        Address = address; Headers = headers; _again = again is { Length: > 0 } ? again : null;
        _keepAlive = TimeSpan.FromSeconds(Math.Clamp(keepAliveSeconds, 1, 600)); _keepAliveTimeout = TimeSpan.FromSeconds(Math.Clamp(keepAliveTimeoutSeconds, 1, 600));
        var o = OnlineData.Now; _connectWait = TimeSpan.FromSeconds(Math.Clamp(o.Menu.TimeoutSeconds, 1, 120)); _piece = Math.Clamp(o.Match.PieceBytes, 4096, 1 << 22); _mostIn = Math.Clamp(Math.Max(o.Match.FrameMostBytes, o.Lobby.MessageMostBytes) * 2, 65536, Wire.MostUnpacked);
        _ = Task.Run(Run);
    }

    public Uri Address { get; }
    public IReadOnlyList<(string Name, string Value)> Headers { get; }

    public PipeState State => _state; public int Opened => Volatile.Read(ref _opened); public string Why => _why; public int Waiting => Math.Max(0, Volatile.Read(ref _waiting));
    public long SentBytes => Interlocked.Read(ref _sent); public long TakenBytes => Interlocked.Read(ref _taken);

    public bool Send(ReadOnlySpan<byte> message, bool text = false, int most = int.MaxValue)
    {
        if (_state != PipeState.Open || Waiting >= most) return false;
        var bytes = ArrayPool<byte>.Shared.Rent(Math.Max(1, message.Length)); message.CopyTo(bytes); Interlocked.Increment(ref _waiting); _out.Enqueue(new PipeMessage(bytes, message.Length, text)); _wake.Release(); return true;
    }

    public bool TryTake(out PipeMessage message)
    {
        if (!_in.TryDequeue(out message)) return false; Interlocked.Add(ref _taken, message.Length); return true;
    }

    public void Return(in PipeMessage message) { if (message.Bytes is { Length: > 0 } b) ArrayPool<byte>.Shared.Return(b); }

    public void Close(string why)
    {
        ClientWebSocket? ws;
        lock (_gate) { if (_state == PipeState.Closed) return; _state = PipeState.Closed; _why = why; ws = _ws; }
        if (ws is not null && ws.State == WebSocketState.Open)
        {
            var words = why.Length > 120 ? why[..120] : why; _flushing = true; // v0.3 join: what was queued before the close (a Leave or End frame) still goes out, for at most two seconds
            _ = Task.Run(async () => { try { for (var i = 0; i < 40 && Waiting > 0 && ws.State == WebSocketState.Open; i++) await Task.Delay(50).ConfigureAwait(false); await Shut(ws, WebSocketCloseStatus.NormalClosure, words).ConfigureAwait(false); } finally { _flushing = false; _stop.Cancel(); } });
        }
        else _stop.Cancel();
        _wake.Release();
    }

    public void Dispose()
    {
        Close(_why == "" ? "closed" : _why); if (!_flushing) Drain(); while (_in.TryDequeue(out var m)) Return(m); // a flushing close leaves the queue to the send task (the connection's task drains the rest)
    }

    // ---- The connection's own task: connect, read, send, and again after a drop.

    private async Task Run()
    {
        var tries = 0;
        while (!_stop.IsCancellationRequested && _state != PipeState.Closed)
        {
            var ws = new ClientWebSocket(); ws.Options.KeepAliveInterval = _keepAlive; ws.Options.KeepAliveTimeout = _keepAliveTimeout;
            var lost = "lost";
            try
            {
                foreach (var (name, value) in Headers) ws.Options.SetRequestHeader(name, value); // review 10: a bad header ends the pipe as Closed, never a silent dead task
                using (var t = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token)) { t.CancelAfter(_connectWait); await ws.ConnectAsync(Address, t.Token).ConfigureAwait(false); }
                lock (_gate) { if (_state == PipeState.Closed) return; _ws = ws; _why = ""; Interlocked.Increment(ref _opened); _state = PipeState.Open; }
                tries = 0; using var sendStop = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                var sending = Task.Run(() => SendLoop(ws, sendStop.Token)); lost = await ReadLoop(ws, _stop.Token).ConfigureAwait(false); sendStop.Cancel();
                try { await sending.ConfigureAwait(false); } catch (Exception e) when (e is OperationCanceledException or WebSocketException or ObjectDisposedException or IOException) { }
            }
            catch (OperationCanceledException) { }
            catch (Exception e) when (e is WebSocketException or IOException or System.Net.Http.HttpRequestException or InvalidOperationException or ObjectDisposedException) { lost = "lost"; }
            catch (Exception e) when (e is ArgumentException or UriFormatException or NotSupportedException) { lost = "address"; } // the address or a header can't be used: trying again won't help (closed for good, why "address")
            finally
            {
                lock (_gate) if (ReferenceEquals(_ws, ws)) _ws = null;
                try { ws.Abort(); } catch (Exception e) when (e is ObjectDisposedException or InvalidOperationException) { }
                ws.Dispose(); Drain();
            }
            if (_state == PipeState.Closed || _stop.IsCancellationRequested) break;
            if (lost != "lost" || _again is null) { lock (_gate) if (_state != PipeState.Closed) { _state = PipeState.Closed; _why = lost; } break; } // a close word for good, or no reconnecting
            lock (_gate) { if (_state == PipeState.Closed) break; _state = PipeState.Down; _why = "lost"; }
            var wait = _again[Math.Min(tries, _again.Length - 1)]; tries++;
            try { await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(wait, 0.1, 600)), _stop.Token).ConfigureAwait(false); } catch (OperationCanceledException) { break; }
            lock (_gate) { if (_state == PipeState.Closed) break; _state = PipeState.Connecting; }
        }
        lock (_gate) if (_state != PipeState.Closed) { _state = PipeState.Closed; if (_why == "") _why = "closed"; }
    }

    /// <summary>Reads whole messages until the socket closes; returns the close word: "lost" (try again), or token, replaced, over, refused, closed (for good).</summary>
    private async Task<string> ReadLoop(ClientWebSocket ws, CancellationToken stop)
    {
        var buf = ArrayPool<byte>.Shared.Rent(65536); var n = 0;
        try
        {
            while (true)
            {
                if (buf.Length - n < 16384)
                {
                    if (buf.Length >= _mostIn) { await Shut(ws, WebSocketCloseStatus.MessageTooBig, "big").ConfigureAwait(false); return "lost"; }
                    var bigger = ArrayPool<byte>.Shared.Rent(Math.Min(_mostIn, buf.Length * 2)); buf.AsSpan(0, n).CopyTo(bigger); ArrayPool<byte>.Shared.Return(buf); buf = bigger;
                }
                var r = await ws.ReceiveAsync(buf.AsMemory(n, Math.Min(buf.Length, _mostIn) - n), stop).ConfigureAwait(false);
                if (r.MessageType == WebSocketMessageType.Close) return CloseWord(ws.CloseStatus);
                n += r.Count; if (!r.EndOfMessage) continue;
                _in.Enqueue(new PipeMessage(buf, n, r.MessageType == WebSocketMessageType.Text)); buf = ArrayPool<byte>.Shared.Rent(65536); n = 0;
            }
        }
        catch (OperationCanceledException) { return "closed"; }
        catch (Exception e) when (e is WebSocketException or IOException or ObjectDisposedException or InvalidOperationException) { return ws.CloseStatus is { } s ? CloseWord(s) : "lost"; }
        finally { ArrayPool<byte>.Shared.Return(buf); }
    }

    /// <summary>docs/ONLINE.md section 4: 4001 token, 4002 replaced, 4000 and 4005 over, 4006 refused, 1000 closed (all for good); anything else is a lost link.</summary>
    private static string CloseWord(WebSocketCloseStatus? status) => (int?)status switch
    {
        4001 => "token", 4002 => "replaced", 4000 or 4005 => "over", 4006 => "refused", 1000 => "closed", _ => "lost",
    };

    private async Task SendLoop(ClientWebSocket ws, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            await _wake.WaitAsync(stop).ConfigureAwait(false);
            while (_out.TryDequeue(out var m))
            {
                try
                {
                    var type = m.Text ? WebSocketMessageType.Text : WebSocketMessageType.Binary; var at = 0;
                    do { var len = Math.Min(_piece, m.Length - at); await ws.SendAsync(m.Bytes.AsMemory(at, len), type, at + len >= m.Length, stop).ConfigureAwait(false); at += len; } while (at < m.Length);
                    Interlocked.Add(ref _sent, m.Length);
                }
                finally { Interlocked.Decrement(ref _waiting); Return(m); } // counted as waiting until it has gone, so a close waits for it
            }
        }
    }

    private static async Task Shut(ClientWebSocket ws, WebSocketCloseStatus status, string why)
    {
        try { using var t = new CancellationTokenSource(TimeSpan.FromSeconds(2)); await ws.CloseOutputAsync(status, why, t.Token).ConfigureAwait(false); }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException or IOException) { }
    }

    private void Drain() { while (_out.TryDequeue(out var m)) { Interlocked.Decrement(ref _waiting); Return(m); } }
}
