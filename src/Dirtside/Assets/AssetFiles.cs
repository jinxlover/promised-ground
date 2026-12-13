using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace Dirtside.Assets;

/// <summary>
/// v0.3.11 (load): how the game's big files are read while it starts. The owner's game stands on a USB hard disk: one large file alone comes at 71 MB/s, several at once at 41, and each small file
/// costs 8 ms whatever its size. So (1) one file is read at a time, whoever asks; (2) one thread reads them all ahead into Windows' memory, in the order the last start wanted them, while
/// the others unpack; (3) when that was slow, a copy of them all is kept as one file on the drive of the game's cache (<see cref="KeptFiles"/>), and the next start reads that.
/// Nothing depends on any of it: whatever goes wrong here, a file is read as it always was.
/// </summary>
public static class AssetFiles
{
    /// <summary>What a start reads of the assets folder. Volumes only when they are packed (the raw ones are read when it is their turn: 1.4 GB nobody needs twice).</summary>
    private static readonly string[] Folders = ["textures", "models", "anim", "places", "volumes", "audio"];
    internal const long MostVolume = 8 << 20;
    /// <summary>Slow: the disk took longer than this for what this start read, and gave less than this a second.</summary>
    private const double SlowSeconds = 6, SlowRate = 120;
    /// <summary>A copy is kept only where this much stays free after it.</summary>
    private const long RoomLeft = 15L << 30;

    private static readonly SemaphoreSlim One = new(1); private static int _waiting;
    private static readonly ConcurrentDictionary<string, bool> Seen = new(StringComparer.OrdinalIgnoreCase); // in Windows' memory by now
    private static readonly List<string> Order = []; private static readonly HashSet<string> Ordered = new(StringComparer.OrdinalIgnoreCase); private static bool _ordering = true;
    private static readonly TaskCompletionSource FirstRead = new(TaskCreationOptions.RunContinuationsAsynchronously), AllRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static string _root = ""; private static List<KeptFiles.Source> _files = []; private static volatile KeptFiles? _kept; private static bool _begun; private static int _keeping;
    private static long _bytes, _ticks, _keptBytes; private static (long Bytes, long Ticks, long Kept) _told;

    private static string Home => Path.Combine(Homes.Cache, "files");
    private static string OrderFile => Path.Combine(Homes.Cache, "read order.txt");

