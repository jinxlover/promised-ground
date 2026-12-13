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
    private static string? _listening, _why; private static KeyClash? _clash; // v0.1.2 (ui-build W4): a key taken from another deed waits here, under its row, until that deed has a new one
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
    private static readonly string[] Named = ["Space", "Shift", "Ctrl", "Alt", "Tab", "Backspace", "Home", "End", "Insert", "Delete", "PageUp", "PageDown", "Up", "Down", "Left", "Right", "Enter", "KpDecimal", /* v0.3.2 (contract): calls from orbit in W A S D */ "CapsLock"];
    /// <summary>A function key or one of <see cref="Named"/> pressed this frame, or null.</summary>
    public static string? PressedKey(IReadOnlyList<string> pressed) { if (FunctionKey(pressed) is { } f) return f; for (var i = 0; i < pressed.Count; i++) if (Array.IndexOf(Named, pressed[i]) >= 0) return pressed[i]; return null; }

    /// <summary>Why this key can't be given to this commander's deed, or null if it can (taken by another deed is a swap, asked separately). Refused for every deed: the keys the game
    /// keeps for itself (<see cref="KeyMap.Reserved"/>: Esc, Space, F1, F2, F9, F11, F12, - and +, the camera's). Hiding the interface takes only a function key (F3 to F8, F10): it comes
    /// first of all the keys, so a letter there would be eaten from the build bar and the orders.</summary>
    public static string? Refused(string deed, string key, bool wasd)
    {
        foreach (var r in KeyMap.Reserved(wasd)) if (r == key && !KeyMap.MayTakeOwn(deed, key)) return $"{KeyMap.Shown(key)} is the game's own key.";
        if (deed == "hide" && Array.IndexOf(Functions, key) < 0) return "Function keys only: F3 to F8, F10.";
        return null;
    }

    /// <summary>The same with the whole map, for either list. Direct control's deeds may not take Esc, pause, saving, the window key F11 (<see cref="KeyMap.DirectFixed"/>), nor the keys that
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
        var key = PressedKey(pressed) ?? KeyMap.FromTyped(typed.Length > 0 ? typed[^1..] : ""); var escape = pressed.Contains("Escape");
        if (_clash is { } clash) { if (escape) { _clash = null; _why = null; } else if (key is not null) clash.Offer(map, key); key = null; } // the other deed's new key, or Back
        if (_listening is { } deed && key is not null)
        {
            if (Refused(map, deed, key) is { } why) _why = why; // the game's own keys, and for hiding anything but a function key: say why, keep listening
            else { _why = null; if (map.HeldBesides(key, deed) is { } by) _clash = new KeyClash(deed, key, by, map[deed], map.HeldBesides(key, deed, by)); /* review: a key two deeds share on purpose (E) asks a new key for both */ else Keep(host, map, deed, key, null, null); _listening = null; }
        }
        if (_listening is not null && escape) { _listening = null; _why = null; }
        // v0.1.2 (ui-build W4, B5 item 5, board q21): headings in one style: the commander's keys, the camera's, direct control's.
        // v0.3.3 (v033-panel, H05): the commander's keys in short headed groups, as the panels group them; then a list of the keys that can't be changed.
        Heading(ui, "Commander"); foreach (var (words, rows) in Grouped) { ui.Space(2); ui.Text(words, SubInk, 14); Group(ui, host, map, rows); }
        ui.Space(); Heading(ui, "Camera"); Group(ui, host, map, KeyMap.Camera); ui.Space(); Heading(ui, "Direct control"); Group(ui, host, map, KeyMap.Direct);
        ui.Space(); Heading(ui, "Fixed keys"); Fixed(ui, map);
        ui.Space(); ui.Call("keys.reset"); if (ui.Button("Reset to default keys", 220)) Reset(host, map);
    }

    private static void Heading(IUi ui, string words) => ui.Text(words, Ui.Bone, 16);
    private static readonly Vector4 SubInk = new(0.60f, 0.57f, 0.50f, 1);

    /// <summary>v0.3.3 (v033-panel, H05): the commander's deeds by heading, each deed of <see cref="KeyMap.All"/> in exactly one. A deed another track adds and puts in no line here falls
    /// into "More" (so it still shows and can be changed).</summary>
    private static readonly (string Words, string[] Deeds)[] Sections =
    [
        ("Orders", ["move", "attack", "stop", "hold", "holdfire", "patrol", "back", "reverse", "waypoint.drop"]),
        ("Squads", ["entrench", "stance.stand", "stance.crouch", "stance.prone", "getcrate", "unload", "join", "part", "line", "loose", "column", "ring"]),
        ("Guns and calls", ["artillery", "aim.field", "aim.walk", "aim.hold", "packup", "tow", "calls"]),
        ("Building", ["build", "deconstruct", "mend", "pipette", "floorup", "floordown"]), // v0.3.4 (v034-hand): Mend
        ("Finding", ["idle.squad", "idle.engineers", "idle.labourers", "idle.building", "next", "ship", "map"]),
        ("Pages", ["research", "inventory", "direct", "hide", "chat"]),
    ];
    /// <summary>The sections with their rows looked up once in <see cref="KeyMap.All"/>, and "More" last when anything is left over.</summary>
    private static readonly (string Words, (string Deed, string Says, string Classic, string Wasd)[] Rows)[] Grouped = MakeGroups();
    private static (string, (string, string, string, string)[])[] MakeGroups()
    {
        var all = new List<(string, (string, string, string, string)[])>(); var used = new HashSet<string>();
        foreach (var (words, deeds) in Sections) { var rows = new List<(string, string, string, string)>(); foreach (var d in deeds) foreach (var a in KeyMap.All) if (a.Deed == d && used.Add(d)) rows.Add(a); if (rows.Count > 0) all.Add((words, [.. rows])); }
        var more = KeyMap.All.Where(a => !used.Contains(a.Deed)).ToArray(); if (more.Length > 0) all.Add(("More", more)); return [.. all];
    }

    /// <summary>v0.3.3 (v033-panel, H05): the keys that can't be changed, one line each, read only. Two lines are made from keys the player can change (the camera spots, Fire),
    /// again only when those keys change.</summary>
    private static void Fixed(IUi ui, KeyMap map)
    {
        string s1 = map["camera.spot1"], s2 = map["camera.spot2"], s3 = map["camera.spot3"], s4 = map["camera.spot4"], fire = map["artillery"];
        if (!ReferenceEquals(s1, _spotsFrom[0]) || !ReferenceEquals(s2, _spotsFrom[1]) || !ReferenceEquals(s3, _spotsFrom[2]) || !ReferenceEquals(s4, _spotsFrom[3])) { _spotsFrom = [s1, s2, s3, s4]; _spots = $"Ctrl+{KeyMap.Shown(s1)}, {KeyMap.Shown(s2)}, {KeyMap.Shown(s3)}, {KeyMap.Shown(s4)}"; }
        if (!ReferenceEquals(fire, _smokeFrom)) { _smokeFrom = fire; _smoke = "Shift+" + KeyMap.Shown(fire); }
        foreach (var (keys, words) in FixedKeys) Line(ui, keys switch { SpotsSlot => _spots, SmokeSlot => _smoke, _ => keys }, words);
    }
    private static void Line(IUi ui, string keys, string words) { if (ui is Ui u) u.Pair(keys, words, 190); else ui.Text(keys + ": " + words, null, 14); }
    private const string SpotsSlot = "#spots", SmokeSlot = "#smoke";
    private static string[] _spotsFrom = ["", "", "", ""]; private static string _spots = "", _smokeFrom = "", _smoke = "";
    private static readonly (string Keys, string Words)[] FixedKeys =
    [
        ("Space", "Pause"), ("+ and -", "Faster, slower"), ("Esc", "Back one step, then the menu"), ("Ctrl+A", "The whole army"),
        ("1 to 0", "Pick a group. Twice: go there"), ("Ctrl+1 to 0", "Keep a group (loose men: a new squad)"), ("Shift+1 to 0", "Add to a group"), ("Alt+1 to 0", "Only on this number"),
        ("Shift with an order", "After what they do now"), ("Shift+click", "Add or take out"), ("Ctrl+click", "Every one of its kind on screen"), ("Double click", "Select and follow; a building: all of its kind on screen"),
        ("Right click", "Go, attack or work there"), ("Double right click", "Charge"), ("Right drag", "Line up facing the drag"), ("Ctrl+right click (squads)", "Fire here") /* v0.3.5 (v035-orders, C10) */, ("Hold Alt", "Orders, health and labels"),
        ("Hold middle, wheel", "Turn, zoom"), (SpotsSlot, "Keep a camera spot"), (SmokeSlot, "Smoke"), ("R, Shift+R", "Turn the building in hand"),
        ("Tab (build list open)", "Next page of the list"), ("Shift+Tab (build list open)", "Page back"), ("Build letters (a maker chosen)", "Make by tile; Shift: five"), ("Drag (a line in hand)", "One piece"), ("Ctrl+C, Ctrl+V, Ctrl+Z", "Copy, paste, undo buildings"), ("1 to 8 (calls lit)", "Pick a call"), ("9, 0 (calls lit)", "A squad asks: look there, send it"), ("1 to 8 (Strike in hand)", "The load. Again: crew's choice"), ("1, 2 (Lift in hand)", "Land, ropes"), ("Drag (Strike, Cover)", "The line; the circle's size"), ("Shift+click (a call)", "Keep the call in hand"), ("Right click (an aircraft)", "Move its circle or route") /* v0.3.10 (v0310-hand) */, ("Ctrl+U", "Commander"),
        ("Ctrl+S, F9", "Quick save, quick load"), ("F1, hold F2", "Battle numbers, compare (not online)"), ("F11", "Window or full screen"), ("F12, Ctrl+F12", "Developer panel, problem report"),
    ];

    /// <summary>One list's rows: the key (click it, then press another) and the deed. Under the row that listens: "Press a key"; under the row whose key is taken from another deed:
    /// the box that names that deed and waits for its new key (v0.1.2, ui-build W4: nothing is ever left without a key). A key shared on purpose says so.</summary>
    private static void Group(IUi ui, IKeysHost host, KeyMap map, (string Deed, string Says, string Classic, string Wasd)[] deeds)
    {
        foreach (var (d, says, _, _) in deeds)
        {
            ui.Call("key." + d); if (ui.Button(KeyMap.Shown(map[d]), 90) && _clash is null) { _listening = d; _why = null; } ui.SameLine(); ui.Text(says);
            if (KeyMap.SharedWith(d) is { } partner && map[partner] == map[d]) ui.Text($"Also {KeyMap.Says(partner)}", Ui.Dim, 13); // E: Entrench with a squad chosen, Turn right with nothing chosen
            if (_listening == d) { ui.Text("Press a key", Ui.Glow, 15); if (_why is not null) ui.Text(_why, Ui.Dim, 14); ui.Call("keys.cancel"); if (ui.Button("Back", 120)) { _listening = null; _why = null; } }
            if (_clash is { } c && c.Deed == d) Clash(ui, host, map, c);
        }
    }

    /// <summary>The clash box: "G is used by Artillery", then the other deed's new key (press one), Keep only once it has one, Back undoes both. A key two deeds share on purpose
    /// (E) asks a new key for each of them, one after the other.</summary>
    private static void Clash(IUi ui, IKeysHost host, KeyMap map, KeyClash c)
    {
        ui.Text(c.Second is { } two ? $"{KeyMap.Shown(c.Key)} is used by {KeyMap.Says(c.Other)} and {KeyMap.Says(two)}" : $"{KeyMap.Shown(c.Key)} is used by {KeyMap.Says(c.Other)}", Ui.Glow, 15);
        ui.Text(c.OtherKey is { } k ? $"{KeyMap.Says(c.Other)}: {KeyMap.Shown(k)}" : $"New key for {KeyMap.Says(c.Other)}", c.OtherKey is null ? Ui.Glow : Ui.Bone, 14);
        if (c.Second is { } second && c.OtherKey is not null) ui.Text(c.SecondKey is { } k2 ? $"{KeyMap.Says(second)}: {KeyMap.Shown(k2)}" : $"New key for {KeyMap.Says(second)}", c.SecondKey is null ? Ui.Glow : Ui.Bone, 14);
        if (c.Why is not null) ui.Text(c.Why, Ui.Dim, 14);
        if (c.CanKeep) { ui.Call("keys.keep"); if (ui.Button("Keep", 120)) { Keep(host, map, c.Deed, c.Key, c.Other, c.OtherKey, c.Second, c.SecondKey); _clash = null; } ui.SameLine(); }
        ui.Call("keys.back"); if (ui.Button("Back", 120)) _clash = null;
    }

    /// <summary>A key given to a deed, and another to a second one (a swap), kept and put on the map at once.</summary>
    private static void Keep(IKeysHost host, KeyMap map, string deed, string key, string? other, string? otherKey, string? second = null, string? secondKey = null)
    {
        var changed = new Dictionary<string, string>(host.Settings.Keys ?? []) { [deed] = key }; if (other is not null && otherKey is not null) changed[other] = otherKey; if (second is not null && secondKey is not null) changed[second] = secondKey;
        host.Remember(host.Settings with { Keys = changed }); map.Use(host.Settings.Wasd, changed);
    }
    private static void Use(IKeysHost host, bool wasd, bool asked = false) { host.Remember(host.Settings with { Wasd = wasd, KeysAsked = host.Settings.KeysAsked || asked }); host.Map?.Use(wasd, host.Settings.Keys ?? []); }
    /// <summary>"Reset to default keys": every key of the layout in use as it comes.</summary>
    private static void Reset(IKeysHost host, KeyMap map) { var keep = new Dictionary<string, string>(); host.Remember(host.Settings with { Keys = keep }); map.Use(host.Settings.Wasd, keep); _listening = _why = null; _clash = null; }
}

