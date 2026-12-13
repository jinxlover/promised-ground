using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace Dirtside.Assets;

/// <summary>
/// v0.3.11 (load): how the game's big files are read while it starts. The owner's game stands on a USB hard disk: one large file alone comes at 71 MB/s, several at once at 41, and each small file
/// costs 8 ms whatever its size. So (1) one file is read at a time, whoever asks; (2) one thread reads them all ahead into Windows' memory, in the order the last start wanted them, while
/// the others unpack.
/// Nothing depends on any of it: whatever goes wrong here, a file is read as it always was.
/// </summary>
public static class AssetFiles
{
    private readonly record struct Source(string Full, string Name, long Length);
    /// <summary>What a start reads of the assets folder. Volumes only when they are packed (the raw ones are read when it is their turn: 1.4 GB nobody needs twice).</summary>
    private static readonly string[] Folders = ["textures", "models", "anim", "places", "volumes", "audio"];
    internal const long MostVolume = 8 << 20;
    private static readonly SemaphoreSlim One = new(1); private static int _waiting;
    private static readonly ConcurrentDictionary<string, bool> Seen = new(StringComparer.OrdinalIgnoreCase); // in Windows' memory by now
    private static readonly List<string> Order = []; private static readonly HashSet<string> Ordered = new(StringComparer.OrdinalIgnoreCase); private static bool _ordering = true;
    private static readonly TaskCompletionSource FirstRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static string _root = ""; private static bool _begun; private static int _stood;
    private static long _bytes, _ticks; private static (long Bytes, long Ticks) _told;

    private static string OrderFile => Path.Combine(Homes.Cache, "read order.txt");

    /// <summary>All of a file, as File.ReadAllBytes gives it (and fails).</summary>
    public static byte[] Read(string path)
    {
        var full = Path.GetFullPath(path); Note(full);
        if (Seen.ContainsKey(full)) return File.ReadAllBytes(full);
        Interlocked.Increment(ref _waiting); One.Wait(); Interlocked.Decrement(ref _waiting);
        try { var t = Stopwatch.GetTimestamp(); var bytes = File.ReadAllBytes(full); Count(bytes.Length, t); Seen[full] = true; return bytes; }
        finally { One.Release(); }
    }

    /// <summary>A long read of somebody's own, when it is its turn: two at once take twice as long on a hard disk.</summary>
    public static void Turn(long bytes, Action read)
    {
        Interlocked.Increment(ref _waiting); One.Wait(); Interlocked.Decrement(ref _waiting);
        try { var t = Stopwatch.GetTimestamp(); read(); Count(bytes, t); } finally { One.Release(); }
    }

    /// <summary>Done when what a battle's picture needs has been read ahead (or nobody reads ahead): the sounds are read after it.</summary>
    public static Task Pictures => _begun ? FirstRead.Task : Task.CompletedTask;

    /// <summary>The thread that reads ahead begins (once, first thing in the window's start).</summary>
    public static void Ahead()
    {
        if (_begun) return; _begun = true; new Thread(ReadAhead) { IsBackground = true, Name = "reading ahead" }.Start();
    }

    /// <summary>The first picture stands: the sounds need not wait for what it did without, and the order its files were wanted in is written down for the next start.</summary>
    public static void Stands()
    {
        FirstRead.TrySetResult(); if (!_begun || Interlocked.Exchange(ref _stood, 1) != 0) return;
        string[] order; lock (Order) { _ordering = false; order = [.. Order]; }
        WriteOrder(order);
    }

    /// <summary>Since this was last asked: megabytes read from the game's folder, and the seconds that took.</summary>
    public static (double Mb, double Seconds) Taken()
    {
        var now = (Interlocked.Read(ref _bytes), Interlocked.Read(ref _ticks)); var was = _told; _told = now;
        return ((now.Item1 - was.Bytes) / 1048576.0, (now.Item2 - was.Ticks) / (double)Stopwatch.Frequency);
    }

