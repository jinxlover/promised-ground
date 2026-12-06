using System.Numerics;

namespace Dirtside.Play;

/// <summary>
/// The keys in the menu (docs/CONTROLS.md 2): the two layouts, every key, click one and press another (taken: say by what and offer to swap), two buttons that put a whole layout back,
/// the two choices about the mouse, and the first question on the first start. What the player chose is kept in the settings (<see cref="PlaySettings.Wasd"/>, Keys, KeysAsked).
/// </summary>
public static class KeysPage
{
    private static string? _listening, _taken, _wanted, _why;

    /// <summary>The function keys a deed may take (F1, F2, F9, F11, F12 are the game's own).</summary>
    private static readonly string[] Functions = ["F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12"];

    /// <summary>A function key pressed this frame (they type nothing, so the typed letters never show them), or null.</summary>
    public static string? FunctionKey(IReadOnlyList<string> pressed) { for (var i = 0; i < pressed.Count; i++) if (Array.IndexOf(Functions, pressed[i]) >= 0) return pressed[i]; return null; }

    /// <summary>Why this key can't be given to this deed, or null if it can (taken by another deed is a swap, asked separately). Refused for every deed: the keys the game keeps for itself
    /// (<see cref="KeyMap.Reserved"/>: Esc, Space, F1, F2, F9, F11, F12, - and +, the camera's). Hiding the interface takes only a function key (F3 to F8, F10): it comes first of all the keys,
    /// so a letter there would be eaten from the build bar and the orders.</summary>
    public static string? Refused(string deed, string key, bool wasd)
    {
        foreach (var r in KeyMap.Reserved(wasd)) if (r == key) return $"{KeyMap.Shown(key)} is the game's own key. Pick another.";
        if (deed == "hide" && Array.IndexOf(Functions, key) < 0) return "Hiding the interface takes a function key: F3 to F8, or F10.";
        return null;
    }

    /// <summary>Why a swap can't be offered, or null: the key belongs to another deed, which would get this deed's key in return, and that deed refuses it (hiding takes only a function key).</summary>
    public static string? SwapRefused(KeyMap map, string deed, string key)
    {
        var by = map.TakenBy(key); if (by is null || by == deed) return null;
        return Refused(by, map[deed], map.Wasd) is null ? null : $"{KeyMap.Shown(key)} hides the interface, and hiding would get {KeyMap.Shown(map[deed])} in a swap. Give hiding another function key first.";
    }

    /// <summary>The first start asks, with two big buttons. True while it is asked.</summary>
    public static bool Ask(Ui ui, PlayApp app, Vector2 at)
    {
        if (app.Settings.KeysAsked) return false;
        if (ui.Panel("first keys", "", at, new Vector2(440, 0), false))
        {
            ui.Friendly = true;
            try
            {
                ui.Text("How do you move the view?", null, 24); ui.Text("Pick what your hands know. You can change it later in the menu, under Keys.", Ui.Bone, 17); ui.Space();
                ui.Call("keys.arrows"); if (ui.Button("Arrows move the view", 200)) Use(app, false, asked: true); ui.SameLine(); ui.Call("keys.wasd"); if (ui.Button("WASD moves the view", 200)) Use(app, true, asked: true);
                ui.Text("Arrows: A attacks and S stops, as in most strategy games. WASD: R attacks and Y stops.", Ui.Dim, 14);
            }
            finally { ui.Friendly = false; }
        }
        ui.EndPanel(); return true;
    }

