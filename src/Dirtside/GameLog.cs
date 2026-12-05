using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace Dirtside;

/// <summary>What a line of the log is about. Each can be told to say more.</summary>
public enum Area : byte { Game, Rules, Decisions, Orders, Artillery, Effects, Sound, Graphics, Input, Files }

/// <summary>
/// One readable log for each time the game runs, in %APPDATA%\Promised Ground\logs (<see cref="Homes.Player"/>). Lines are only handed over here; another thread writes them, without the player's folders (<see cref="Homes.Hide(string)"/>). Before <see cref="Start"/> nothing is kept.
/// </summary>
public static class GameLog
{
    private const int Keep = 20, Remembered = 400; private const long Verbose = 24L << 20, Most = 32L << 20;
    private readonly record struct Line(string? File, string Text); private static readonly BlockingCollection<Line> Waiting = new(new ConcurrentQueue<Line>(), 100000); private static readonly string[] Last = new string[Remembered]; private static long _last; private static int _crashed;
    private static Thread? _writer; private static StreamWriter? _file; private static long _bytes; private static bool _full, _overflow; private static readonly Dictionary<string, StreamWriter> Others = []; private static readonly object Writing = new();

    /// <summary>The folder for this session's log, and its file. "" before the start.</summary>
    public static string Folder { get; private set; } = "";
    public static string Path { get; private set; } = "";
    /// <summary>The battle's tick, written beside the clock. Set by whoever steps the battle.</summary>
    public static long Tick { get; set; }
    /// <summary>One bit for each area that says everything.</summary>
    public static int More { get; set; }
    public static bool On(Area a) => (More & 1 << (int)a) != 0;

    public static void Start(string folder, string head)
    {
        if (_writer is not null) return; Directory.CreateDirectory(folder); Folder = folder; var name = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture); Path = System.IO.Path.Combine(folder, name + ".txt"); for (var k = 2; File.Exists(Path); k++) Path = System.IO.Path.Combine(folder, $"{name} ({k}).txt");
        _file = new StreamWriter(new FileStream(Path, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete), new UTF8Encoding(false)); _file.WriteLine(Homes.Hide(head)); _file.WriteLine("Each line: clock, tick of the battle (20 a second), what it is about, what happened."); _file.Flush(); Clear(folder);
        _writer = new Thread(Write) { IsBackground = true, Name = "log", Priority = ThreadPriority.BelowNormal }; _writer.Start();
    }

    /// <summary>Only the newest sessions stay, each with its recordings.</summary>
    private static void Clear(string folder)
    {
        foreach (var f in new DirectoryInfo(folder).GetFiles("*.txt").Where(f => !f.Name.Contains("battle")).OrderByDescending(f => f.Name, StringComparer.Ordinal).Skip(Keep)) try { var stem = System.IO.Path.GetFileNameWithoutExtension(f.Name); foreach (var r in Directory.GetFiles(folder, stem + " battle *.txt")) File.Delete(r); f.Delete(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Always written.</summary>
    public static void Say(Area a, string words)
    {
        var line = string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:HH:mm:ss.fff} {Tick,6}  {a,-9} {words}"); Last[(Interlocked.Increment(ref _last) - 1) % Remembered] = line; if (_writer is not null && !Waiting.TryAdd(new Line(null, line))) _overflow = true;
    }

    /// <summary>Written when that area is told to say everything. Ask <see cref="On"/> first if making the words costs something.</summary>
    public static void Tell(Area a, string words) { if (On(a)) Say(a, words); }

    /// <summary>A line for a file beside the log (a battle's recording).</summary>
    public static void Beside(string file, string line) { if (_writer is not null) Waiting.TryAdd(new Line(file, line)); }

    private static void Write()
    {
        while (!Waiting.IsCompleted)
        {
            if (!Waiting.TryTake(out var l, 250)) { lock (Writing) Flush(); continue; } lock (Writing) { var n = 0; do Put(l); while (++n < 2000 && Waiting.TryTake(out l)); if (Waiting.Count == 0) Flush(); }
        }
    }

    private static void Flush() { try { _file?.Flush(); foreach (var o in Others.Values) o.Flush(); } catch (Exception e) when (e is IOException or ObjectDisposedException) { } }

    private static void Put(Line l)
    {
        l = l with { Text = Homes.Hide(l.Text) }; try
        {
            if (l.File is { } f) { if (!Others.TryGetValue(f, out var o)) Others[f] = o = new StreamWriter(new FileStream(f, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete), new UTF8Encoding(false)); o.WriteLine(l.Text); return; }
            if (_full || _file is null) return; _bytes += l.Text.Length + 2; _file.WriteLine(l.Text); if (_overflow) { _overflow = false; _file.WriteLine("(some lines were lost here: too many at once)"); }
            if (_bytes > Verbose && More != 0) { More = 0; _file.WriteLine("(the log has grown large: saying everything was switched off for all areas)"); } if (_bytes > Most) { _full = true; _file.WriteLine("(the log is full; only a crash is still written)"); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Everything handed over so far is in the files.</summary>
    public static void Settle()
    {
        if (_writer is null) return; lock (Writing) { while (Waiting.TryTake(out var l)) Put(l); Flush(); }
    }

    /// <summary>An error nobody caught. Written at once, with what led up to it. False: another one was first.</summary>
    public static bool Crash(Exception? e, IEnumerable<string> before)
    {
        if (Interlocked.Exchange(ref _crashed, 1) != 0) return false; Settle(); lock (Writing) try
        {
            if (_file is null) return true; _file.WriteLine(); _file.WriteLine("==== THE GAME STOPPED BECAUSE OF AN ERROR ===="); _file.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:HH:mm:ss.fff}, tick {Tick}")); foreach (var line in (e?.ToString() ?? "Nobody said what.").Split('\n')) _file.WriteLine(Homes.Hide(line.TrimEnd('\r'))); _file.WriteLine(); _file.WriteLine("---- the last things the log heard ----");
            var n = Interlocked.Read(ref _last); for (var i = Math.Max(0, n - Remembered); i < n; i++) _file.WriteLine(Homes.Hide(Last[i % Remembered])); _file.WriteLine(); _file.WriteLine("---- the last things the battle did ----"); foreach (var l in before) _file.WriteLine(Homes.Hide(l)); _file.WriteLine("==== END ===="); Flush();
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or ObjectDisposedException) { } return true;
    }

    public static void End() { if (_writer is null) return; if (_crashed == 0) Say(Area.Game, "The game was closed in the ordinary way."); Settle(); }

    /// <summary>Everything the rest of the program prints goes into the log, line by line.</summary>
    public sealed class Printed(bool wrong) : TextWriter
    {
        private readonly StringBuilder _now = new(); public override Encoding Encoding => Encoding.UTF8;
        public override void Write(char c) { string? line = null; lock (_now) { if (c == '\n') { line = _now.ToString().TrimEnd('\r'); _now.Clear(); } else _now.Append(c); } if (!string.IsNullOrWhiteSpace(line)) Say(Area.Game, wrong ? "WRONG: " + line : line); }
        public override void Write(string? s) { if (s is null) return; foreach (var c in s) Write(c); }
        public override void WriteLine(string? s) { Write(s); Write('\n'); }
    }
}
