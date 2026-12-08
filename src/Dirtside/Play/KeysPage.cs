using System.Numerics;

namespace Dirtside.Play;

/// <summary>What the keys page needs of the game: the settings, keeping them, and the key map of the war that is on (null in the menu before a war).</summary>
public interface IKeysHost { PlaySettings Settings { get; } void Remember(PlaySettings s); KeyMap? Map { get; } }

/// <summary>
/// The keys in the menu (docs/CONTROLS.md 2). v0.1.1 (items 6, 8, 9, 10, A3 note 20): "Camera control:" with two pictures (the arrow keys, W A S D), the one in use lit; the panning
/// speed; every key the player can change, the commander's and direct control's, click one and press another (taken: say by what and offer to swap); one "Reset to default keys"
/// at the bottom (the layout in use, every key as it comes). Only keys that can be changed are shown: the rest are learnt by playing and from the buttons on the screen.
/// The first start asks with the same two pictures. What the player chose is kept in the settings (<see cref="PlaySettings.Wasd"/>, Keys, KeysAsked, PanSpeed).
/// </summary>
public static class KeysPage
{
    private static string? _listening, _taken, _wanted, _why; private static string _wanting = "";
    private static KeyMap? _menuMap;

    /// <summary>The two pictures: the arrow keys, and W A S D (each an inverted T).</summary>
    public const string Arrows = "Arrows", Wasd = "W A S D";
    private static readonly string[] ArrowsTop = ["Up"], ArrowsBottom = ["Left", "Down", "Right"], WasdTop = ["W"], WasdBottom = ["A", "S", "D"];

    /// <summary>The function keys a deed may take (F1, F2, F9, F11, F12 are the game's own).</summary>
    private static readonly string[] Functions = ["F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12"];

    /// <summary>A function key pressed this frame (they type nothing, so the typed letters never show them), or null.</summary>
    public static string? FunctionKey(IReadOnlyList<string> pressed) { for (var i = 0; i < pressed.Count; i++) if (Array.IndexOf(Functions, pressed[i]) >= 0) return pressed[i]; return null; }

    /// <summary>Review (keys W1): keys that type nothing but a deed may still want: direct control's Shift and Space can be given back after a change, and Ctrl, Tab, Home and the
    /// like can be chosen. The commander's deeds refuse the modifiers and the arrows (<see cref="KeyMap.Reserved"/>).</summary>
    private static readonly string[] Named = ["Space", "Shift", "Ctrl", "Alt", "Tab", "Backspace", "Home", "End", "Insert", "Delete", "PageUp", "PageDown", "Up", "Down", "Left", "Right"];
    /// <summary>A function key or one of <see cref="Named"/> pressed this frame, or null.</summary>
    public static string? PressedKey(IReadOnlyList<string> pressed) { if (FunctionKey(pressed) is { } f) return f; for (var i = 0; i < pressed.Count; i++) if (Array.IndexOf(Named, pressed[i]) >= 0) return pressed[i]; return null; }

    /// <summary>Why this key can't be given to this commander's deed, or null if it can (taken by another deed is a swap, asked separately). Refused for every deed: the keys the game
    /// keeps for itself (<see cref="KeyMap.Reserved"/>: Esc, Space, F1, F2, F9, F11, F12, - and +, the camera's). Hiding the interface takes only a function key (F3 to F8, F10): it comes
    /// first of all the keys, so a letter there would be eaten from the build bar and the orders.</summary>
    public static string? Refused(string deed, string key, bool wasd)
    {
        foreach (var r in KeyMap.Reserved(wasd)) if (r == key) return $"{KeyMap.Shown(key)} is the game's own key.";
        if (deed == "hide" && Array.IndexOf(Functions, key) < 0) return "Function keys only: F3 to F8, F10.";
        return null;
    }

    /// <summary>The same with the whole map, for either list. Direct control's deeds may not take Esc, pause, saving, full screen (<see cref="KeyMap.DirectFixed"/>), nor the keys that
    /// still act while driving: "direct" (it cycles the views) and "hide". Those two may not take a key a direct-control deed has.</summary>
    public static string? Refused(KeyMap map, string deed, string key)
    {
        if (KeyMap.IsDirect(deed))
        {
            if (Array.IndexOf(KeyMap.DirectFixed, key) >= 0) return $"{KeyMap.Shown(key)} is the game's own key.";
            foreach (var through in (ReadOnlySpan<string>)["direct", "hide"]) if (map[through] == key) return $"{KeyMap.Shown(key)} is taken by: {KeyMap.Says(through)}.";
            return null;
        }
        if (Refused(deed, key, map.Wasd) is { } why) return why;
        if (deed is "direct" or "hide" && map.TakenBy(key, true) is { } d) return $"{KeyMap.Shown(key)} is taken by: {KeyMap.Says(d)}.";
        return null;
    }

    /// <summary>Why a swap can't be offered, or null: the key belongs to another deed of the same list, which would get this deed's key in return, and that deed refuses it.</summary>
    public static string? SwapRefused(KeyMap map, string deed, string key)
    {
        var by = map.TakenBy(key, KeyMap.IsDirect(deed)); if (by is null || by == deed) return null;
        return Refused(map, by, map[deed]) is null ? null : $"{KeyMap.Says(by)} can't take {KeyMap.Shown(map[deed])}.";
    }

