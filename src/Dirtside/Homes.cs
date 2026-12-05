using System.Text;
using System.Text.RegularExpressions;

namespace Dirtside;

/// <summary>
/// Where the game writes: nowhere else. Its own folder is only read. What the player made (changed numbers, logs, reports) is in %APPDATA%\Dirtside, what can be made again in %LOCALAPPDATA%\Dirtside.
/// Asked by the environment first, so a test can point both at empty folders (Windows' own answer doesn't listen to it).
/// </summary>
public static partial class Homes
{
    public static string Player => Path.Combine(Known("APPDATA", Environment.SpecialFolder.ApplicationData), "Dirtside");
    public static string Cache => Path.Combine(Known("LOCALAPPDATA", Environment.SpecialFolder.LocalApplicationData), "Dirtside");
    private static string Known(string name, Environment.SpecialFolder folder) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v && Path.IsPathFullyQualified(v) ? v : Environment.GetFolderPath(folder) is { Length: > 0 } f ? f : Path.GetTempPath();

    /// <summary>A file's place in words that work in Windows' address bar and don't name the player: %APPDATA%\...</summary>
    public static string Shown(string path) { foreach (var (name, home) in new[] { ("APPDATA", Player), ("LOCALAPPDATA", Cache) }) if (path.StartsWith(home + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return $"%{name}%\\Dirtside{path[home.Length..]}"; return path; }

    // ---- What a log or a report may say

    private static readonly (string Path, string Word)[] Ours = [.. new[] { (AppContext.BaseDirectory, "<game>"), (Player, "<settings>"), (Cache, "<cache>"), (Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "<home>") }.Select(p => (p.Item1.TrimEnd('\\', '/'), p.Item2)).Where(p => p.Item1.Length > 3)];

    /// <summary>No path in a line tells anything about the player: our own folders get a word, of all others only the last name stays.</summary>
    public static string Hide(string line)
    {
        if (line.AsSpan().IndexOfAny('\\', '/') < 0) return line; foreach (var (path, word) in Ours) { line = line.Replace(path, word, StringComparison.OrdinalIgnoreCase); line = line.Replace(path.Replace("\\", "\\\\"), word, StringComparison.OrdinalIgnoreCase); line = line.Replace(path.Replace('\\', '/'), word, StringComparison.OrdinalIgnoreCase); }
        return Folders().Replace(line, "<somewhere>\\");
    }
    public static byte[] Hide(byte[] text) => Encoding.UTF8.GetBytes(string.Join('\n', Encoding.UTF8.GetString(text).Split('\n').Select(Hide)));

    [GeneratedRegex("""(?:<home>|(?<![A-Za-z])[A-Za-z]:|(?<![\\\w:>])[\\/])[\\/]+(?:[^\\/:*?"<>|\r\n]+[\\/]+)*""")]
    private static partial Regex Folders();
}

/// <summary>Something the player can be told in plain words. <see cref="Detail"/> is for the log.</summary>
public sealed class PlainTrouble(string words, string detail, Exception? inner = null) : Exception(words, inner)
{
    public string Detail { get; } = detail;
    public override string ToString() => $"{Detail}\n{base.ToString()}";

    public const string Driver = "Please install the newest driver for your graphics card, from the website of NVIDIA, AMD or Intel, and start the game again.";

    /// <summary>The same trouble in words for the player, or null when we don't know what it means.</summary>
    public static string? For(Exception? e)
    {
        for (var x = e; x is not null; x = x.InnerException)
        {
            if (x is PlainTrouble p) return p.Message; var said = x.Message; if (x is Brutal.VulkanApi.VkResultError v) said += " " + v.Result;
            if (said.Contains("DeviceLost")) return "The graphics card stopped answering, so the game cannot go on.\n\nThis can happen when the card has too much to do or runs out of memory, when its driver was just updated, or when it is overclocked.\n\nThe next start will use low graphics. You can change that in the menu under Graphics.";
            if (said.Contains("OutOfDeviceMemory") || said.Contains("OutOfPoolMemory")) return "The graphics card has run out of memory.\n\nPlease close other games and programs that use the card. The next start will use low graphics.";
            if (said.Contains("GPU did not finish")) return "The graphics card took too long and the game gave up waiting.\n\nThe next start will use low graphics.";
            if (x is OutOfMemoryException || said.Contains("OutOfHostMemory")) return "Windows has no memory left for the game.\n\nPlease close other programs and start it again.";
            if (x is Assets.AssetException or FileNotFoundException or DirectoryNotFoundException) return "Some of the game's files are missing or damaged.\n\nPlease unpack the whole zip into a new folder and start Dirtside.exe from there. It cannot be started from inside the zip.";
            if (x is DllNotFoundException or BadImageFormatException) return $"A file the game needs could not be loaded.\n\nPlease unpack the whole zip into a new folder and start Dirtside.exe from there.";
        }
        return null;
    }
    /// <summary>Lower graphics may help against this.</summary>
    public static bool IsCards(Exception? e) => For(e) is { } w && w.Contains("low graphics");
}
