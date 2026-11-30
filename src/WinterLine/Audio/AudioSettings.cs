using System.Globalization;

namespace WinterLine.Audio;

/// <summary>
/// The player's volume and mute, remembered between runs in %LOCALAPPDATA%\WinterLine\audio.txt (two lines:
/// "volume 0.50", "muted no"). Default: 50%, not muted. A missing or unreadable file gives the default; automated runs
/// (smoke test, captures) never read or write it.
/// </summary>
public sealed record AudioSettings(float Volume = Mixer.DefaultVolume, bool Muted = false)
{
    public static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinterLine", "audio.txt");

    public static AudioSettings Load(string? path = null)
    {
        try
        {
            var s = new AudioSettings();
            foreach (var line in File.ReadAllLines(path ?? FilePath))
            {
                var parts = line.Split(' ', 2, StringSplitOptions.TrimEntries);
                if (parts.Length != 2) continue;
                if (parts[0] == "volume" && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && float.IsFinite(v))
                    s = s with { Volume = Math.Clamp(v, 0f, 1f) };
                if (parts[0] == "muted")
                    s = s with { Muted = parts[1] == "yes" };
            }
            return s;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new AudioSettings();
        }
    }

    public void Save(string? path = null)
    {
        try
        {
            path ??= FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, FormattableString.Invariant($"volume {Volume:F2}\nmuted {(Muted ? "yes" : "no")}\n"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not save the sound settings: {e.Message}");
        }
    }
}
