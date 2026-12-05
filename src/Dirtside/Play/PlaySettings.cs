using System.Text.Json;

namespace Dirtside.Play;

/// <summary>What the player chose, remembered in %LOCALAPPDATA%\Promised Ground\play.json.</summary>
public sealed record PlaySettings(string Quality = "normal", bool FullScreen = false, float RenderScale = 1, float Volume = 0.5f, int Bugs = 3000, int Men = 300)
{
    /// <summary>Nothing was remembered: this is the first start on this PC, and the graphics are chosen by the card (<see cref="Fit"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool First { get; init; }

    public static string Usual => Path.Combine(Homes.Cache, "play.json");

    public static PlaySettings Load(string path)
    {
        try
        {
            var s = JsonSerializer.Deserialize<PlaySettings>(File.ReadAllText(path)) ?? new();
            return s with { Quality = s.Quality is "low" or "normal" or "high" ? s.Quality : "normal", RenderScale = float.IsFinite(s.RenderScale) ? Math.Clamp(s.RenderScale, 0.5f, 1) : 1, Volume = float.IsFinite(s.Volume) ? Math.Clamp(s.Volume, 0, 1) : 0.5f, Bugs = Math.Clamp(s.Bugs, 500, 10000), Men = Math.Clamp(s.Men, 100, 600) };
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new() { First = true }; }
    }

    public void Save(string path)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, JsonSerializer.Serialize(this)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"Could not save the settings: {e.Message}"); }
    }
}