    private static void Count(long bytes, long began) { Interlocked.Add(ref _bytes, bytes); Interlocked.Add(ref _ticks, Stopwatch.GetTimestamp() - began); }
    private static void Note(string full) { if (!_ordering || !_begun) return; lock (Order) if (_ordering && Ordered.Add(full)) Order.Add(full); }

    private static void ReadAhead()
    {
        try
        {
            _root = AssetFolder.Find(); var rank = Ranks(); var firsts = true; var room = new byte[1 << 20];
            var lean = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes < 12L << 30; // a PC with little memory would throw out what the battle still needs
            foreach (var (file, when) in List().Select(f => (f, rank(f))).OrderBy(f => f.Item2.Group).ThenBy(f => f.Item2.Place).ThenBy(f => f.f.Full, StringComparer.OrdinalIgnoreCase))
            {
                if (firsts && when.Group > 0) { firsts = false; FirstRead.TrySetResult(); }
                if (when.Group > 1 && lean) break;
                if (Seen.ContainsKey(file.Full)) continue;
                while (Volatile.Read(ref _waiting) > 0) Thread.Sleep(1); // whoever needs a file now goes first
                One.Wait();
                try
                {
                    if (Seen.ContainsKey(file.Full)) continue;
                    var t = Stopwatch.GetTimestamp(); long n = 0; using (var s = new FileStream(file.Full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan)) while (s.Read(room) is var got and > 0) n += got;
                    Count(n, t); Seen[file.Full] = true;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // whoever needs it will say so
                finally { One.Release(); }
            }
        }
        catch (Exception e) { GameLog.Say(Area.Game, $"Reading ahead stopped: {e.Message}"); } // only slower
        finally { FirstRead.TrySetResult(); }
    }

    /// <summary>Every file of <see cref="Folders"/>, from the folders' own lists (no file is opened for it).</summary>
    private static List<Source> List()
    {
        var all = new List<Source>(4096);
        foreach (var folder in Folders)
            if (new DirectoryInfo(Path.Combine(_root, folder)) is { Exists: true } d)
                foreach (var f in d.EnumerateFiles("*", SearchOption.AllDirectories))
                    if (f.Length > 0 && (folder != "volumes" || f.Length <= MostVolume)) all.Add(new(f.FullName, Path.GetRelativePath(_root, f.FullName), f.Length));
        return all;
    }

    /// <summary>When a file is read: 0 what the last start's first picture used, in its order (with nothing written down yet: every picture, model and clip), 1 the sounds, 2 the rest.</summary>
    private static Func<Source, (int Group, int Place)> Ranks()
    {
        var known = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        try { if (File.Exists(OrderFile)) foreach (var l in File.ReadLines(OrderFile)) known.TryAdd(l, known.Count); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        var some = known.Count > 100; string models = Path.Combine("textures", "models") + Path.DirectorySeparatorChar, places = Path.Combine("textures", "places"), paint = Path.Combine("textures", "paint");
        return f =>
        {
            if (f.Name.StartsWith("audio", StringComparison.OrdinalIgnoreCase)) return (1, 0); if (known.TryGetValue(f.Name, out var at)) return (0, at);
            bool In(string folder) => f.Name.StartsWith(folder, StringComparison.OrdinalIgnoreCase);
            return (some ? 2 : 0, In(models) ? 4 : In(places) || In(paint) ? 5 : In("textures") ? 1 : In("models") ? 2 : In("anim") ? 3 : In("volumes") ? 6 : 7);
        };
    }

    private static void WriteOrder(string[] order)
    {
        var names = order.Where(f => f.StartsWith(_root, StringComparison.OrdinalIgnoreCase)).Select(f => Path.GetRelativePath(_root, f)).ToArray(); if (_root == "" || names.Length <= 100) return;
        try
        {
            if (File.Exists(OrderFile) && File.ReadLines(OrderFile).SequenceEqual(names)) return;
            Directory.CreateDirectory(Homes.Cache); var part = $"{OrderFile}.{Environment.ProcessId}.part"; File.WriteAllLines(part, names); File.Move(part, OrderFile, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // the next start reads in the plain order
    }
}
