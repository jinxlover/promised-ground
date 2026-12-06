using System.Text.Json;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>What the player chose, remembered in %LOCALAPPDATA%\Promised Ground\play.json.</summary>
public sealed record PlaySettings(string Quality = "normal", bool FullScreen = false, float RenderScale = 1, float Volume = 0.5f, int Bugs = 3000, int Men = 300, string Planet = "1", WarSetup? War = null)
{
    /// <summary>The second key layout (W A S D move the view), and keys the player changed: deed and key (<see cref="KeyMap"/>). Asked: the first question has been answered.</summary>
    public bool Wasd { get; init; } public Dictionary<string, string>? Keys { get; init; } public bool KeysAsked { get; init; }
    /// <summary>The tutorial has been offered once (on the first start).</summary>
    public bool TutorialAsked { get; init; }

    /// <summary>The gore level in the game menu: 0 Off, 1 Less, 2 Full (the default). <see cref="Dirtside.Gore.GorePart.Level"/> reads it.</summary>
    public int Gore { get; init; } = 2;
    /// <summary>The music's volume, 0..1, beside <see cref="Volume"/> (the effects). The audio-engine track draws its slider.</summary>
    public float MusicVolume { get; init; } = 0.6f;

    /// <summary>v0.1.1 (A3 note 20): how fast keys and the screen's edge move the view, in % of interface.json's camera speeds (25 to 200). A play.json without it starts at camera.panSpeedStart.</summary>
    public float PanSpeed { get; init; } = PanStart;
    public const float PanLeast = 25, PanMost = 200;
    public static float PanStart => float.IsFinite(InterfaceData.Now.Camera.PanSpeedStart) ? Math.Clamp(InterfaceData.Now.Camera.PanSpeedStart, PanLeast, PanMost) : 60;

    /// <summary>Minutes between automatic saves; 0: only when the player leaves.</summary>
    public float Autosave { get; init; } = 5;

    /// <summary>Nothing was remembered: this is the first start on this PC, and the graphics are chosen by the card (<see cref="Fit"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool First { get; init; }

    /// <summary>"NaN" in a hand-edited file reads as a number (then clamped), not as a broken file.</summary>
    private static readonly JsonSerializerOptions Json = new() { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };
    public static string Usual => Path.Combine(Homes.Cache, "play.json");

    public static PlaySettings Load(string path)
    {
        try
        {
            var s = JsonSerializer.Deserialize<PlaySettings>(File.ReadAllText(path), Json) ?? new();
            return s with { Quality = s.Quality is "low" or "normal" or "high" ? s.Quality : "normal", RenderScale = float.IsFinite(s.RenderScale) ? Math.Clamp(s.RenderScale, 0.5f, 1) : 1, Volume = float.IsFinite(s.Volume) ? Math.Clamp(s.Volume, 0, 1) : 0.5f, Bugs = Math.Clamp(s.Bugs, 500, 10000), Men = Math.Clamp(s.Men, 100, 600), Autosave = float.IsFinite(s.Autosave) ? Math.Clamp(s.Autosave, 0, 60) : 5, Keys = Dropped(s.Keys), Planet = s.Planet ?? "1", Gore = Math.Clamp(s.Gore, 0, 2), MusicVolume = float.IsFinite(s.MusicVolume) ? Math.Clamp(s.MusicVolume, 0, 1) : 0.6f, PanSpeed = float.IsFinite(s.PanSpeed) ? Math.Clamp(s.PanSpeed, PanLeast, PanMost) : PanStart };
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new() { First = true }; }
    }

    /// <summary>v0.1.1: the three Keys-page options and the "Last alarm" deed are gone; a key file that still has them loads without them.</summary>
    public static readonly string[] Gone = ["option.hold", "option.drag", "option.hints", "alarm"];
    private static Dictionary<string, string>? Dropped(Dictionary<string, string>? keys) { if (keys is null) return null; var kept = new Dictionary<string, string>(keys); foreach (var k in Gone) kept.Remove(k); return kept; }

    public void Save(string path)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, JsonSerializer.Serialize(this, Json)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"Could not save the settings: {e.Message}"); }
    }
}
