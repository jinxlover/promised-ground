using System.Globalization;
using System.Numerics;

namespace Dirtside.Play;

/// <summary>The menu's pages for loading and saving: the list on the left, what is known of the chosen one on the right.</summary>
public sealed class SavesPage(PlayApp app)
{
    private List<Saves.Entry> _list = []; private int _version = -1; private bool _was; private string _chosen = "", _name = "", _drawn = ""; private bool _sure; private readonly List<(int X, int Y, int W, Vector4 Colour)> _strips = [];

    /// <param name="save">The page for saving; otherwise the one for loading.</param>
    public void Draw(Ui ui, Vector2 at, bool save)
    {
        if (_version != app.SavesVersion || _was != save) { _list = Saves.List(); if (_was != save || _version < 0) { _chosen = save ? "" : _list.FirstOrDefault()?.File ?? ""; _name = save ? $"Planet {app.Setup.Seed}" : ""; } _version = app.SavesVersion; _was = save; _sure = false; }
        var tall = ui.Size.Y - at.Y - 16; const float wide = 440; if (ui.Panel(save ? "page save" : "page load", "", at, new Vector2(wide, tall), false))
        {
            ui.Text(save ? "Save" : "Load", null, 22); ui.Space(); if (save)
            {
                ui.Text("Name"); if (ui.TextBox("name", ref _name, 280)) _sure = false; ui.SameLine(); var file = Saves.FileFor(_name); var there = file is not null && _list.Any(e => e.File.Equals(file, StringComparison.OrdinalIgnoreCase)); if (ui.Button(there && _sure ? "Yes, replace it" : "Save", 118)) if (there && !_sure) _sure = true; else if (file is not null) { app.Save(file, _name.Trim()); _sure = false; }
                ui.Text(file is null ? "Give it a name first." : app.Saving ? "Saving..." : there && _sure ? "There is one with this name already." : "Ctrl+S saves quickly at any time, F9 goes back to that.", there && _sure ? Ui.Glow : Ui.Dim, 14); var every = app.Settings.Autosave; if (ui.Slider("every", "By itself every (min)", ref every, 0, 30, "0", "Into five places that take turns, and when you leave. 0: only when you leave.")) app.Remember(app.Settings with { Autosave = MathF.Round(every) }); ui.Space();
            }
            if (_list.Count == 0) ui.Text("There are no saves yet.", Ui.Dim); foreach (var e in _list)
            {
                if (save && e.Look?.Info.Kind != "own") continue; if (ui.Button($"{Short(e.Name)}   {Day(e.Date)}", wide - 34, e.File == _chosen)) { _chosen = e.File; _sure = false; if (save) _name = e.Name; }
            }
        }
        ui.EndPanel(); if (_list.FirstOrDefault(e => e.File == _chosen) is { } c) One(ui, at + new Vector2(wide + 12, 0), c, save);
    }

    private void One(Ui ui, Vector2 at, Saves.Entry e, bool save)
    {
        const float wide = 408, side = wide - 24, high = side * Saves.High / Saves.Wide; if (ui.Panel("page one save", "", at, new Vector2(wide, 0), false))
        {
            var i = e.Look?.Info; if (i is { Wide: > 0 }) { Strips(e); var dot = side / i.Wide; foreach (var s in _strips) ui.Box(at + new Vector2(12) + new Vector2(s.X, s.Y) * dot, new Vector2(s.W * dot + 0.5f, dot + 0.5f), s.Colour); ui.Space(high + 8); } ui.Text(e.Name, null, 18);
            if (i is null) ui.Text(e.Trouble, Ui.Glow); else { ui.Pair("Saved", e.Date.ToString("d MMMM yyyy, HH:mm", CultureInfo.InvariantCulture), 92); ui.Pair("Played", Saves.Hours(i.Played), 92); ui.Pair("War time", Saves.Hours(i.Seconds), 92); ui.Pair("The war", i.Line, 92); ui.Pair("Planet", FormattableString.Invariant($"{e.Look!.Seed}, {e.Look.War.Half / 500:0.#} km across"), 92); }
            ui.Space(); if (_sure && !save) { ui.Text("Delete it for good?", Ui.Glow); if (ui.Button("Yes, delete", 120)) { try { File.Delete(e.File); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { app.Menu.Trouble = x.Message; } _chosen = ""; _version = -1; } ui.SameLine(); if (ui.Button("No", 60)) _sure = false; }
            else if (!save) { if (i is not null && ui.Button("Load", 120)) app.Open(e.File); if (i is not null) ui.SameLine(); if (ui.Button("Delete", 80)) _sure = true; if (app.CanSave && i is not null) ui.Text("The war you are in is saved first.", Ui.Dim, 14); }
        }
        ui.EndPanel();
    }

    /// <summary>The small picture as rows of boxes; neighbours that look alike become one.</summary>
    private void Strips(Saves.Entry e)
    {
        var key = e.File + e.Date.Ticks; if (_drawn == key) return; _drawn = key; _strips.Clear(); var (p, w, h) = (e.Look!.Picture, e.Look.Info.Wide, e.Look.Info.High); (int, int, int) At(int x, int y) { var i = (y * w + x) * 3; return (p[i] & ~3, p[i + 1] & ~3, p[i + 2] & ~3); }
        static float L(int v) { var f = v / 255f; return f <= 0.04045f ? f / 12.92f : MathF.Pow((f + 0.055f) / 1.055f, 2.4f); }
        for (var y = 0; y < h; y++) for (var x = 0; x < w;) { var c = At(x, y); var n = 1; while (x + n < w && At(x + n, y) == c) n++; _strips.Add((x, y, n, new Vector4(L(c.Item1), L(c.Item2), L(c.Item3), 1))); x += n; }
    }

    private static string Short(string s) => s.Length > 30 ? s[..29] + "..." : s;
    private static string Day(DateTime d) => d.Date == DateTime.Today ? d.ToString("HH:mm", CultureInfo.InvariantCulture) : d.ToString(d.Year == DateTime.Today.Year ? "d MMM HH:mm" : "d MMM yyyy", CultureInfo.InvariantCulture);
}
