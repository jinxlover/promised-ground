using System.Diagnostics;
using System.Text;

namespace Dirtside.Assets;

/// <summary>v0.3.11 (load): where the time goes while a battle's picture is made, as one line in the log. The laps are the main thread's own time, one after another, so they add up to what the
/// player waits; what the other threads did beside it (reading, unpacking) is said after them.</summary>
public static class LoadTimes
{
    private static readonly List<(string Name, double Ms)> Laps = []; private static long _at, _began, _unpacking, _packedBytes; private static int _pictures, _setsMade, _setsKept; private static double _setBytes;

    public static void Begin() { Laps.Clear(); _at = _began = Stopwatch.GetTimestamp(); _setsMade = _setsKept = 0; _setBytes = 0; Interlocked.Exchange(ref _unpacking, 0); Interlocked.Exchange(ref _packedBytes, 0); Interlocked.Exchange(ref _pictures, 0); AssetFiles.Taken(); }

    /// <summary>What was done since the last lap has this name. Nothing between two pictures.</summary>
    public static void Lap(string name)
    {
        if (_began == 0) return; var now = Stopwatch.GetTimestamp(); var ms = Stopwatch.GetElapsedTime(_at, now).TotalMilliseconds; _at = now; var i = Laps.FindIndex(l => l.Name == name);
        if (i < 0) Laps.Add((name, ms)); else Laps[i] = (name, Laps[i].Ms + ms);
    }

    internal static void Unpacked(long bytes, long ticks) { Interlocked.Add(ref _unpacking, ticks); Interlocked.Add(ref _packedBytes, bytes); Interlocked.Increment(ref _pictures); }
    /// <summary>A model's own pictures: made, or still on the card from the battle before.</summary>
    internal static void Set(bool kept, long bytes) { if (kept) _setsKept++; else _setsMade++; _setBytes += bytes; }

    /// <summary>The line, once; laps under 50 ms are put together as "small things".</summary>
    public static string Line()
    {
        var all = Stopwatch.GetElapsedTime(_began).TotalSeconds; var (mb, seconds, kept) = AssetFiles.Taken(); var b = new StringBuilder(); b.Append(FormattableString.Invariant($"Loading the picture: {all:0.0} s: "));
        var small = 0.0; foreach (var (name, ms) in Laps) if (ms >= 50) b.Append(FormattableString.Invariant($"{name} {ms / 1000:0.0}, ")); else small += ms;
        b.Append(FormattableString.Invariant($"small things {small / 1000:0.0}. Beside it: {mb:0} MB read from the game's folder in {seconds:0.0} s, {kept:0} MB from the kept copy; {Volatile.Read(ref _pictures)} pictures unpacked in {Interlocked.Read(ref _unpacking) / (double)Stopwatch.Frequency:0.0} s of all threads together; models' own sets: {_setsMade} made, {_setsKept} still on the card, {_setBytes / 1048576:0} MB"));
        _began = 0; return b.ToString();
    }
}
