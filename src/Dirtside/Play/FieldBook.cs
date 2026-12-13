using System.Globalization;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// v0.1.2 (app; B13 gap 63): a page of the menu with one plain card for every unit, building and bug kind: its picture, its name, what it does in a line, its price
/// and a few numbers. A bug's card stays blank until our side has seen one in this war. The page's name is a [LINE SLOT] for the owner (data/interface.json app.fieldBookName).
/// </summary>
public sealed partial class FieldBook
{
    /// <summary>The page's name on the menu.</summary>
    public static string Title => InterfaceData.Now.App.FieldBookName is { Length: > 0 } n ? n : "Field book";

    public enum Shelf { Units, Buildings, Bugs }
    /// <summary>One card. Kind: the body kind's place in bodies.json (bugs only, for "seen"); -1 otherwise.</summary>
    public sealed record Entry(Shelf Shelf, string Name, string Picture, string Title, string Means, Cost Cost, float Seconds, int Crew, int Kind);

    private int _shelf, _chosen = -1; private bool _bugs;
    private static readonly Lazy<Entry[]> All = new(() => Make(BattleData.Load(), InterfaceData.Now.App.FieldBook));
    public static IReadOnlyList<Entry> Entries => All.Value;
    /// <summary>v0.2.1 (v021-bugui): in a war played as the bugs the book is the Hive's own, in the bugs' words: the household and every bug kind, the places the Hive grows,
    /// the lessons in their order, and the shells a household may be raised in.</summary>
    private static readonly Lazy<Entry[]> Bug = new(() => MakeBugs(BattleData.Load()));
    public static IReadOnlyList<Entry> BugEntries => Bug.Value;
    private static readonly string[] BugShelves = [BugUi.Word("book.bugs", "Bugs"), BugUi.Word("book.places", "Places"), BugUi.Word("book.lessons", "Lessons"), BugUi.Word("book.shells", "Shells")];

    /// <summary>The bug player's cards: shelf 0 the household and the bug kinds, 1 the places (the Great Comb and what may be grown), 2 the lessons, 3 the shells.</summary>
    public static Entry[] MakeBugs(BattleData d)
    {
        var l = new List<Entry>();
        foreach (var m in d.Makes) if (m.Made == Made.Nest) l.Add(new Entry((Shelf)0, m.Name, CostCard.MakePicture(m.Name), BugUi.Word("place.nest", "Household"), m.Means, m.Cost, m.Seconds, 0, -1));
        for (var k = 0; k < d.Kinds.Length; k++)
        {
            var b = d.Kinds[k]; if (b.Side != "bugs") continue; var short_ = b.Name.StartsWith("bug_", StringComparison.Ordinal) ? b.Name[4..] : b.Name;
            l.Add(new Entry((Shelf)0, b.Name, "card.bug." + short_, BugUi.Kind(b.Name), string.Create(CultureInfo.InvariantCulture, $"Health {b.Health:0}. Speed {b.Run:0.#} m/s. Sight {b.Sight:0} m."), default, 0, 0, -1));
        }
        foreach (var b in d.Buildings) if (b.Whose == Side.Bugs && (b.CanBuild || b.Does == Purpose.Headquarters)) l.Add(new Entry((Shelf)1, b.Name, CostCard.BuildingPicture(b.Name), BugUi.Building(b.Name, b.Shown), b.Means, b.Cost, b.Seconds, b.Crew, -1));
        foreach (var x in d.Hive.Lessons ?? [])
        {
            var after = x.After is { Length: > 0 } a ? BugUi.Lesson(a, a) : ""; foreach (var y in d.Hive.Lessons ?? []) if (y.Name == x.After) after = BugUi.Lesson(y.Name, y.Shown);
            l.Add(new Entry((Shelf)2, x.Name, "lesson." + x.Name, BugUi.Lesson(x.Name, x.Shown), after == "" ? "" : $"{BugUi.Word("book.after", "After")}: {after}", default, x.Settle, 0, -1));
        }
        foreach (var s in d.Shells)
        {
            var shown = s.Name.Length > 0 ? char.ToUpperInvariant(s.Name[0]) + s.Name[1..] : s.Name;
            l.Add(new Entry((Shelf)3, s.Name, "shell." + s.Name, BugUi.Shell(s.Name, shown), string.Create(CultureInfo.InvariantCulture, $"Armour {s.Armour * 100:0}%, health {s.Health * 100:0}%, speed {s.Speed * 100:0}%, flame {s.Flame * 100:0}%"), default, 0, 0, -1));
        }
        return [.. l];
    }