    /// <summary>All of a file, as File.ReadAllBytes gives it (and fails).</summary>
    public static byte[] Read(string path)
    {
        var full = Path.GetFullPath(path); Note(full);
        if (_kept?.Read(full) is { } copy) { Interlocked.Add(ref _keptBytes, copy.Length); return copy; }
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

    /// <summary>The first picture stands: the order its files were wanted in is written down for the next start, and if the disk was slow a copy of them all is made, quietly.</summary>
    /// <param name="keep">A player's own start: only then is a copy made. (Scripts and other checkouts of the game on this PC use the one that fits them, and leave it alone.)</param>
    public static void Stands(bool keep)
    {
        FirstRead.TrySetResult(); if (!_begun || Interlocked.Exchange(ref _keeping, 1) != 0) return; // the sounds need not wait for what this picture did without
        string[] order; lock (Order) { _ordering = false; order = [.. Order]; }
        new Thread(() => { try { WriteOrder(order); if (!keep) return; AllRead.Task.Wait(); Thread.Sleep(20_000); KeepCopy(); } catch (Exception e) { GameLog.Say(Area.Game, $"The game's files were not kept ready: {e.GetBaseException().Message}"); } })
        { IsBackground = true, Name = "keeping files", Priority = ThreadPriority.Lowest }.Start();
    }

    /// <summary>Since this was last asked: megabytes read from the game's folder, the seconds that took, and megabytes taken from the kept copy.</summary>
    public static (double Mb, double Seconds, double KeptMb) Taken()
    {
        var now = (Interlocked.Read(ref _bytes), Interlocked.Read(ref _ticks), Interlocked.Read(ref _keptBytes)); var was = _told; _told = now;
        return ((now.Item1 - was.Bytes) / 1048576.0, (now.Item2 - was.Ticks) / (double)Stopwatch.Frequency, (now.Item3 - was.Kept) / 1048576.0);
    }

    private static void Count(long bytes, long began) { Interlocked.Add(ref _bytes, bytes); Interlocked.Add(ref _ticks, Stopwatch.GetTimestamp() - began); }
    private static void Note(string full) { if (!_ordering || !_begun) return; lock (Order) if (_ordering && Ordered.Add(full)) Order.Add(full); }

    private static void ReadAhead()
    {
        try
        {
            _root = AssetFolder.Find(); _files = List(); _kept = KeptFiles.Open(Home, _files); var rank = Ranks(); var firsts = true; var room = new byte[1 << 20];
            var lean = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes < 12L << 30; // a PC with little memory would throw out what the battle still needs
            foreach (var (file, when) in _files.Select(f => (f, rank(f))).OrderBy(f => f.Item2.Group).ThenBy(f => f.Item2.Place).ThenBy(f => f.f.Full, StringComparer.OrdinalIgnoreCase))
            {
                if (firsts && when.Group > 0) { firsts = false; FirstRead.TrySetResult(); }
                if (when.Group > 1 && lean) break;
                if (Seen.ContainsKey(file.Full)) continue;
                while (Volatile.Read(ref _waiting) > 0) Thread.Sleep(1); // whoever needs a file now goes first
                One.Wait();
                try
                {
                    if (Seen.ContainsKey(file.Full)) continue;
                    if (_kept is { } kept && kept.Pass(file.Full, room)) continue;
                    var t = Stopwatch.GetTimestamp(); long n = 0; using (var s = new FileStream(file.Full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan)) while (s.Read(room) is var got and > 0) n += got;
                    Count(n, t); Seen[file.Full] = true;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // whoever needs it will say so
                finally { One.Release(); }
            }
        }
        catch (Exception e) { GameLog.Say(Area.Game, $"Reading ahead stopped: {e.Message}"); } // only slower
        finally { FirstRead.TrySetResult(); AllRead.TrySetResult(); }
    }

    /// <summary>Every file of <see cref="Folders"/>, from the folders' own lists (no file is opened for it).</summary>
    private static List<KeptFiles.Source> List()
    {
        var all = new List<KeptFiles.Source>(4096);
        foreach (var folder in Folders)
            if (new DirectoryInfo(Path.Combine(_root, folder)) is { Exists: true } d)
                foreach (var f in d.EnumerateFiles("*", SearchOption.AllDirectories))
                    if (f.Length > 0 && (folder != "volumes" || f.Length <= MostVolume)) all.Add(new(f.FullName, Path.GetRelativePath(_root, f.FullName), f.Length, f.LastWriteTimeUtc.Ticks));
        return all;
    }

    /// <summary>When a file is read: 0 what the last start's first picture used, in its order (with nothing written down yet: every picture, model and clip), 1 the sounds, 2 the rest.</summary>
    private static Func<KeptFiles.Source, (int Group, int Place)> Ranks()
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

    /// <summary>One file with all of them on the cache's drive, when the game's own is another one and was slow just now. About 1.2 GB; the old copy goes once the new one is used.</summary>
    private static void KeepCopy()
    {
        var (mb, seconds) = (Interlocked.Read(ref _bytes) / 1048576.0, Interlocked.Read(ref _ticks) / (double)Stopwatch.Frequency); if (seconds < SlowSeconds || mb / seconds > SlowRate) return;
        Directory.CreateDirectory(Home); string there = Path.GetPathRoot(Path.GetFullPath(Home)) ?? "", here = Path.GetPathRoot(_root) ?? ""; if (there == "" || there.Equals(here, StringComparison.OrdinalIgnoreCase)) return;
        var rank = Ranks(); var files = _files.OrderBy(f => rank(f).Group).ThenBy(f => rank(f).Place).ThenBy(f => f.Full, StringComparer.OrdinalIgnoreCase).ToList(); var size = files.Sum(f => f.Length);
        if (files.Count == 0 || _kept is { } kept && files.All(f => kept.Has(f.Full))) return;
        if (new DriveInfo(there).AvailableFreeSpace < size + RoomLeft) { GameLog.Say(Area.Game, "The game's drive is slow, but the cache's has too little room for a copy of its files"); return; }
        var t = Stopwatch.StartNew(); KeptFiles.Write(Home, files);
        GameLog.Say(Area.Game, FormattableString.Invariant($"The game's drive gave {mb / seconds:0} MB/s ({mb:0} MB in {seconds:0.0} s): its files are kept for the next start, {size >> 20} MB, written in {t.Elapsed.TotalSeconds:0} s"));
    }
}

/// <summary>
/// v0.3.11 (load): many files in one, on the drive of the game's cache. A file counts only while its size and the time it was last changed are still the same in the game's folder, and only if its
/// bytes add up (<see cref="Sum"/>); any other is read from the game's folder. Layout: "PGFILES1", i32 count, i64 length of it all, then a line a file (name, length, ticks, where it begins, sum), then the files.
/// </summary>
public sealed class KeptFiles : IDisposable
{
    public readonly record struct Source(string Full, string Name, long Length, long Ticks);
    private readonly record struct Entry(long At, int Length, uint Sum);
    private static ReadOnlySpan<byte> Magic => "PGFILES1"u8;
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase); private readonly Microsoft.Win32.SafeHandles.SafeFileHandle _file; private int _broken;

    private KeptFiles(Microsoft.Win32.SafeHandles.SafeFileHandle file) => _file = file;

    /// <summary>The newest copy in a folder that holds any of these files as they are today, or null. What is damaged or was never finished goes; a whole one that belongs to another version or
    /// another copy of the game stays until a new one is written (<see cref="Write"/>).</summary>
    public static KeptFiles? Open(string folder, IReadOnlyList<Source> files)
    {
        if (!Directory.Exists(folder)) return null;
        foreach (var path in Directory.GetFiles(folder).OrderByDescending(f => f, StringComparer.Ordinal))
        {
            var pack = path.EndsWith(".pack", StringComparison.Ordinal); var stays = false; if (pack && TryOpen(path, files, out stays) is { } found) return found;
            if (!stays) Drop(path); // also one that was being written when the game was closed; one another copy of the game is writing now is locked, and stays
        }
        return null;
    }

    private static void Drop(string path) { try { File.Delete(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }

    private static KeptFiles? TryOpen(string path, IReadOnlyList<Source> files, out bool stays)
    {
        stays = false; Microsoft.Win32.SafeHandles.SafeFileHandle? h = null;
        try
        {
            h = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete); var kept = new KeptFiles(h); var length = RandomAccess.GetLength(h);
            using var r = new BinaryReader(new BufferedStream(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete), 1 << 16));
            if (!r.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic)) throw new InvalidDataException("not a copy of ours"); var n = r.ReadInt32(); if (n is <= 0 or > 1_000_000 || r.ReadInt64() != length) throw new InvalidDataException("cut off");
            var now = files.ToDictionary(f => f.Name, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < n; i++)
            {
                var name = r.ReadString(); long size = r.ReadInt64(), ticks = r.ReadInt64(), at = r.ReadInt64(); var sum = r.ReadUInt32(); if (size is <= 0 or > int.MaxValue || at < 0 || at + size > length) throw new InvalidDataException("its list is damaged");
                if (now.TryGetValue(name, out var f) && f.Length == size && f.Ticks == ticks) kept._entries[f.Full] = new(at, (int)size, sum);
            }
            stays = true; if (!kept._entries.IsEmpty) return kept; h.Dispose(); return null; // nothing in it is today's
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or FormatException) { h?.Dispose(); stays = e is UnauthorizedAccessException or IOException and not EndOfStreamException; return null; } // somebody else has it open, or the drive is busy: nothing is known against it
    }

