using System.Text.Json;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>What the player chose, remembered in %LOCALAPPDATA%\Promised Ground\play.json.</summary>
public sealed record PlaySettings(string Quality = "normal", float RenderScale = 1, float Volume = 0.5f, int Bugs = 3000, int Men = 300, string Planet = "1", WarSetup? War = null)
{
    /// <summary>v0.2.1 (window): how the window is shown: "windowed", "borderless" (a window without edges over the whole screen) or "full" (full screen); FullKind: the
    /// full-screen kind F11 goes to from windowed ("borderless" or "full"), the last one chosen. An old play.json's FullScreen is read once by <see cref="Load"/>.</summary>
    public string Window { get; init; } = "windowed"; public string FullKind { get; init; } = "full";
    public static bool IsWindow(string? mode) => mode is "windowed" or "borderless" or "full";

    /// <summary>The second key layout (W A S D move the view), and keys the player changed: deed and key (<see cref="KeyMap"/>). Asked: the first question has been answered.</summary>
    public bool Wasd { get; init; } public Dictionary<string, string>? Keys { get; init; } public bool KeysAsked { get; init; }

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

    /// <summary>v0.1.2 (app; B13 gaps 59-62): interface size (0.75..1.5 of the window's own), brightness (0.5..1.5, times the picture's exposure), vsync, a frame limit
    /// (frames a second; 0: none), the master, interface and ambience volumes (0..1, beside Effects and Music), quiet while the window is not in front, and the colours
    /// ("usual" or "redGreen": the interface palette only, data/interface.json "palettes").</summary>
    public float UiSize { get; init; } = 1; public float Brightness { get; init; } = 1; public bool Vsync { get; init; } = true; public int FrameLimit { get; init; }
    public float MasterVolume { get; init; } = 1; public float InterfaceVolume { get; init; } = 1; public float AmbienceVolume { get; init; } = 1; /* v0.3.10 (issue 92) */ public float AircraftVolume { get; init; } = 1; public bool QuietBehind { get; init; }
    public string Colours { get; init; } = "usual";
    public const float UiLeast = 0.75f, UiMost = 1.5f, BrightLeast = 0.5f, BrightMost = 1.5f; public static readonly int[] Limits = [0, 30, 60, 90, 120, 144, 240];
    /// <summary>v0.1.2 (app; 3-hour run issue 10): the player's graphics before a graphics-card failure lowered them (null: nothing lowered), put back once a start reaches its
    /// first war tick; CardFails: card failures in a row since the last good start (a second one with the earlier graphics keeps Low).</summary>
    public GraphicsWas? Earlier { get; init; } public int CardFails { get; init; }

    /// <summary>v0.1.2 (rtsui; B13 gaps 38, 41, 43): the screen's edge pans the view, and the pointer is kept in the window while a war runs (off: neither); look speed (%, direct control
    /// and the middle button), invert look up and down, zoom speed (%), the small map's size ("small", "usual", "large") and the big map's layers (a bit each: <see cref="MapLayer"/>).</summary>
    public bool EdgePan { get; init; } = true; public float LookSpeed { get; init; } = 100; public bool InvertLook { get; init; } public float ZoomSpeed { get; init; } = 100;
    public string SmallMap { get; init; } = "usual"; public int MapLayers { get; init; } = MapLayer.All;
    public const float LookLeast = 25, LookMost = 300, ZoomLeast = 50, ZoomMost = 200;
    /// <summary>The small map's size choice as a share of interface.json smallMap.size.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public float SmallMapShare => SmallMap switch { "small" => 0.75f, "large" => 1.35f, _ => 1 };

    /// <summary>v0.3 (mp-lobby): the name this PC's player goes online with ("" until first given; Net.Wire.CleanName's rules), and the names of the players they hid in the lobby
    /// (their chat and challenges don't show; at most online.json chat.hiddenMost). Kept only here, never sent. The private id is not here: Net.OnlineId keeps it in %APPDATA%.</summary>
    public string OnlineName { get; init; } = ""; public string[]? Hidden { get; init; }

    /// <summary>Nothing was remembered: this is the first start on this PC, and the graphics are chosen by the card (<see cref="Fit"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool First { get; init; }

    /// <summary>"NaN" in a hand-edited file reads as a number (then clamped), not as a broken file.</summary>
    private static readonly JsonSerializerOptions Json = new() { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };
    public static string Usual => Path.Combine(Homes.Cache, "play.json");

