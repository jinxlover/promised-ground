using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Dirtside.Net;

/// <summary>
/// v0.3 (mp-lobby): how many play online, for the main menu's "12 online" beside Play Online (plan 2.2, 2.6). <c>GET /count</c> with the build header, once when the main menu
/// shows and then every online.json menu.countPollSeconds, only while it shows: the menu calls <see cref="Frame"/> each frame it draws, and nothing asks while it doesn't.
/// No name or id is sent. Off-line, or the server doesn't answer: the words are "" (the menu shows nothing); the button still works.
/// </summary>
public sealed class CountPoll : IDisposable
{
    /// <summary>A larger answer than 4096 bytes fails before it is read whole (review 6).</summary>
    private static readonly Lazy<HttpClient> Client = new(() => new HttpClient { Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = 4096 });
    private Task? _asking; private CancellationTokenSource? _stop; private double _next = double.NegativeInfinity, _lastFrame = double.NegativeInfinity; private volatile LobbyCounts? _counts; private LobbyCounts? _wordsOf; private string _words = "";

    /// <summary>The newest counts (null: none yet, or the last ask failed).</summary>
    public LobbyCounts? Counts => _counts;

    /// <summary>"12 online": people in the lobby and at war (two a war), or "" when unknown. Made again only when the counts change.</summary>
    public string Words
    {
        get
        {
            var c = _counts; if (ReferenceEquals(c, _wordsOf)) return _words; _wordsOf = c;
            return _words = c is null ? "" : (c.Online + 2 * c.Wars).ToString(CultureInfo.InvariantCulture) + " online";
        }
    }

    /// <summary>Each frame the main menu shows (window thread; never blocks). A menu that was away a while asks at once when it comes back.</summary>
    public void Frame(double now)
    {
        var o = OnlineData.Now; if (now - _lastFrame > 1) _next = Math.Min(_next, now); _lastFrame = now;
        if (now < _next || _asking is { IsCompleted: false }) return; _next = now + Math.Max(5, o.Menu.CountPollSeconds);
        _stop ??= new CancellationTokenSource(); var stop = _stop.Token; var seconds = Math.Max(1, o.Menu.TimeoutSeconds); Uri address;
        try { address = o.Plain(Wire.CountPath); } catch (UriFormatException) { _counts = null; return; }
        _asking = Task.Run(async () =>
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop); timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
                using var ask = new HttpRequestMessage(HttpMethod.Get, address); ask.Headers.TryAddWithoutValidation(Wire.BuildHeader, GameVersion.Build); ask.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                using var answer = await Client.Value.SendAsync(ask, HttpCompletionOption.ResponseContentRead, timeout.Token).ConfigureAwait(false);
                if (!answer.IsSuccessStatusCode) { _counts = null; return; }
                var bytes = await answer.Content.ReadAsByteArrayAsync(timeout.Token).ConfigureAwait(false); if (bytes.Length > 4096) { _counts = null; return; }
                var c = JsonSerializer.Deserialize<LobbyCounts>(bytes, Wire.Json); _counts = c is { Online: >= 0, Humans: >= 0, Bugs: >= 0, Either: >= 0, Wars: >= 0 } ? c : null;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException or IOException or InvalidOperationException or NotSupportedException or ObjectDisposedException) { _counts = null; }
        });
    }

    public void Dispose() { _stop?.Cancel(); _stop?.Dispose(); _stop = null; }
}
