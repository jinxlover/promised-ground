namespace Dirtside.Play;

/// <summary>
/// v0.1.2 (rtsui; B13 gaps 38, 41, 43): the Keys page's view preferences under the panning speed: edge panning on or off, look speed and invert look (direct control and the middle
/// button), zoom speed, and the small map's size. Preferences of the player, kept in play.json; none switches old and new behaviour.
/// </summary>
public static class CameraPrefs
{
    private static readonly string[] Sizes = ["Small", "Usual", "Large"], SizeIds = ["small", "usual", "large"];

    public static void Draw(IUi ui, IKeysHost host)
    {
        var s = host.Settings;
        var edge = s.EdgePan; ui.Call("keys.edgepan"); if (ui.Toggle("Edge panning", ref edge)) host.Remember(host.Settings with { EdgePan = edge });
        var look = s.LookSpeed; if (ui.Slider("look", "Look speed (%)", ref look, PlaySettings.LookLeast, PlaySettings.LookMost, "0")) host.Remember(host.Settings with { LookSpeed = Math.Clamp(look, PlaySettings.LookLeast, PlaySettings.LookMost) });
        var invert = s.InvertLook; if (ui.Toggle("Invert look up and down", ref invert)) host.Remember(host.Settings with { InvertLook = invert });
        var zoom = s.ZoomSpeed; if (ui.Slider("zoom", "Zoom speed (%)", ref zoom, PlaySettings.ZoomLeast, PlaySettings.ZoomMost, "0")) host.Remember(host.Settings with { ZoomSpeed = Math.Clamp(zoom, PlaySettings.ZoomLeast, PlaySettings.ZoomMost) });
        var at = Math.Max(0, Array.IndexOf(SizeIds, s.SmallMap)); ui.Text("Small map"); ui.SameLine(); if (ui.Tabs("smallmap", ref at, Sizes)) host.Remember(host.Settings with { SmallMap = SizeIds[Math.Clamp(at, 0, 2)] });
    }
}
