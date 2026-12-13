using System.Text.Json;
using Dirtside.Assets;
using NVorbis;

namespace Dirtside.Audio;

/// <summary>
/// The sound files in memory, by group (assets/audio/bank.json lists them; each group has one or more variants). All
/// mono, 48 kHz or 24 kHz (far takes), two bytes a sample (<see cref="SoundTake"/>). Sounds of 6 seconds and longer are stored as Ogg Vorbis (v0.3.10) and
/// unpacked once, on spare threads, while the menu shows. A missing or damaged file, or a group the <see cref="SoundTable"/> needs that is missing, is an
/// <see cref="AssetException"/> naming it.
/// </summary>
public sealed class SoundBank
{
    public const int Rate = SoundBuild.Rate;
    /// <summary>What far takes may be stored at: half the mixer's rate, half the memory.</summary>
    public const int FarRate = Rate / 2;
    /// <summary>A loop stored as Ogg carries this share of a second of its other end before and after it, because Ogg spoils a file's two ends; it is left out in unpacking,
    /// and the loop's last share glides into what came before its start, so the join is whole (tools/audio/check.py does the same).</summary>
    public const int LoopPad = 10;
    private readonly Dictionary<string, SoundTake[]> _groups;
    private readonly List<string> _standIns = [], _silent = [];

    /// <summary>The groups. Every live sound (data/audio.json) whose own takes are not in the bank yet plays its fallback group: today's
    /// sound stays until real takes are added, by itself, sound by sound (never a setting).</summary>
    public SoundBank(Dictionary<string, SoundTake[]> groups)
    {
        _groups = groups;
        foreach (var d in AudioData.Current.Sounds.Values)
        {
            d.Standing = false;
            d.Group = d.Near;
            if (!_groups.ContainsKey(d.Near))
            {
                if (d.Fallback is { } f && _groups.ContainsKey(f)) { d.Group = f; d.Standing = true; _standIns.Add($"{d.Name}: {d.Near} <- {f}"); }
                else _silent.Add(d.Name);
            }
            if (d.Pass && _groups.TryGetValue(d.Group, out var passes)) foreach (var t in passes) if (t.Ready) _ = t.PeakAt; // worked out now (a long one when it is unpacked), never while the sound thread plays
            d.FarGroup = d.Far is { } far && _groups.ContainsKey(far) ? far : d.FarFallback is { } ff && _groups.ContainsKey(ff) ? ff : null;
        }
    }

    /// <summary>Sounds that play their fallback ("sound: group <- fallback").</summary>
    public IReadOnlyList<string> StandIns => _standIns;
    /// <summary>Live sounds with neither takes nor a fallback yet: silent until the sounds track adds them.</summary>
    public IReadOnlyList<string> Silent => _silent;

    public IReadOnlyCollection<string> Groups => _groups.Keys;
    public bool Has(string group) => _groups.ContainsKey(group);
    public int Variants(string group) => _groups.TryGetValue(group, out var g) ? g.Length : 0;
    public SoundTake Get(string group, int variant) => _groups[group][variant % _groups[group].Length];
    public long Bytes => _groups.Values.Sum(g => g.Sum(v => (long)v.Length * sizeof(short)));

    public static string Folder => Path.Combine(AssetFolder.Find(), "audio");

