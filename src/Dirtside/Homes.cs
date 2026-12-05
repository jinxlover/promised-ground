using System.Text;
using System.Text.RegularExpressions;

namespace Dirtside;

/// <summary>
/// Where the game writes: nowhere else. Its own folder is only read. What the player made (changed numbers, logs, reports) is in %APPDATA%\Promised Ground, what can be made again in %LOCALAPPDATA%\Promised Ground.
/// Asked by the environment first, so a test can point both at empty folders (Windows' own answer doesn't listen to it).
/// </summary>
public static partial class Homes
{
    /// <summary>What players call the game. "Dirtside" is only the project's working title: code, folders, branches. This is the one place for it in the code (tools/publish_itch.py reads it here).</summary>
    public const string Name = "Promised Ground";
    private const string Working = "Dirtside";

    private static string Roaming => Known("APPDATA", Environment.SpecialFolder.ApplicationData);
    private static string Local => Known("LOCALAPPDATA", Environment.SpecialFolder.LocalApplicationData);
    public static string Player => Path.Combine(Roaming, Name);
    public static string Cache => Path.Combine(Local, Name);

    /// <summary>Builds before the game had its name kept the player's things under the working title. They are copied once; the old ones stay. Logs, reports and caches are left.</summary>
    public static void BringOver() => BringOver(Path.Combine(Roaming, Working), Path.Combine(Local, Working), Player, Cache);
    public static int BringOver(string oldPlayer, string oldCache, string player, string cache)
    {
        var done = Path.Combine(cache, "brought over.txt"); var n = 0; if (File.Exists(done) || !Directory.Exists(oldPlayer) && !Directory.Exists(oldCache)) return 0;
        void Take(string from, string to) { if (!File.Exists(from) || File.Exists(to)) return; Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(from, to); n++; }
        try
        {
            foreach (var f in new[] { "play.json", "audio.txt" }) Take(Path.Combine(oldCache, f), Path.Combine(cache, f));
            if (Directory.Exists(oldPlayer)) foreach (var f in Directory.EnumerateFiles(oldPlayer, "*", SearchOption.AllDirectories)) if (Path.GetRelativePath(oldPlayer, f) is var r && r.Split(Path.DirectorySeparatorChar)[0] is not ("logs" or "reports")) Take(f, Path.Combine(player, r));
            Directory.CreateDirectory(cache); File.WriteAllText(done, "Settings from an older build were copied here once. If this file goes, they are looked for again.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // tried again next time
        return n;
    }

    private static string Known(string name, Environment.SpecialFolder folder) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v && Path.IsPathFullyQualified(v) ? v : Environment.GetFolderPath(folder) is { Length: > 0 } f ? f : Path.GetTempPath();

    /// <summary>A file's place in words that work in Windows' address bar and don't name the player: %APPDATA%\...</summary>
    public static string Shown(string path) { foreach (var (name, home) in new[] { ("APPDATA", Player), ("LOCALAPPDATA", Cache) }) if (path.StartsWith(home + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return $"%{name}%\\{Name}{path[home.Length..]}"; return path; }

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
            if (x is Assets.AssetException or FileNotFoundException or DirectoryNotFoundException) return "Some of the game's files are missing or damaged.\n\nPlease unpack the whole zip into a new folder and start the game from there. It cannot be started from inside the zip.";
            if (x is DllNotFoundException && !File.Exists(Path.Combine(Environment.SystemDirectory, "vulkan-1.dll"))) return "The game draws with Vulkan, which comes with the driver of the graphics card, and this PC doesn't have it.\n\n" + Driver;
            if (x is DllNotFoundException or BadImageFormatException) return "A file the game needs could not be loaded.\n\nPlease unpack the whole zip into a new folder and start the game from there.";
        }
        return null;
    }
    /// <summary>Lower graphics may help against this.</summary>
    public static bool IsCards(Exception? e) => For(e) is { } w && w.Contains("low graphics");
}