    /// <summary>The first start asks, with the two pictures. True while it is asked.</summary>
    public static bool Ask(Ui ui, PlayApp app, Vector2 at)
    {
        if (app.Settings.KeysAsked) return false;
        if (ui.Panel("first keys", "", at, new Vector2(440, 0), false))
        {
            ui.Friendly = true;
            try
            {
                ui.Text("Camera control:", null, 24); ui.Space(4);
                ui.Call("keys.arrows"); if (ui.Keycaps(Arrows, ArrowsTop, ArrowsBottom, false)) Use(app, false, asked: true); ui.SameLine(); ui.Call("keys.wasd"); if (ui.Keycaps(Wasd, WasdTop, WasdBottom, false)) Use(app, true, asked: true);
            }
            finally { ui.Friendly = false; }
        }
        ui.EndPanel(); return true;
    }

    /// <summary>The page itself, in the menu's panel.</summary>
    public static void Draw(Ui ui, PlayApp app) => Draw(ui, app, ui.KeysPressed, ui.Typed);

    /// <summary>The page on any interface (the tests draw it on paper). Pressed and typed: the keys of this frame, for the deed that listens for one.</summary>
    public static void Draw(IUi ui, IKeysHost host, IReadOnlyList<string> pressed, string typed)
    {
        var s = host.Settings; var map = host.Map ?? (_menuMap ??= new KeyMap(s.Wasd, s.Keys)); if (map.Wasd != s.Wasd || host.Map is null) map.Use(s.Wasd, s.Keys ?? []);
        ui.Text("Keys", null, 22); ui.Space(4);
        ui.Text("Camera control:"); ui.SameLine(); ui.Call("keys.arrows"); if (ui.Keycaps(Arrows, ArrowsTop, ArrowsBottom, !s.Wasd)) Use(host, false); ui.SameLine(); ui.Call("keys.wasd"); if (ui.Keycaps(Wasd, WasdTop, WasdBottom, s.Wasd)) Use(host, true);
        ui.Space(4); var pan = host.Settings.PanSpeed; if (ui.Slider("pan", "Panning speed (%)", ref pan, PlaySettings.PanLeast, PlaySettings.PanMost, "0")) host.Remember(host.Settings with { PanSpeed = Math.Clamp(pan, PlaySettings.PanLeast, PlaySettings.PanMost) });
        CameraPrefs.Draw(ui, host); // v0.1.2 (rtsui): edge panning, look speed and invert, zoom speed, the small map's size
        ui.Space(6);
        if (_listening is { } deed)
        {
            ui.Text($"Press a key for: {KeyMap.Says(deed)}", Ui.Glow, 15); var key = PressedKey(pressed) ?? KeyMap.FromTyped(typed.Length > 0 ? typed[^1..] : ""); if (pressed.Contains("Escape")) { _listening = null; _why = null; key = null; }
            if (key is not null)
            {
                if (Refused(map, deed, key) is { } why) _why = why; // the game's own keys, and for hiding anything but a function key: say why, keep listening
                else if (SwapRefused(map, deed, key) is { } no) _why = no; // a swap would hand a deed a key it can't take
                else { _why = null; var by = map.TakenBy(key, KeyMap.IsDirect(deed)); if (by is not null && by != deed) { _taken = by; _wanted = key; } else Keep(host, map, deed, key, null, null); _listening = null; }
            }
            if (_why is not null) ui.Text(_why, Ui.Dim, 14);
            if (ui.Button("Cancel", 120)) { _listening = null; _why = null; }
        }
        if (_taken is { } other && _wanted is { } wanted && _listening is null)
        {
            ui.Text($"{KeyMap.Shown(wanted)} is taken by: {KeyMap.Says(other)}", Ui.Glow, 15);
            if (ui.Button("Swap them", 120)) { Keep(host, map, _wanting, wanted, other, map[_wanting]); _taken = _wanted = null; } ui.SameLine(); if (ui.Button("Leave it", 120)) _taken = _wanted = null;
        }
        Group(ui, map, KeyMap.All); ui.Space(); ui.Text("Direct control", Ui.Dim, 14); Group(ui, map, KeyMap.Direct);
        ui.Space(); ui.Call("keys.reset"); if (ui.Button("Reset to default keys", 220)) Reset(host, map);
    }

    private static void Group(IUi ui, KeyMap map, (string Deed, string Says, string Classic, string Wasd)[] deeds)
    {
        foreach (var (d, says, _, _) in deeds) { ui.Call("key." + d); if (ui.Button(KeyMap.Shown(map[d]), 90)) { _listening = d; _taken = null; _why = null; _wanting = d; } ui.SameLine(); ui.Text(says); }
    }

    /// <summary>A key given to a deed, and another to a second one (a swap), kept and put on the map at once.</summary>
    private static void Keep(IKeysHost host, KeyMap map, string deed, string key, string? other, string? otherKey)
    {
        var changed = new Dictionary<string, string>(host.Settings.Keys ?? []) { [deed] = key }; if (other is not null && otherKey is not null) changed[other] = otherKey;
        host.Remember(host.Settings with { Keys = changed }); map.Use(host.Settings.Wasd, changed);
    }
    private static void Use(IKeysHost host, bool wasd, bool asked = false) { host.Remember(host.Settings with { Wasd = wasd, KeysAsked = host.Settings.KeysAsked || asked }); host.Map?.Use(wasd, host.Settings.Keys ?? []); }
    /// <summary>"Reset to default keys": every key of the layout in use as it comes.</summary>
    private static void Reset(IKeysHost host, KeyMap map) { var keep = new Dictionary<string, string>(); host.Remember(host.Settings with { Keys = keep }); map.Use(host.Settings.Wasd, keep); _listening = _taken = _wanted = _why = null; }
}
