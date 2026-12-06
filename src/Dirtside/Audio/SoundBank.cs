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

    /// <summary>The groups, and for every live sound (data/audio.json) whose own takes are not in the bank yet, its fallback group under the
    /// sound's name: today's sound plays until real takes are added, by itself, group by group (never a setting).</summary>
    public SoundBank(Dictionary<string, float[][]> groups)
    {
        _groups = new Dictionary<string, float[][]>(groups);
        foreach (var d in AudioData.Current.Sounds.Values)
        {
            Stand(d.Near, d.Fallback, d.Name);
            if (d.Far is { } far) Stand(far, d.FarFallback, null);
        }
    }

    private void Stand(string group, string? fallback, string? silentName)
    {
        if (_groups.ContainsKey(group)) return;
        if (fallback is not null && _groups.TryGetValue(fallback, out var f)) { _groups[group] = f; _standIns.Add($"{group} <- {fallback}"); }
        else if (silentName is not null && !_silent.Contains(silentName)) _silent.Add(silentName);
    }

    /// <summary>Groups that play their fallback ("group <- fallback").</summary>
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
