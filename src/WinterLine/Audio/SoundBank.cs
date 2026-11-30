using System.Text.Json;
using WinterLine.Assets;

namespace WinterLine.Audio;

/// <summary>
/// The sound files in memory, by group (assets/audio/bank.json lists them; each group has one or more variants). All
/// mono 48 kHz. A missing or damaged file, or a group the <see cref="SoundTable"/> needs that is missing, is an
/// <see cref="AssetException"/> naming it.
/// </summary>
public sealed class SoundBank
{
    public const int Rate = SoundBuild.Rate;
    private readonly Dictionary<string, float[][]> _groups;

    public SoundBank(Dictionary<string, float[][]> groups) => _groups = groups;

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
            throw new AssetException(manifest, $"the sound table needs groups that are not in the bank: {string.Join(", ", missing)} (rebuild with WinterLine --build-sounds)");
        return new SoundBank(groups.ToDictionary(p => p.Key, p => p.Value.ToArray()));
    }
}
