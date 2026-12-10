namespace Dirtside.Net;

/// <summary>
/// v0.3: the real pipe: one System.Net.WebSockets.ClientWebSocket to the server (docs/ONLINE.md "Pipes"). It connects on its own task as soon as it is made; keeps a ReceiveAsync
/// waiting at all times (protocol pings need it); sends from a queue on its own task; cuts messages larger than one piece into pieces as docs/ONLINE.md says; and, when made with
/// <c>again</c>, reconnects by itself after a drop at those waits (seconds; the last repeats) with the same address and headers (State Down meanwhile, Opened grows on success).
/// A close word from the server (docs/ONLINE.md "Close words") that means "for good" stops the reconnecting.
/// Wave 0 contract stub: it never connects (State Closed, Why "unbuilt"). mp-netwar fills it; the constructor's signature stays.
/// </summary>
public sealed class WsPipe : IPipe
{
    /// <param name="address">wss://... (OnlineData.Socket).</param>
    /// <param name="headers">Sent with the opening request: X-PG-Build, X-PG-Proto, and X-PG-Token for a match (docs/ONLINE.md "Routes").</param>
    /// <param name="again">Waits between tries after a drop (online.json lobby.reconnectSeconds or match.reconnectSeconds); null: a drop closes it for good.</param>
    /// <param name="keepAliveSeconds">ClientWebSocketOptions.KeepAliveInterval.</param>
    /// <param name="keepAliveTimeoutSeconds">ClientWebSocketOptions.KeepAliveTimeout: no pong this long and the link is lost.</param>
    public WsPipe(Uri address, IReadOnlyList<(string Name, string Value)> headers, float[]? again, float keepAliveSeconds, float keepAliveTimeoutSeconds)
    {
        Address = address; Headers = headers;
    }

    public Uri Address { get; }
    public IReadOnlyList<(string Name, string Value)> Headers { get; }

    public PipeState State => PipeState.Closed; public int Opened => 0; public string Why => "unbuilt"; public int Waiting => 0; public long SentBytes => 0; public long TakenBytes => 0;
    public bool Send(ReadOnlySpan<byte> message, bool text = false, int most = int.MaxValue) => false;
    public bool TryTake(out PipeMessage message) { message = default; return false; }
    public void Return(in PipeMessage message) { }
    public void Close(string why) { }
    public void Dispose() { }
}