    public static PlaySettings Load(string path)
    {
        try
        {
            var text = File.ReadAllText(path); var s = JsonSerializer.Deserialize<PlaySettings>(text, Json) ?? new();
            var window = IsWindow(s.Window) ? s.Window : OldFull(text) ? "full" : "windowed"; // v0.2.1 (window): a play.json from before has FullScreen, read once
            return s with { Window = window, FullKind = s.FullKind is "borderless" or "full" ? s.FullKind : "full", Quality = s.Quality is "low" or "normal" or "high" ? s.Quality : "normal", RenderScale = float.IsFinite(s.RenderScale) ? Math.Clamp(s.RenderScale, 0.5f, 1) : 1, Volume = float.IsFinite(s.Volume) ? Math.Clamp(s.Volume, 0, 1) : 0.5f, Bugs = Math.Clamp(s.Bugs, 500, 10000), Men = Math.Clamp(s.Men, 100, 600), Autosave = float.IsFinite(s.Autosave) ? Math.Clamp(s.Autosave, 0, 60) : 5, Keys = Dropped(s.Keys), Planet = s.Planet ?? "1", Gore = Math.Clamp(s.Gore, 0, 2), MusicVolume = float.IsFinite(s.MusicVolume) ? Math.Clamp(s.MusicVolume, 0, 1) : 0.6f, PanSpeed = float.IsFinite(s.PanSpeed) ? Math.Clamp(s.PanSpeed, PanLeast, PanMost) : PanStart,
                UiSize = Fin(s.UiSize, 1, UiLeast, UiMost), Brightness = Fin(s.Brightness, 1, BrightLeast, BrightMost), FrameLimit = Array.IndexOf(Limits, s.FrameLimit) >= 0 ? s.FrameLimit : 0, MasterVolume = Fin(s.MasterVolume, 1, 0, 1), InterfaceVolume = Fin(s.InterfaceVolume, 1, 0, 1),
                AmbienceVolume = Fin(s.AmbienceVolume, 1, 0, 1), AircraftVolume = Fin(s.AircraftVolume, 1, 0, 1), Colours = s.Colours is "usual" or "redGreen" ? s.Colours : "usual", Earlier = s.Earlier is { Quality: "low" or "normal" or "high" } e ? e with { Scale = Fin(e.Scale, 1, 0.5f, 1) } : null, CardFails = Math.Clamp(s.CardFails, 0, 9),
                LookSpeed = Fin(s.LookSpeed, 100, LookLeast, LookMost), ZoomSpeed = Fin(s.ZoomSpeed, 100, ZoomLeast, ZoomMost), SmallMap = s.SmallMap is "small" or "usual" or "large" ? s.SmallMap : "usual", MapLayers = s.MapLayers & MapLayer.All,
                OnlineName = Net.Wire.CleanName(s.OnlineName, 1, 64) ?? "", Hidden = s.Hidden is { } h ? [.. h.Where(n => n is { Length: > 0 and <= 64 }).Distinct().Take(Net.OnlineData.Now.Chat.HiddenMost)] : null }; // v0.1.2 (app); v0.1.2 (rtsui); v0.3 (mp-lobby)
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new() { First = true }; }
    }

    /// <summary>v0.2.1 (window): an old play.json's "FullScreen": true. Nothing writes it again.</summary>
    private static bool OldFull(string text)
    {
        try { using var d = JsonDocument.Parse(text); return d.RootElement.ValueKind == JsonValueKind.Object && d.RootElement.TryGetProperty("FullScreen"u8, out var f) && f.ValueKind == JsonValueKind.True; }
        catch (JsonException) { return false; }
    }

    private static float Fin(float v, float usual, float least, float most) => float.IsFinite(v) ? Math.Clamp(v, least, most) : usual;

    /// <summary>v0.1.1: the three Keys-page options and the "Last alarm" deed are gone; a key file that still has them loads without them.</summary>
    public static readonly string[] Gone = ["option.hold", "option.drag", "option.hints", "alarm", "work"]; // v0.1.2 (C0): "work" (Back to work) is gone with the trucks' hauling
    private static Dictionary<string, string>? Dropped(Dictionary<string, string>? keys) { if (keys is null) return null; var kept = new Dictionary<string, string>(keys); foreach (var k in Gone) kept.Remove(k); return kept; }

    public void Save(string path)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, JsonSerializer.Serialize(this, Json)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"Could not save the settings: {e.Message}"); }
    }
}

/// <summary>v0.1.2 (rtsui; B13 gap 41): the big map's layers, a bit each.</summary>
public static class MapLayer { public const int Ore = 1, Lines = 2, Ours = 4, Bugs = 8, All = 15; }

/// <summary>v0.1.2 (app): the graphics a player had chosen: quality, sharpness (render scale), full screen. v0.2.1 (window): Window, the window's mode ("windowed",
/// "borderless", "full"); an older play.json has only Full (<see cref="Mode"/>).</summary>
public sealed record GraphicsWas(string Quality, float Scale, bool Full)
{
    public string? Window { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public string Mode => PlaySettings.IsWindow(Window) ? Window! : Full ? "full" : "windowed";
}
