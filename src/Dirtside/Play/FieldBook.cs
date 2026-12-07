using System.Globalization;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// v0.1.2 (app; B13 gap 63): a page of the menu with one plain card for every unit, building and bug kind: its picture, its name, what it does in a line, its price
/// and a few numbers. A bug's card stays blank until our side has seen one in this war. The page's name is a [LINE SLOT] for the owner (data/interface.json app.fieldBookName).
/// </summary>
public sealed class FieldBook
{
    /// <summary>The page's name on the menu.</summary>
    public static string Title => InterfaceData.Now.App.FieldBookName is { Length: > 0 } n ? n : "[LINE SLOT]";

    public enum Shelf { Units, Buildings, Bugs }
    /// <summary>One card. Kind: the body kind's place in bodies.json (bugs only, for "seen"); -1 otherwise.</summary>
    public sealed record Entry(Shelf Shelf, string Name, string Picture, string Title, string Means, Cost Cost, float Seconds, int Crew, int Kind);

    private int _shelf, _chosen = -1;
    private static readonly Lazy<Entry[]> All = new(() => Make(BattleData.Load(), InterfaceData.Now.App.FieldBook));
    public static IReadOnlyList<Entry> Entries => All.Value;

    /// <summary>Every card, from the game's data: what the ship makes (troops and vehicles), what we build, and every bug kind.</summary>
    public static Entry[] Make(BattleData d, IReadOnlyDictionary<string, BookWords> words)
    {
        var l = new List<Entry>(); string Line(string name, string own) => words.TryGetValue(name, out var w) && w.Does != "" ? w.Does : own;
        foreach (var m in d.Makes) if (m.Made is Made.Squad or Made.Engineers or Made.Labourers or Made.Transport or Made.Officer or Made.Plough or Made.ClearingSquad)
            l.Add(new Entry(Shelf.Units, m.Name, m.Icon is { Length: > 0 } icon ? icon : CostCard.MakePicture(m.Name), m.Shown, Line(m.Name, m.Means), m.Cost, m.Seconds, 0, -1));
        foreach (var r in d.Recipes) if (r.Raises is { Length: > 0 }) l.Add(new Entry(Shelf.Units, r.Name, CostCard.RecipePicture(r.Name, Good.None), r.Shown, Line(r.Name, ""), r.Cost, r.Seconds, 0, -1));
        foreach (var b in d.Buildings) if (b.Whose == Side.Humans && (b.CanBuild || b.Does == Purpose.Headquarters)) l.Add(new Entry(Shelf.Buildings, b.Name, CostCard.BuildingPicture(b.Name), b.Shown, Line(b.Name, b.Means), b.Cost, b.Seconds, b.Crew, -1));
        for (var k = 0; k < d.Kinds.Length; k++)
        {
            var b = d.Kinds[k]; if (b.Side != "bugs") continue; var w = words.GetValueOrDefault(b.Name); var short_ = b.Name.StartsWith("bug_", StringComparison.Ordinal) ? b.Name[4..] : b.Name;
            var facts = string.Create(CultureInfo.InvariantCulture, $"Health {b.Health:0}. Speed {b.Run:0.#} m/s. Sight {b.Sight:0} m.");
            l.Add(new Entry(Shelf.Bugs, b.Name, "card.bug." + short_, w?.Name is { Length: > 0 } n ? n : short_, (w?.Does is { Length: > 0 } does ? does + "\n" : "") + facts, default, 0, 0, k));
        }
        return [.. l];
    }

    /// <summary>Has our side seen this card's bug in the war now? (Units and buildings: always.)</summary>
    public static bool Seen(Entry e, BattleSim? war) => e.Kind < 0 || war is { AtWar: true } && war.KindSeen(e.Kind);

    public void Draw(Ui ui, Vector2 at, PlayApp app)
    {
        var wide = MathF.Min(720, ui.Size.X - at.X - 16); var war = app.Context?.Live?.Sim as BattleSim;
        if (ui.Panel("page book", "", at, new Vector2(wide, ui.Size.Y - at.Y - 16), false))
        {
            ui.Text(Title, null, 22); ui.Space(); if (ui.Tabs("book shelf", ref _shelf, "Units", "Buildings", "Bugs")) _chosen = -1; ui.Space();
            const float tile = 96; var across = Math.Max(1, (int)((wide - 24) / (tile + UiStyle.Gap))); var n = 0; var entries = Entries; var top = 0f;
            for (var i = 0; i < entries.Count; i++)
            {
                var e = entries[i]; if ((int)e.Shelf != _shelf) continue; if (n++ % across != 0) ui.SameLine(); var seen = Seen(e, war);
                if (ui.Tile(seen ? e.Picture : "", seen ? e.Title : "Not seen", tile)) _chosen = i; if (i == _chosen) top = ui.LastTile.At.Y;
            }
            if (_chosen >= 0 && _chosen < entries.Count && (int)entries[_chosen].Shelf == _shelf)
            {
                var e = entries[_chosen]; if (Seen(e, war)) ui.Card(e.Picture, e.Title, e.Means, e.Cost, e.Seconds, null, e.Crew, null, top); else ui.Card("", "Not seen", "", default, 0, null, 0, null, top);
            }
        }
        ui.EndPanel();
    }
}