    public bool Has(string full) => _entries.ContainsKey(full);

    /// <summary>The file as it was kept, or null: not in it, or damaged.</summary>
    public byte[]? Read(string full)
    {
        if (!_entries.TryGetValue(full, out var e)) return null;
        try
        {
            var bytes = GC.AllocateUninitializedArray<byte>(e.Length); var at = 0; while (at < bytes.Length) { var n = RandomAccess.Read(_file, bytes.AsSpan(at), e.At + at); if (n <= 0) break; at += n; }
            if (at == bytes.Length && Sum(0, bytes) == e.Sum) return bytes;
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or ObjectDisposedException) { }
        _entries.TryRemove(full, out _); if (Interlocked.Exchange(ref _broken, 1) == 0) GameLog.Say(Area.Game, "The kept copy of the game's files is damaged: what doesn't add up is read from the game's folder"); return null;
    }

    /// <summary>Reads a file of it through, so Windows has it in memory. False: it isn't in it.</summary>
    public bool Pass(string full, byte[] room)
    {
        if (!_entries.TryGetValue(full, out var e)) return false;
        for (long at = 0; at < e.Length;) { var n = RandomAccess.Read(_file, room.AsSpan(0, (int)Math.Min(room.Length, e.Length - at)), e.At + at); if (n <= 0) return false; at += n; }
        return true;
    }

