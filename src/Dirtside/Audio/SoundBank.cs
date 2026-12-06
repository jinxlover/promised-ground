using System.Text.Json;
using Dirtside.Assets;

namespace Dirtside.Audio;

/// <summary>
/// The sound files in memory, by group (assets/audio/bank.json lists them; each group has one or more variants). All
/// mono 48 kHz. A missing or damaged file, or a group the <see cref="SoundTable"/> needs that is missing, is an
/// <see cref="AssetException"/> naming it.
/// </summary>
public sealed class SoundBank
{
    public const int Rate = SoundBuild.Rate;
    private readonly Dictionary<string, float[][]> _groups;
    private readonly List<string> _standIns = [], _silent = [];

    /// <summary>The groups. Every live sound (data/audio.json) whose own takes are not in the bank yet plays its fallback group: today's
    /// sound stays until real takes are added, by itself, sound by sound (never a setting).</summary>
    public SoundBank(Dictionary<string, float[][]> groups)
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
    public float[] Get(string group, int variant) => _groups[group][variant % _groups[group].Length];
    public long Bytes => _groups.Values.Sum(g => g.Sum(v => (long)v.Length * sizeof(float)));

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
        var groups = new Dictionary<string, List<float[]>>();
        foreach (var e in entries)
        {
            var path = Path.Combine(folder, e.File);
            var pcm = Wav.Read(path);
            if (pcm.SampleRate != Rate || pcm.Channels != 1)
                throw new AssetException(path, $"expected mono {Rate} Hz, got {pcm.Channels} channels at {pcm.SampleRate} Hz");
            if (!groups.TryGetValue(e.Group, out var list))
                groups[e.Group] = list = [];
            list.Add(pcm.Samples);
        }
        var missing = SoundTable.Groups().Where(g => !groups.ContainsKey(g)).ToList();
        if (missing.Count > 0)
            throw new AssetException(manifest, $"the sound table needs groups that are not in the bank: {string.Join(", ", missing)} (rebuild with Dirtside --build-sounds)");
        var bank = new SoundBank(groups.ToDictionary(p => p.Key, p => p.Value.ToArray()));
        if (bank.Silent.Count > 0)
            Console.WriteLine($"Sounds with no takes yet (silent): {string.Join(", ", bank.Silent)}");
        return bank;
    }
}