/// <summary>v0.1.2 (ui-build W4; B5 item 5, board q21, the owner: "you MUST reassign that other action before carrying on"): a key taken from another deed. Deed wants Key, which Other
/// has; Other needs a new key before this can be kept, so no deed is ever left without one. Was: Deed's key before (Other may take it: a swap). Second: a deed that shares Key with
/// Other on purpose (E: Entrench and Turn right); it needs a new key too, after Other's.</summary>
public sealed class KeyClash(string deed, string key, string other, string was, string? second = null)
{
    public string Deed { get; } = deed; public string Key { get; } = key; public string Other { get; } = other; public string Was { get; } = was; public string? Second { get; } = second;
    /// <summary>Other's new key, once one is offered that it may take; null until then.</summary>
    public string? OtherKey { get; private set; }
    /// <summary>Second's new key (after Other's); null until then, or when there is no Second.</summary>
    public string? SecondKey { get; private set; }
    /// <summary>Why the last key offered was refused, or null.</summary>
    public string? Why { get; private set; }
    /// <summary>Keep may be pressed: Other (and Second, if any) has its new key.</summary>
    public bool CanKeep => OtherKey is not null && (Second is null || SecondKey is not null);

    /// <summary>A key pressed for Other, then for Second: refused if it is the key being taken, a key the game keeps, one that deed can't take, or one a third deed has (Deed's old
    /// key is free unless a partner of Deed's shares it: Deed gives it up).</summary>
    public void Offer(KeyMap map, string key)
    {
        if (CanKeep) return; var who = OtherKey is null ? Other : Second!;
        if (key == Key) { Why = $"{KeyMap.Shown(key)} goes to {KeyMap.Says(Deed)}."; return; }
        if (KeysPage.Refused(map, who, key) is { } no) { Why = no; return; }
        if (map.HeldBesides(key, who, key == Was ? Deed : null) is { } third && !(who == Second && third == Other)) { Why = $"{KeyMap.Shown(key)} is used by {KeyMap.Says(third)}."; return; }
        if (who == Second && key == OtherKey && !KeyMap.Shared(Other, Second)) { Why = $"{KeyMap.Shown(key)} goes to {KeyMap.Says(Other)}."; return; }
        Why = null; if (who == Other) OtherKey = key; else SecondKey = key;
    }
}