    /// <summary>The page itself, in the menu's panel.</summary>
    public static void Draw(Ui ui, PlayApp app)
    {
        var map = app.Context?.Map ?? new KeyMap(app.Settings.Wasd, app.Settings.Keys); if (map.Wasd != app.Settings.Wasd) map.Use(app.Settings.Wasd, app.Settings.Keys);
        ui.Text("Keys", null, 22); ui.Space(4); var layout = app.Settings.Wasd ? 1 : 0; if (ui.Tabs("layout", ref layout, "Arrows move the view (Classic)", "WASD moves the view")) Use(app, layout == 1);
        ui.Space(4); if (ui.Button("Classic again", 150)) Reset(app, false); ui.SameLine(); if (ui.Button("WASD again", 150)) Reset(app, true); ui.Space(6);
        var changed = Changed(app); var hold = map.HoldToStart; if (ui.Toggle("Before the war: hold one second to start it", ref hold)) { if (hold) changed.Remove("option.hold"); else changed["option.hold"] = "off"; Keep(app, changed); }
        var points = map.DragPoints; if (ui.Toggle("Drag with one squad: only point the way they look", ref points)) { if (points) changed["option.drag"] = "points"; else changed.Remove("option.drag"); Keep(app, changed); }
        var hints = map.Hints; if (ui.Toggle("Hints by the cursor (door, cover shield, meeting point)", ref hints)) { if (hints) changed.Remove("option.hints"); else changed["option.hints"] = "off"; Keep(app, changed); } // Build 3, hands-ui
        ui.Space(6); ui.Text("Click a key, then press the one you want.", Ui.Dim, 14);
        if (_listening is { } deed)
        {
            ui.Text($"Press a key for: {Says(deed)}.   Esc: never mind", Ui.Glow, 15); var typed = FunctionKey(ui.KeysPressed) ?? KeyMap.FromTyped(ui.Typed.Length > 0 ? ui.Typed[^1..] : "");
            if (typed is not null)
            {
                if (Refused(deed, typed, map.Wasd) is { } why) _why = why; // the game's own keys, and for hiding anything but a function key: say why, keep listening
                else if (SwapRefused(map, deed, typed) is { } no) _why = no; // a swap would hand hiding a key it can't take
                else { _why = null; var by = map.TakenBy(typed); if (by is not null && by != deed) { _taken = by; _wanted = typed; } else { changed[deed] = typed; Keep(app, changed); } _listening = null; }
            }
            if (_why is not null) ui.Text(_why, Ui.Dim, 14);
            if (ui.Button("Never mind", 120)) { _listening = null; _why = null; }
        }
        if (_taken is { } other && _wanted is { } key && _listening is null)
        {
            ui.Text($"{KeyMap.Shown(key)} is taken by: {Says(other)}.", Ui.Glow, 15); if (ui.Button("Swap them", 120)) { var mine = Wanting; changed[mine] = key; changed[other] = map[mine]; Keep(app, changed); _taken = _wanted = null; } ui.SameLine(); if (ui.Button("Leave it", 120)) _taken = _wanted = null;
        }
        foreach (var (d, says, _, _) in KeyMap.All) { if (ui.Button(KeyMap.Shown(map[d]), 90)) { _listening = d; _taken = null; _why = null; Wanting = d; } ui.SameLine(); ui.Text(says); }
        ui.Space(); ui.Text("Company of Heroes 2 players: H is hold fire there for some units. Here that is " + KeyMap.Shown(map["holdfire"]) + ".", Ui.Dim, 14); ui.Space();
        foreach (var (name, keys) in app.AllKeys()) { if (name != "") { ui.Space(); ui.Text(name, Ui.Dim, 14); } foreach (var (k, what) in keys) ui.Pair(k, what, 190); }
    }
    private static string Wanting = "";

    private static string Says(string deed) { foreach (var a in KeyMap.All) if (a.Deed == deed) return a.Says; return deed; }
    private static Dictionary<string, string> Changed(PlayApp app) => new(app.Settings.Keys ?? []);
    private static void Keep(PlayApp app, Dictionary<string, string> changed) { app.Remember(app.Settings with { Keys = changed }); app.Context?.Map.Use(app.Settings.Wasd, changed); }
    private static void Use(PlayApp app, bool wasd, bool asked = false) { app.Remember(app.Settings with { Wasd = wasd, KeysAsked = app.Settings.KeysAsked || asked }); app.Context?.Map.Use(wasd, app.Settings.Keys ?? []); }
    /// <summary>A whole layout back: its keys as they come, the two choices kept.</summary>
    private static void Reset(PlayApp app, bool wasd) { var keep = new Dictionary<string, string>(); foreach (var (k, v) in app.Settings.Keys ?? []) if (k.StartsWith("option.", StringComparison.Ordinal)) keep[k] = v; app.Remember(app.Settings with { Wasd = wasd, Keys = keep }); app.Context?.Map.Use(wasd, keep); }
}