    /// <summary>Every card, from the game's data: what the ship makes (troops and vehicles), what we build, and every bug kind.</summary>
    public static Entry[] Make(BattleData d, IReadOnlyDictionary<string, BookWords> words)
    {
        var l = new List<Entry>(); string Line(string name, string own) => words.TryGetValue(name, out var w) && w.Does != "" ? w.Does : own;
        foreach (var m in d.Makes) if (m.Made is Made.Squad or Made.Engineers or Made.MedicTeam or Made.Labourers or Made.Transport or Made.Officer or Made.Plough or Made.ClearingSquad or Made.Craft /* v0.3.10 (v0310-hand) */)
            l.Add(new Entry(Shelf.Units, m.Name, m.Icon is { Length: > 0 } icon ? icon : CostCard.MakePicture(m.Name), m.Shown, Line(m.Name, m.Means) + AirFacts(d, m.Name) /* v0.3.10 (v0310-hand, FieldBook.Air.cs) */, m.Cost, m.Seconds, 0, -1));
        Loads(l, d, words); foreach (var r in d.Recipes) if (r.Raises is { Length: > 0 }) l.Add(new Entry(Shelf.Units, r.Name, CostCard.RecipePicture(r.Name, Good.None), r.Shown, Line(r.Name, ""), r.Cost, r.Seconds, 0, -1));
        foreach (var b in d.Buildings) if (b.Whose == Side.Humans && (b.CanBuild || b.Does == Purpose.Headquarters || b.Beds > 0 && !b.CanBuild /* v0.3.3 (v033-ages): the ship's sections, so their beds can be read; v0.3.4 (v034-garrison, B23): whatever they do now */)) l.Add(new Entry(Shelf.Buildings, b.Name, CostCard.BuildingPicture(b.Name), b.Shown, Line(b.Name, b.Means) + AirFacts(d, b.Name, b.Does), b.Does == Purpose.Airstrip ? new Cost(d.Airstrip.Iron, 0, 0, 0, Stone: d.Airstrip.Stone) /* v0.3.10 (v0310-hand): a piece */ : b.Cost, b.Does == Purpose.Airstrip ? d.Airstrip.Work : b.Seconds, b.Crew, -1));
        for (var k = 0; k < d.Kinds.Length; k++)
        {
            var b = d.Kinds[k]; if (b.Side != "bugs") continue; var w = words.GetValueOrDefault(b.Name); var short_ = b.Name.StartsWith("bug_", StringComparison.Ordinal) ? b.Name[4..] : b.Name;
            var facts = string.Create(CultureInfo.InvariantCulture, $"Health {b.Health:0}. Speed {b.Run:0.#} m/s. Sight {b.Sight:0} m.");
            l.Add(new Entry(Shelf.Bugs, b.Name, "card.bug." + short_, w?.Name is { Length: > 0 } n ? n : short_, (w?.Does is { Length: > 0 } does ? does + "\n" : "") + facts + AirFacts(d, b.Name), default, 0, 0, k));
        }
        return [.. l];
    }

    /// <summary>Has our side seen this card's bug in the war now? (Units and buildings: always.)</summary>
    public static bool Seen(Entry e, BattleSim? war) => e.Kind < 0 || war is { AtWar: true } && war.KindSeen(e.Kind);
    /// <summary>v0.3: the same for an online guest's war (the host tells it what its side's records have seen).</summary>
    public static bool Seen(Entry e, Net.RemoteWar? war) => e.Kind < 0 || war is { AtWar: true } && war.KindSeen(e.Kind);
    private static bool Seen(Entry e, object? war) => war is Net.RemoteWar online ? Seen(e, online) : Seen(e, war as BattleSim);

    public void Draw(Ui ui, Vector2 at, PlayApp app)
    {
        var wide = MathF.Min(720, ui.Size.X - at.X - 16); var war = app.Context?.Live?.Sim; // v0.3: a BattleSim, or an online guest's RemoteWar
        if (ui.Panel("page book", "", at, new Vector2(wide, ui.Size.Y - at.Y - 16), false))
        {
            var bugs = BugUi.Playing(war); if (bugs != _bugs) { _bugs = bugs; _shelf = 0; _chosen = -1; } // v0.2.1 (v021-bugui): a war played as the bugs has the Hive's own book
            ui.Text(Title, null, 22); ui.Space(); if (bugs ? ui.Tabs("book shelf", ref _shelf, BugShelves) : ui.Tabs("book shelf", ref _shelf, "Units", "Buildings", "Bugs")) _chosen = -1; ui.Space();
            const float tile = 96; var across = Math.Max(1, (int)((wide - 24) / (tile + UiStyle.Gap))); var n = 0; var entries = bugs ? BugEntries : Entries; var top = 0f;
            for (var i = 0; i < entries.Count; i++)
            {
                var e = entries[i]; if ((int)e.Shelf != _shelf) continue; if (n++ % across != 0) ui.SameLine(); var seen = bugs || Seen(e, war);
                if (ui.Tile(seen ? e.Picture : "", seen ? e.Title : "Not seen", tile)) _chosen = i; if (i == _chosen) top = ui.LastTile.At.Y;
            }
            if (_chosen >= 0 && _chosen < entries.Count && (int)entries[_chosen].Shelf == _shelf)
            {
                var e = entries[_chosen]; if (bugs || Seen(e, war)) ui.Card(e.Picture, e.Title, e.Means, e.Cost, e.Seconds, null, e.Crew, null, top); else ui.Card("", "Not seen", "", default, 0, null, 0, null, top);
            }
        }
        ui.EndPanel();
    }
}