    /// <summary>Writes a copy of these files beside the one in use (the next start takes the newest), slowly enough not to be felt.</summary>
    public static void Write(string folder, IReadOnlyList<Source> files)
    {
        var name = DateTime.UtcNow.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture); var part = Path.Combine(folder, $"{name}.{Environment.ProcessId}.part"); var sums = new uint[files.Count];
        try
        {
            using (var s = new FileStream(part, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 20))
            {
                using var w = new BinaryWriter(s, System.Text.Encoding.UTF8, leaveOpen: true); Head(w, 0); w.Flush(); var first = s.Position; var whole = first + files.Sum(f => f.Length); long since = 0;
                var room = new byte[1 << 20]; // the same for every file: somebody is playing meanwhile, and 1.4 GB of new memory for this would have to be tidied up under him
                for (var i = 0; i < files.Count; i++)
                {
                    using var from = new FileStream(files[i].Full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan); long n = 0; uint sum = 0;
                    while (from.ReadAtLeast(room, room.Length, throwOnEndOfStream: false) is var got and > 0) { sum = Sum(sum, room.AsSpan(0, got)); s.Write(room, 0, got); n += got; if ((since += got) > 8 << 20) { since = 0; Thread.Sleep(25); } }
                    if (n != files[i].Length) throw new IOException($"{files[i].Name} changed meanwhile"); sums[i] = sum;
                }
                s.Position = 0; Head(w, whole); w.Flush(); if (s.Position != first || s.Length != whole) throw new IOException("the copy came out another length"); s.Flush(true);
                void Head(BinaryWriter to, long length)
                {
                    to.Write(Magic); to.Write(files.Count); to.Write(length); var at = length - files.Sum(f => f.Length);
                    for (var i = 0; i < files.Count; i++) { to.Write(files[i].Name); to.Write(files[i].Length); to.Write(files[i].Ticks); to.Write(at); to.Write(sums[i]); at += files[i].Length; }
                }
            }
            File.Move(part, Path.Combine(folder, name + ".pack")); foreach (var old in Directory.GetFiles(folder, "*.pack")) if (Path.GetFileName(old) != name + ".pack") Drop(old);
        }
        catch { Drop(part); throw; }
    }

    private static uint Sum(uint sum, ReadOnlySpan<byte> bytes)
    {
        var words = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ulong>(bytes); foreach (var w in words) sum = System.Numerics.BitOperations.Crc32C(sum, w); foreach (var b in bytes[(words.Length * 8)..]) sum = System.Numerics.BitOperations.Crc32C(sum, b); return sum;
    }

    public void Dispose() => _file.Dispose();
}
