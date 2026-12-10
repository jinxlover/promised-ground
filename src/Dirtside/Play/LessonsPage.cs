using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.2.1 (track v021-bugui): the lessons page, in a war played as the bugs, where the research tree is for the humans (the same key and corner button). The lesson points the swarm has
/// (bodies carried home give them) stand at the top; under them the lessons in rows by their order (hive.json "after": a lesson waits for the one before it), each a card with its
/// picture (lesson.&lt;name&gt;), its name in the bugs' words, its price in points, known, or how far it is being learnt. Under each card its Learn button: lit when it may be picked
/// now (<see cref="LessonNow.Why"/> 0), else grey with the reason. Picking pays its points at once; one lesson is learnt at a time.
/// </summary>
public sealed class LessonsPage
{
    public bool Open;
    private readonly LessonNow[] _l = new LessonNow[32]; private readonly int[] _depth = new int[32]; private int _n; private long _asked = -100;
    private readonly Dictionary<(int, int), string> _learn = []; private readonly Dictionary<int, string> _rows = []; private string _points = ""; private int _pointsWas = -1;

    private void Ask(IWar w)
    {
        if (w.Tick - _asked < 10 && w.Tick >= _asked) return; _asked = w.Tick; _n = w is IBugWar b ? b.CopyLessons(_l) : 0;
        for (var i = 0; i < _n; i++) _depth[i] = -1; for (var i = 0; i < _n; i++) Depth(i, 0);
    }
    /// <summary>How many lessons come before it in its chain (a broken or looping chain counts as the first row).</summary>
    private int Depth(int i, int guard)
    {
        if (_depth[i] >= 0) return _depth[i]; if (guard > _n) return 0; var after = _l[i].After; var d = 0;
        for (var j = 0; j < _n; j++) if (after >= 0 && _l[j].Index == after) { d = Depth(j, guard + 1) + 1; break; } return _depth[i] = d;
    }
    private string NameOf(int index) { for (var j = 0; j < _n; j++) if (_l[j].Index == index) return BugUi.Lesson(_l[j].Name, _l[j].Shown); return ""; }

    public void Draw(PlayContext c, IUi ui, IWar w)
    {
        if (!Open) return; Ask(w); var bugs = w as IBugWar; var now = bugs?.BugSummary ?? default;
        var top = UiStyle.PanelsY; var wide = MathF.Max(420, MathF.Min(900, ui.Size.X - 12 - 172)); var at = new Vector2(12, top); var tall = MathF.Max(300, ui.Size.Y - top - 130);
        if (ui.Panel("lessons", BugUi.Word("panel.lessons", "Lessons") + "  (I)", at, new Vector2(wide, tall), false))
        {
            if (now.Points != _pointsWas) { _pointsWas = now.Points; _points = $"{BugUi.Word("count.points", "Points")} {now.Points}"; }
            ui.Text(_points, Ui.Glow, 18); ui.Text(BugUi.Word("panel.points", "Carry the dead home for points"), Ui.Dim, 13); ui.Space(4);
            if (_n == 0) ui.Text(BugUi.Word("panel.nolessons", "Nothing to learn yet"), Ui.Dim, 14);
            var room = ui is Ui u0 ? u0.Room : wide - 20; var across = Math.Max(1, (int)((room + 7) / (UiStyle.Tile + 7))); var tile = MathF.Max(UiStyle.Tile, MathF.Min(UiStyle.Tile * 1.4f, (room - (across - 1) * 7) / across));
            var most = 0; for (var i = 0; i < _n; i++) most = Math.Max(most, _depth[i]);
            for (var d = 0; d <= most; d++)
            {
                if (!_rows.TryGetValue(d, out var head)) _rows[d] = head = d == 0 ? BugUi.Word("panel.first", "First") : BugUi.Word("panel.then", "Then");
                ui.Text(head, Ui.Dim, 13);
                // the cards of this row, then their Learn buttons under them, as many to a line as fit
                for (var from = 0; from < _n;)
                {
                    var k = 0; var end = from; for (; end < _n && k < across; end++) if (_depth[end] == d) k++; if (k == 0) break;
                    var m = 0; for (var i = from; i < end; i++) if (_depth[i] == d) { if (m++ > 0) ui.SameLine(); Card(c, ui, _l[i], tile); }
                    m = 0; for (var i = from; i < end; i++) if (_depth[i] == d) { if (m++ > 0) ui.SameLine(); Learn(c, ui, _l[i], tile); }
                    from = end;
                }
                ui.Space(6);
            }
        }
        ui.EndPanel();
    }

    /// <summary>A lesson's card: its picture and name; known, learning with how far, or its price.</summary>
    private void Card(PlayContext c, IUi ui, in LessonNow l, float tile)
    {
        var name = BugUi.Lesson(l.Name, l.Shown); var picture = "lesson." + l.Name; ui.Call(picture);
        if (ui is not Ui u) { ui.Tile(picture, name, tile); return; }
        u.Tile(picture, name, tile); var spot = u.LastTile;
        var mark = l.Known ? Palette.Good : l.Learning ? Ui.Orange : default; if (mark.W > 0) ui.Box(spot.At + new Vector2(0, spot.Size.Y - UiStyle.Underline), new Vector2(l.Learning ? spot.Size.X * Math.Clamp(l.Part, 0.04f, 1) : spot.Size.X, UiStyle.Underline), mark);
        if (u.LastHover) u.Card(picture, name, l.Known ? BugUi.Word("lessonwhy.1", "Known") : PointsWords(l.Points), default, 0, null, 0, BugUi.LessonWhy(l, AfterOf(c, l)) is { } why && l.Why is 3 or 4 or 5 or 6 ? why : null);
    }

    /// <summary>The Learn button under a card: lit while it may be picked, else grey with why not.</summary>
    private void Learn(PlayContext c, IUi ui, in LessonNow l, float tile)
    {
        var off = BugUi.LessonWhy(l, AfterOf(c, l)); var words = LearnWords(l); ui.Call("learn." + l.Name);
        var pressed = ui is Ui u ? u.IconButton("order.learn", words, tile, off, l.Learning) : ui.Button(words, tile, off);
        if (!pressed) return; c.Battle.Give(new Order(OrderKind.Learn, -1, What: l.Index)); c.Deeds.Did("learn"); BugHands.Told(c); _asked = -100;
    }

    /// <summary>v0.3.3 (v033-ages): what a lesson waits for, in words: the lesson before it, or (Why 6) the Hive's work that brings the growth it needs (Short).</summary>
    private string AfterOf(PlayContext c, in LessonNow l) => l.Why == 6 && c.War is { } w ? AgesWords.WorkWord(w, AgesWords.WorkFor(w, l.Short), true) : NameOf(l.After);

    private string LearnWords(in LessonNow l)
    {
        var key = (l.Index, l.Learning ? -1 - (int)(l.Part * 100) : l.Points); if (_learn.TryGetValue(key, out var s)) return s;
        return _learn[key] = l.Learning ? $"{BugUi.Word("lessonwhy.2", "Learning")} {l.Part * 100:0}%" : $"{BugUi.Word("button.learn", "Learn")} {l.Points}";
    }
    private readonly Dictionary<int, string> _pointsWords = [];
    private string PointsWords(int points) { if (!_pointsWords.TryGetValue(points, out var s)) _pointsWords[points] = s = $"{points} {BugUi.Word("count.points", "Points").ToLowerInvariant()}"; return s; }
}