    public static SoundBank Load(string? folder = null)
    {
        folder ??= Folder;
        var manifest = Path.Combine(folder, "bank.json");
        List<SoundBuild.Entry> entries;
        try
        {
            entries = JsonSerializer.Deserialize<List<SoundBuild.Entry>>(File.ReadAllText(manifest))
                ?? throw new AssetException(manifest, "the sound list is empty");
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            throw new AssetException(manifest, $"the sound list could not be read: {e.Message}");
        }
        var groups = new Dictionary<string, List<SoundTake>>();
        var packed = new List<(string Path, SoundTake Take, int Skip, bool Pass)>();
        var passes = AudioData.Current.Sounds.Values.Where(d => d.Pass).Select(d => d.Near).ToHashSet();
        foreach (var e in entries)
        {
            var path = Path.Combine(folder, e.File);
            SoundTake take;
            if (path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
            {
                take = RoomFor(path, e.Loop, out var skip);
                packed.Add((path, take, skip, passes.Contains(e.Group)));
            }
            else
            {
                var (samples, rate, channels) = Wav.Read16(path);
                Check(path, rate, channels);
                take = new SoundTake(samples, rate);
            }
            if (!groups.TryGetValue(e.Group, out var list))
                groups[e.Group] = list = [];
            list.Add(take);
        }
        var missing = SoundTable.Groups().Where(g => !groups.ContainsKey(g)).ToList();
        if (missing.Count > 0)
            throw new AssetException(manifest, $"the sound table needs groups that are not in the bank: {string.Join(", ", missing)} (rebuild with Dirtside --build-sounds)");
        var bank = new SoundBank(groups.ToDictionary(p => p.Key, p => p.Value.ToArray())) { _unpacking = packed.Count == 0 ? Task.CompletedTask : Task.Run(() => Unpack(packed)) };
        if (bank.Silent.Count > 0)
            Console.WriteLine($"Sounds with no takes yet (silent): {string.Join(", ", bank.Silent)}");
        return bank;
    }

    private Task _unpacking = Task.CompletedTask;

    /// <summary>Waits until every long sound is unpacked (a mix written to a file needs them all; the game doesn't wait).</summary>
    public SoundBank Whole()
    {
        _unpacking.Wait();
        return this;
    }

    private static void Check(string path, int rate, int channels)
    {
        if (rate is not (Rate or FarRate) || channels != 1)
            throw new AssetException(path, $"expected mono {Rate} Hz (or {FarRate} Hz, for a far take), got {channels} channels at {rate} Hz");
    }

    /// <summary>Opens an Ogg sound to see that it is there and how long it is, and makes the room for it.</summary>
    private static SoundTake RoomFor(string path, bool loop, out int skip)
    {
        try
        {
            using var r = new VorbisReader(new MemoryStream(AssetFiles.Read(path), writable: false)); // v0.3.11 (load)
            Check(path, r.SampleRate, r.Channels);
            if (r.TotalSamples is <= 0 or > 600L * Rate) throw new AssetException(path, "the sound has no length, or is longer than ten minutes");
            skip = loop ? r.SampleRate / LoopPad : 0;
            if (r.TotalSamples <= 3 * skip) throw new AssetException(path, "the loop is too short");
            return SoundTake.Later((int)r.TotalSamples - 2 * skip, r.SampleRate);
        }
        catch (Exception e) when (e is not (AssetException or OutOfMemoryException))
        {
            throw new AssetException(path, $"the sound could not be read as Ogg Vorbis: {e.Message}");
        }
    }

    /// <summary>Fills the long sounds, at most half the PC's threads at once, longest first. One that breaks part-way is silent from there on, and says so.</summary>
    private static void Unpack(List<(string Path, SoundTake Take, int Skip, bool Pass)> packed)
    {
        packed.Sort((a, b) => b.Take.Length.CompareTo(a.Take.Length));
        Parallel.ForEach(packed, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, () => new float[8192], (p, _, read) =>
        {
            try
            {
                using var r = new VorbisReader(new MemoryStream(AssetFiles.Read(p.Path), writable: false));
                var into = p.Take.Samples;
                var at = -p.Skip;
                var before = new float[p.Skip];
                while (at < into.Length)
                {
                    var n = r.ReadSamples(read, 0, Math.Min(read.Length, into.Length - at));
                    if (n <= 0) break;
                    for (var i = 0; i < n && at + i < 0; i++) before[at + i + p.Skip] = read[i];
                    for (var i = Math.Max(0, -at); i < n; i++) into[at + i] = (short)Math.Clamp(MathF.Round(read[i] * 32768f), -32768f, 32767f);
                    at += n;
                }
                for (var i = 0; i < p.Skip; i++)
                {
                    var w = i / (float)Math.Max(1, p.Skip - 1);
                    ref var s = ref into[into.Length - p.Skip + i];
                    s = (short)Math.Clamp(MathF.Round(s * (1f - w) + before[i] * 32768f * w), -32768f, 32767f);
                }
            }
            catch (Exception e) when (e is not OutOfMemoryException) { Console.WriteLine($"The sound {p.Path} stopped reading part-way: {e.Message}"); }
            p.Take.Unpacked(p.Pass);
            return read;
        }, _ => { });
    }
}
